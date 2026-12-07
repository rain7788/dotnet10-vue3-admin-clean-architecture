namespace Art.Infra.Framework;

/// <summary>
/// 接口不记录请求体和响应体（登录、改密、刷新 Token 等包含凭据的接口）
/// 仍会记录路径、状态码、耗时等元数据
/// </summary>
public sealed class SkipBodyLoggingMeta
{
    public static readonly SkipBodyLoggingMeta Instance = new();

    private SkipBodyLoggingMeta()
    {
    }
}
