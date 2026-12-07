# 多租户

Art Admin 内置了基于 **共享数据库 + 行级隔离** 的多租户方案。实体实现 `ITenantEntity` 即自动启用租户过滤，零侵入。

## 快速接入

### 1. 实体实现 ITenantEntity

```csharp
public interface ITenantEntity
{
    string TenantId { get; set; }
}

// 示例：订单表需要按租户隔离
[Table("order")]
public class Order : EntityBase, ITenantEntity
{
    public string TenantId { get; set; } = default!;
    public string OrderNo { get; set; } = default!;
    public decimal Amount { get; set; }
}
```

### 2. 自动生效

就这样，不需要其他配置。框架会自动：
- **查询时** — 自动添加 `WHERE tenant_id = 'xxx'` 过滤
- **插入时** — 自动填充 `TenantId` 字段

## 工作原理

### MultiTenantDbContext

`ArtDbContext` 继承自 `MultiTenantDbContext`，核心逻辑：

```csharp
public abstract class MultiTenantDbContext : DbContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    // 延迟获取 RequestContext，兼容 DbContextPool
    public string CurrentTenantId => RequestContext?.TenantId ?? "default";
    public bool IgnoreTenantFilter => RequestContext?.IgnoreTenantFilter ?? false;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // 自动为所有 ITenantEntity 添加全局查询过滤器
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                // 动态调用 ApplyTenantFilter<TEntity>
                // → HasQueryFilter(e => IgnoreTenantFilter || e.TenantId == CurrentTenantId)
            }
        }
    }

    // SaveChanges 时自动填充 TenantId
    private void ApplyTenantIdOnSave()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State == EntityState.Added && string.IsNullOrEmpty(entry.Entity.TenantId))
                entry.Entity.TenantId = CurrentTenantId;
        }
    }
}
```

### 租户解析

租户在鉴权完成后确定，规则如下：

| 场景 | 当前租户 |
| --- | --- |
| 未登录 | `default` |
| 普通用户 | 登录上下文中的租户（`CachedUserInfo.TenantId`），为空时为 `default` |
| 超级管理员 | 默认同上；可通过 `X-Tenant-Id` Header 切换到指定租户 |

```bash
# 超级管理员切换到租户 A（普通用户携带此 Header 会被忽略）
curl -H "Authorization: Bearer sc_xxx" -H "X-Tenant-Id: tenant-a" /admin/order/list
```

::: warning 安全约束
- 普通用户发送的 `X-Tenant-Id` 一律忽略，不能借此读取其他租户数据。
- 跨租户查询只能由服务端代码显式开启（设置 `RequestContext.IgnoreTenantFilter = true` 或使用 `IgnoreQueryFilters()`），不接受客户端 Header。
- 内置的 `sys_user` 表没有租户字段，开箱即用时普通用户都属于 `default` 租户。需要按用户划分租户时，为用户表增加租户字段，并在鉴权中间件读取用户信息时填充 `CachedUserInfo.TenantId`。
:::

`MultiTenantDbContext` 每次都从当前请求的 `RequestContext` 读取租户，不缓存，DbContextPool 复用的实例不会带着上一个请求的租户。

## 单租户模式

如果不需要多租户，不实现 `ITenantEntity` 即可。`TenantId` 默认值为 `"default"`，不影响任何功能。
