# 认证鉴权

Art Admin 使用 **Reference Token（引用令牌）** 而非 JWT 进行认证。令牌只在服务端保存摘要，配合 Redis 缓存校验，并在后端按接口校验权限。

## 为什么不用 JWT？

| | JWT | Reference Token |
| --- | --- | --- |
| Token 内容 | 携带用户信息（可解码） | 不透明随机字符串（`sc_` + 64 位十六进制） |
| 即时吊销 | ❌ 无法及时失效 | ✅ 服务端删除即失效 |
| 服务端状态 | 无状态 | 有状态（数据库 + Redis） |

Reference Token 的优势：可以随时吊销、不泄露用户信息。

## Token 生命周期

```
用户登录
  │
  ▼
创建 RefreshToken（180 天有效）── 摘要存入 token_refresh 表
创建 AccessToken（1 小时有效）── 摘要存入 token_access 表
  │
  ▼
返回明文 Token 给客户端（服务端不保存明文）
  │
  ├─── 正常请求 ──► Authorization: Bearer sc_xxx
  │                   │
  │                   ▼
  │              鉴权中间件：SHA-256 摘要 → Redis 缓存 → 数据库
  │
  ├─── AccessToken 过期 ──► POST /admin/system/user/token/refresh
  │                          轮换 RefreshToken：旧 RefreshToken 立即失效，返回新的一对 Token
  │
  └─── 退出登录 ──► POST /admin/system/user/logout（无需登录，请求体可带 refreshToken）
                     吊销当前 AccessToken 和对应的 RefreshToken，并清除 Redis 缓存
                     AccessToken 已过期时凭 refreshToken 仍可吊销
```

- **只存摘要**：`token_access.token` 和 `token_refresh.token` 保存 `TokenHelper.Hash(token)`（SHA-256，Base64Url 无填充，43 个字符）。数据库泄露不会直接暴露可用的 Token。
- **刷新令牌轮换**：刷新在事务中以“Id + 旧摘要”做条件更新，同一个 RefreshToken 并发刷新只有一次成功；已禁用的用户无法刷新。
- **会话吊销**：修改密码会吊销该用户的其他会话（保留当前会话）；管理员重置密码、禁用或删除用户会吊销该用户的全部会话。吊销时先作废 RefreshToken（替换摘要并设为过期），再撤销 AccessToken，与吊销同时进行的刷新请求无法再签发新 Token。
- **过期清理**：`DailyWorker.ClearExpiredTokens` 每天凌晨清理过期超过 7 天的 Token 记录。

::: warning 升级已有数据库
从明文 Token 升级时需执行 `database/migrations/20261207_hash_tokens.sql`，把已签发的 Token 就地转换为摘要，现有会话保持有效。未执行时旧会话失效，用户重新登录即可。
:::

## 鉴权中间件流程

```csharp
public async Task Invoke(HttpContext context, ArtDbContext dbContext, RequestContext requestContext,
    IAuthCache cache, PermissionChecker permissionChecker)
{
    // 1. 读取路由元数据：ApiMeta（Token 类型）和 PermissionMeta（接口权限）
    // 2. 提取 Token：Authorization: Bearer sc_xxx
    // 3. 需要鉴权时：Token 摘要 → Redis 缓存 → 数据库，校验过期时间并填充 RequestContext
    //    声明了接口权限的接口一律要求平台端登录，即使被误标记为匿名
    // 4. 确定租户（见多租户文档）
    // 5. 接口权限校验：没有任一所需权限时返回 403（超级管理员直接放行）
    await _next(context);
}
```

Redis 缓存的过期时间不会超过 Token 本身的剩余有效期（生产环境最长 10 分钟），缓存中的会话也会按过期时间校验。

吊销会话时先写入 10 分钟的撤销标记，再删除缓存。中间件从数据库查到会话后，用一个 Redis 脚本原子地检查撤销标记并写入缓存：已有标记时不写入并拒绝请求，因此查询期间被吊销的会话既不会写回缓存，也不会被并发请求读到。

吊销用户的全部会话（如修改密码）时，先在数据库中让 Token 失效，再读回本次实际失效的 Token 写入撤销标记，因此改密过程中其他设备刚刚刷新出的 Token 也会立即失效，不会在缓存中残留。

## 接口权限

后端按接口校验权限，前端隐藏按钮只是交互优化，不能替代后端校验。

权限标识来自 `sys_menu.code`（页面）和 `sys_permission.code`（按钮），统一定义在 `PermissionCodes`：

```csharp
userGroup.MapPost("list", ...)
    .RequireMenu(PermissionCodes.UserPage);                          // 用户管理页面

userGroup.MapPost("update", ...)
    .RequirePermission(PermissionCodes.UserAdd, PermissionCodes.UserEdit); // 拥有任一权限即可

// 也可以加在分组上，对分组内所有接口生效（Demo 路由即如此）
var demo = group.MapGroup("demo/queue").RequireMenu(PermissionCodes.DemoMessageQueuePage);
```

- 用户的权限 = 其**启用**角色关联的**有效**菜单和按钮权限的编码；禁用的角色不会授予任何权限。菜单自身及所有上级菜单都启用才算有效，按钮权限还要求自身启用且所属菜单有效，因此禁用一个菜单或目录会同时停用其下所有页面和按钮的接口权限。
- 菜单和按钮分别匹配，即使编码相同也不能互相授权。配置时编码仍须跨 `sys_menu`、`sys_permission` 两张表唯一。新增菜单或按钮、修改编码时，检查与保存在同一个可串行化事务中完成，并发提交同一编码时只有一个会成功，另一个提示稍后重试。已有菜单和按钮的编码只有超级管理员可以修改，因为改名会改变所有分配了该项的角色能做什么。
- `RequireMenu` 和 `RequirePermission` 分别校验菜单和按钮。传入多个编码时，拥有任意一个即可访问；超级管理员直接放行。
- 新增和编辑共用一个接口时，Service 内部还会按 `Id` 是否存在分别校验新增或编辑权限。
- 非超级管理员不能修改超级管理员，不能分配自己未拥有的角色、菜单或按钮权限，也不能删除当前登录用户。
- 非超级管理员只能编辑、重置密码或删除“所有角色自己都拥有”的用户（目标用户已禁用的角色也计算在内），只能编辑或删除菜单和按钮都在自己授权范围内的角色，不能接管或削弱权限更高的账号和角色。
- `RequireSuperAdmin()` 仅允许超级管理员访问。`AllowAnyAdmin()` 允许任意已登录的后台用户访问，用于个人信息、修改密码和个人菜单。接口上的规则优先于分组规则。
- 平台端接口漏配访问规则时，普通管理员收到 403。中间件拒绝访问时记录请求方法、路径、用户 ID、租户、规则类型和所需编码。
- `AdminRoutePermissionTests` 检查所有后台接口的声明。仅登录和匿名接口还须分别登记到对应白名单。匿名接口目前包括登录、刷新 Token 和退出登录。

## 密码与登录防护

- 密码使用 ASP.NET Core Identity 的 `PasswordHasher`（PBKDF2 + 随机盐）存储，长度要求 6~128 位。
- 旧版 SHA-256 哈希仍可登录，登录成功后自动升级为新格式。
- 同一“用户名 + IP”在 24 小时内连续失败 10 次后锁定，成功登录后重置计数；演示模式下不锁定。
- 用户名不存在、密码错误统一返回“用户名或密码错误”，账号禁用只在密码正确后提示，避免枚举账号。

::: warning 初始账号
种子数据中的初始账号为 `admin / 123456`，部署到正式环境后请立即修改密码。
:::

## 代理与客户端 IP

登录失败计数和日志依赖客户端 IP。服务只信任 `Settings:TrustedProxyNetworks` 中网段发来的 `X-Forwarded-For`，默认是本机和私有网段（`10.0.0.0/8`、`172.16.0.0/12`、`192.168.0.0/16`）。反向代理不在这些网段时需要显式配置：

```json
{
  "Settings": {
    "TrustedProxyNetworks": ["10.42.0.0/16"]
  }
}
```

## RequestContext

鉴权成功后，用户信息填充到 `RequestContext`（Scoped 生命周期）：

```csharp
public class RequestContext
{
    public long Id { get; set; }            // 用户 ID
    public string? Name { get; set; }       // 用户名
    public bool IsSuper { get; set; }       // 是否超管
    public string TenantId { get; set; }    // 租户 ID
    public string RequestId { get; set; }   // 请求追踪 ID
    public string? RequestIp { get; set; }
    public string? AccessToken { get; set; }
}
```

在 Service 中直接注入使用：

```csharp
[Service(ServiceLifetime.Scoped)]
public class SysUserService
{
    private readonly RequestContext _user;

    public async Task<UserInfoResponse> GetCurrentUserAsync()
    {
        // 直接使用当前登录用户的 ID
        var user = await _db.SysUser
            .Where(x => x.Id == _user.Id)
            .FirstOrDefaultAsync();
    }
}
```

## 多端 Token 隔离

| Token 类型 | 路由前缀 | 鉴权接口 |
| --- | --- | --- |
| 平台端 Token | `/admin/*` | `IAdminRouterBase` |
| 客户端 Token | `/app/*` | `IAppRouterBase` |
| 无需 Token | `/common/*` | `ICommonRouterBase` |

平台端和客户端使用不同的 `TokenType`，互相不能混用。
