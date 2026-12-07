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
    /// 读取 Token 对应的用户信息
    /// </summary>
    CachedUserInfo? GetUser(string tokenHash);

    /// <summary>
    /// 写入 Token 对应的用户信息
    /// </summary>
    void SetUser(string tokenHash, CachedUserInfo userInfo, TimeSpan ttl);

    /// <summary>
    /// 删除 Token 对应的用户信息
    /// </summary>
    void RemoveUsers(IEnumerable<string> tokenHashes);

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

    public void SetUser(string tokenHash, CachedUserInfo userInfo, TimeSpan ttl)
    {
        var seconds = (int)Math.Ceiling(ttl.TotalSeconds);
        if (seconds <= 0)
            return;

        _redis.Set(CacheKeys.UserToken(tokenHash), JsonSerializer.Serialize(userInfo), seconds);
    }

    public void RemoveUsers(IEnumerable<string> tokenHashes)
    {
        var keys = tokenHashes.Distinct().Select(CacheKeys.UserToken).ToArray();
        if (keys.Length > 0)
            _redis.Del(keys);
    }

    public long GetLoginFailures(string identifier)
    {
        var value = _redis.Get<string>(CacheKeys.LoginFailCount(identifier));
        return long.TryParse(value, out var count) ? count : 0;
    }

    public long IncrementLoginFailures(string identifier, TimeSpan window)
    {
        var key = CacheKeys.LoginFailCount(identifier);
        var count = _redis.Incr(key);
        if (count == 1)
            _redis.Expire(key, window);
        return count;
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
