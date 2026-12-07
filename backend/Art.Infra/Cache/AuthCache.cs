using System.Text.Json;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Infra.Framework;
using RedisClient = FreeRedis.RedisClient;
using Microsoft.Extensions.DependencyInjection;

namespace Art.Infra.Cache;

/// <summary>
/// 认证状态缓存：Token 对应的用户信息
/// 鉴权中间件和会话撤销共用同一份 Key 规则，业务代码不直接拼接这些 Key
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
