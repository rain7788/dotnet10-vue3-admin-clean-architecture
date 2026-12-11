namespace Art.Domain.Constants;

/// <summary>
/// Redis Key 常量管理
/// </summary>
public static class CacheKeys
{
    private const string Prefix = "sc:";

    /// <summary>
    /// 用户 Token 缓存
    /// </summary>
    public static string UserToken(string tokenHash) => $"{Prefix}ut:{tokenHash}";

    /// <summary>
    /// 已撤销 Token 标记（短期保留，防止并发请求把已撤销的会话写回缓存）
    /// </summary>
    public static string RevokedToken(string tokenHash) => $"{Prefix}ut:revoked:{tokenHash}";

    /// <summary>
    /// 登录失败计数
    /// </summary>
    public static string LoginFailCount(string identifier) => $"{Prefix}login:fail:{identifier}";

    /// <summary>
    /// Demo：消息队列（Redis List）
    /// </summary>
    public static string DemoMessageQueue => $"{Prefix}demo:mq";

    /// <summary>
    /// Demo：队列接口限流计数器
    /// </summary>
    public static string DemoQueueRateLimit => $"{Prefix}demo:mq:rate";

    /// <summary>
    /// Demo：延迟消息队列（Redis Sorted Set）
    /// </summary>
    public static string DemoDelayQueue => $"{Prefix}demo:dq";

    /// <summary>
    /// Demo：延迟队列接口限流计数器
    /// </summary>
    public static string DemoDelayQueueRateLimit => $"{Prefix}demo:dq:rate";

    /// <summary>
    /// 内置菜单与权限启动同步锁（配合 RedisLockExtensions，不手工加 lock: 前缀）
    /// </summary>
    public static string BuiltinMenuSyncLock => $"{Prefix}menu:sync";
}
