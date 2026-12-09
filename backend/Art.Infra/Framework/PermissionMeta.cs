namespace Art.Infra.Framework;

public enum AdminAccess
{
    Menu,
    Button,
    SuperAdmin,
    AnyAdmin
}

/// <summary>
/// 后台接口访问规则，独立于分组的 Token 类型。菜单和按钮分别匹配，多个编码满足其一即可。
/// </summary>
public sealed class PermissionMeta
{
    public static PermissionMeta AnyAdmin { get; } = new(AdminAccess.AnyAdmin, []);
    public static PermissionMeta SuperAdmin { get; } = new(AdminAccess.SuperAdmin, []);

    public static PermissionMeta Menu(params string[] codes) => new(AdminAccess.Menu, codes);
    public static PermissionMeta Button(params string[] codes) => new(AdminAccess.Button, codes);

    private PermissionMeta(AdminAccess access, string[]? codes)
    {
        var copy = codes == null ? [] : codes.ToArray();
        if (access is AdminAccess.Menu or AdminAccess.Button &&
            (copy.Length == 0 || copy.Any(string.IsNullOrWhiteSpace)))
            throw new ArgumentException("权限标识不能为空", nameof(codes));

        Access = access;
        Codes = copy;
    }

    public AdminAccess Access { get; }
    public IReadOnlyList<string> Codes { get; }
}
