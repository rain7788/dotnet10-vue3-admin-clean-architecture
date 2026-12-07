namespace Art.Domain.Models;

/// <summary>
/// 分页参数归一化：页码从 1 开始，每页条数限制在 1 ~ MaxPageSize
/// </summary>
public static class Paging
{
    /// <summary>
    /// 默认每页条数
    /// </summary>
    public const int DefaultPageSize = 20;

    /// <summary>
    /// 每页条数上限，防止一次性拉取过多数据
    /// </summary>
    public const int MaxPageSize = 100;

    /// <summary>
    /// 归一化页码和每页条数：非法页码回退为 1，非法条数回退为默认值，超过上限按上限处理
    /// </summary>
    public static (int PageIndex, int PageSize) Normalize(int? pageIndex, int? pageSize)
    {
        var index = pageIndex is > 0 ? pageIndex.Value : 1;
        var size = pageSize is > 0 ? Math.Min(pageSize.Value, MaxPageSize) : DefaultPageSize;
        return (index, size);
    }

    /// <summary>
    /// 计算跳过的记录数（溢出时取 int.MaxValue，查询结果为空页）
    /// </summary>
    public static int Skip(int pageIndex, int pageSize)
        => (int)Math.Min((long)(pageIndex - 1) * pageSize, int.MaxValue);
}
