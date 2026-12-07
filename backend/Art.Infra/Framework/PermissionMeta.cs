namespace Art.Infra.Framework;

/// <summary>
/// 接口权限元数据：当前用户拥有任意一个权限标识即可访问
/// 与 <see cref="ApiMeta"/> 分开存放，避免覆盖分组上的鉴权类型
/// </summary>
public sealed class PermissionMeta
{
    public PermissionMeta(params string[] codes)
    {
        if (codes.Length == 0 || codes.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("权限标识不能为空", nameof(codes));

        Codes = codes;
    }

    /// <summary>
    /// 权限标识（满足任意一个即可）
    /// </summary>
    public IReadOnlyList<string> Codes { get; }
}
