using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Art.Infra.Framework;

/// <summary>
/// 后台用户权限校验
/// 权限标识 = 用户所有启用角色拥有的有效菜单编码 + 所属菜单有效的启用按钮权限编码；超级管理员拥有全部权限。
/// 有效菜单指自身及所有上级菜单都启用。
/// 每次请求实时查询数据库，角色、菜单、权限的启用状态和分配关系变更后立即生效。
/// </summary>
[Service(ServiceLifetime.Scoped)]
public class PermissionChecker
{
    private readonly ArtDbContext _context;
    private readonly RequestContext _user;
    private UserGrants? _currentUserGrants;

    public PermissionChecker(ArtDbContext context, RequestContext user)
    {
        _context = context;
        _user = user;
    }

    /// <summary>
    /// 获取指定用户通过启用角色获得的授权
    /// </summary>
    public async Task<UserGrants> GetGrantsAsync(long userId)
    {
        var roleIds = await (
                from userRole in _context.SysUserRole
                join role in _context.SysRole on userRole.RoleId equals role.Id
                where userRole.UserId == userId && role.Status == ActiveStatus.正常
                select role.Id)
            .ToListAsync();

        if (roleIds.Count == 0)
            return UserGrants.Empty;

        // 菜单自身及所有上级都启用才算有效；禁用目录会连带停用其下的页面和按钮
        var activeMenuCodes = await GetActiveMenuCodesAsync();

        var menus = (await _context.SysRoleMenu
                .Where(x => roleIds.Contains(x.RoleId))
                .Select(x => x.MenuId)
                .Distinct()
                .ToListAsync())
            .Where(activeMenuCodes.ContainsKey)
            .Select(id => new { Id = id, Code = activeMenuCodes[id] })
            .ToList();

        // 按钮权限还要求所属菜单有效：禁用菜单后，其下按钮的接口权限同时失效
        var permissions = (await (
                    from rolePermission in _context.SysRolePermission
                    join permission in _context.SysPermission on rolePermission.PermissionId equals permission.Id
                    where roleIds.Contains(rolePermission.RoleId) && permission.Status == ActiveStatus.正常
                    select new { permission.Id, permission.Code, permission.MenuId })
                .Distinct()
                .ToListAsync())
            .Where(x => activeMenuCodes.ContainsKey(x.MenuId))
            .ToList();

        return new UserGrants(
            roleIds.ToHashSet(),
            menus.Select(x => x.Id).ToHashSet(),
            permissions.Select(x => x.Id).ToHashSet(),
            menus.Select(x => x.Code).Concat(permissions.Select(x => x.Code)).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>
    /// 获取有效菜单（自身及所有上级都启用）的 ID → 编码
    /// </summary>
    private async Task<Dictionary<long, string>> GetActiveMenuCodesAsync()
    {
        var all = await _context.SysMenu
            .Select(m => new { m.Id, m.ParentId, m.Code, m.Status })
            .ToDictionaryAsync(m => m.Id);

        var active = new Dictionary<long, string>();
        foreach (var menu in all.Values)
        {
            var visited = new HashSet<long>();
            var current = menu;
            while (current != null && current.Status == ActiveStatus.正常 && visited.Add(current.Id))
            {
                if (current.ParentId == null)
                {
                    active[menu.Id] = menu.Code;
                    break;
                }

                current = all.GetValueOrDefault(current.ParentId.Value);
            }
        }

        return active;
    }

    /// <summary>
    /// 获取当前登录用户的授权（同一请求内只查询一次）
    /// </summary>
    public async Task<UserGrants> GetCurrentUserGrantsAsync()
    {
        if (!_user.IsAuthenticated)
            return UserGrants.Empty;

        return _currentUserGrants ??= await GetGrantsAsync(_user.Id);
    }

    /// <summary>
    /// 当前用户是否拥有任意一个权限标识
    /// </summary>
    public async Task<bool> HasAnyAsync(IEnumerable<string> codes)
    {
        if (!_user.IsAuthenticated)
            return false;

        if (_user.IsSuper)
            return true;

        var grants = await GetCurrentUserGrantsAsync();
        return codes.Any(grants.Codes.Contains);
    }

    /// <summary>
    /// 校验当前用户拥有任意一个权限标识，否则抛出 403
    /// </summary>
    public async Task EnsureAnyAsync(params string[] codes)
    {
        if (!await HasAnyAsync(codes))
            throw new ForbiddenException("没有操作权限");
    }

    /// <summary>
    /// 获取菜单 ID 及其所有启用的父级菜单 ID
    /// </summary>
    public async Task<HashSet<long>> GetMenuIdsWithAncestorsAsync(IEnumerable<long> menuIds)
    {
        var result = new HashSet<long>(menuIds);
        if (result.Count == 0)
            return result;

        var parentMap = await _context.SysMenu
            .Where(m => m.Status == ActiveStatus.正常)
            .Select(m => new { m.Id, m.ParentId })
            .ToDictionaryAsync(m => m.Id, m => m.ParentId);

        var queue = new Queue<long>(result);
        while (queue.Count > 0)
        {
            var currentId = queue.Dequeue();
            if (parentMap.TryGetValue(currentId, out var parentId) &&
                parentId.HasValue &&
                result.Add(parentId.Value))
                queue.Enqueue(parentId.Value);
        }

        return result;
    }
}

/// <summary>
/// 用户授权快照
/// </summary>
public sealed class UserGrants
{
    public static readonly UserGrants Empty = new(
        new HashSet<long>(),
        new HashSet<long>(),
        new HashSet<long>(),
        new HashSet<string>(StringComparer.Ordinal));

    public UserGrants(
        IReadOnlySet<long> roleIds,
        IReadOnlySet<long> menuIds,
        IReadOnlySet<long> permissionIds,
        IReadOnlySet<string> codes)
    {
        RoleIds = roleIds;
        MenuIds = menuIds;
        PermissionIds = permissionIds;
        Codes = codes;
    }

    /// <summary>
    /// 启用的角色 ID
    /// </summary>
    public IReadOnlySet<long> RoleIds { get; }

    /// <summary>
    /// 启用角色分配的启用菜单 ID（不含自动补全的父级）
    /// </summary>
    public IReadOnlySet<long> MenuIds { get; }

    /// <summary>
    /// 启用角色分配的启用按钮权限 ID
    /// </summary>
    public IReadOnlySet<long> PermissionIds { get; }

    /// <summary>
    /// 权限标识集合（菜单编码 + 按钮权限编码）
    /// </summary>
    public IReadOnlySet<string> Codes { get; }
}
