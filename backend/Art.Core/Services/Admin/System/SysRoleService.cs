using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Art.Domain.Constants;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Domain.Models;
using Art.Infra.Data;
using Art.Infra.Framework;

namespace Art.Core.Services.Admin.System;

/// <summary>
/// 角色管理服务
/// </summary>
[Service(ServiceLifetime.Scoped)]
public class SysRoleService
{
    private readonly ArtDbContext _context;
    private readonly RequestContext _user;
    private readonly PermissionChecker _permission;

    public SysRoleService(ArtDbContext context, RequestContext user, PermissionChecker permission)
    {
        _context = context;
        _user = user;
        _permission = permission;
    }

    /// <summary>
    /// 获取角色列表
    /// </summary>
    public async Task<RoleListResponse> GetRoleListAsync(RoleListRequest request)
    {
        // 使用 PredicateBuilder 构建动态条件
        var predicate = PredicateBuilder.New<SysRole>(true);

        if (!string.IsNullOrWhiteSpace(request.Name))
            predicate = predicate.And(x => x.Name.Contains(request.Name));

        if (!string.IsNullOrWhiteSpace(request.Code))
            predicate = predicate.And(x => x.Code.Contains(request.Code));

        if (request.Status.HasValue)
            predicate = predicate.And(x => x.Status == request.Status.Value);

        var query = _context.SysRole
            .AsExpandable()
            .Where(predicate)
            .OrderByDescending(x => x.CreatedTime)
            .ThenByDescending(x => x.Id);

        // 总数
        var total = await query.CountAsync();

        // 分页
        var (pageIndex, pageSize) = Paging.Normalize(request.PageIndex, request.PageSize);
        var roles = await query
            .Skip(Paging.Skip(pageIndex, pageSize))
            .Take(pageSize)
            .Select(x => new RoleListItem
            {
                Id = x.Id,
                Name = x.Name,
                Code = x.Code,
                Description = x.Description,
                Status = x.Status,
                CreatedTime = x.CreatedTime
            })
            .ToListAsync();

        // 获取角色菜单信息
        var roleIds = roles.Select(x => x.Id).ToList();
        var roleMenus = await _context.SysRoleMenu
            .Where(x => roleIds.Contains(x.RoleId))
            .GroupBy(x => x.RoleId)
            .ToDictionaryAsync(g => g.Key, g => g.Select(x => x.MenuId).ToList());

        var rolePermissions = await _context.SysRolePermission
            .Where(x => roleIds.Contains(x.RoleId))
            .GroupBy(x => x.RoleId)
            .ToDictionaryAsync(g => g.Key, g => g.Select(x => x.PermissionId).ToList());

        foreach (var role in roles)
        {
            role.MenuIds = roleMenus.TryGetValue(role.Id, out var menus) ? menus : new();
            role.PermissionIds = rolePermissions.TryGetValue(role.Id, out var perms) ? perms : new();
        }

        return new RoleListResponse
        {
            Total = total,
            Items = roles
        };
    }

    /// <summary>
    /// 获取所有角色（用于下拉选择）
    /// </summary>
    public async Task<List<RoleSelectItem>> GetRoleSelectListAsync()
    {
        return await _context.SysRole
            .Where(x => x.Status == ActiveStatus.正常)
            .OrderByDescending(x => x.CreatedTime)
            .Select(x => new RoleSelectItem
            {
                Id = x.Id,
                Name = x.Name,
                Code = x.Code
            })
            .ToListAsync();
    }

    /// <summary>
    /// 新增/更新角色
    /// </summary>
    public async Task<UpdateRoleResponse> UpdateRoleAsync(UpdateRoleRequest request)
    {
        SysRole? role = null;

        // 新增和编辑分别校验按钮权限
        await _permission.EnsureAnyAsync(request.Id.HasValue ? PermissionCodes.RoleEdit : PermissionCodes.RoleAdd);

        // 有 ID 则为更新
        if (request.Id.HasValue)
        {
            role = await _context.SysRole.FirstOrDefaultAsync(x => x.Id == request.Id.Value);
            if (role == null)
                throw new BadRequestException("角色不存在");

            await EnsureCanManageRoleAsync(role.Id);

            // 检查编码是否重复（排除当前）
            if (!string.IsNullOrWhiteSpace(request.Code) &&
                await _context.SysRole.AnyAsync(x => x.Code == request.Code && x.Id != request.Id.Value))
                throw new BadRequestException("角色编码已存在");
        }
        else
        {
            // 新增
            if (string.IsNullOrWhiteSpace(request.Name))
                throw new BadRequestException("角色名称不能为空");

            if (string.IsNullOrWhiteSpace(request.Code))
                throw new BadRequestException("角色编码不能为空");

            if (await _context.SysRole.AnyAsync(x => x.Code == request.Code))
                throw new BadRequestException("角色编码已存在");

            role = new SysRole();
            _context.Add(role);
        }

        // 更新字段
        role.Name = request.Name ?? role.Name;
        role.Code = request.Code ?? role.Code;
        role.Description = request.Description ?? role.Description;
        role.Status = request.Status ?? role.Status;
        if (request.Id.HasValue)
            role.UpdatedTime = DateTime.Now;

        // 处理角色菜单和按钮权限（ID 在实体创建时已生成，与角色信息在同一次 SaveChanges 中提交）
        if (request.MenuIds != null)
            await ReplaceRoleMenusAsync(role.Id, request.MenuIds);

        if (request.PermissionIds != null)
            await ReplaceRolePermissionsAsync(role.Id, request.PermissionIds);

        await _context.SaveChangesAsync();

        return new UpdateRoleResponse { Id = role.Id };
    }

    /// <summary>
    /// 非超级管理员只能管理权限范围不超过自己的角色（菜单和按钮都在自己的授权内），
    /// 不能禁用、删除或削减比自己权限更高的角色
    /// </summary>
    private async Task EnsureCanManageRoleAsync(long roleId)
    {
        if (_user.IsSuper)
            return;

        var grants = await _permission.GetCurrentUserGrantsAsync();
        var grantableMenuIds = await _permission.GetMenuIdsWithAncestorsAsync(grants.MenuIds);

        var menuIds = await _context.SysRoleMenu.Where(x => x.RoleId == roleId).Select(x => x.MenuId).ToListAsync();
        var permissionIds = await _context.SysRolePermission.Where(x => x.RoleId == roleId).Select(x => x.PermissionId).ToListAsync();

        if (menuIds.Any(id => !grantableMenuIds.Contains(id)) || permissionIds.Any(id => !grants.PermissionIds.Contains(id)))
            throw new ForbiddenException("无权管理权限超出自己范围的角色");
    }

    /// <summary>
    /// 替换角色菜单：校验菜单存在，非超级管理员只能授予自己可访问的菜单
    /// </summary>
    private async Task ReplaceRoleMenusAsync(long roleId, IEnumerable<long> menuIds)
    {
        var requestedMenuIds = menuIds.ToHashSet();

        var existingMenuCount = await _context.SysMenu.CountAsync(x => requestedMenuIds.Contains(x.Id));
        if (existingMenuCount != requestedMenuIds.Count)
            throw new BadRequestException("菜单不存在");

        var existing = await _context.SysRoleMenu.Where(x => x.RoleId == roleId).ToListAsync();
        var existingIds = existing.Select(x => x.MenuId).ToHashSet();

        if (!_user.IsSuper)
        {
            // 父级菜单随子菜单一起可见，允许授予
            var grants = await _permission.GetCurrentUserGrantsAsync();
            var grantableMenuIds = await _permission.GetMenuIdsWithAncestorsAsync(grants.MenuIds);
            if (requestedMenuIds.Except(existingIds).Any(menuId => !grantableMenuIds.Contains(menuId)))
                throw new ForbiddenException("不能授予自己未拥有的菜单");
        }

        _context.RemoveRange(existing.Where(x => !requestedMenuIds.Contains(x.MenuId)));
        foreach (var menuId in requestedMenuIds.Where(menuId => !existingIds.Contains(menuId)))
        {
            _context.Add(new SysRoleMenu
            {
                RoleId = roleId,
                MenuId = menuId
            });
        }
    }

    /// <summary>
    /// 替换角色按钮权限：校验权限存在，非超级管理员只能授予自己拥有的权限
    /// </summary>
    private async Task ReplaceRolePermissionsAsync(long roleId, IEnumerable<long> permissionIds)
    {
        var requestedPermissionIds = permissionIds.ToHashSet();

        var existingPermissionCount = await _context.SysPermission.CountAsync(x => requestedPermissionIds.Contains(x.Id));
        if (existingPermissionCount != requestedPermissionIds.Count)
            throw new BadRequestException("权限不存在");

        var existing = await _context.SysRolePermission.Where(x => x.RoleId == roleId).ToListAsync();
        var existingIds = existing.Select(x => x.PermissionId).ToHashSet();

        if (!_user.IsSuper)
        {
            var grants = await _permission.GetCurrentUserGrantsAsync();
            if (requestedPermissionIds.Except(existingIds).Any(permissionId => !grants.PermissionIds.Contains(permissionId)))
                throw new ForbiddenException("不能授予自己未拥有的权限");
        }

        _context.RemoveRange(existing.Where(x => !requestedPermissionIds.Contains(x.PermissionId)));
        foreach (var permissionId in requestedPermissionIds.Where(permissionId => !existingIds.Contains(permissionId)))
        {
            _context.Add(new SysRolePermission
            {
                RoleId = roleId,
                PermissionId = permissionId
            });
        }
    }

    /// <summary>
    /// 删除角色
    /// </summary>
    public async Task<bool> DeleteRoleAsync(long id)
    {
        var role = await _context.SysRole.FirstOrDefaultAsync(x => x.Id == id);
        if (role == null)
            throw new BadRequestException("角色不存在");

        await EnsureCanManageRoleAsync(role.Id);

        // 检查角色是否被用户使用
        if (await _context.SysUserRole.AnyAsync(x => x.RoleId == id))
            throw new BadRequestException("该角色已被分配给用户，无法删除");

        // 删除角色菜单关联
        var roleMenus = await _context.SysRoleMenu.Where(x => x.RoleId == id).ToListAsync();
        if (roleMenus.Any())
            _context.RemoveRange(roleMenus);

        // 删除角色权限关联
        var rolePerms = await _context.SysRolePermission.Where(x => x.RoleId == id).ToListAsync();
        if (rolePerms.Any())
            _context.RemoveRange(rolePerms);

        _context.Remove(role);
        await _context.SaveChangesAsync();

        return true;
    }
}

#region 请求/响应模型

/// <summary>
/// 角色列表请求
/// </summary>
public class RoleListRequest
{
    /// <summary>
    /// 角色名称
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// 角色编码
    /// </summary>
    public string? Code { get; set; }

    /// <summary>
    /// 状态
    /// </summary>
    public ActiveStatus? Status { get; set; }

    /// <summary>
    /// 页码
    /// </summary>
    public int? PageIndex { get; set; } = 1;

    /// <summary>
    /// 每页条数
    /// </summary>
    public int? PageSize { get; set; } = 20;
}

/// <summary>
/// 角色列表响应
/// </summary>
public class RoleListResponse
{
    public int Total { get; set; }
    public List<RoleListItem> Items { get; set; } = new();
}

/// <summary>
/// 角色列表项
/// </summary>
public class RoleListItem
{
    public long Id { get; set; }
    public string Name { get; set; } = default!;
    public string Code { get; set; } = default!;
    public string? Description { get; set; }
    public ActiveStatus Status { get; set; }
    public string StatusText => Status.ToString();
    public DateTime CreatedTime { get; set; }
    public List<long> MenuIds { get; set; } = new();
    public List<long> PermissionIds { get; set; } = new();
}

/// <summary>
/// 角色选择项
/// </summary>
public class RoleSelectItem
{
    public long Id { get; set; }
    public string Name { get; set; } = default!;
    public string Code { get; set; } = default!;
}

/// <summary>
/// 新增/更新角色请求
/// </summary>
public class UpdateRoleRequest
{
    /// <summary>
    /// 角色ID（新增时为空）
    /// </summary>
    public long? Id { get; set; }

    /// <summary>
    /// 角色名称
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// 角色编码
    /// </summary>
    public string? Code { get; set; }

    /// <summary>
    /// 角色描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 状态
    /// </summary>
    public ActiveStatus? Status { get; set; }

    /// <summary>
    /// 菜单ID列表
    /// </summary>
    public List<long>? MenuIds { get; set; }

    /// <summary>
    /// 权限ID列表
    /// </summary>
    public List<long>? PermissionIds { get; set; }
}

/// <summary>
/// 更新角色响应
/// </summary>
public class UpdateRoleResponse
{
    public long Id { get; set; }
}

#endregion
