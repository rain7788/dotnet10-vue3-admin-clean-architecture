using System.Text.Json;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Infra.Framework;
using RedisClient = FreeRedis.RedisClient;
using Microsoft.Extensions.DependencyInjection;

namespace Art.Infra.Cache;

/// <summary>
/// 认证状态缓存：Token 对应的用户信息、登录失败计数
/// 鉴权中间件、会话撤销和登录共用同一份 Key 规则，业务代码不直接拼接这些 Key
/// </summary>
public interface IAuthCache
{
    /// <summary>
    /// 用户信息缓存的最长有效期；撤销标记保留同样长的时间
    /// </summary>
    static readonly TimeSpan MaxUserTtl = TimeSpan.FromMinutes(10);

    /// <summary>
    /// 读取 Token 对应的用户信息
    /// </summary>
    CachedUserInfo? GetUser(string tokenHash);

    /// <summary>
    /// 写入 Token 对应的用户信息；Token 已有撤销标记时不写入并返回 false。
    /// 检查标记与写入原子完成，撤销之后不会再把撤销前查到的会话写回缓存。
    /// </summary>
    bool TrySetUser(string tokenHash, CachedUserInfo userInfo, TimeSpan ttl);

    /// <summary>
    /// 删除 Token 对应的用户信息
    /// </summary>
    void RemoveUsers(IEnumerable<string> tokenHashes);

    /// <summary>
    /// 撤销 Token：先写入撤销标记（保留 <see cref="MaxUserTtl"/>），再删除缓存的用户信息。
    /// 之后 <see cref="TrySetUser"/> 不会再写入这些 Token。
    /// </summary>
    void RevokeUsers(IEnumerable<string> tokenHashes);

    /// <summary>
    /// Token 是否在最近 <see cref="MaxUserTtl"/> 内被撤销
    /// </summary>
    bool IsRevoked(string tokenHash);

    /// <summary>
    /// 获取登录失败次数
    /// </summary>
    long GetLoginFailures(string identifier);

    /// <summary>
    /// 登录失败次数加一并返回最新值；计数窗口从第一次失败开始计算
    /// </summary>
    long IncrementLoginFailures(string identifier, TimeSpan window);

    /// <summary>
    /// 清除登录失败次数
    /// </summary>
    void ResetLoginFailures(string identifier);
}

/// <summary>
/// 基于 Redis 的认证状态缓存
/// </summary>
[Service(ServiceLifetime.Singleton)]
public class RedisAuthCache : IAuthCache
{
    private readonly RedisClient _redis;

    public RedisAuthCache(RedisClient redis)
    {
        _redis = redis;
    }

    public CachedUserInfo? GetUser(string tokenHash)
    {
        var cached = _redis.Get<string>(CacheKeys.UserToken(tokenHash));
        return string.IsNullOrEmpty(cached) ? null : JsonSerializer.Deserialize<CachedUserInfo>(cached);
    }

    /// <summary>
    /// 没有撤销标记时才写入用户信息（单节点 Redis，两个 Key 在同一个库）
    /// </summary>
    private const string SetUserUnlessRevokedScript = """
        if redis.call('EXISTS', KEYS[2]) == 1 then
            return 0
        end
        redis.call('SET', KEYS[1], ARGV[1], 'EX', ARGV[2])
        return 1
        """;

    public bool TrySetUser(string tokenHash, CachedUserInfo userInfo, TimeSpan ttl)
    {
        var seconds = (int)Math.Ceiling(ttl.TotalSeconds);
        if (seconds <= 0)
            return !IsRevoked(tokenHash);

        var written = _redis.Eval(
            SetUserUnlessRevokedScript,
            [CacheKeys.UserToken(tokenHash), CacheKeys.RevokedToken(tokenHash)],
            JsonSerializer.Serialize(userInfo),
            seconds);
        return Convert.ToInt64(written) == 1;
    }

    public void RemoveUsers(IEnumerable<string> tokenHashes)
    {
        var keys = tokenHashes.Distinct().Select(CacheKeys.UserToken).ToArray();
        if (keys.Length > 0)
            _redis.Del(keys);
    }

    public void RevokeUsers(IEnumerable<string> tokenHashes)
    {
        var hashes = tokenHashes.Distinct().ToArray();
        if (hashes.Length == 0)
            return;

        // 同一管道内按顺序执行：撤销标记先于删除缓存生效
        var seconds = (int)IAuthCache.MaxUserTtl.TotalSeconds;
        using var pipe = _redis.StartPipe();
        foreach (var hash in hashes)
            pipe.Set(CacheKeys.RevokedToken(hash), 1, seconds);
        pipe.Del(hashes.Select(CacheKeys.UserToken).ToArray());
        pipe.EndPipe();
    }

    public bool IsRevoked(string tokenHash)
    {
        return _redis.Exists(CacheKeys.RevokedToken(tokenHash));
    }

    public long GetLoginFailures(string identifier)
    {
        var value = _redis.Get<string>(CacheKeys.LoginFailCount(identifier));
        return long.TryParse(value, out var count) ? count : 0;
    }

    /// <summary>
    /// 计数和设置过期在同一个脚本内原子完成；没有过期时间的旧计数（如历史上 INCR 后进程中断）也会补上过期时间
    /// </summary>
    private const string IncrementWithWindowScript = """
        local count = redis.call('INCR', KEYS[1])
        if count == 1 or redis.call('PTTL', KEYS[1]) == -1 then
            redis.call('PEXPIRE', KEYS[1], ARGV[1])
        end
        return count
        """;

    public long IncrementLoginFailures(string identifier, TimeSpan window)
    {
        var result = _redis.Eval(
            IncrementWithWindowScript,
            [CacheKeys.LoginFailCount(identifier)],
            (long)window.TotalMilliseconds);
        return Convert.ToInt64(result);
    }

    public void ResetLoginFailures(string identifier)
    {
        _redis.Del(CacheKeys.LoginFailCount(identifier));
    }
}

/// <summary>
/// 缓存的用户信息
/// </summary>
public class CachedUserInfo
{
    public long? UserId { get; set; }
    public long? PlayerId { get; set; }
    public string? Name { get; set; }
    public string? Account { get; set; }
    public TokenType? TokenType { get; set; }
    public ClientType? ClientType { get; set; }

    /// <summary>
    /// 用户所属租户 ID
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>
    /// 是否超级管理员
    /// </summary>
    public bool IsSuper { get; set; }

    /// <summary>
    /// 令牌过期时间，缓存命中时仍需校验
    /// </summary>
    public DateTime ExpiresAt { get; set; }
}
