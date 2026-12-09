# Routing

Art Admin uses .NET **Minimal API** for route definitions. Routes are organized by interface contracts into three categories.

## Route Interfaces

| Interface | Prefix | Auth |
| --- | --- | --- |
| `IAdminRouterBase` | `/admin/*` | Platform Token |
| `IAppRouterBase` | `/app/*` | Client Token |
| `ICommonRouterBase` | `/common/*` | Public |

## Route Example

```csharp
public class UserRouter : IAdminRouterBase
{
    public void AddRoutes(RouteGroupBuilder group)
    {
        var g = group.MapGroup("system/user")
            .WithGroupName(ApiGroups.Admin)
            .WithTags("User Management");

        g.MapPost("list", async (UserListRequest req, UserService svc)
            => await svc.GetListAsync(req))
            .RequireMenu(PermissionCodes.UserPage)
            .WithSummary("User List");

        g.MapPost("save", async (UserSaveRequest req, UserService svc)
            => await svc.SaveAsync(req))
            .RequirePermission(PermissionCodes.UserAdd, PermissionCodes.UserEdit)
            .WithSummary("Add/Edit User");

        g.MapDelete("{id}", async (long id, UserService svc)
            => await svc.DeleteAsync(id))
            .RequirePermission(PermissionCodes.UserDelete)
            .WithSummary("Delete User");
    }
}
```

## Key Rules

### All List Queries Use POST

```csharp
// ✅ Correct — pagination + filters in request body
g.MapPost("list", async (UserListRequest req, UserService svc)
    => await svc.GetListAsync(req));

// ❌ Wrong — GET with query params
g.MapGet("list", async ([AsParameters] UserListRequest req, UserService svc)
    => await svc.GetListAsync(req));
```

Services normalize paging with `Paging.Normalize`: a page index below 1 becomes 1, and the page size is clamped to 1–100 (default 20). When the sort key can repeat, add `Id` as a secondary sort so pages stay stable:

```csharp
var (pageIndex, pageSize) = Paging.Normalize(request.PageIndex, request.PageSize);
var items = await query
    .OrderByDescending(x => x.CreatedTime)
    .ThenByDescending(x => x.Id)
    .Skip(Paging.Skip(pageIndex, pageSize))
    .Take(pageSize)
    .ToListAsync();
```

### Service Injection via Lambda Parameters

Services are injected through Minimal API's lambda parameter binding — no need for `[FromServices]`:

```csharp
g.MapPost("list", async (
    UserListRequest req,    // request body
    UserService svc         // auto-injected from DI
) => await svc.GetListAsync(req));
```

### Override Authentication

Call `AllowAnonymous()` on an endpoint or group to skip default authentication (writes `ApiMeta { AuthType = TokenType.无 }`):

```csharp
g.MapGet("public-data", ...)
    .AllowAnonymous();
```

### Endpoint Metadata Extensions

| Extension | Purpose |
| --- | --- |
| `RequireMenu(params string[] codes)` | Any listed menu grant |
| `RequirePermission(params string[] codes)` | Any listed button grant |
| `RequireSuperAdmin()` | Super admins only |
| `AllowAnyAdmin()` | Any signed-in admin |
| `SkipBodyLogging()` | Don't log request and response bodies, for endpoints carrying credentials such as login, change password and token refresh |
| `SkipRequestLogging()` | Don't write request logs for successful calls, for high-frequency probes such as health checks; failures are still logged |

Declare an access rule on each admin endpoint or its group. Missing rules return 403 for ordinary admins. Register login-only and anonymous routes in the test allow lists. See [Authentication](./authentication#endpoint-permissions).

## Multi-Client Support

The same business logic can serve both Admin and App clients. Token types are distinguished by middleware, and `RequestContext` is populated accordingly.

```
Admin routes → Platform Token → RequestContext.Id
App routes   → Client Token  → RequestContext.Id
```
