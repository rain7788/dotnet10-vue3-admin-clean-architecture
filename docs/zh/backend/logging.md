# 日志系统

Art Admin 使用 **Serilog** 日志框架，自研 **按天分表 MySQL Sink**，在采集阶段脱敏，使用有界队列批量写入并自动建表。

## 架构一览

```
HTTP 请求 → RequestResponseLoggingMiddleware（读取并脱敏请求/响应正文，写入 DiagnosticContext）
         → UseSerilogRequestLogging（请求结束时生成一条请求日志）
应用日志 ─┘
         → Serilog Pipeline → DailyMySqlSink（有界队列 + 批量写入）→ logs_yyyyMMdd 表
```

## 按天分表

每天的日志写入独立的表（如 `logs_20250315`），好处是：

- **查询快** — 只扫当天分表，不受历史数据影响
- **清理简单** — 直接 `DROP TABLE` 老表，无需 DELETE
- **运维友好** — 单表体积可控

`DailyLogTableManager` 负责表名（`logs_yyyyMMdd`）、自动建表（`CREATE TABLE IF NOT EXISTS`）和删除旧表，并缓存已创建的表名避免重复建表。

## DailyMySqlSink

```csharp
// Program.cs
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.DailyMySQL(connectionString!) // 按天分表写入 MySQL
    .CreateLogger();
```

- **有界队列**：日志先进入容量 10,000 的内存队列，后台消费者按批写入（默认每批 50 条，最长等待 2 秒），请求线程不等待数据库。
- **背压保护**：队列满时丢弃新日志并累计 `DroppedCount`，不会因为数据库变慢拖垮请求；写入失败的批次累计到 `FailedCount`。
- **退出时排空**：应用停止时最多等待 10 秒把队列中的日志写完。

## 请求日志与脱敏

`RequestResponseLoggingMiddleware` 把请求和响应正文写入 Serilog `DiagnosticContext`，由 `UseSerilogRequestLogging` 生成的请求日志一并落库。

记录规则：

- 只记录 JSON 正文，其他类型只记录 `[非 JSON 正文未记录]` 占位；请求体最多记录 10KB，超过时记录 `[Content too large]`；响应体最多记录前 10KB，超出部分以 `... [truncated]` 结尾。
- 响应正文边写边捕获，不改变响应流，不会把大响应整体缓存在内存中。
- 正文和 Query 在**写入日志前**脱敏，数据库中不保存明文凭据。

脱敏规则（`SensitiveDataMasker`）：

| 字段 | 处理 |
| --- | --- |
| `password`、`pwd`、`token`、`secret`、`authorization`、`apiKey`、`credential(s)` | 完全替换为 `***` |
| 以 `password`、`pwd`、`token`、`secret`、`apikey` 结尾的字段（如 `oldPassword`、`refreshToken`） | 完全替换为 `***` |
| `phone`、`mobile` | 保留前 3 位和后 4 位 |

字段名不区分大小写（转义写法如 `pass\u0077ord` 同样识别），嵌套对象和数组同样生效。

脱敏按 JSON 词法逐个读取后重新输出，与接口一样允许注释和尾随逗号：

- 被截断的 JSON（如超过 10KB 的响应）只保留已完整读取的部分，敏感字段的值即使只出现一半也不会输出。
- 无法按 JSON 读取的正文无法可靠脱敏，整体记录为 `[无法解析的 JSON 正文未记录]`，不做正则兜底。

### 接口级控制

```csharp
// 包含凭据的接口：不记录正文（仍记录路径、状态码、耗时）
g.MapPost("login", ...).SkipBodyLogging();

// 高频探针：成功请求不写请求日志，失败（5xx 或异常）仍按 Error 记录
group.MapGroup("health").SkipRequestLogging();
```

内置的登录、刷新 Token、修改密码接口已标记 `SkipBodyLogging`，健康检查接口已标记 `SkipRequestLogging`。

::: warning 历史日志
早期版本会把登录请求等正文明文写入日志表。升级后新日志已脱敏，历史日志表中可能仍有明文密码或 Token，正式环境请评估是否删除旧日志表并轮换相关凭据。
:::

## 日志清理

配合 [定时任务](/zh/backend/task-scheduler) 自动清理过期日志表：`DailyWorker.ClearLogs` 每天凌晨 2~3 点删除 30 天前的 `logs_*` 分表。

## 日志级别配置

```json
// appsettings.json
{
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "Microsoft.EntityFrameworkCore": "Warning"
      }
    }
  }
}
```

## 切换到 Elasticsearch

如果日志量极大（日均百万+），建议从 MySQL 分表切换到 Elasticsearch：

- 安装 `Serilog.Sinks.Elasticsearch`
- 替换 Sink 配置，结构化日志天然适合 ES
- Kibana 面板可视化

::: tip
中小规模场景，MySQL 按天分表已足够高效且运维简单。只有当需要全文检索或跨天复杂聚合时，才需要引入 ES。
:::
