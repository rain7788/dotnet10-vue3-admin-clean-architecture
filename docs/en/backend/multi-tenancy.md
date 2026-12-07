# Multi-Tenancy

Art Admin has built-in multi-tenancy based on a **shared database with row-level isolation**. Entities that implement `ITenantEntity` get tenant filtering automatically, with no other changes.

## Getting Started

### 1. Implement ITenantEntity

```csharp
public interface ITenantEntity
{
    string TenantId { get; set; }
}

// Example: orders isolated per tenant
[Table("order")]
public class Order : EntityBase, ITenantEntity
{
    public string TenantId { get; set; } = default!;
    public string OrderNo { get; set; } = default!;
    public decimal Amount { get; set; }
}
```

### 2. It Just Works

No other configuration is needed. The framework automatically:
- **On query** — adds a `WHERE tenant_id = 'xxx'` filter
- **On insert** — fills the `TenantId` field

## How It Works

### MultiTenantDbContext

`ArtDbContext` inherits from `MultiTenantDbContext`. The core logic:

```csharp
public abstract class MultiTenantDbContext : DbContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    // RequestContext is resolved lazily, compatible with DbContextPool
    public string CurrentTenantId => RequestContext?.TenantId ?? "default";
    public bool IgnoreTenantFilter => RequestContext?.IgnoreTenantFilter ?? false;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Add a global query filter to every ITenantEntity
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                // Calls ApplyTenantFilter<TEntity> dynamically
                // → HasQueryFilter(e => IgnoreTenantFilter || e.TenantId == CurrentTenantId)
            }
        }
    }

    // Fill TenantId on SaveChanges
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

### Tenant Resolution

The tenant is resolved after authentication:

| Scenario | Current tenant |
| --- | --- |
| Not logged in | `default` |
| Regular user | The tenant from the login context (`CachedUserInfo.TenantId`), or `default` if empty |
| Super admin | Same as above by default; can switch with the `X-Tenant-Id` header |

```bash
# A super admin switches to tenant A (ignored for regular users)
curl -H "Authorization: Bearer sc_xxx" -H "X-Tenant-Id: tenant-a" /admin/order/list
```

::: warning Security constraints
- `X-Tenant-Id` sent by regular users is always ignored, so it cannot be used to read other tenants' data.
- Cross-tenant queries can only be enabled explicitly by server code (set `RequestContext.IgnoreTenantFilter = true` or use `IgnoreQueryFilters()`), never by a client header.
- The built-in `sys_user` table has no tenant column, so out of the box every regular user belongs to the `default` tenant. To assign tenants per user, add a tenant column to the user table and fill `CachedUserInfo.TenantId` where the auth middleware loads the user.
:::

`MultiTenantDbContext` reads the tenant from the current request's `RequestContext` every time without caching, so a pooled DbContext instance never carries the previous request's tenant.

## Single-Tenant Mode

If you don't need multi-tenancy, just don't implement `ITenantEntity`. `TenantId` defaults to `"default"` and affects nothing.
