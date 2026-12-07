namespace Art.Domain.Constants;

/// <summary>
/// 后端接口权限标识
/// 页面权限对应 sys_menu.code，按钮权限对应 sys_permission.code，两者共同组成用户的权限标识集合
/// </summary>
public static class PermissionCodes
{
    #region 页面（sys_menu.code）

    /// <summary>
    /// 用户管理页面
    /// </summary>
    public const string UserPage = "user";

    /// <summary>
    /// 角色管理页面
    /// </summary>
    public const string RolePage = "role";

    /// <summary>
    /// 菜单管理页面
    /// </summary>
    public const string MenuPage = "menu";

    /// <summary>
    /// 系统日志页面
    /// </summary>
    public const string LogPage = "log";

    /// <summary>
    /// Demo：消息队列页面
    /// </summary>
    public const string DemoMessageQueuePage = "MessageQueue";

    /// <summary>
    /// Demo：分布式锁页面
    /// </summary>
    public const string DemoDistributedLockPage = "DistributedLock";

    /// <summary>
    /// Demo：延迟队列页面
    /// </summary>
    public const string DemoDelayQueuePage = "DelayQueue";

    #endregion

    #region 按钮（sys_permission.code）

    public const string UserAdd = "system:user:add";
    public const string UserEdit = "system:user:edit";
    public const string UserDelete = "system:user:delete";

    public const string RoleAdd = "system:role:add";
    public const string RoleEdit = "system:role:edit";
    public const string RoleDelete = "system:role:delete";

    public const string MenuAdd = "system:menu:add";
    public const string MenuEdit = "system:menu:edit";
    public const string MenuDelete = "system:menu:delete";

    #endregion
}
