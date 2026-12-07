namespace Art.Infra.Framework;

/// <summary>
/// 接口成功时不写请求日志（健康检查探针等高频接口），失败（5xx 或异常）仍按错误级别记录
/// </summary>
public sealed class SkipRequestLoggingMeta
{
    public static readonly SkipRequestLoggingMeta Instance = new();

    private SkipRequestLoggingMeta()
    {
    }
}
