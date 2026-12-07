using System.Text;
using Art.Infra.Logging;
using Microsoft.AspNetCore.Http;
using Serilog;

namespace Art.Infra.Framework.Middlewares;

/// <summary>
/// 请求/响应内容记录中间件
/// 将请求体和响应体记录到 Serilog DiagnosticContext，供日志字段提取使用。
/// - 采集阶段完成脱敏，密码、令牌等不会进入持久化日志
/// - 标记 SkipBodyLogging 的接口不记录正文
/// - 只记录 JSON 正文，文件、流和其他类型只记录元数据
/// - 响应体边写边转发，最多捕获 10KB，不缓冲完整响应
/// </summary>
public class RequestResponseLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IDiagnosticContext _diagnosticContext;

    /// <summary>
    /// 请求/响应体最大记录长度（10KB）
    /// </summary>
    internal const int MaxContentLength = 10 * 1024;

    public RequestResponseLoggingMiddleware(
        RequestDelegate next,
        IDiagnosticContext diagnosticContext)
    {
        _next = next;
        _diagnosticContext = diagnosticContext;
    }

    public async Task Invoke(HttpContext context)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<SkipBodyLoggingMeta>() != null)
        {
            await _next(context);
            return;
        }

        var requestParams = await GetRequestParamsAsync(context);
        if (!string.IsNullOrEmpty(requestParams))
            _diagnosticContext.Set("Request", requestParams);

        var originalBody = context.Response.Body;
        var captureStream = new ResponseCaptureStream(originalBody, MaxContentLength);
        context.Response.Body = captureStream;

        try
        {
            await _next(context);
        }
        finally
        {
            context.Response.Body = originalBody;
        }

        var responseBody = GetResponseBody(context, captureStream);
        if (!string.IsNullOrEmpty(responseBody))
            _diagnosticContext.Set("Response", responseBody);
    }

    /// <summary>
    /// 获取请求参数
    /// GET/DELETE: 返回脱敏后的 QueryString
    /// POST/PUT/PATCH: 返回脱敏后的 JSON 请求体；非 JSON 或超长时只记录说明
    /// </summary>
    private static async Task<string> GetRequestParamsAsync(HttpContext context)
    {
        try
        {
            var request = context.Request;

            if (HttpMethods.IsGet(request.Method) || HttpMethods.IsDelete(request.Method))
                return SensitiveDataMasker.MaskQueryString(request.QueryString.Value) ?? string.Empty;

            if (!HttpMethods.IsPost(request.Method) && !HttpMethods.IsPut(request.Method) && !HttpMethods.IsPatch(request.Method))
                return string.Empty;

            if (request.ContentLength is 0)
                return string.Empty;

            if (!IsJson(request.ContentType))
                return $"[{request.ContentType ?? "unknown"} 正文未记录]";

            if (request.ContentLength > MaxContentLength)
                return "[Content too large]";

            // 启用请求体缓冲（允许后续模型绑定再次读取）
            request.EnableBuffering();
            request.Body.Seek(0, SeekOrigin.Begin);

            var buffer = new char[MaxContentLength + 1];
            using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
            var read = await reader.ReadBlockAsync(buffer, 0, buffer.Length);
            request.Body.Seek(0, SeekOrigin.Begin);

            if (read > MaxContentLength)
                return "[Content too large]";

            return SensitiveDataMasker.MaskJson(new string(buffer, 0, read)) ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string? GetResponseBody(HttpContext context, ResponseCaptureStream captureStream)
    {
        if (captureStream.CapturedLength == 0 || !IsJson(context.Response.ContentType))
            return null;

        var body = Encoding.UTF8.GetString(captureStream.GetCapturedBytes());
        var masked = SensitiveDataMasker.MaskJson(body);
        return captureStream.Truncated ? masked + "... [truncated]" : masked;
    }

    private static bool IsJson(string? contentType)
    {
        return !string.IsNullOrEmpty(contentType) &&
               (contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase) ||
                contentType.Contains("+json", StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// 透传写入的响应流，同时最多捕获前 N 个字节用于日志
/// </summary>
internal sealed class ResponseCaptureStream : Stream
{
    private readonly Stream _inner;
    private readonly int _limit;
    private readonly MemoryStream _captured = new();

    public ResponseCaptureStream(Stream inner, int limit)
    {
        _inner = inner;
        _limit = limit;
    }

    public bool Truncated { get; private set; }

    public long CapturedLength => _captured.Length;

    public byte[] GetCapturedBytes() => _captured.ToArray();

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        _inner.Write(buffer, offset, count);
        Capture(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        _inner.Write(buffer);
        Capture(buffer);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await _inner.WriteAsync(buffer, cancellationToken);
        Capture(buffer.Span);
    }

    public override void Flush() => _inner.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => _inner.FlushAsync(cancellationToken);

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    private void Capture(ReadOnlySpan<byte> data)
    {
        var remaining = _limit - (int)_captured.Length;
        if (data.Length > remaining)
            Truncated = true;

        if (remaining > 0)
            _captured.Write(data[..Math.Min(remaining, data.Length)]);
    }
}
