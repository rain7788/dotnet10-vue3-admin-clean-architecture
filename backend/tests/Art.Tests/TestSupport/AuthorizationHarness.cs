using Art.Core.Shared;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Infra.Cache;
using Art.Infra.Data;
using Art.Infra.Framework;
using Art.Infra.Framework.Middlewares;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging;

namespace Art.Tests.TestSupport;

/// <summary>
/// 直接调用鉴权中间件，模拟一次带指定路由元数据的请求
/// </summary>
public sealed class AuthorizationHarness
{
    private readonly TestDatabase _db;

    public AuthorizationHarness(TestDatabase db, InMemoryAuthCache? cache = null)
        : this(db, (IAuthCache)(cache ?? new InMemoryAuthCache()))
    {
    }

    /// <summary>
    /// 使用指定的认证缓存实现（如集成测试中的 Redis）
    /// </summary>
    public AuthorizationHarness(TestDatabase db, IAuthCache authCache)
    {
        _db = db;
        AuthCache = authCache;
    }

    public IAuthCache AuthCache { get; }

    /// <summary>
    /// 内存缓存（默认实现），用于断言缓存内容
    /// </summary>
    public InMemoryAuthCache Cache => (InMemoryAuthCache)AuthCache;

    /// <summary>
    /// 中间件使用的 DbContext 拦截器（用于插入并发操作）
    /// </summary>
    public List<IInterceptor> Interceptors { get; } = new();

    /// <summary>
    /// 每次请求附带的额外请求头
    /// </summary>
    public Dictionary<string, string> Headers { get; } = new();

    public string Method { get; set; } = HttpMethods.Get;

    public string Path { get; set; } = "/admin/test";

    public RecordingDiagnosticContext Diagnostics { get; } = new();

    public List<RecordedLog> Logs { get; } = new();

    /// <summary>
    /// 为用户签发平台端 Token，返回明文 Token
    /// </summary>
    public async Task<string> LoginAsync(SysUser user)
    {
        await using var context = _db.CreateDbContext();
        return (await new TokenService(context, AuthCache).CreateTokenAsync(user.Id, TokenType.平台端, ClientType.未知)).Token;
    }

    public Task<AuthorizationResult> InvokeAsync(string? token, params object[] endpointMetadata) =>
        InvokeAsync(token, new EndpointMetadataCollection(endpointMetadata));

    public async Task<AuthorizationResult> InvokeAsync(string? token, EndpointMetadataCollection endpointMetadata)
    {
        Diagnostics.Properties.Clear();
        var nextCalled = false;
        var middleware = new AuthorizationMiddleware(
            _ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            },
            new HostingEnvironment { EnvironmentName = Environments.Production },
            new RecordingLogger<AuthorizationMiddleware>(Logs),
            Diagnostics,
            new UnavailableDbContextFactory());

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = Method;
        httpContext.Request.Path = Path;
        if (token != null)
            httpContext.Request.Headers.Authorization = $"Bearer {token}";
        foreach (var (name, value) in Headers)
            httpContext.Request.Headers[name] = value;
        httpContext.SetEndpoint(new Endpoint(_ => Task.CompletedTask, endpointMetadata, "test"));

        await using var context = _db.CreateDbContext(Interceptors.ToArray());
        var requestContext = new RequestContext();
        await middleware.Invoke(httpContext, context, requestContext, AuthCache, new PermissionChecker(context, requestContext));

        return new AuthorizationResult(requestContext, nextCalled);
    }

    private sealed class RecordingLogger<T>(List<RecordedLog> logs) : ILogger<T>
    {
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var properties = new Dictionary<string, object?>(StringComparer.Ordinal);
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                foreach (var (key, value) in pairs)
                    properties[key] = value;
            }

            logs.Add(new RecordedLog(logLevel, formatter(state, exception), properties));
        }

        private sealed class NullScope : IDisposable
        {
            public static readonly NullScope Instance = new();
            public void Dispose() { }
        }
    }

    /// <summary>
    /// 中间件异步更新活跃时间使用的工厂；测试中直接失败，避免与测试共享 SQLite 连接
    /// </summary>
    private sealed class UnavailableDbContextFactory : IDbContextFactory<ArtDbContext>
    {
        public ArtDbContext CreateDbContext() => throw new InvalidOperationException("测试中不更新活跃时间");
    }
}

public sealed record AuthorizationResult(RequestContext RequestContext, bool NextCalled);

public sealed record RecordedLog(LogLevel Level, string Message, IReadOnlyDictionary<string, object?> Properties);
