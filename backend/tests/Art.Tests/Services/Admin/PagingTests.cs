using Art.Core.Services.Admin.System;
using Art.Domain.Entities;
using Art.Domain.Models;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Art.Tests.Services.Admin;

public class PagingTests
{
    [Theory]
    [InlineData(null, null, 1, Paging.DefaultPageSize)]
    [InlineData(0, 0, 1, Paging.DefaultPageSize)]
    [InlineData(-3, -10, 1, Paging.DefaultPageSize)]
    [InlineData(2, 10, 2, 10)]
    [InlineData(5, 100_000, 5, Paging.MaxPageSize)]
    public void Normalize_ClampsPageIndexAndPageSize(int? pageIndex, int? pageSize, int expectedIndex, int expectedSize)
    {
        var (index, size) = Paging.Normalize(pageIndex, pageSize);

        Assert.Equal(expectedIndex, index);
        Assert.Equal(expectedSize, size);
    }

    [Fact]
    public void Skip_DoesNotOverflow()
    {
        Assert.Equal(0, Paging.Skip(1, 20));
        Assert.Equal(40, Paging.Skip(3, 20));
        Assert.Equal(int.MaxValue, Paging.Skip(int.MaxValue, Paging.MaxPageSize));
    }

    [Fact]
    public async Task UserList_InvalidPagingFallsBackToDefaults()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        using var scope = new AdminScope(db, admin);

        var result = await scope.Users.GetUserListAsync(new UserListRequest { PageIndex = -1, PageSize = 0 });

        Assert.Equal(1, result.Total);
        Assert.Single(result.Items);
    }

    [Fact]
    public async Task UserList_CapsPageSize()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        for (var i = 0; i < Paging.MaxPageSize + 5; i++)
            db.AddUser($"user{i:D3}");
        using var scope = new AdminScope(db, admin);

        var result = await scope.Users.GetUserListAsync(new UserListRequest { PageIndex = 1, PageSize = 10_000 });

        Assert.Equal(Paging.MaxPageSize + 6, result.Total);
        Assert.Equal(Paging.MaxPageSize, result.Items.Count);
    }

    [Fact]
    public async Task UserList_SameCreatedTime_PagesAreStableAndDisjoint()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        for (var i = 0; i < 6; i++)
            db.AddUser($"user{i}");
        await SetSameCreatedTimeAsync<SysUser>(db);
        using var scope = new AdminScope(db, admin);

        var pages = new List<long>();
        for (var page = 1; page <= 4; page++)
        {
            var result = await scope.Users.GetUserListAsync(new UserListRequest { PageIndex = page, PageSize = 2 });
            pages.AddRange(result.Items.Select(x => x.UserId));
        }

        Assert.Equal(7, pages.Count);
        Assert.Equal(pages.OrderByDescending(x => x), pages);
    }

    [Fact]
    public async Task RoleList_SameCreatedTime_PagesAreStableAndDisjoint()
    {
        using var db = new TestDatabase();
        var admin = db.AddUser("admin", isSuper: true);
        for (var i = 0; i < 5; i++)
            db.AddRole($"R_{i}");
        await SetSameCreatedTimeAsync<SysRole>(db);
        using var scope = new AdminScope(db, admin);

        var pages = new List<long>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await scope.Roles.GetRoleListAsync(new RoleListRequest { PageIndex = page, PageSize = 2 });
            pages.AddRange(result.Items.Select(x => x.Id));
        }

        Assert.Equal(5, pages.Count);
        Assert.Equal(pages.OrderByDescending(x => x), pages);
    }

    private static async Task SetSameCreatedTimeAsync<TEntity>(TestDatabase db) where TEntity : EntityBase
    {
        await using var context = db.CreateDbContext();
        var createdTime = new DateTime(2026, 1, 1, 8, 0, 0);
        await context.Set<TEntity>().ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedTime, createdTime));
    }
}
