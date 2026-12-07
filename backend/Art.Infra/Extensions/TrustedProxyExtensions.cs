using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using IPNetwork = System.Net.IPNetwork;

namespace Art.Infra.Extensions;

/// <summary>
/// 代理转发头配置
/// 只信任来自可信网段的 X-Forwarded-For / Proto / Host，防止客户端伪造 IP
/// </summary>
public static class TrustedProxyExtensions
{
    /// <summary>
    /// 配置项：可信代理网段（CIDR）
    /// </summary>
    public const string TrustedNetworksKey = "Settings:TrustedProxyNetworks";

    /// <summary>
    /// 默认可信网段：本机和私有网段（K8s Ingress、Docker 网络、内网负载均衡）
    /// </summary>
    public static readonly string[] DefaultTrustedNetworks =
    [
        "127.0.0.0/8",
        "::1/128",
        "10.0.0.0/8",
        "172.16.0.0/12",
        "192.168.0.0/16",
        "fc00::/7"
    ];

    public static IServiceCollection AddTrustedForwardedHeaders(this IServiceCollection services, IConfiguration configuration)
    {
        var networks = configuration.GetSection(TrustedNetworksKey).Get<string[]>();
        if (networks == null || networks.Length == 0)
            networks = DefaultTrustedNetworks;

        var parsed = networks.Select(IPNetwork.Parse).ToList();

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var network in parsed)
                options.KnownIPNetworks.Add(network);
        });

        return services;
    }
}
