using Microsoft.Extensions.Configuration;
using Xunit;

namespace Art.Tests.Hosting;

/// <summary>
/// 随应用发布的默认配置：正式环境不依赖额外配置即为安全状态
/// </summary>
public class ConfigurationDefaultsTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void DemoMode_IsOffUnlessExplicitlyEnabled(string environment)
    {
        // 演示模式会放开 Swagger、跳过登录失败锁定，只应由演示站显式开启（Settings__DemoMode=true）
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .Build();

        Assert.False(configuration.GetValue<bool>("Settings:DemoMode"));
    }
}
