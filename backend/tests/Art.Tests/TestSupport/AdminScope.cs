using Art.Core.Services.Admin.System;
using Art.Core.Shared;
using Art.Domain.Entities;
using Art.Infra.Data;
using Art.Infra.Framework;
using Microsoft.Extensions.Configuration;
using RedisClient = FreeRedis.RedisClient;

namespace Art.Tests.TestSupport;

/// <summary>
/// 以指定后台用户身份构造 Scoped 业务服务，模拟一次请求作用域
/// </summary>
public sealed class AdminScope : IDisposable
{
    private static readonly RedisClient UnusedRedis = new("127.0.0.1:1");

    public AdminScope(TestDatabase db, SysUser actor, InMemoryAuthCache? cache = null, IDictionary<string, string?>? settings = null)
    {
        Context = db.CreateDbContext();
        Cache = cache ?? new InMemoryAuthCache();
        User = new RequestContext { Id = actor.Id, Name = actor.Username, IsSuper = actor.IsSuper };
        Permission = new PermissionChecker(Context, User);
        Configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build();
    }

    public ArtDbContext Context { get; }
    public InMemoryAuthCache Cache { get; }
    public RequestContext User { get; }
    public PermissionChecker Permission { get; }
    public IConfiguration Configuration { get; }

    public TokenService Tokens => new(Context, Cache);
    public SysUserService Users => new(Context, User, Tokens, UnusedRedis, Permission, Configuration);
    public SysRoleService Roles => new(Context, User, Permission);
    public SysMenuService Menus => new(Context, User, Permission);

    public void Dispose() => Context.Dispose();
}
