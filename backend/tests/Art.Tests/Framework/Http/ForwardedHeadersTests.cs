using System.Net;
using Art.Infra.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Art.Tests.Framework.Http;

public class ForwardedHeadersTests
{
    [Fact]
    public async Task ForwardedFor_FromUntrustedClient_IsIgnored()
    {
        var remote = await InvokeAsync("203.0.113.5", "1.2.3.4");

        Assert.Equal("203.0.113.5", remote);
    }

    [Fact]
    public async Task ForwardedFor_FromPrivateProxy_IsApplied()
    {
        var remote = await InvokeAsync("10.42.0.7", "198.51.100.20");

        Assert.Equal("198.51.100.20", remote);
    }

    [Fact]
    public async Task ConfiguredNetworks_ReplaceDefaults()
    {
        var remote = await InvokeAsync("10.42.0.7", "198.51.100.20", new Dictionary<string, string?>
        {
            [$"{TrustedProxyExtensions.TrustedNetworksKey}:0"] = "192.0.2.0/24"
        });

        Assert.Equal("10.42.0.7", remote);
    }

    private static async Task<string?> InvokeAsync(string remoteIp, string forwardedFor, Dictionary<string, string?>? settings = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build();
        using var services = new ServiceCollection().AddTrustedForwardedHeaders(configuration).BuildServiceProvider();
        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            services.GetRequiredService<IOptions<ForwardedHeadersOptions>>());

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;

        await middleware.Invoke(context);
        return context.Connection.RemoteIpAddress?.ToString();
    }
}
