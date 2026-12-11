using Art.Core.Services.Admin.System;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Infra.Framework;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Art.Tests.Integration.IntegrationEnvironment;

namespace Art.Tests.Integration;

/// <summary>
/// 权限查询与内置菜单同步在 MySQL（Pomelo 翻译）下的行为
/// </summary>
[Trait("Category", "Integration")]
public class MySqlPermissionTests
{
    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task Grants_ExcludeMenusAndButtonsUnderDisabledMenus()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        await using var context = CreateMySqlContext();
        var user = new SysUser { Username = $"it_{suffix}", Password = "unused", Status = ActiveStatus.正常 };
        var role = new SysRole { Name = $"R_{suffix}", Code = $"R_{suffix}", Status = ActiveStatus.正常 };
        var directory = new SysMenu { Name = "dir", Code = $"dir-{suffix}", Status = ActiveStatus.不可用 };
        var page = new SysMenu { Name = "page", Code = $"page-{suffix}", Status = ActiveStatus.正常 };
        var standalone = new SysMenu { Name = "standalone", Code = $"standalone-{suffix}", Status = ActiveStatus.正常 };
        context.AddRange(user, role, directory, page, standalone);
        page.ParentId = directory.Id;
        var button = new SysPermission { MenuId = page.Id, Name = "button", Code = $"it:{suffix}:add", Status = ActiveStatus.正常 };
        context.AddRange(button,
            new SysUserRole { UserId = user.Id, RoleId = role.Id },
            new SysRoleMenu { RoleId = role.Id, MenuId = page.Id },
            new SysRoleMenu { RoleId = role.Id, MenuId = standalone.Id },
            new SysRolePermission { RoleId = role.Id, PermissionId = button.Id });
        await context.SaveChangesAsync();

        var grants = await new PermissionChecker(context, new RequestContext()).GetGrantsAsync(user.Id);

        Assert.Equal([standalone.Code], grants.MenuCodes);
        Assert.Empty(grants.ButtonCodes);
    }

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task BuiltinMenuSync_IsIdempotentOnMySql()
    {
        await using (var first = CreateMySqlContext())
            await new BuiltinMenuSyncService(first).SyncAsync();

        await using var second = CreateMySqlContext();
        var secondResult = await new BuiltinMenuSyncService(second).SyncAsync();

        Assert.Equal(0, secondResult.InsertedMenus);
        Assert.Equal(0, secondResult.UpdatedMenus);
        Assert.Equal(0, secondResult.PrunedMenus);
        Assert.Equal(0, secondResult.InsertedPermissions);
        Assert.Equal(0, secondResult.UpdatedPermissions);
        Assert.Equal(0, secondResult.PrunedPermissions);
        Assert.Equal(BuiltinMenuManifest.Menus.Count, await second.SysMenu.CountAsync());
        Assert.Equal(BuiltinMenuManifest.Permissions.Count, await second.SysPermission.CountAsync());
    }
}
