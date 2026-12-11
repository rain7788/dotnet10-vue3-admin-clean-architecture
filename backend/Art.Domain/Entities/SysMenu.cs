using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Art.Domain.Enums;

namespace Art.Domain.Entities;

/// <summary>
/// 系统菜单表
/// </summary>
[Table("sys_menu")]
public class SysMenu : EntityBaseWithUpdate
{
    /// <summary>
    /// 父级菜单ID
    /// </summary>
    public long? ParentId { get; set; }

    /// <summary>
    /// 菜单名称
    /// </summary>
    [MaxLength(50)]
    public string Name { get; set; } = default!;

    /// <summary>
    /// 菜单编码
    /// </summary>
    [MaxLength(50)]
    public string Code { get; set; } = default!;

    /// <summary>
    /// 路由路径
    /// </summary>
    [MaxLength(200)]
    public string? Path { get; set; }

    /// <summary>
    /// 组件路径
    /// </summary>
    [MaxLength(200)]
    public string? Component { get; set; }

    /// <summary>
    /// 菜单图标
    /// </summary>
    [MaxLength(100)]
    public string? Icon { get; set; }

    /// <summary>
    /// 排序（升序）
    /// </summary>
    public int Sort { get; set; } = 0;

    /// <summary>
    /// 是否可见
    /// </summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>
    /// 是否缓存
    /// </summary>
    public bool KeepAlive { get; set; } = true;

    /// <summary>
    /// 显示徽章圆点
    /// </summary>
    public bool ShowBadge { get; set; } = false;

    /// <summary>
    /// 文本徽章，如 New、Hot
    /// </summary>
    [MaxLength(50)]
    public string? ShowTextBadge { get; set; }

    /// <summary>
    /// 固定标签
    /// </summary>
    public bool FixedTab { get; set; } = false;

    /// <summary>
    /// 标签隐藏
    /// </summary>
    public bool IsHideTab { get; set; } = false;

    /// <summary>
    /// 状态
    /// </summary>
    public ActiveStatus Status { get; set; } = ActiveStatus.正常;
}
