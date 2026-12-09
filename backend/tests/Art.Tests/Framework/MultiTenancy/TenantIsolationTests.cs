using Art.Domain.Enums;
using Art.Domain.MultiTenancy;
using Art.Infra.Framework;
using Art.Infra.MultiTenancy;
using Art.Tests.TestSupport;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Art.Tests.Framework.MultiTenancy;

public class TenantIsolationTests
{
    private static readonly object[] LoginOnly = [new ApiMeta { AuthType = TokenType.平台端 }, PermissionMeta.AnyAdmin];

    [Fact]
    public async Task ReusedContextInstance_FollowsTheCurrentRequestTenant()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var accessor = new HttpContextAccessor();
        await using var context = new TenantTestDbContext(connection, accessor);
        await context.Database.EnsureCreatedAsync();
        context.Notes.AddRange(
            new TenantNote { Id = 1, TenantId = "a", Text = "A" },
            new TenantNote { Id = 2, TenantId = "b", Text = "B" });
        await context.SaveChangesAsync();

        // 同一个 DbContext 实例先后服务两个请求（DbContextPool 复用场景）
        accessor.HttpContext = RequestFor("a");
        Assert.Equal(["A"], await context.Notes.Select(x => x.Text).ToListAsync());

        accessor.HttpContext = RequestFor("b");
        Assert.Equal(["B"], await context.Notes.Select(x => x.Text).ToListAsync());
    }

    [Fact]
    public async Task NewEntities_AreStampedWithCurrentTenant()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var accessor = new HttpContextAccessor { HttpContext = RequestFor("tenant-x") };
        await using var context = new TenantTestDbContext(connection, accessor);
        await context.Database.EnsureCreatedAsync();

        context.Notes.Add(new TenantNote { Id = 1, Text = "note" });
        await context.SaveChangesAsync();

        Assert.Equal("tenant-x", (await context.Notes.IgnoreQueryFilters().SingleAsync()).TenantId);
    }

    [Fact]
    public async Task ClientHeaders_CannotSwitchTenantOrDisableFilter_ForRegularUsers()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("user"));
        harness.Headers["X-Tenant-Id"] = "other-tenant";
        harness.Headers["X-Ignore-Tenant-Filter"] = "true";

        var result = await harness.InvokeAsync(token, LoginOnly);

        Assert.Equal("default", result.RequestContext.TenantId);
        Assert.False(result.RequestContext.IgnoreTenantFilter);
    }

    [Fact]
    public async Task SuperAdmin_CanSwitchTenant_ButNotDisableFilterViaHeader()
    {
        using var db = new TestDatabase();
        var harness = new AuthorizationHarness(db);
        var token = await harness.LoginAsync(db.AddUser("root", isSuper: true));
        harness.Headers["X-Tenant-Id"] = "tenant-b";
        harness.Headers["X-Ignore-Tenant-Filter"] = "true";

        var result = await harness.InvokeAsync(token, LoginOnly);

        Assert.Equal("tenant-b", result.RequestContext.TenantId);
        Assert.False(result.RequestContext.IgnoreTenantFilter);
    }

    private static HttpContext RequestFor(string tenantId)
    {
        return new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(new RequestContext { TenantId = tenantId })
                .BuildServiceProvider()
        };
    }

    public sealed class TenantNote : ITenantEntity
    {
        public long Id { get; set; }
        public string TenantId { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }

    private sealed class TenantTestDbContext : MultiTenantDbContext
    {
        public TenantTestDbContext(SqliteConnection connection, IHttpContextAccessor accessor)
            : base(new DbContextOptionsBuilder<TenantTestDbContext>().UseSqlite(connection).Options, accessor)
        {
        }

        public DbSet<TenantNote> Notes => Set<TenantNote>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TenantNote>();
            base.OnModelCreating(modelBuilder);
        }
    }
}
