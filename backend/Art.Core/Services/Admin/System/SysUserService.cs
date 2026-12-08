using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Art.Core.Shared;
using Art.Domain.Constants;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Domain.Models;
using Art.Infra.Cache;
using Art.Infra.Data;
using Art.Infra.Framework;

namespace Art.Core.Services.Admin.System;

/// <summary>
/// 系统用户服务
/// </summary>
[Service(ServiceLifetime.Scoped)]
public class SysUserService
{
    private readonly ArtDbContext _context;
    private readonly RequestContext _user;
    private readonly TokenService _tokenService;
    private readonly IAuthCache _authCache;
    private readonly PermissionChecker _permission;
    private readonly bool _isDemoMode;

    /// <summary>
    /// 同一用户名 + IP 在计数窗口内允许的最大失败次数
    /// </summary>
    public const int MaxLoginFailures = 10;

    /// <summary>
    /// 登录失败计数窗口
    /// </summary>
    public static readonly TimeSpan LoginFailureWindow = TimeSpan.FromHours(24);

    private const string InvalidCredentialsMessage = "用户名或密码错误";

    public SysUserService(
        ArtDbContext context,
        RequestContext user,
        TokenService tokenService,
        IAuthCache authCache,
        PermissionChecker permission,
        IConfiguration configuration)
    {
        _context = context;
        _user = user;
        _tokenService = tokenService;
        _authCache = authCache;
        _permission = permission;
        _isDemoMode = configuration.GetValue<bool>("Settings:DemoMode");
    }

    /// <summary>
    /// 用户登录
    /// - 失败次数按“用户名 + IP”计数，避免他人通过输错密码锁定任意账号
    /// - 用户不存在和密码错误返回相同提示，并对齐验证耗时
    /// - 历史密码哈希在登录成功后自动升级
    /// </summary>
    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var username = request.Username?.Trim();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(request.Password))
            throw new BadRequestException("用户名和密码不能为空");

        // Demo 模式下跳过失败计数，避免演示账号被锁定
        var failureKey = $"{username.ToLowerInvariant()}:{_user.RequestIp ?? "unknown"}";
        if (!_isDemoMode && _authCache.GetLoginFailures(failureKey) >= MaxLoginFailures)
            throw new BadRequestException("密码错误次数过多，请稍后再试");

        var user = await _context.SysUser
            .FirstOrDefaultAsync(x => x.Username == username);

        PasswordVerificationResult verification;
        if (user == null)
        {
            PasswordHelper.VerifyDummy(request.Password);
            verification = PasswordVerificationResult.Failed;
        }
        else
        {
            verification = PasswordHelper.Verify(request.Password, user.Password);
        }

        if (user == null || verification == PasswordVerificationResult.Failed)
        {
            if (_isDemoMode)
                throw new BadRequestException(InvalidCredentialsMessage);

            var failures = _authCache.IncrementLoginFailures(failureKey, LoginFailureWindow);
            var remaining = Math.Max(0, MaxLoginFailures - failures);
            throw new BadRequestException($"{InvalidCredentialsMessage}，剩余尝试次数：{remaining}");
        }

        // 密码正确后才提示禁用状态，避免泄露账号状态
        if (user.Status != ActiveStatus.正常)
            throw new BadRequestException("用户已被禁用");

        if (!_isDemoMode)
            _authCache.ResetLoginFailures(failureKey);

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.Password = PasswordHelper.ComputeHash(request.Password);

        // 创建 Token
        var tokenInfo = await _tokenService.CreateTokenAsync(user.Id, TokenType.平台端, ClientType.未知);

        // 更新最后登录时间
        user.LastLoginTime = DateTime.Now;
        await _context.SaveChangesAsync();

        return new LoginResponse
        {
            UserId = user.Id,
            Username = user.Username,
            RealName = user.RealName,
            Token = tokenInfo.Token,
            RefreshToken = tokenInfo.RefreshToken,
            TokenExpiresTime = tokenInfo.TokenExpiresTime
        };
    }

    /// <summary>
    /// 刷新 Token
    /// </summary>
    public async Task<TokenInfo> RefreshTokenAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedException("RefreshToken 不能为空");

        var tokenInfo = await _tokenService.RefreshTokenAsync(refreshToken);
        if (tokenInfo == null)
            throw new UnauthorizedException("RefreshToken 已过期或无效");

        return tokenInfo;
    }

    /// <summary>
    /// 退出登录：撤销当前会话的 AccessToken 和 RefreshToken
    /// </summary>
    public async Task LogoutAsync(string? refreshToken = null)
    {
        // 退出接口允许匿名访问：AccessToken 已过期时凭 RefreshToken 仍能吊销会话
        await _tokenService.RevokeSessionAsync(_user.AccessToken, refreshToken);
    }

    /// <summary>
    /// 获取当前用户信息
    /// </summary>
    public async Task<UserInfoResponse> GetCurrentUserAsync()
    {
        var user = await _context.SysUser
            .Where(x => x.Id == _user.Id)
            .Select(x => new UserInfoResponse
            {
                UserId = x.Id,
                Username = x.Username,
                RealName = x.RealName,
                Phone = x.Phone,
                Avatar = x.Avatar,
                IsSuper = x.IsSuper,
                Status = x.Status,
                LastLoginTime = x.LastLoginTime,
                LastActiveTime = x.LastActiveTime,
                CreatedTime = x.CreatedTime
            })
            .FirstOrDefaultAsync();

        if (user == null)
            throw new NotFoundException("用户不存在");

        return user;
    }

    /// <summary>
    /// 修改密码
    /// </summary>
    public async Task ChangePasswordAsync(ChangePasswordRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.OldPassword) || string.IsNullOrWhiteSpace(request.NewPassword))
            throw new BadRequestException("旧密码和新密码不能为空");

        var user = await _context.SysUser.FirstOrDefaultAsync(x => x.Id == _user.Id);
        if (user == null)
            throw new NotFoundException("用户不存在");

        if (PasswordHelper.Verify(request.OldPassword, user.Password) == PasswordVerificationResult.Failed)
            throw new BadRequestException("旧密码错误");

        PasswordHelper.EnsureValid(request.NewPassword);
        user.Password = PasswordHelper.ComputeHash(request.NewPassword);

        // 修改密码后其他设备的会话全部失效，保留当前会话
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.SaveChangesAsync();
        await _tokenService.RevokeUserSessionsAsync(user.Id, TokenType.平台端, _user.AccessToken);
        await transaction.CommitAsync();
    }

    /// <summary>
    /// 获取用户列表
    /// </summary>
    public async Task<UserListResponse> GetUserListAsync(UserListRequest request)
    {
        // 使用 PredicateBuilder 构建动态条件
        var predicate = PredicateBuilder.New<SysUser>(true);

        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            predicate = predicate.And(x =>
                x.Username.Contains(request.Keyword) ||
                (x.RealName != null && x.RealName.Contains(request.Keyword)) ||
                (x.Phone != null && x.Phone.Contains(request.Keyword)));
        }

        if (request.Status.HasValue)
            predicate = predicate.And(x => x.Status == request.Status.Value);

        if (request.LastActiveTimeStart.HasValue)
            predicate = predicate.And(x => x.LastActiveTime >= request.LastActiveTimeStart.Value);

        if (request.LastActiveTimeEnd.HasValue)
            predicate = predicate.And(x => x.LastActiveTime <= request.LastActiveTimeEnd.Value);

        var query = _context.SysUser
            .AsExpandable()
            .Where(predicate)
            .OrderByDescending(x => x.CreatedTime)
            .ThenByDescending(x => x.Id);

        // 总数
        var total = await query.CountAsync();

        // 分页
        var (pageIndex, pageSize) = Paging.Normalize(request.PageIndex, request.PageSize);
        var users = await query
            .Skip(Paging.Skip(pageIndex, pageSize))
            .Take(pageSize)
            .Select(x => new UserListItem
            {
                UserId = x.Id,
                Username = x.Username,
                RealName = x.RealName,
                Phone = x.Phone,
                Avatar = x.Avatar,
                IsSuper = x.IsSuper,
                Status = x.Status,
                LastLoginTime = x.LastLoginTime,
                LastActiveTime = x.LastActiveTime,
                CreatedTime = x.CreatedTime
            })
            .ToListAsync();

        // 获取用户角色信息
        var userIds = users.Select(x => x.UserId).ToList();
        var userRoles = await _context.SysUserRole
            .Where(x => userIds.Contains(x.UserId))
            .Join(_context.SysRole, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, RoleId = r.Id, RoleName = r.Name })
            .GroupBy(x => x.UserId)
            .ToDictionaryAsync(g => g.Key, g => g.ToList());

        foreach (var user in users)
        {
            if (userRoles.TryGetValue(user.UserId, out var roles))
            {
                user.RoleIds = roles.Select(x => x.RoleId).ToList();
                user.RoleNames = roles.Select(x => x.RoleName).ToList();
            }
        }

        return new UserListResponse
        {
            Total = total,
            Items = users
        };
    }

    /// <summary>
    /// 新增/更新用户
    /// </summary>
    public async Task<UpdateUserResponse> UpdateUserAsync(UpdateUserRequest request)
    {
        SysUser? user = null;

        // 新增和编辑分别校验按钮权限
        await _permission.EnsureAnyAsync(request.Id.HasValue ? PermissionCodes.UserEdit : PermissionCodes.UserAdd);

        // 有 ID 则为更新
        if (request.Id.HasValue)
        {
            user = await _context.SysUser.FirstOrDefaultAsync(x => x.Id == request.Id.Value);
            if (user == null)
                throw new BadRequestException("用户不存在");

            // 只有超级管理员可以修改超级管理员
            if (user.IsSuper && !_user.IsSuper)
                throw new ForbiddenException("无权修改超级管理员");

            await EnsureCanManageUserAsync(user.Id);

            // 超级管理员不能修改状态
            if (user.IsSuper && request.Status.HasValue && request.Status.Value != ActiveStatus.正常)
                throw new BadRequestException("超级管理员状态不能修改");

            // 检查用户名是否重复（排除当前用户）
            if (!string.IsNullOrWhiteSpace(request.Username) &&
                await _context.SysUser.AnyAsync(x => x.Username == request.Username && x.Id != request.Id.Value))
                throw new BadRequestException("用户名已存在");
        }
        else
        {
            // 新增
            if (string.IsNullOrWhiteSpace(request.Username))
                throw new BadRequestException("用户名不能为空");

            if (string.IsNullOrWhiteSpace(request.Password))
                throw new BadRequestException("密码不能为空");

            PasswordHelper.EnsureValid(request.Password);

            if (await _context.SysUser.AnyAsync(x => x.Username == request.Username))
                throw new BadRequestException("用户名已存在");

            user = new SysUser();
            _context.Add(user);
        }

        if (request.Id.HasValue && !string.IsNullOrWhiteSpace(request.Password))
            PasswordHelper.EnsureValid(request.Password);

        // 重置密码或禁用用户后，该用户已有会话全部失效
        var revokeSessions = request.Id.HasValue &&
                             (!string.IsNullOrWhiteSpace(request.Password) ||
                              request.Status is { } status && status != ActiveStatus.正常);

        // 更新字段
        user.Username = request.Username ?? user.Username;
        if (!string.IsNullOrWhiteSpace(request.Password))
            user.Password = PasswordHelper.ComputeHash(request.Password);
        user.RealName = request.RealName ?? user.RealName;
        user.Phone = request.Phone ?? user.Phone;
        user.Avatar = request.Avatar ?? user.Avatar;
        user.Status = request.Status ?? user.Status;

        // 处理用户角色关联（ID 在实体创建时已生成，与用户信息在同一次 SaveChanges 中提交）
        if (request.RoleIds != null)
            await ReplaceUserRolesAsync(user.Id, request.RoleIds);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.SaveChangesAsync();
        if (revokeSessions)
            await _tokenService.RevokeUserSessionsAsync(user.Id, TokenType.平台端);
        await transaction.CommitAsync();

        return new UpdateUserResponse { Id = user.Id };
    }

    /// <summary>
    /// 非超级管理员只能管理"所有角色自己都拥有"的用户，
    /// 否则可以通过重置密码等操作接管权限比自己更高的账号。
    /// 目标用户的禁用角色同样计入，避免角色重新启用后获得更高权限。
    /// </summary>
    private async Task EnsureCanManageUserAsync(long userId)
    {
        if (_user.IsSuper)
            return;

        var grants = await _permission.GetCurrentUserGrantsAsync();
        var targetRoleIds = await _context.SysUserRole
            .Where(x => x.UserId == userId)
            .Select(x => x.RoleId)
            .ToListAsync();

        if (targetRoleIds.Any(roleId => !grants.RoleIds.Contains(roleId)))
            throw new ForbiddenException("无权管理拥有更高权限的用户");
    }

    /// <summary>
    /// 替换用户角色：校验角色存在，非超级管理员只能分配自己拥有的角色
    /// </summary>
    private async Task ReplaceUserRolesAsync(long userId, IEnumerable<long> roleIds)
    {
        var requestedRoleIds = roleIds.ToHashSet();

        var existingRoleCount = await _context.SysRole.CountAsync(x => requestedRoleIds.Contains(x.Id));
        if (existingRoleCount != requestedRoleIds.Count)
            throw new BadRequestException("角色不存在");

        var existingRoles = await _context.SysUserRole.Where(x => x.UserId == userId).ToListAsync();

        if (!_user.IsSuper)
        {
            var grants = await _permission.GetCurrentUserGrantsAsync();
            var addedRoleIds = requestedRoleIds.Except(existingRoles.Select(x => x.RoleId));
            if (addedRoleIds.Any(roleId => !grants.RoleIds.Contains(roleId)))
                throw new ForbiddenException("不能分配自己未拥有的角色");
        }

        _context.RemoveRange(existingRoles.Where(x => !requestedRoleIds.Contains(x.RoleId)));

        var keptRoleIds = existingRoles.Select(x => x.RoleId).ToHashSet();
        foreach (var roleId in requestedRoleIds.Where(roleId => !keptRoleIds.Contains(roleId)))
        {
            _context.Add(new SysUserRole
            {
                UserId = userId,
                RoleId = roleId
            });
        }
    }

    /// <summary>
    /// 删除用户
    /// </summary>
    public async Task<bool> DeleteUserAsync(long id)
    {
        var user = await _context.SysUser.FirstOrDefaultAsync(x => x.Id == id);
        if (user == null)
            throw new BadRequestException("用户不存在");

        if (user.IsSuper)
            throw new BadRequestException("超级管理员不能删除");

        if (user.Id == _user.Id)
            throw new BadRequestException("不能删除当前登录用户");

        await EnsureCanManageUserAsync(user.Id);

        // 删除用户角色关联
        var userRoles = await _context.SysUserRole.Where(x => x.UserId == user.Id).ToListAsync();
        if (userRoles.Any())
            _context.RemoveRange(userRoles);

        _context.Remove(user);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.SaveChangesAsync();
        await _tokenService.RevokeUserSessionsAsync(user.Id, TokenType.平台端);
        await transaction.CommitAsync();

        return true;
    }
}

#region 请求/响应模型

/// <summary>
/// 登录请求
/// </summary>
public class LoginRequest
{
    /// <summary>
    /// 用户名
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// 密码
    /// </summary>
    public string? Password { get; set; }
}

/// <summary>
/// 登录响应
/// </summary>
public class LoginResponse
{
    /// <summary>
    /// 用户 ID
    /// </summary>
    public long UserId { get; set; }

    /// <summary>
    /// 用户名
    /// </summary>
    public string Username { get; set; } = default!;

    /// <summary>
    /// 真实姓名
    /// </summary>
    public string? RealName { get; set; }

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

/// <summary>
/// 退出登录请求
/// </summary>
public class LogoutRequest
{
    /// <summary>
    /// 刷新令牌（可选）；AccessToken 已过期时用它定位并吊销会话
    /// </summary>
    public string? RefreshToken { get; set; }
}

/// <summary>
/// 刷新 Token 请求
/// </summary>
public class RefreshTokenRequest
{
    /// <summary>
    /// 刷新令牌
    /// </summary>
    public string RefreshToken { get; set; } = default!;
}

/// <summary>
/// 用户信息响应
/// </summary>
public class UserInfoResponse
{
    /// <summary>
    /// 用户 ID
    /// </summary>
    public long UserId { get; set; }

    /// <summary>
    /// 用户名
    /// </summary>
    public string Username { get; set; } = default!;

    /// <summary>
    /// 真实姓名
    /// </summary>
    public string? RealName { get; set; }

    /// <summary>
    /// 手机号
    /// </summary>
    public string? Phone { get; set; }

    /// <summary>
    /// 头像
    /// </summary>
    public string? Avatar { get; set; }

    /// <summary>
    /// 是否超级管理员
    /// </summary>
    public bool IsSuper { get; set; }

    /// <summary>
    /// 状态
    /// </summary>
    public ActiveStatus Status { get; set; }

    /// <summary>
    /// 最后登录时间
    /// </summary>
    public DateTime? LastLoginTime { get; set; }

    /// <summary>
    /// 最近活跃时间
    /// </summary>
    public DateTime? LastActiveTime { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedTime { get; set; }
}

/// <summary>
/// 修改密码请求
/// </summary>
public class ChangePasswordRequest
{
    /// <summary>
    /// 旧密码
    /// </summary>
    public string? OldPassword { get; set; }

    /// <summary>
    /// 新密码
    /// </summary>
    public string? NewPassword { get; set; }
}

/// <summary>
/// 用户列表请求
/// </summary>
public class UserListRequest
{
    /// <summary>
    /// 关键词（用户名/姓名/手机号）
    /// </summary>
    public string? Keyword { get; set; }

    /// <summary>
    /// 状态筛选
    /// </summary>
    public ActiveStatus? Status { get; set; }

    /// <summary>
    /// 最近活跃时间开始（含）
    /// </summary>
    public DateTime? LastActiveTimeStart { get; set; }

    /// <summary>
    /// 最近活跃时间结束（含）
    /// </summary>
    public DateTime? LastActiveTimeEnd { get; set; }

    /// <summary>
    /// 页码（从 1 开始）
    /// </summary>
    public int? PageIndex { get; set; } = 1;

    /// <summary>
    /// 每页条数
    /// </summary>
    public int? PageSize { get; set; } = 20;
}

/// <summary>
/// 用户列表响应
/// </summary>
public class UserListResponse
{
    /// <summary>
    /// 总数
    /// </summary>
    public int Total { get; set; }

    /// <summary>
    /// 列表数据
    /// </summary>
    public List<UserListItem> Items { get; set; } = new();
}

/// <summary>
/// 用户列表项
/// </summary>
public class UserListItem
{
    /// <summary>
    /// 用户 ID
    /// </summary>
    public long UserId { get; set; }

    /// <summary>
    /// 用户名
    /// </summary>
    public string Username { get; set; } = default!;

    /// <summary>
    /// 真实姓名
    /// </summary>
    public string? RealName { get; set; }

    /// <summary>
    /// 手机号
    /// </summary>
    public string? Phone { get; set; }

    /// <summary>
    /// 头像
    /// </summary>
    public string? Avatar { get; set; }

    /// <summary>
    /// 是否超级管理员
    /// </summary>
    public bool IsSuper { get; set; }

    /// <summary>
    /// 状态
    /// </summary>
    public ActiveStatus Status { get; set; }

    /// <summary>
    /// 状态文本
    /// </summary>
    public string StatusText => Status.ToString();

    /// <summary>
    /// 最后登录时间
    /// </summary>
    public DateTime? LastLoginTime { get; set; }

    /// <summary>
    /// 最近活跃时间
    /// </summary>
    public DateTime? LastActiveTime { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedTime { get; set; }

    /// <summary>
    /// 角色ID列表
    /// </summary>
    public List<long> RoleIds { get; set; } = new();

    /// <summary>
    /// 角色名称列表
    /// </summary>
    public List<string> RoleNames { get; set; } = new();
}

/// <summary>
/// 新增/更新用户请求
/// </summary>
public class UpdateUserRequest
{
    /// <summary>
    /// 用户ID（新增时为空）
    /// </summary>
    public long? Id { get; set; }

    /// <summary>
    /// 用户名
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// 密码
    /// </summary>
    public string? Password { get; set; }

    /// <summary>
    /// 真实姓名
    /// </summary>
    public string? RealName { get; set; }

    /// <summary>
    /// 手机号
    /// </summary>
    public string? Phone { get; set; }

    /// <summary>
    /// 头像
    /// </summary>
    public string? Avatar { get; set; }

    /// <summary>
    /// 状态
    /// </summary>
    public ActiveStatus? Status { get; set; }

    /// <summary>
    /// 角色ID列表
    /// </summary>
    public List<long>? RoleIds { get; set; }
}

/// <summary>
/// 更新用户响应
/// </summary>
public class UpdateUserResponse
{
    /// <summary>
    /// 用户ID
    /// </summary>
    public long Id { get; set; }
}

#endregion
