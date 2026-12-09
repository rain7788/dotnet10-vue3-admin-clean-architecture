# Authentication

Art Admin authenticates with **Reference Tokens** instead of JWT. The server stores only token digests, validates them through a Redis cache, and enforces permissions per endpoint on the backend.

## Why Not JWT?

| | JWT | Reference Token |
| --- | --- | --- |
| Content | Carries user data (decodable) | Opaque random string (`sc_` + 64 hex chars) |
| Instant revocation | ❌ Not possible until expiry | ✅ Invalid as soon as the server deletes it |
| Server state | Stateless | Stateful (database + Redis) |

Reference Tokens can be revoked at any time and leak no user information.

## Token Lifecycle

```
User login
  │
  ▼
Create RefreshToken (valid 180 days) ── digest stored in token_refresh
Create AccessToken (valid 1 hour)    ── digest stored in token_access
  │
  ▼
Return plaintext tokens to the client (the server never stores plaintext)
  │
  ├─── Normal request ──► Authorization: Bearer sc_xxx
  │                         │
  │                         ▼
  │                    Auth middleware: SHA-256 digest → Redis cache → database
  │
  ├─── AccessToken expired ──► POST /admin/system/user/token/refresh
  │                             Rotates the RefreshToken: the old one is invalid immediately, a new pair is returned
  │
  └─── Logout ──► POST /admin/system/user/logout (no login required, the body may carry refreshToken)
                   Revokes the current AccessToken and its RefreshToken and clears the Redis cache
                   Still works with the refreshToken after the AccessToken has expired
```

- **Digests only**: `token_access.token` and `token_refresh.token` hold `TokenHelper.Hash(token)` (SHA-256, unpadded Base64Url, 43 chars). A database leak does not expose usable tokens.
- **Refresh token rotation**: refresh runs in a transaction with a conditional update on "Id + old digest", so concurrent refreshes with the same RefreshToken succeed only once. Disabled users cannot refresh.
- **Session revocation**: changing your password revokes your other sessions (the current one is kept). An admin resetting a password, disabling a user or deleting a user revokes all of that user's sessions. Revocation invalidates the RefreshToken first (replacing its digest and expiring it) and then the AccessTokens, so a refresh running at the same time cannot issue new tokens.
- **Cleanup**: `DailyWorker.ClearExpiredTokens` deletes tokens that expired more than 7 days ago, early every morning.

::: warning Upgrading an existing database
When upgrading from plaintext tokens, run `database/migrations/20261207_hash_tokens.sql`. It converts issued tokens to digests in place so existing sessions stay valid. If you skip it, old sessions become invalid and users simply log in again.
:::

## Auth Middleware Flow

```csharp
public async Task Invoke(HttpContext context, ArtDbContext dbContext, RequestContext requestContext,
    IAuthCache cache, PermissionChecker permissionChecker)
{
    // 1. Read endpoint metadata: ApiMeta (token type) and PermissionMeta (endpoint permissions)
    // 2. Extract the token: Authorization: Bearer sc_xxx
    // 3. If auth is required: token digest → Redis cache → database, check expiry, fill RequestContext
    //    Endpoints that declare permissions always require a platform login, even if marked anonymous
    // 4. Resolve the tenant (see Multi-Tenancy)
    // 5. Permission check: 403 if the user has none of the required permissions (super admins pass)
    await _next(context);
}
```

The Redis cache TTL never exceeds the token's remaining lifetime (10 minutes at most in production), and cached sessions are also checked against their expiry time.

Revoking a session first writes a 10-minute revocation marker and then deletes the cache entry. When the middleware loads a session from the database, a Redis script checks the marker and writes the cache entry in one atomic step. If the marker exists, nothing is written and the request is rejected, so a session revoked during the lookup is never written back to the cache or served to a concurrent request.

When all of a user's sessions are revoked (for example after a password change), the tokens are first invalidated in the database and then the ones actually invalidated are read back and marked as revoked. A token that another device refreshed during the password change is therefore revoked immediately too and does not linger in the cache.

## Endpoint Permissions

Permissions are enforced per endpoint on the backend. Hiding buttons on the frontend only improves the UX and is not a substitute.

Permission codes come from `sys_menu.code` (pages) and `sys_permission.code` (buttons), and are defined in `PermissionCodes`:

```csharp
userGroup.MapPost("list", ...)
    .RequireMenu(PermissionCodes.UserPage);                          // User management page

userGroup.MapPost("update", ...)
    .RequirePermission(PermissionCodes.UserAdd, PermissionCodes.UserEdit); // Any one of them is enough

// It can also be applied to a group, covering every endpoint in it (as the demo routes do)
var demo = group.MapGroup("demo/queue").RequireMenu(PermissionCodes.DemoMessageQueuePage);
```

- A user's permissions are the codes of the **effective** menus and buttons linked to the user's **active** roles. Disabled roles grant nothing. A menu is effective only when it and all of its ancestors are active, and a button also needs to be active itself and belong to an effective menu. Disabling a menu or directory therefore also turns off the endpoint permissions of every page and button under it.
- Menu and button codes are matched separately. Identical codes cannot grant access across types. Configuration still requires unique codes across `sys_menu` and `sys_permission`. Creating a menu or button, or changing a code, checks and saves the code in one serializable transaction. If two requests submit the same code at once, only one succeeds and the other is asked to retry. Only super admins can change the code of an existing menu or button, because renaming it changes what every role assigned to it can do.
- When `RequireMenu` (menus) or `RequirePermission` (buttons) lists several codes, any one of them grants access. Super admins always pass.
- When one endpoint handles both create and edit, the service also checks the add or edit permission depending on whether `Id` is present.
- Non-super users cannot modify a super admin, cannot assign roles, menus or buttons they don't hold themselves, and cannot delete the currently logged-in user.
- Non-super users can only edit, reset the password of, or delete users whose roles they all hold themselves (including the target's disabled roles). They can only edit or delete roles whose menus and buttons are all within their own grants, so they cannot take over or weaken more privileged accounts and roles.
- `RequireSuperAdmin()` restricts access to super admins. `AllowAnyAdmin()` accepts any signed-in admin for their profile, password change and personal menu. Endpoint rules override group rules.
- A missing access rule on a platform endpoint returns 403 for ordinary admins. The middleware logs the HTTP method, path, user ID, tenant, rule type and required codes when it denies access.
- `AdminRoutePermissionTests` checks every admin endpoint for an access rule. Register login-only and anonymous endpoints in their respective allow lists. Anonymous endpoints currently cover login, token refresh and logout.

## Passwords and Login Protection

- Passwords are stored with ASP.NET Core Identity's `PasswordHasher` (PBKDF2 with a random salt) and must be 6–128 characters.
- Legacy SHA-256 hashes still work and are upgraded to the new format automatically on a successful login.
- 10 consecutive failures for the same "username + IP" within 24 hours lock further attempts. A successful login resets the counter. Demo mode does not lock.
- Unknown usernames and wrong passwords both return "invalid username or password". A disabled account is only reported after the correct password, so accounts cannot be enumerated.

::: warning Initial account
The seed data creates `admin / 123456`. Change the password right after deploying to a real environment.
:::

## Proxies and Client IP

Login failure counting and logs depend on the client IP. The service only trusts `X-Forwarded-For` from networks listed in `Settings:TrustedProxyNetworks`. The default is localhost plus the private ranges (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`). Configure it explicitly when your reverse proxy is elsewhere:

```json
{
  "Settings": {
    "TrustedProxyNetworks": ["10.42.0.0/16"]
  }
}
```

## RequestContext

After authentication, user info is filled into `RequestContext` (Scoped):

```csharp
public class RequestContext
{
    public long Id { get; set; }            // User ID
    public string? Name { get; set; }       // Username
    public bool IsSuper { get; set; }       // Is super admin
    public string TenantId { get; set; }    // Tenant ID
    public string RequestId { get; set; }   // Request trace ID
    public string? RequestIp { get; set; }
    public string? AccessToken { get; set; }
}
```

Inject it directly in services:

```csharp
[Service(ServiceLifetime.Scoped)]
public class SysUserService
{
    private readonly RequestContext _user;

    public async Task<UserInfoResponse> GetCurrentUserAsync()
    {
        // Use the current user's ID directly
        var user = await _db.SysUser
            .Where(x => x.Id == _user.Id)
            .FirstOrDefaultAsync();
    }
}
```

## Token Isolation per Client

| Token type | Route prefix | Router interface |
| --- | --- | --- |
| Platform token | `/admin/*` | `IAdminRouterBase` |
| Client token | `/app/*` | `IAppRouterBase` |
| No token | `/common/*` | `ICommonRouterBase` |

Platform and client tokens use different `TokenType` values and cannot be used interchangeably.
