using Art.Infra.Logging;
using Serilog.Events;
using Serilog.Parsing;
using Xunit;

namespace Art.Tests.Framework.Logging;

public class DailyMySqlSinkTests
{
    [Fact]
    public void Dispose_WritesAllQueuedLogs()
    {
        var written = new List<LogEvent>();
        var sink = new DailyMySqlSink(batch =>
        {
            lock (written)
                written.AddRange(batch);
            return Task.CompletedTask;
        }, batchSize: 10, flushInterval: TimeSpan.FromMinutes(1), queueCapacity: 1000);

        for (var i = 0; i < 25; i++)
            sink.Emit(CreateEvent());

        sink.Dispose();

        Assert.Equal(25, written.Count);
        Assert.Equal(0, sink.DroppedCount);
    }

    [Fact]
    public void FullQueue_DropsNewLogs_WithoutBlocking()
    {
        var release = new ManualResetEventSlim();
        var sink = new DailyMySqlSink(_ =>
        {
            release.Wait();
            return Task.CompletedTask;
        }, batchSize: 1, flushInterval: TimeSpan.FromMilliseconds(1), queueCapacity: 5);

        for (var i = 0; i < 100; i++)
            sink.Emit(CreateEvent());

        Assert.True(sink.DroppedCount > 0);
        release.Set();
        sink.Dispose();
    }

    [Fact]
    public void FailedWrites_AreCounted()
    {
        var sink = new DailyMySqlSink(_ => throw new InvalidOperationException("db down"),
            batchSize: 5, flushInterval: TimeSpan.FromMilliseconds(1), queueCapacity: 100);

        for (var i = 0; i < 5; i++)
            sink.Emit(CreateEvent());
        sink.Dispose();

        Assert.Equal(5, sink.FailedCount);
    }

    [Fact]
    public void ExtractProperties_KeepsBodiesOutOfPropertiesJson_AndMasksThem()
    {
        var logEvent = CreateEvent(
            new LogEventProperty("Request", new ScalarValue("""{"password":"pwd-123"}""")),
            new LogEventProperty("Response", new ScalarValue("""{"token":"sc_abc"}""")),
            new LogEventProperty("RequestMethod", new ScalarValue("POST")),
            new LogEventProperty("RequestPath", new ScalarValue("/admin/system/user/update")));

        var properties = DailyMySqlSink.ExtractProperties(logEvent);

        Assert.DoesNotContain("pwd-123", properties.Json);
        Assert.DoesNotContain("Request\"", properties.Json);
        Assert.DoesNotContain("pwd-123", properties.Request);
        Assert.DoesNotContain("sc_abc", properties.Response);
        Assert.Equal("POST", properties.RequestMethod);
        Assert.Equal("/admin/system/user/update", properties.RequestPath);
    }

    private static LogEvent CreateEvent(params LogEventProperty[] properties)
    {
        return new LogEvent(
            DateTimeOffset.Now,
            LogEventLevel.Information,
            null,
            new MessageTemplateParser().Parse("test"),
            properties);
    }
}
