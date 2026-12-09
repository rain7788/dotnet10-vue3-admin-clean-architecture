using Art.Core.Shared;
using Art.Domain.Constants;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Cache;
using Art.Infra.Common;
using Art.Infra.Framework;
using Art.Tests.TestSupport;
using Xunit;
using static Art.Tests.Integration.IntegrationEnvironment;

namespace Art.Tests.Integration;

/// <summary>
/// RedisAuthCache 在真实 Redis 下的行为（Lua 脚本、管道顺序、过期时间）
/// </summary>
[Trait("Category", "Integration")]
public class RedisAuthCacheTests
{
    private static readonly object[] LoginOnly = [new ApiMeta { AuthType = TokenType.平台端 }, PermissionMeta.AnyAdmin];

    [IntegrationFact(IntegrationDependency.Redis)]
    public void LoginFailures_IncrementAtomically_AndHealCountersWithoutExpiry()
    {
        using var redis = CreateRedis();
        var cache = new RedisAuthCache(redis);
        var identifier = $"it:{Guid.NewGuid():N}";
        var key = CacheKeys.LoginFailCount(identifier);
        var window = TimeSpan.FromHours(24);

        Assert.Equal(1, cache.IncrementLoginFailures(identifier, window));
        Assert.Equal(2, cache.IncrementLoginFailures(identifier, window));
        Assert.InRange(redis.PTtl(key), 1, (long)window.TotalMilliseconds);
        Assert.Equal(2, cache.GetLoginFailures(identifier));

        // 旧版本 INCR 后进程中断会留下没有过期时间的计数
        redis.Set(key, 5);
        Assert.Equal(-1, redis.PTtl(key));
        Assert.Equal(6, cache.IncrementLoginFailures(identifier, window));
        Assert.InRange(redis.PTtl(key), 1, (long)window.TotalMilliseconds);

        cache.ResetLoginFailures(identifier);
        Assert.Equal(0, cache.GetLoginFailures(identifier));
    }

    [IntegrationFact(IntegrationDependency.Redis)]
    public void RevokeUsers_WritesMarkerAndDeletesCachedUser()
    {
        using var redis = CreateRedis();
        var cache = new RedisAuthCache(redis);
        var hash = $"it-{Guid.NewGuid():N}";
        Assert.True(cache.TrySetUser(hash, new CachedUserInfo { UserId = 1, TokenType = TokenType.平台端, ExpiresAt = DateTime.Now.AddHours(1) }, TimeSpan.FromMinutes(5)));

        cache.RevokeUsers([hash, hash]);

        Assert.Null(cache.GetUser(hash));
        Assert.True(cache.IsRevoked(hash));
        Assert.InRange(redis.Ttl(CacheKeys.RevokedToken(hash)), 1, (long)IAuthCache.MaxUserTtl.TotalSeconds);
    }

    [IntegrationFact(IntegrationDependency.Redis)]
    public void TrySetUser_WritesWithTtl_AndRefusesRevokedToken()
    {
        using var redis = CreateRedis();
        var cache = new RedisAuthCache(redis);
        var info = new CachedUserInfo { UserId = 1, TokenType = TokenType.平台端, ExpiresAt = DateTime.Now.AddHours(1) };
        var active = $"it-{Guid.NewGuid():N}";
        var revoked = $"it-{Guid.NewGuid():N}";

        Assert.True(cache.TrySetUser(active, info, TimeSpan.FromMinutes(5)));
        Assert.Equal(1, cache.GetUser(active)?.UserId);
        Assert.InRange(redis.Ttl(CacheKeys.UserToken(active)), 1, 300);

        cache.RevokeUsers([revoked]);
        Assert.False(cache.TrySetUser(revoked, info, TimeSpan.FromMinutes(5)));
        Assert.False(redis.Exists(CacheKeys.UserToken(revoked)));
    }

    [IntegrationFact(IntegrationDependency.Redis)]
    public async Task SessionRevokedWhileMiddlewareLoadsUser_IsNotCached()
    {
        using var redis = CreateRedis();
        var redisCache = new RedisAuthCache(redis);
        var cache = new ConcurrentReaderProbe(redisCache);
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db, cache);
        var token = await harness.LoginAsync(db.AddUser("user"));

        var revokeMidRequest = new OnceBeforeQuery("sys_user", async () =>
        {
            await using var context = db.CreateDbContext();
            await new TokenService(context, cache).RevokeSessionAsync(token);
        });
        harness.Interceptors.Add(revokeMidRequest);

        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
        Assert.True(revokeMidRequest.Fired);
        Assert.Null(cache.GetUser(TokenHelper.Hash(token)));
        Assert.Empty(cache.ServedRevoked);

        harness.Interceptors.Clear();
        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
    }
}
