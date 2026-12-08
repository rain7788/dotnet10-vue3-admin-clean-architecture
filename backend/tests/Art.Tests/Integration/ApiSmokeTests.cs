using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Art.Infra.Common;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Art.Tests.Integration.IntegrationEnvironment;

namespace Art.Tests.Integration;

/// <summary>
/// 对容器中运行的 API 做端到端冒烟：真实的路由绑定、中间件顺序、MySQL 和 Redis
/// 使用种子数据中的 admin / 123456
/// </summary>
[Trait("Category", "Integration")]
public class ApiSmokeTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [IntegrationFact(IntegrationDependency.Api)]
    public async Task ReadinessProbe_ReportsHealthy()
    {
        using var client = CreateClient();

        var response = await client.GetAsync("/common/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [IntegrationFact(IntegrationDependency.Api)]
    public async Task Logout_RevokesAccessAndRefreshToken()
    {
        using var client = CreateClient();
        var session = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/admin/system/user/info", session.Token)).StatusCode);

        var logout = await SendAsync(client, HttpMethod.Post, "/admin/system/user/logout", session.Token, new { refreshToken = session.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, "/admin/system/user/info", session.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, session.RefreshToken)).StatusCode);
    }

    [IntegrationFact(IntegrationDependency.Api | IntegrationDependency.MySql)]
    public async Task Logout_WithExpiredAccessToken_RevokesRefreshToken()
    {
        using var client = CreateClient();
        var session = await LoginAsync(client);
        var accessHash = TokenHelper.Hash(session.Token);
        await using (var context = CreateMySqlContext())
            await context.TokenAccess.Where(x => x.Token == accessHash)
                .ExecuteUpdateAsync(x => x.SetProperty(t => t.ExpirationTime, DateTime.Now.AddDays(-1)));

        // 过期的 AccessToken 仍随请求头发送，退出接口不应返回 401
        var logout = await SendAsync(client, HttpMethod.Post, "/admin/system/user/logout", session.Token, new { refreshToken = session.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, session.RefreshToken)).StatusCode);
    }

    [IntegrationFact(IntegrationDependency.Api)]
    public async Task Logout_WithoutBodyOrToken_Succeeds()
    {
        using var client = CreateClient();

        var response = await client.PostAsync("/admin/system/user/logout", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static HttpClient CreateClient() => new() { BaseAddress = new Uri(IntegrationEnvironment.Api!), Timeout = TimeSpan.FromSeconds(30) };

    private static async Task<Session> LoginAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/admin/system/user/login", new { username = "admin", password = "123456" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Session>(Json))!;
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken) =>
        client.PostAsJsonAsync("/admin/system/user/token/refresh", new { refreshToken });

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null)
            request.Content = JsonContent.Create(body);
        return client.SendAsync(request);
    }

    private sealed record Session(string Token, string RefreshToken);
}
