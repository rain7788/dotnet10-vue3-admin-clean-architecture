using Art.Core.Services.Admin.System;
using Art.Core.Shared;
using Art.Domain.Entities;
using Art.Infra.Data;
using Art.Infra.Framework;
using Microsoft.Extensions.Configuration;

namespace Art.Tests.TestSupport;

/// <summary>
/// 以指定后台用户身份构造 Scoped 业务服务，模拟一次请求作用域
/// </summary>
public sealed class AdminScope : IDisposable
{
    /// <summary>
    /// 匿名请求作用域（如登录）
    /// </summary>
    public AdminScope(TestDatabase db, InMemoryAuthCache? cache = null, IDictionary<string, string?>? settings = null, string requestIp = "203.0.113.10")
        : this(db, new SysUser { Id = 0, Username = string.Empty }, cache, settings)
    {
        User.Id = 0;
        User.RequestIp = requestIp;
    }

    public AdminScope(TestDatabase db, SysUser actor, InMemoryAuthCache? cache = null, IDictionary<string, string?>? settings = null)
    {
        Context = db.CreateDbContext();
        Cache = cache ?? new InMemoryAuthCache();
        User = new RequestContext { Id = actor.Id, Name = actor.Username, IsSuper = actor.IsSuper, RequestIp = "203.0.113.10" };
        Permission = new PermissionChecker(Context, User);
        Configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build();
    }

    public ArtDbContext Context { get; }
    public InMemoryAuthCache Cache { get; }
    public RequestContext User { get; }
    public PermissionChecker Permission { get; }
    public IConfiguration Configuration { get; }

    public TokenService Tokens => new(Context, Cache);
    public SysUserService Users => new(Context, User, Tokens, Cache, Permission, Configuration);
    public SysRoleService Roles => new(Context, User, Permission);
    public SysMenuService Menus => new(Context, User, Permission);

    public void Dispose() => Context.Dispose();
}
