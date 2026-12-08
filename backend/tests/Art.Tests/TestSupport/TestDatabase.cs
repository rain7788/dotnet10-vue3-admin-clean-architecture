using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Infra.Common;
using Art.Infra.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Art.Tests.TestSupport;

/// <summary>
/// SQLite 内存数据库：每个实例独立，连接关闭后数据销毁
/// </summary>
public sealed class TestDatabase : IDbContextFactory<ArtDbContext>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<ArtDbContext> _options;

    /// <summary>
    /// 默认密码的哈希只计算一次，避免 PBKDF2 拖慢测试
    /// </summary>
    public const string DefaultPassword = "old-password";

    private static readonly Lazy<string> DefaultPasswordHash = new(() => Art.Core.Shared.PasswordHelper.ComputeHash(DefaultPassword));

    static TestDatabase()
    {
        // 实体构造时生成雪花 ID，测试进程使用固定 WorkerId
        SnowflakeIdGenerator.Initialize(1);
    }

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<ArtDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = CreateDbContext();
        context.Database.EnsureCreated();
    }

    public ArtDbContext CreateDbContext() => new(_options, new HttpContextAccessor());

    /// <summary>
    /// 带拦截器的 DbContext，用于在指定 SQL 执行前后插入并发操作，稳定复现竞争条件
    /// </summary>
    public ArtDbContext CreateDbContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<ArtDbContext>().UseSqlite(_connection).AddInterceptors(interceptors).Options,
            new HttpContextAccessor());

    public void Dispose() => _connection.Dispose();

    public SysUser AddUser(string username, bool isSuper = false, ActiveStatus status = ActiveStatus.正常, string? passwordHash = null)
    {
        using var context = CreateDbContext();
        var user = new SysUser
        {
            Username = username,
            Password = passwordHash ?? DefaultPasswordHash.Value,
            IsSuper = isSuper,
            Status = status
        };
        context.Add(user);
        context.SaveChanges();
        return user;
    }

    public SysRole AddRole(string code, ActiveStatus status = ActiveStatus.正常)
    {
        using var context = CreateDbContext();
        var role = new SysRole { Name = code, Code = code, Status = status };
        context.Add(role);
        context.SaveChanges();
        return role;
    }

    public SysMenu AddMenu(string code, long? parentId = null, ActiveStatus status = ActiveStatus.正常)
    {
        using var context = CreateDbContext();
        var menu = new SysMenu { Name = code, Code = code, ParentId = parentId, Status = status };
        context.Add(menu);
        context.SaveChanges();
        return menu;
    }

    public SysPermission AddPermission(long menuId, string code, ActiveStatus status = ActiveStatus.正常)
    {
        using var context = CreateDbContext();
        var permission = new SysPermission { MenuId = menuId, Name = code, Code = code, Status = status };
        context.Add(permission);
        context.SaveChanges();
        return permission;
    }

    public void AssignRole(SysUser user, SysRole role)
    {
        using var context = CreateDbContext();
        context.Add(new SysUserRole { UserId = user.Id, RoleId = role.Id });
        context.SaveChanges();
    }

    public void GrantMenu(SysRole role, SysMenu menu)
    {
        using var context = CreateDbContext();
        context.Add(new SysRoleMenu { RoleId = role.Id, MenuId = menu.Id });
        context.SaveChanges();
    }

    public void GrantPermission(SysRole role, SysPermission permission)
    {
        using var context = CreateDbContext();
        context.Add(new SysRolePermission { RoleId = role.Id, PermissionId = permission.Id });
        context.SaveChanges();
    }

    /// <summary>
    /// 创建一个在页面和按钮上都有授权的普通管理员
    /// </summary>
    public SysUser AddUserWithGrants(string username, params string[] codes)
    {
        var user = AddUser(username);
        var role = AddRole($"R_{username}");
        AssignRole(user, role);

        foreach (var code in codes)
        {
            if (code.Contains(':'))
            {
                var menu = AddMenu($"{code}-menu");
                GrantPermission(role, AddPermission(menu.Id, code));
            }
            else
            {
                GrantMenu(role, AddMenu(code));
            }
        }

        return user;
    }
}
