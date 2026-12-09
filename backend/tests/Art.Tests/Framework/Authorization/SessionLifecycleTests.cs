using Art.Core.Services.Admin.System;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Cache;
using Art.Infra.Common;
using Art.Infra.Framework;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Art.Tests.Framework.Authorization;

/// <summary>
/// 会话生命周期：退出、改密、禁用、重置密码后旧会话立即失效
/// </summary>
public class SessionLifecycleTests
{
    private static readonly object[] LoginOnly = [new ApiMeta { AuthType = TokenType.平台端 }, PermissionMeta.AnyAdmin];

    [Fact]
    public async Task Logout_InvalidatesAccessTokenRefreshTokenAndCache()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var user = db.AddUser("user");
        string refreshToken;
        string token;
        await using (var context = db.CreateDbContext())
        {
            var issued = await new Art.Core.Shared.TokenService(context, harness.Cache).CreateTokenAsync(user.Id, TokenType.平台端);
            token = issued.Token;
            refreshToken = issued.RefreshToken;
        }

        Assert.True((await harness.InvokeAsync(token, LoginOnly)).NextCalled);
        Assert.NotEmpty(harness.Cache.CachedTokenHashes);

        using (var scope = new AdminScope(db, user, harness.Cache))
        {
            scope.User.AccessToken = token;
            await scope.Users.LogoutAsync();
        }

        Assert.Empty(harness.Cache.CachedTokenHashes);
        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
        using (var scope = new AdminScope(db, user, harness.Cache))
            await Assert.ThrowsAsync<UnauthorizedException>(() => scope.Users.RefreshTokenAsync(refreshToken));
    }

    [Fact]
    public async Task ChangePassword_RevokesOtherSessions_KeepsCurrentSession()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var user = db.AddUser("user");
        var current = await harness.LoginAsync(user);
        var otherDevice = await harness.LoginAsync(user);
        await harness.InvokeAsync(otherDevice, LoginOnly);

        using (var scope = new AdminScope(db, user, harness.Cache))
        {
            scope.User.AccessToken = current;
            await scope.Users.ChangePasswordAsync(new ChangePasswordRequest { OldPassword = "old-password", NewPassword = "new-password" });
        }

        Assert.True((await harness.InvokeAsync(current, LoginOnly)).NextCalled);
        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(otherDevice, LoginOnly));
    }

    [Fact]
    public async Task DisablingUser_RevokesCachedSessionsImmediately()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var root = db.AddUser("root", isSuper: true);
        var user = db.AddUser("user");
        var token = await harness.LoginAsync(user);
        Assert.True((await harness.InvokeAsync(token, LoginOnly)).NextCalled);

        using (var scope = new AdminScope(db, root, harness.Cache))
            await scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = user.Id, Status = ActiveStatus.不可用 });

        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
    }

    [Fact]
    public async Task AdminResettingPassword_RevokesUserSessions()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var root = db.AddUser("root", isSuper: true);
        var user = db.AddUser("user");
        var token = await harness.LoginAsync(user);
        await harness.InvokeAsync(token, LoginOnly);

        using (var scope = new AdminScope(db, root, harness.Cache))
            await scope.Users.UpdateUserAsync(new UpdateUserRequest { Id = user.Id, Password = "reset-password" });

        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
    }

    [Fact]
    public async Task CachedUser_IsRejectedOnceTokenExpires()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("user"));
        harness.Cache.TrySetUser(TokenHelper.Hash(token), new CachedUserInfo
        {
            UserId = 1,
            TokenType = TokenType.平台端,
            ExpiresAt = DateTime.Now.AddSeconds(-1)
        }, TimeSpan.FromMinutes(10));

        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
    }

    [Fact]
    public async Task CacheLifetime_DoesNotExceedTokenLifetime()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("user"));
        var hash = TokenHelper.Hash(token);
        await using (var context = db.CreateDbContext())
        {
            await context.TokenAccess.Where(x => x.Token == hash)
                .ExecuteUpdateAsync(x => x.SetProperty(t => t.ExpirationTime, DateTime.Now.AddSeconds(30)));
        }

        await harness.InvokeAsync(token, LoginOnly);

        var cachedUntil = harness.Cache.ExpiresAtOf(hash);
        Assert.NotNull(cachedUntil);
        Assert.True(cachedUntil <= DateTime.UtcNow.AddSeconds(31));
    }

    [Fact]
    public async Task Logout_WithExpiredAccessToken_RevokesSessionByRefreshToken()
    {
        using var db = new TestDatabase();
        var user = db.AddUser("user");
        var cache = new InMemoryAuthCache();
        Art.Core.Shared.TokenInfo issued;
        await using (var context = db.CreateDbContext())
        {
            issued = await new Art.Core.Shared.TokenService(context, cache).CreateTokenAsync(user.Id, TokenType.平台端);
            await context.TokenAccess.ExecuteUpdateAsync(x => x.SetProperty(t => t.ExpirationTime, DateTime.Now.AddMinutes(-1)));
        }

        // 退出接口允许匿名：过期的 AccessToken 无法登录态鉴权，凭请求体中的 RefreshToken 吊销
        using (var scope = new AdminScope(db, cache))
        {
            scope.User.AccessToken = issued.Token;
            await scope.Users.LogoutAsync(issued.RefreshToken);
        }

        using (var scope = new AdminScope(db, cache))
            await Assert.ThrowsAsync<UnauthorizedException>(() => scope.Users.RefreshTokenAsync(issued.RefreshToken));
    }

    [Fact]
    public async Task SessionRevokedWhileMiddlewareLoadsUser_IsNotWrittenBackToCache()
    {
        using var db = new TestDatabase();
        var memory = new InMemoryAuthCache();
        var probe = new ConcurrentReaderProbe(memory);
        var harness = new AuthorizationHarness(db, probe);
        var user = db.AddUser("user");
        var token = await harness.LoginAsync(user);

        // 中间件已从数据库确认 Token 有效、尚未写入缓存时，会话被吊销
        var revokeMidRequest = new OnceBeforeQuery("sys_user", async () =>
        {
            await using var context = db.CreateDbContext();
            await new Art.Core.Shared.TokenService(context, probe).RevokeSessionAsync(token);
        });
        harness.Interceptors.Add(revokeMidRequest);

        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
        Assert.True(revokeMidRequest.Fired);
        Assert.Empty(memory.CachedTokenHashes);
        // 回填过程中的任何时刻，并发请求都不能从缓存读到已撤销的会话
        Assert.Empty(probe.ServedRevoked);

        harness.Interceptors.Clear();
        await Assert.ThrowsAsync<UnauthorizedException>(() => harness.InvokeAsync(token, LoginOnly));
    }
}
