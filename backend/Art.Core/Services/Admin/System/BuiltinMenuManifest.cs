using Art.Domain.Constants;

namespace Art.Core.Services.Admin.System;

/// <summary>
/// 内置菜单与按钮权限代码清单（Single Source of Truth）。
/// 采用三层结构：静态顶级分组 → 可折叠模块/直达页面 → 具体业务页面。
/// 路由路径、组件路径与权限编码由代码声明并在应用启动时幂等同步入库；
/// 后台管理端仅负责调整菜单显示名称、图标、分组位置、排序与可见性。
/// </summary>
public static class BuiltinMenuManifest
{
    public const string SuperAdminRoleCode = "SUPER_ADMIN";

    /// <summary>
    /// 内置菜单清单（按父级优先顺序声明）
    /// </summary>
    public static IReadOnlyList<BuiltinMenuDefinition> Menus { get; } =
    [
        // 静态分组 1：概览
        new(1000000000001000, null, "概览", "dashboard", "/dashboard", "/index/index", "ri:dashboard-3-line", 1),
        new(1000000000001001, "dashboard", "总览指挥舱", "console", "console", "/dashboard/console", "ri:pulse-line", 1, FixedTab: true),

        // 静态分组 2：系统管理
        new(1000000000002000, null, "系统管理", "system", "/system", "/index/index", "ri:settings-3-line", 2),
        new(1000000000002010, "system", "组织与权限", "system-access", "/system/access", "", "ri:shield-user-line", 1),
        new(1000000000002001, "system-access", "用户管理", PermissionCodes.UserPage, "/system/user", "/system/user", "ri:user-line", 1),
        new(1000000000002002, "system-access", "角色管理", PermissionCodes.RolePage, "/system/role", "/system/role", "ri:shield-keyhole-line", 2),
        new(1000000000002003, "system", "菜单编排", PermissionCodes.MenuPage, "/system/menu", "/system/menu", "ri:menu-line", 2),
        new(1000000000002004, "system", "系统日志", PermissionCodes.LogPage, "/system/log", "/system/log", "ri:history-line", 3),

        // 静态分组 3：基础设施
        new(1891234567890123456, null, "基础设施", "Demo", "/demo", "/index/index", "ri:server-line", 3),
        new(1891234567890123460, "Demo", "分布式实验室", "demo-lab", "/demo/lab", "", "ri:flask-line", 1),
        new(1891234567890123458, "demo-lab", "分布式锁", PermissionCodes.DemoDistributedLockPage, "/demo/distributed-lock", "/examples/distributed-lock/index", "ri:lock-line", 1),
        new(1891234567890123459, "demo-lab", "延迟队列", PermissionCodes.DemoDelayQueuePage, "/demo/delay-queue", "/examples/delay-queue/index", "ri:timer-line", 2),
        new(1891234567890123457, "demo-lab", "消息队列", PermissionCodes.DemoMessageQueuePage, "/demo/message-queue", "/examples/message-queue/index", "ri:mail-send-line", 3)
    ];

    /// <summary>
    /// 内置按钮权限清单
    /// </summary>
    public static IReadOnlyList<BuiltinPermissionDefinition> Permissions { get; } =
    [
        new(1000000000003001, PermissionCodes.UserPage, "新增", PermissionCodes.UserAdd, 1),
        new(1000000000003002, PermissionCodes.UserPage, "编辑", PermissionCodes.UserEdit, 2),
        new(1000000000003003, PermissionCodes.UserPage, "删除", PermissionCodes.UserDelete, 3),

        new(1000000000003004, PermissionCodes.RolePage, "新增", PermissionCodes.RoleAdd, 1),
        new(1000000000003005, PermissionCodes.RolePage, "编辑", PermissionCodes.RoleEdit, 2),
        new(1000000000003006, PermissionCodes.RolePage, "删除", PermissionCodes.RoleDelete, 3),

        new(1000000000003008, PermissionCodes.MenuPage, "编排菜单", PermissionCodes.MenuEdit, 1)
    ];
}

public sealed record BuiltinMenuDefinition(
    long Id,
    string? ParentCode,
    string DefaultName,
    string Code,
    string Path,
    string Component,
    string DefaultIcon,
    int DefaultSort,
    bool DefaultIsVisible = true,
    bool FixedTab = false);

public sealed record BuiltinPermissionDefinition(
    long Id,
    string MenuCode,
    string Name,
    string Code,
    int Sort);
