using Art.Api.Hosting;
using Art.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Art.Tests.Framework.Health;

public class EfCoreWarmupTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Start_ReadsMenuAndAllowsStartupEvenWhenQueryFails(bool failQuery)
    {
        using var db = new TestDatabase();
        var menu = db.AddMenu("warmup");
        var query = new OnceBeforeQuery("sys_menu", () =>
            failQuery ? throw new InvalidOperationException("Database unavailable") : Task.CompletedTask);
        await using var provider = new ServiceCollection()
            .AddScoped(_ => db.CreateDbContext(query))
            .BuildServiceProvider();
        var warmup = new EfCoreWarmup(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<EfCoreWarmup>.Instance);

        await warmup.StartAsync(CancellationToken.None);

        Assert.True(query.Fired);
        using var check = db.CreateDbContext();
        Assert.Equal(menu.Id, Assert.Single(check.SysMenu).Id);
    }

    [Fact]
    public async Task Start_PropagatesHostCancellation()
    {
        await using var provider = new ServiceCollection().BuildServiceProvider();
        var warmup = new EfCoreWarmup(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<EfCoreWarmup>.Instance);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => warmup.StartAsync(new CancellationToken(true)));
    }
}
