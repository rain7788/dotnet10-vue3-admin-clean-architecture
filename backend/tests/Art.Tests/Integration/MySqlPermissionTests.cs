using Art.Core.Services.Admin.System;
using Art.Domain.Entities;
using Art.Domain.Enums;
using Art.Domain.Exceptions;
using Art.Infra.Framework;
using Art.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;
using static Art.Tests.Integration.IntegrationEnvironment;

namespace Art.Tests.Integration;

/// <summary>
/// 权限查询在 MySQL（Pomelo 翻译）下的行为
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
    public async Task MenuCode_CannotReuseButtonCode()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        await using var context = CreateMySqlContext();
        var menu = new SysMenu { Name = "page", Code = $"page-{suffix}", Status = ActiveStatus.正常 };
        context.Add(menu);
        var button = new SysPermission { MenuId = menu.Id, Name = "button", Code = $"it:{suffix}:delete", Status = ActiveStatus.正常 };
        context.Add(button);
        await context.SaveChangesAsync();
        var admin = new RequestContext { Id = 1, IsSuper = true };
        var service = new SysMenuService(context, admin, new PermissionChecker(context, admin));

        var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
            service.UpdateMenuAsync(new UpdateMenuRequest { Name = "伪装菜单", Code = button.Code }));

        Assert.Equal("编码已被按钮权限使用", ex.Message);
    }

    [IntegrationFact(IntegrationDependency.MySql)]
    public async Task ConcurrentMenuAndButtonWithSameCode_OnlyOneIsSaved()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var code = $"it:{suffix}:race";
        var page = new SysMenu { Name = "page", Code = $"page-{suffix}", Status = ActiveStatus.正常 };
        await using (var setup = CreateMySqlContext())
        {
            setup.Add(page);
            await setup.SaveChangesAsync();
        }

        // 两个请求都完成编码检查后再同时写入：检查与写入之间不能被对方插入同一编码
        var menuChecked = new TaskCompletionSource();
        var buttonChecked = new TaskCompletionSource();
        var createMenu = RunAsService(
            new OnceBeforeWrite(() => Rendezvous(menuChecked, buttonChecked)),
            service => service.UpdateMenuAsync(new UpdateMenuRequest { Name = "menu", Code = code }));
        var createButton = RunAsService(
            new OnceBeforeWrite(() => Rendezvous(buttonChecked, menuChecked)),
            service => service.UpdatePermissionAsync(new UpdatePermissionRequest { MenuId = page.Id, Name = "button", Code = code }));

        var outcomes = await Task.WhenAll(Capture(createMenu), Capture(createButton));

        Assert.Single(outcomes, x => x == null);
        var rejected = Assert.Single(outcomes, x => x != null);
        Assert.True(rejected is BadRequestException, rejected!.ToString());
        await using var verify = CreateMySqlContext();
        Assert.Equal(1,
            await verify.SysMenu.CountAsync(x => x.Code == code) + await verify.SysPermission.CountAsync(x => x.Code == code));
    }

    private static async Task RunAsService(IInterceptor hook, Func<SysMenuService, Task> action)
    {
        await using var context = CreateMySqlContext(hook);
        var admin = new RequestContext { Id = 1, IsSuper = true };
        await action(new SysMenuService(context, admin, new PermissionChecker(context, admin)));
    }

    private static async Task Rendezvous(TaskCompletionSource arrived, TaskCompletionSource other)
    {
        arrived.TrySetResult();
        await other.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static async Task<Exception?> Capture(Task task)
    {
        try
        {
            await task;
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }
}
