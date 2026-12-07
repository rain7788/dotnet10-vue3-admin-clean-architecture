using System.Security.Cryptography;
using System.Text;
using Art.Core.Services.Admin.System;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Art.Tests.Services.Admin;

public class LoginTests
{
    [Fact]
    public async Task UnknownUserAndWrongPassword_ReturnTheSameMessage()
    {
        using var db = new TestDatabase();
        db.AddUser("admin");
        using var scope = new AdminScope(db);

        var unknown = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Users.LoginAsync(new LoginRequest { Username = "nobody", Password = "x" }));
        var wrong = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Users.LoginAsync(new LoginRequest { Username = "admin", Password = "x" }));

        Assert.StartsWith("用户名或密码错误", unknown.Message);
        Assert.StartsWith("用户名或密码错误", wrong.Message);
    }

    [Fact]
    public async Task FailuresFromOneIp_DoNotLockOutOtherIps()
    {
        using var db = new TestDatabase();
        db.AddUser("admin");
        var cache = new InMemoryAuthCache();

        using (var attacker = new AdminScope(db, cache, requestIp: "198.51.100.66"))
        {
            for (var i = 0; i < SysUserService.MaxLoginFailures; i++)
            {
                await Assert.ThrowsAsync<BadRequestException>(() =>
                    attacker.Users.LoginAsync(new LoginRequest { Username = "admin", Password = "guess" }));
            }

            var locked = await Assert.ThrowsAsync<BadRequestException>(() =>
                attacker.Users.LoginAsync(new LoginRequest { Username = "admin", Password = TestDatabase.DefaultPassword }));
            Assert.Contains("次数过多", locked.Message);
        }

        using var owner = new AdminScope(db, cache, requestIp: "203.0.113.10");
        var response = await owner.Users.LoginAsync(new LoginRequest { Username = "admin", Password = TestDatabase.DefaultPassword });
        Assert.False(string.IsNullOrEmpty(response.Token));
    }

    [Fact]
    public async Task DisabledStatus_IsOnlyRevealedAfterCorrectPassword()
    {
        using var db = new TestDatabase();
        db.AddUser("frozen", status: ActiveStatus.不可用);
        using var scope = new AdminScope(db);

        var wrong = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Users.LoginAsync(new LoginRequest { Username = "frozen", Password = "x" }));
        var right = await Assert.ThrowsAsync<BadRequestException>(() =>
            scope.Users.LoginAsync(new LoginRequest { Username = "frozen", Password = TestDatabase.DefaultPassword }));

        Assert.StartsWith("用户名或密码错误", wrong.Message);
        Assert.Equal("用户已被禁用", right.Message);
    }

    [Fact]
    public async Task LegacyPasswordHash_IsUpgradedOnSuccessfulLogin()
    {
        using var db = new TestDatabase();
        var legacy = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("123456")));
        var user = db.AddUser("admin", passwordHash: legacy);
        using var scope = new AdminScope(db);

        await scope.Users.LoginAsync(new LoginRequest { Username = "admin", Password = "123456" });

        await using var verify = db.CreateDbContext();
        var stored = (await verify.SysUser.SingleAsync(x => x.Id == user.Id)).Password;
        Assert.NotEqual(legacy, stored);
        Assert.Equal(Microsoft.AspNetCore.Identity.PasswordVerificationResult.Success, Art.Core.Shared.PasswordHelper.Verify("123456", stored));
    }
}
