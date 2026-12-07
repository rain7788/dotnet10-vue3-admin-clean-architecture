using Art.Infra.Framework;
using Microsoft.AspNetCore.Http;
using Serilog.Events;

namespace Art.Infra.Logging;

/// <summary>
/// 请求日志级别：与 Serilog 默认规则一致（异常或 5xx 为 Error，其余为 Information），
/// 标记 SkipRequestLogging 的接口成功时降为 Verbose，不进入日志库
/// </summary>
public static class RequestLogLevel
{
    public static LogEventLevel Resolve(HttpContext context, double elapsedMilliseconds, Exception? exception)
    {
        if (exception != null || context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
            return LogEventLevel.Error;

        return context.GetEndpoint()?.Metadata.GetMetadata<SkipRequestLoggingMeta>() != null
            ? LogEventLevel.Verbose
            : LogEventLevel.Information;
    }
}
