using MySqlConnector;
using Serilog;
using Serilog.Configuration;
using Serilog.Core;
using Serilog.Events;
using System.Text.Json;
using System.Threading.Channels;

namespace Art.Infra.Logging;

/// <summary>
/// 自定义 MySQL Sink - 支持按天分表
/// 日志会写入当天对应的表 logs_YYYYMMDD
/// - Emit 只写入有界队列，不阻塞请求线程；队列满时丢弃新日志并计数
/// - 单个后台消费者按批量或时间间隔写库
/// - Dispose 时停止接收并在超时时间内排空队列
/// </summary>
public class DailyMySqlSink : ILogEventSink, IDisposable
{
    /// <summary>
    /// 队列容量（超过后丢弃新日志）
    /// </summary>
    internal const int DefaultQueueCapacity = 10_000;

    /// <summary>
    /// 关闭时等待日志写完的最长时间
    /// </summary>
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(10);

    private readonly Func<IReadOnlyList<LogEvent>, Task> _writeBatch;
    private readonly int _batchSize;
    private readonly TimeSpan _flushInterval;
    private readonly Channel<LogEvent> _queue;
    private readonly Task _consumer;
    private long _droppedCount;
    private long _failedCount;
    private int _disposed;

    private readonly string _connectionString;
    private readonly DailyLogTableManager? _tableManager;

    public DailyMySqlSink(
        string connectionString,
        int batchSize = 50,
        TimeSpan? flushInterval = null)
        : this(connectionString, null, batchSize, flushInterval, DefaultQueueCapacity)
    {
    }

    /// <summary>
    /// 测试用：自定义批量写入逻辑
    /// </summary>
    internal DailyMySqlSink(
        Func<IReadOnlyList<LogEvent>, Task> writeBatch,
        int batchSize,
        TimeSpan? flushInterval,
        int queueCapacity)
        : this(string.Empty, writeBatch, batchSize, flushInterval, queueCapacity)
    {
    }

    private DailyMySqlSink(
        string connectionString,
        Func<IReadOnlyList<LogEvent>, Task>? writeBatch,
        int batchSize,
        TimeSpan? flushInterval,
        int queueCapacity)
    {
        _connectionString = connectionString;
        _tableManager = writeBatch == null ? new DailyLogTableManager(connectionString) : null;
        _writeBatch = writeBatch ?? (logs => WriteBatchAsync(logs.ToList()));
        _batchSize = batchSize;
        _flushInterval = flushInterval ?? TimeSpan.FromSeconds(2);
        _queue = Channel.CreateBounded<LogEvent>(new BoundedChannelOptions(queueCapacity)
        {
            // Wait 模式下 TryWrite 在队列满时立即返回 false，不阻塞调用方，便于统计丢弃数
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
        _consumer = Task.Run(ConsumeAsync);
    }

    /// <summary>
    /// 因队列已满被丢弃的日志数
    /// </summary>
    public long DroppedCount => Interlocked.Read(ref _droppedCount);

    /// <summary>
    /// 写入数据库失败的日志数
    /// </summary>
    public long FailedCount => Interlocked.Read(ref _failedCount);

    public void Emit(LogEvent logEvent)
    {
        if (Volatile.Read(ref _disposed) == 1 || !_queue.Writer.TryWrite(logEvent))
            Interlocked.Increment(ref _droppedCount);
    }

    private async Task ConsumeAsync()
    {
        var batch = new List<LogEvent>(_batchSize);
        var reader = _queue.Reader;

        while (await reader.WaitToReadAsync().ConfigureAwait(false))
        {
            var deadline = DateTime.UtcNow + _flushInterval;
            while (batch.Count < _batchSize)
            {
                if (reader.TryRead(out var logEvent))
                {
                    batch.Add(logEvent);
                    continue;
                }

                var remaining = deadline - DateTime.UtcNow;
                if (remaining <= TimeSpan.Zero)
                    break;

                using var timeout = new CancellationTokenSource(remaining);
                try
                {
                    if (!await reader.WaitToReadAsync(timeout.Token).ConfigureAwait(false))
                        break;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            await WriteSafelyAsync(batch).ConfigureAwait(false);
            batch.Clear();
        }
    }

    private async Task WriteSafelyAsync(List<LogEvent> batch)
    {
        if (batch.Count == 0)
            return;

        try
        {
            await _writeBatch(batch).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // 日志写入失败不应影响应用程序
            var failed = Interlocked.Add(ref _failedCount, batch.Count);
            Console.Error.WriteLine($"Failed to write {batch.Count} logs to MySQL (total failed: {failed}): {ex.Message}");
        }
    }

    private async Task WriteBatchAsync(List<LogEvent> logs)
    {
        // 按日期分组
        var groupedByDate = logs.GroupBy(l => l.Timestamp.LocalDateTime.Date);

        foreach (var group in groupedByDate)
        {
            var date = group.Key;
            var tableName = DailyLogTableManager.GetTableName(date);

            // 确保表存在
            await _tableManager!.EnsureTableExistsAsync(date);

            // 批量插入
            await InsertLogsAsync(tableName, group.ToList());
        }
    }

    private async Task InsertLogsAsync(string tableName, List<LogEvent> logs)
    {
        await using var connection = new MySqlConnection(_connectionString);
        await connection.OpenAsync();

        var sql = $@"
INSERT INTO `{tableName}` 
(`timestamp`, `level`, `template`, `message`, `exception`, `properties`, `_ts`,
 `request_path`, `request_method`, `status_code`, `request_id`, `ip_address`, `user_id`, `user_name`, `elapsed`,
 `request`, `response`)
VALUES 
(@timestamp, @level, @template, @message, @exception, @properties, @ts,
 @request_path, @request_method, @status_code, @request_id, @ip_address, @user_id, @user_name, @elapsed,
 @request, @response)";

        foreach (var log in logs)
        {
            try
            {
                await using var command = new MySqlCommand(sql, connection);

                var properties = ExtractProperties(log);

                command.Parameters.AddWithValue("@timestamp", log.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fffzzz"));
                command.Parameters.AddWithValue("@level", log.Level.ToString());
                command.Parameters.AddWithValue("@template", log.MessageTemplate.Text ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@message", log.RenderMessage() ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@exception", log.Exception?.ToString() ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@properties", properties.Json ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@ts", log.Timestamp.LocalDateTime);

                // 提取的字段
                command.Parameters.AddWithValue("@request_path", properties.RequestPath ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@request_method", properties.RequestMethod ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@status_code", properties.StatusCode.HasValue ? properties.StatusCode.Value : DBNull.Value);
                command.Parameters.AddWithValue("@request_id", properties.RequestId ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@ip_address", properties.IpAddress ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@user_id", properties.UserId ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@user_name", properties.UserName ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@elapsed", properties.Elapsed.HasValue ? properties.Elapsed.Value : DBNull.Value);
                command.Parameters.AddWithValue("@request", properties.Request ?? (object)DBNull.Value);
                command.Parameters.AddWithValue("@response", properties.Response ?? (object)DBNull.Value);

                await command.ExecuteNonQueryAsync();
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _failedCount);
                Console.Error.WriteLine($"Failed to insert log: {ex.Message}");
            }
        }
    }

    internal static ExtractedProperties ExtractProperties(LogEvent logEvent)
    {
        var result = new ExtractedProperties();
        var propertiesDict = new Dictionary<string, object?>();

        foreach (var property in logEvent.Properties)
        {
            var value = GetPropertyValue(property.Value);

            // 请求/响应正文已有独立字段，不在 properties 中重复保存
            if (property.Key is not ("Request" or "Response"))
                propertiesDict[property.Key] = value;

            // 提取常用字段
            switch (property.Key)
            {
                case "RequestPath":
                    result.RequestPath = value?.ToString();
                    break;
                case "RequestMethod":
                    result.RequestMethod = value?.ToString();
                    break;
                case "StatusCode":
                    if (int.TryParse(value?.ToString(), out var statusCode))
                        result.StatusCode = statusCode;
                    break;
                case "RequestId":
                    result.RequestId = value?.ToString();
                    break;
                case "IpAddress":
                    result.IpAddress = value?.ToString();
                    break;
                case "UserId":
                    result.UserId = value?.ToString();
                    break;
                case "UserName":
                    result.UserName = value?.ToString();
                    break;
                case "Elapsed":
                    if (decimal.TryParse(value?.ToString(), out var elapsed))
                        result.Elapsed = elapsed;
                    break;
                case "Request":
                    result.Request = TruncateContent(SensitiveDataMasker.MaskJson(value?.ToString()), 10 * 1024); // 限制 10KB
                    break;
                case "Response":
                    result.Response = TruncateContent(SensitiveDataMasker.MaskJson(value?.ToString()), 10 * 1024); // 限制 10KB
                    break;
            }
        }

        result.Json = JsonSerializer.Serialize(propertiesDict);
        return result;
    }

    /// <summary>
    /// 截断内容，超过限制大小则截断并添加提示
    /// </summary>
    private static string? TruncateContent(string? content, int maxLength)
    {
        if (string.IsNullOrEmpty(content) || content.Length <= maxLength)
            return content;

        return content.Substring(0, maxLength) + SensitiveDataMasker.TruncatedSuffix;
    }

    private static object? GetPropertyValue(LogEventPropertyValue propertyValue)
    {
        return propertyValue switch
        {
            ScalarValue sv => sv.Value,
            SequenceValue seqv => seqv.Elements.Select(GetPropertyValue).ToArray(),
            StructureValue stv => stv.Properties.ToDictionary(p => p.Name, p => GetPropertyValue(p.Value)),
            DictionaryValue dv => dv.Elements.ToDictionary(kvp => GetPropertyValue(kvp.Key)?.ToString() ?? "", kvp => GetPropertyValue(kvp.Value)),
            _ => propertyValue.ToString()
        };
    }

    internal class ExtractedProperties
    {
        public string? Json { get; set; }
        public string? RequestPath { get; set; }
        public string? RequestMethod { get; set; }
        public int? StatusCode { get; set; }
        public string? RequestId { get; set; }
        public string? IpAddress { get; set; }
        public string? UserId { get; set; }
        public string? UserName { get; set; }
        public decimal? Elapsed { get; set; }
        public string? Request { get; set; }
        public string? Response { get; set; }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        // 停止接收新日志，等待队列中的日志写完
        _queue.Writer.TryComplete();
        try
        {
            if (!_consumer.Wait(ShutdownTimeout))
                Console.Error.WriteLine($"MySQL log sink did not drain within {ShutdownTimeout.TotalSeconds}s");
        }
        catch (AggregateException ex)
        {
            Console.Error.WriteLine($"MySQL log sink stopped with error: {ex.InnerException?.Message}");
        }

        var dropped = DroppedCount;
        if (dropped > 0)
            Console.Error.WriteLine($"MySQL log sink dropped {dropped} logs because the queue was full");
    }
}

/// <summary>
/// Serilog 配置扩展
/// </summary>
public static class DailyMySqlSinkExtensions
{
    /// <summary>
    /// 配置按天分表的 MySQL 日志写入
    /// </summary>
    /// <param name="loggerConfiguration">Logger 配置</param>
    /// <param name="connectionString">MySQL 连接字符串</param>
    /// <param name="restrictedToMinimumLevel">最小日志级别</param>
    /// <param name="batchSize">批量写入大小</param>
    /// <param name="flushInterval">刷新间隔</param>
    /// <returns></returns>
    public static LoggerConfiguration DailyMySQL(
        this LoggerSinkConfiguration loggerConfiguration,
        string connectionString,
        LogEventLevel restrictedToMinimumLevel = LogEventLevel.Information,
        int batchSize = 50,
        TimeSpan? flushInterval = null)
    {
        return loggerConfiguration.Sink(
            new DailyMySqlSink(connectionString, batchSize, flushInterval),
            restrictedToMinimumLevel);
    }
}
