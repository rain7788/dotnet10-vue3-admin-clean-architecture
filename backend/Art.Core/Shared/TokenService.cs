using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Infra.Cache;
using Art.Infra.Common;
using Art.Infra.Data;
using Art.Infra.Framework;

namespace Art.Core.Shared;

/// <summary>
/// Token 服务
/// 处理 Token 的签发、刷新和撤销。数据库只保存令牌摘要；撤销时同步清理鉴权缓存。
/// </summary>
[Service(ServiceLifetime.Scoped)]
public class TokenService
{
    /// <summary>
    /// AccessToken 有效期（秒）- 1小时
    /// </summary>
    public const int AccessTokenExpireSeconds = 3600;

    /// <summary>
    /// RefreshToken 有效期（秒）- 180天
    /// </summary>
    public const int RefreshTokenExpireSeconds = 15552000;

    /// <summary>
    /// 已作废 RefreshToken 的摘要前缀（真实摘要是 Base64Url，不含冒号，不会冲突）
    /// </summary>
    private const string RevokedTokenPrefix = "revoked:";

    private readonly ArtDbContext _context;
    private readonly IAuthCache _authCache;

    public TokenService(ArtDbContext context, IAuthCache authCache)
    {
        _context = context;
        _authCache = authCache;
    }

    /// <summary>
    /// 创建 Token（登录时调用）
    /// </summary>
    public async Task<TokenInfo> CreateTokenAsync(long userId, TokenType type, ClientType? client = null)
    {
        var now = DateTime.Now;
        var refreshToken = TokenHelper.GenerateRefreshToken();
        var accessToken = TokenHelper.GenerateAccessToken();

        var refresh = new TokenRefresh
        {
            UserId = userId,
            Type = type,
            Client = client,
            Token = TokenHelper.Hash(refreshToken),
            ExpirationTime = now.AddSeconds(RefreshTokenExpireSeconds),
            CreatedTime = now
        };
        _context.TokenRefresh.Add(refresh);

        _context.TokenAccess.Add(new TokenAccess
        {
            UserId = userId,
            Type = type,
            Client = client,
            Token = TokenHelper.Hash(accessToken),
            ExpirationTime = now.AddSeconds(AccessTokenExpireSeconds),
            CreatedTime = now,
            TokenRefresh = refresh
        });

        await _context.SaveChangesAsync();

        return new TokenInfo
        {
            UserId = userId,
            Token = accessToken,
            RefreshToken = refreshToken,
            TokenExpiresTime = AccessTokenExpireSeconds
        };
    }

    /// <summary>
    /// 刷新 Token：原子轮换 RefreshToken，同一个 RefreshToken 只能成功使用一次
    /// </summary>
    /// <returns>新的 Token 信息；RefreshToken 无效、已使用或用户已禁用时返回 null</returns>
    public async Task<TokenInfo?> RefreshTokenAsync(string refreshToken)
    {
        var now = DateTime.Now;
        var oldHash = TokenHelper.Hash(refreshToken);

        var rt = await _context.TokenRefresh
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Token == oldHash && x.ExpirationTime > now);

        if (rt == null || !await IsUserActiveAsync(rt.UserId, rt.Type))
            return null;

        var newRefreshToken = TokenHelper.GenerateRefreshToken();
        var newRefreshHash = TokenHelper.Hash(newRefreshToken);
        var newExpiration = now.AddSeconds(RefreshTokenExpireSeconds);

        await using var transaction = await _context.Database.BeginTransactionAsync();

        // 以旧摘要为条件更新，并发请求中只有一个能成功
        var rotated = await _context.TokenRefresh
            .Where(x => x.Id == rt.Id && x.Token == oldHash && x.ExpirationTime > now)
            .ExecuteUpdateAsync(x => x
                .SetProperty(t => t.Token, newRefreshHash)
                .SetProperty(t => t.ExpirationTime, newExpiration));

        if (rotated == 0)
            return null;

        var accessToken = TokenHelper.GenerateAccessToken();
        _context.TokenAccess.Add(new TokenAccess
        {
            UserId = rt.UserId,
            Type = rt.Type,
            Client = rt.Client,
            Token = TokenHelper.Hash(accessToken),
            ExpirationTime = now.AddSeconds(AccessTokenExpireSeconds),
            CreatedTime = now,
            RefreshTokenId = rt.Id
        });

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return new TokenInfo
        {
            UserId = rt.UserId,
            Token = accessToken,
            RefreshToken = newRefreshToken,
            TokenExpiresTime = AccessTokenExpireSeconds
        };
    }

    /// <summary>
    /// 注销会话：使会话的 AccessToken 和 RefreshToken 立即失效。
    /// AccessToken 或 RefreshToken 任意一个能定位到会话即可，AccessToken 过期后仍可凭 RefreshToken 退出。
    /// </summary>
    public async Task RevokeSessionAsync(string? accessToken, string? refreshToken = null)
    {
        var now = RevocationTime();
        var accessHash = string.IsNullOrWhiteSpace(accessToken) ? null : TokenHelper.Hash(accessToken);
        var refreshHash = string.IsNullOrWhiteSpace(refreshToken) ? null : TokenHelper.Hash(refreshToken);

        var refreshTokenIds = new HashSet<long>();
        if (accessHash != null &&
            await _context.TokenAccess.Where(x => x.Token == accessHash).Select(x => (long?)x.RefreshTokenId).FirstOrDefaultAsync() is { } byAccess)
            refreshTokenIds.Add(byAccess);
        if (refreshHash != null &&
            await _context.TokenRefresh.Where(x => x.Token == refreshHash).Select(x => (long?)x.Id).FirstOrDefaultAsync() is { } byRefresh)
            refreshTokenIds.Add(byRefresh);

        if (refreshTokenIds.Count == 0)
            return;

        // 先作废 RefreshToken，之后不会再有并发刷新为这个会话签发新的 AccessToken
        await InvalidateRefreshTokensAsync(_context.TokenRefresh.Where(x => refreshTokenIds.Contains(x.Id)), now);

        var revokedAccessHashes = await RevokeAccessTokensAsync(
            _context.TokenAccess.Where(x => refreshTokenIds.Contains(x.RefreshTokenId)), now);
        if (accessHash != null)
            revokedAccessHashes.Add(accessHash);

        _authCache.RevokeUsers(revokedAccessHashes);
    }

    /// <summary>
    /// 撤销用户的所有会话（修改密码、禁用用户时调用）
    /// </summary>
    /// <param name="userId">用户 ID</param>
    /// <param name="type">Token 类型</param>
    /// <param name="keepAccessToken">需要保留的当前会话 AccessToken（明文），为空则全部撤销</param>
    public async Task RevokeUserSessionsAsync(long userId, TokenType type, string? keepAccessToken = null)
    {
        var now = RevocationTime();

        long? keepRefreshTokenId = null;
        if (!string.IsNullOrWhiteSpace(keepAccessToken))
        {
            var keepHash = TokenHelper.Hash(keepAccessToken);
            keepRefreshTokenId = await _context.TokenAccess
                .Where(x => x.Token == keepHash && x.UserId == userId && x.Type == type)
                .Select(x => (long?)x.RefreshTokenId)
                .FirstOrDefaultAsync();
        }

        var refreshQuery = _context.TokenRefresh
            .Where(x => x.UserId == userId && x.Type == type && x.ExpirationTime > now);
        if (keepRefreshTokenId.HasValue)
            refreshQuery = refreshQuery.Where(x => x.Id != keepRefreshTokenId.Value);

        var accessQuery = _context.TokenAccess
            .Where(x => x.UserId == userId && x.Type == type);
        if (keepRefreshTokenId.HasValue)
            accessQuery = accessQuery.Where(x => x.RefreshTokenId != keepRefreshTokenId.Value);

        // 先作废 RefreshToken，再撤销 AccessToken，避免撤销期间并发刷新签发新的 AccessToken
        await InvalidateRefreshTokensAsync(refreshQuery, now);
        var revokedAccessHashes = await RevokeAccessTokensAsync(accessQuery, now);

        _authCache.RevokeUsers(revokedAccessHashes);
    }

    /// <summary>
    /// 作废 RefreshToken：除了让其过期，还把摘要改为不可能匹配的值。
    /// 刷新时以“Id + 旧摘要”做条件更新，摘要被替换后，已经读到旧记录的并发刷新也无法再轮换成功；
    /// 只改过期时间不够，因为并发刷新的过期判断使用的是它自己更早取到的当前时间。
    /// </summary>
    private static Task<int> InvalidateRefreshTokensAsync(IQueryable<TokenRefresh> query, DateTime now)
    {
        return query.ExecuteUpdateAsync(x => x
            .SetProperty(t => t.Token, t => RevokedTokenPrefix + t.Id.ToString())
            .SetProperty(t => t.ExpirationTime, now));
    }

    /// <summary>
    /// 撤销范围内仍有效的 AccessToken，返回被撤销的摘要用于清理鉴权缓存。
    /// 先更新、再按“过期时间 = 本次撤销时间”读回：吊销常在业务事务内执行（如修改密码），
    /// MySQL 可重复读事务里的普通查询读的是事务快照，看不到快照之后并发刷新提交的新 AccessToken；
    /// 更新语句读取最新数据会把它一并撤销，而本事务更新过的行对自身始终可见，读回时不会遗漏。
    /// </summary>
    private static async Task<List<string>> RevokeAccessTokensAsync(IQueryable<TokenAccess> scope, DateTime now)
    {
        await scope.Where(x => x.ExpirationTime > now)
            .ExecuteUpdateAsync(x => x.SetProperty(t => t.ExpirationTime, now));

        return await scope.Where(x => x.ExpirationTime == now).Select(x => x.Token).ToListAsync();
    }

    /// <summary>
    /// 撤销时间取整到秒：读回被撤销记录时按过期时间精确匹配，
    /// 取整后无论 expiration_time 列保存几位小数秒都能匹配
    /// </summary>
    private static DateTime RevocationTime()
    {
        var now = DateTime.Now;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
    }

    private async Task<bool> IsUserActiveAsync(long userId, TokenType type)
    {
        if (type == TokenType.平台端)
            return await _context.SysUser.AnyAsync(x => x.Id == userId && x.Status == ActiveStatus.正常);

        // 其他端接入时在此校验对应用户状态
        return false;
    }
}

/// <summary>
/// Token 信息（用于登录/刷新响应）
/// </summary>
public class TokenInfo
{
    /// <summary>
    /// 用户 ID
    /// </summary>
    public long UserId { get; set; }

    /// <summary>
    /// 访问令牌
    /// </summary>
    public string Token { get; set; } = default!;

    /// <summary>
    /// 刷新令牌
    /// </summary>
    public string RefreshToken { get; set; } = default!;

    /// <summary>
    /// Token 过期时间（秒）
    /// </summary>
    public int TokenExpiresTime { get; set; }
}
