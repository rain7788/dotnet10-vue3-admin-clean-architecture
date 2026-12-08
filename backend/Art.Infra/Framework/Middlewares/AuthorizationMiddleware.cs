using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Art.Infra.Cache;
using Art.Infra.Common;
using Art.Infra.Data;
using Serilog;

namespace Art.Infra.Framework.Middlewares;

/// <summary>
/// 鉴权中间件
/// </summary>
public class AuthorizationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuthorizationMiddleware> _logger;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly IDiagnosticContext _diagnosticContext;
    private readonly IDbContextFactory<ArtDbContext> _dbFactory;

    public AuthorizationMiddleware(
        RequestDelegate next,
        IHostEnvironment hostEnvironment,
        ILogger<AuthorizationMiddleware> logger,
        IDiagnosticContext diagnosticContext,
        IDbContextFactory<ArtDbContext> dbFactory)
    {
        _next = next;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
        _diagnosticContext = diagnosticContext;
        _dbFactory = dbFactory;
    }

    public async Task Invoke(
        HttpContext context,
        ArtDbContext dbContext,
        RequestContext requestContext,
        IAuthCache cache,
        PermissionChecker permissionChecker)
    {
        // 获取路由元数据（鉴权类型和接口权限分开存放，互不覆盖）
        var endpointMetadata = context.GetEndpoint()?.Metadata;
        var requiredTokenType = endpointMetadata?.GetMetadata<ApiMeta>()?.AuthType;
        var permissionMeta = endpointMetadata?.GetMetadata<PermissionMeta>();

        // 提取 Token
        var token = ExtractToken(context);
        requestContext.AccessToken = token;
        requestContext.RequestId = context.TraceIdentifier;
        requestContext.UserAgent = context.Request.Headers.UserAgent.ToString();
        requestContext.RequestIp = GetClientIpAddress(context);

        // 声明了接口权限的接口只对平台端用户开放，即使被误标记为匿名也必须登录
        if (permissionMeta != null && (requiredTokenType == null || requiredTokenType == TokenType.无))
            requiredTokenType = TokenType.平台端;

        // 如果需要鉴权
        if (requiredTokenType != null && requiredTokenType != TokenType.无)
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new UnauthorizedException();

            var userInfo = await GetUserInfo(token, dbContext, cache);

            if (userInfo == null || userInfo.TokenType != requiredTokenType)
                throw new UnauthorizedException();

            // 填充用户上下文
            PopulateContext(requestContext, userInfo);
        }
        else if (!string.IsNullOrWhiteSpace(token))
        {
            // 非必须鉴权的接口，如果有 Token 也尝试解析
            var userInfo = await GetUserInfo(token, dbContext, cache);
            if (userInfo != null)
                PopulateContext(requestContext, userInfo);
        }

        // 租户在认证后确定：普通用户只能使用登录上下文中的租户
        ResolveTenant(context.Request, requestContext);

        // 接口权限校验（超级管理员直接放行）
        if (permissionMeta != null && !await permissionChecker.HasAnyAsync(permissionMeta.Codes))
            throw new ForbiddenException("没有操作权限");

        // 记录用户信息到 Serilog DiagnosticContext（用于日志字段提取）
        _diagnosticContext.Set("UserId", requestContext.Id > 0 ? requestContext.Id.ToString() : null);
        _diagnosticContext.Set("UserName", requestContext.Name);
        _diagnosticContext.Set("IpAddress", requestContext.RequestIp);

        // 日志记录（使用 LoggerScope）
        using (_logger.BeginScope(new Dictionary<string, object?>
        {
            ["UserId"] = requestContext.Id,
            ["TenantId"] = requestContext.TenantId,
            ["UserName"] = requestContext.Name
        }))
        {
            await _next(context);
        }
    }

    /// <summary>
    /// 确定当前请求的租户
    /// - 默认使用登录上下文中的租户（PopulateContext 已填充），未登录为 default
    /// - 只有超级管理员可以通过 X-Tenant-Id 切换租户
    /// - 是否忽略租户过滤只能由服务端代码设置，不接受客户端 Header
    /// </summary>
    internal static void ResolveTenant(HttpRequest request, RequestContext requestContext)
    {
        requestContext.IgnoreTenantFilter = false;

        if (!requestContext.IsSuper)
            return;

        if (request.Headers.TryGetValue("X-Tenant-Id", out var tenantHeader))
        {
            var tenantId = tenantHeader.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(tenantId))
                requestContext.TenantId = tenantId.Trim();
        }
    }

    /// <summary>
    /// 获取客户端 IP 地址
    /// </summary>
    private static string? GetClientIpAddress(HttpContext context)
    {
        var remoteIp = context.Connection.RemoteIpAddress;
        if (remoteIp != null)
        {
            if (remoteIp.IsIPv4MappedToIPv6)
                remoteIp = remoteIp.MapToIPv4();

            return remoteIp.ToString();
        }

        var forwardedFor = context.Request.Headers["X-Forwarded-For"].ToString();
        if (string.IsNullOrWhiteSpace(forwardedFor))
            return null;

        var firstIp = forwardedFor.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrWhiteSpace(firstIp)
            ? null
            : firstIp.Replace("::ffff:", string.Empty);
    }

    private static string ExtractToken(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue("Authorization", out var headerAuth))
        {
            var headerAuthStr = headerAuth.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(headerAuthStr))
            {
                // 支持 "Bearer xxx" 格式
                if (headerAuthStr.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                    return headerAuthStr.Substring("Bearer ".Length).Trim();
                // 也支持直接传 token（如 sc_xxx）
                return headerAuthStr.Trim();
            }
        }
        return string.Empty;
    }

    private async Task<CachedUserInfo?> GetUserInfo(
        string token,
        ArtDbContext dbContext,
        IAuthCache cache)
    {
        // 数据库和缓存都只使用令牌摘要
        var tokenHash = TokenHelper.Hash(token);
        var cacheExpire = _hostEnvironment.IsProduction()
            ? IAuthCache.MaxUserTtl
            : TimeSpan.FromMinutes(1);

        // 尝试从缓存获取；缓存中记录了令牌过期时间，过期即视为无效
        var cached = cache.GetUser(tokenHash);
        if (cached != null)
        {
            if (cached.ExpiresAt > DateTime.Now)
                return cached;

            cache.RemoveUsers([tokenHash]);
            return null;
        }

        // 从数据库查询 Token 信息
        var tokenInfo = await dbContext.TokenAccess
            .Where(x => x.Token == tokenHash && x.ExpirationTime > DateTime.Now)
            .Select(x => new
            {
                x.UserId,
                x.Type,
                x.Client,
                x.ExpirationTime
            })
            .FirstOrDefaultAsync();

        if (tokenInfo == null)
            return null;

        // 根据 TokenType 查询对应的用户信息
        CachedUserInfo? userInfo = null;

        if (tokenInfo.Type == TokenType.平台端)
        {
            userInfo = await dbContext.SysUser
                .Where(x => x.Id == tokenInfo.UserId && x.Status == ActiveStatus.正常)
                .Select(x => new CachedUserInfo
                {
                    UserId = x.Id,
                    Name = x.RealName ?? x.Username,
                    Account = x.Username,
                    TokenType = TokenType.平台端,
                    ClientType = tokenInfo.Client,
                    IsSuper = x.IsSuper,
                    ExpiresAt = tokenInfo.ExpirationTime
                })
                .FirstOrDefaultAsync();
        }
        // 如果需要支持玩家端，可以在这里添加
        // else if (tokenInfo.Type == TokenType.玩家端)
        // {
        //     // 查询玩家表...
        // }

        // 写入缓存
        if (userInfo != null)
        {
            // 缓存有效期不超过令牌剩余有效期
            var remaining = tokenInfo.ExpirationTime - DateTime.Now;
            cache.SetUser(tokenHash, userInfo, remaining < cacheExpire ? remaining : cacheExpire);

            // 查询期间会话可能刚被撤销：撤销先写标记再删缓存，写入缓存后再检查一次标记，
            // 避免把撤销前查到的会话重新写回缓存
            if (cache.IsRevoked(tokenHash))
            {
                cache.RemoveUsers([tokenHash]);
                return null;
            }

            // 异步更新最近活跃时间（不阻塞主流程，使用独立的 DbContext）
            _ = UpdateLastActiveTimeAsync(tokenInfo.Type, tokenInfo.UserId);
        }

        return userInfo;
    }

    /// <summary>
    /// 异步更新用户最近活跃时间
    /// 仅在 GetUserInfo 缓存未命中并成功从 DB 查询到用户后触发
    /// 使用 IDbContextFactory 创建独立的 DbContext，避免请求结束后被释放
    /// </summary>
    private async Task UpdateLastActiveTimeAsync(TokenType tokenType, long userId)
    {
        try
        {
            await using var dbContext = await _dbFactory.CreateDbContextAsync();
            var now = DateTime.Now;

            if (tokenType == TokenType.平台端)
            {
                await dbContext.SysUser
                    .Where(x => x.Id == userId)
                    .ExecuteUpdateAsync(x => x.SetProperty(u => u.LastActiveTime, now));
            }
            // 如果后续有玩家端，可以在这里扩展
            // else if (tokenType == TokenType.玩家端)
            // {
            //     await dbContext.Player
            //         .Where(x => x.Id == userId)
            //         .ExecuteUpdateAsync(x => x.SetProperty(p => p.LastActiveTime, now));
            // }
        }
        catch
        {
            // 更新失败不影响主流程，按约定不记录日志
        }
    }

    private static void PopulateContext(RequestContext ctx, CachedUserInfo info)
    {
        ctx.Id = info.UserId ?? 0;
        ctx.UserId = info.PlayerId ?? 0;
        ctx.Name = info.Name;
        ctx.Account = info.Account;
        ctx.ClientType = info.ClientType;
        ctx.IsSuper = info.IsSuper;

        // 使用登录上下文中的租户
        if (!string.IsNullOrEmpty(info.TenantId))
            ctx.TenantId = info.TenantId;
    }
}
