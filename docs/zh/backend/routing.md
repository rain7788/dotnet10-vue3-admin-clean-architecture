# 路由系统

Art Admin 使用 .NET Minimal API 路由，通过三套路由接口实现 **多端 API 隔离**。路由类实现对应接口，启动时自动扫描注册。

## 三套路由接口

```csharp
// 管理端 — /admin/*，需要平台 Token
public interface IAdminRouterBase
{
    void AddRoutes(RouteGroupBuilder group);
}

// 应用端 — /app/*，需要客户端 Token
public interface IAppRouterBase
{
    void AddRoutes(RouteGroupBuilder group);
}

// 公共端 — /common/*，无需鉴权
public interface ICommonRouterBase
{
    void AddRoutes(RouteGroupBuilder group);
}
```

## 路由定义示例

```csharp
public class SysUserRouter : IAdminRouterBase
{
    public void AddRoutes(RouteGroupBuilder group)
    {
        var g = group.MapGroup("system/user")
            .WithGroupName(ApiGroups.Admin)
            .WithTags("系统用户");

        // 登录（覆盖鉴权 — 无需 Token；请求含密码，不记录正文）
        g.MapPost("login", async (LoginRequest req, SysUserService svc) =>
            await svc.LoginAsync(req))
            .AllowAnonymous()
            .SkipBodyLogging()
            .WithSummary("登录");

        // 获取当前用户信息（默认需要平台 Token）
        g.MapGet("info", async (SysUserService svc) =>
            await svc.GetCurrentUserAsync())
            .AllowAnyAdmin()
            .WithSummary("获取当前用户信息");

        // 获取用户列表（POST 传分页 + 筛选参数；需要用户管理页面权限）
        g.MapPost("list", async (UserListRequest req, SysUserService svc) =>
            await svc.GetUserListAsync(req))
            .RequireMenu(PermissionCodes.UserPage)
            .WithSummary("获取用户列表");

        // 删除用户（需要删除按钮权限）
        g.MapDelete("{id}", async (long id, SysUserService svc) =>
        {
            await svc.DeleteUserAsync(id);
            return Results.Ok(new { message = "删除成功" });
        })
            .RequirePermission(PermissionCodes.UserDelete)
            .WithSummary("删除用户");
    }
}
```

## 关键特性

### 服务通过 Lambda 参数注入

路由 handler 的参数由 DI 容器自动注入，无需手动 `GetService()`：

```csharp
g.MapPost("list", async (UserListRequest req, SysUserService svc) =>
    await svc.GetUserListAsync(req));
//                              ^^^ 自动从 DI 容器注入
```

### 覆盖鉴权

在接口或分组上调用 `AllowAnonymous()` 跳过默认鉴权（底层写入 `ApiMeta { AuthType = TokenType.无 }`）：

```csharp
g.MapGet("public-data", ...)
    .AllowAnonymous();
```

### 接口元数据扩展

| 扩展方法 | 作用 |
| --- | --- |
| `RequireMenu(params string[] codes)` | 拥有任一指定菜单权限 |
| `RequirePermission(params string[] codes)` | 拥有任一指定按钮权限 |
| `RequireSuperAdmin()` | 仅超级管理员 |
| `AllowAnyAdmin()` | 任意已登录的后台用户 |
| `SkipBodyLogging()` | 不记录请求体和响应体，用于登录、改密、刷新 Token 等包含凭据的接口 |
| `SkipRequestLogging()` | 成功请求不写请求日志，用于健康检查等高频探针接口；失败仍会记录 |

后台接口须在路由或分组上声明访问规则。漏配时普通管理员收到 403。仅登录及匿名接口还须登记到架构测试白名单，详见[认证鉴权](./authentication#接口权限)。

### Swagger 分组

每个路由接口对应一个 Swagger 文档分组：

| 接口 | Swagger 分组 | URL |
| --- | --- | --- |
| `IAdminRouterBase` | 管理端 | `/swagger/admin/swagger.json` |
| `IAppRouterBase` | 应用端 | `/swagger/app/swagger.json` |
| `ICommonRouterBase` | 公共端 | `/swagger/common/swagger.json` |

### 所有列表查询用 POST

为什么？因为列表查询通常需要传递复杂的筛选条件和分页参数，GET 请求的 QueryString 不适合传递复杂对象。

```csharp
// ✅ 正确：POST + 请求体
g.MapPost("list", async (UserListRequest req, SysUserService svc) => ...)

// ❌ 避免：GET + 多个 QueryString
g.MapGet("list", async (string? keyword, int? status, int? page) => ...)
```

分页参数在 Service 中统一用 `Paging.Normalize` 归一化：页码小于 1 按 1 处理，每页条数限制在 1~100（默认 20）。排序字段可能重复时追加 `Id` 作为次级排序，保证翻页结果稳定：

```csharp
var (pageIndex, pageSize) = Paging.Normalize(request.PageIndex, request.PageSize);
var items = await query
    .OrderByDescending(x => x.CreatedTime)
    .ThenByDescending(x => x.Id)
    .Skip(Paging.Skip(pageIndex, pageSize))
    .Take(pageSize)
    .ToListAsync();
```
