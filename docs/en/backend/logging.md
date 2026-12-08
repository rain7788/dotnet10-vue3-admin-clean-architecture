# Logging System

Art Admin uses **Serilog** with a custom **daily-partitioned MySQL sink**. Sensitive data is masked at capture time, and logs are written in batches through a bounded queue with automatic table creation.

## Architecture

```
HTTP request → RequestResponseLoggingMiddleware (reads and masks request/response bodies into DiagnosticContext)
            → UseSerilogRequestLogging (emits one request log when the request completes)
App logs ───┘
            → Serilog pipeline → DailyMySqlSink (bounded queue + batch writes) → logs_yyyyMMdd tables
```

## Daily Partitioning

Each day's logs go to a separate table (for example `logs_20250315`):

- **Fast queries** — only the day's table is scanned, unaffected by history
- **Easy cleanup** — just `DROP TABLE` old tables, no DELETE needed
- **Ops friendly** — table size stays under control

`DailyLogTableManager` handles table names (`logs_yyyyMMdd`), automatic creation (`CREATE TABLE IF NOT EXISTS`) and dropping old tables, and caches created table names to avoid repeated DDL.

## DailyMySqlSink

```csharp
// Program.cs
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.DailyMySQL(connectionString!) // daily-partitioned MySQL tables
    .CreateLogger();
```

- **Bounded queue**: logs first enter an in-memory queue with a capacity of 10,000. A background consumer writes them in batches (50 per batch by default, waiting at most 2 seconds), so request threads never wait on the database.
- **Back-pressure protection**: when the queue is full, new logs are dropped and counted in `DroppedCount`, so a slow database cannot take requests down with it. Failed batches are counted in `FailedCount`.
- **Drain on shutdown**: when the app stops, it waits up to 10 seconds to flush the queue.

## Request Logs and Masking

`RequestResponseLoggingMiddleware` writes request and response bodies into the Serilog `DiagnosticContext`, and the request log emitted by `UseSerilogRequestLogging` stores them.

Rules:

- Only JSON bodies are logged. Other content types are recorded as a `[非 JSON 正文未记录]` (non-JSON body not logged) placeholder. Request bodies are capped at 10KB and recorded as `[Content too large]` beyond that. Only the first 10KB of a response is logged, ending with `... [truncated]` when cut.
- The response body is captured as it is written, without changing the response stream or buffering large responses in memory.
- Bodies and query strings are masked **before** they are logged, so no plaintext credentials reach the database.

Masking rules (`SensitiveDataMasker`):

| Field | Treatment |
| --- | --- |
| `password`, `pwd`, `token`, `secret`, `authorization`, `apiKey`, `credential(s)` | Fully replaced with `***` |
| Fields ending in `password`, `pwd`, `token`, `secret`, `apikey` (such as `oldPassword`, `refreshToken`) | Fully replaced with `***` |
| `phone`, `mobile` | Keep the first 3 and last 4 characters |

Field names are case-insensitive (escaped forms such as `pass\u0077ord` are recognized too), and nested objects and arrays are covered.

Masking reads the JSON token by token and writes it back out, accepting comments and trailing commas just like the API:

- Truncated JSON (such as responses over 10KB) keeps only the tokens that were read completely. A sensitive value is never written, even if only part of it is present.
- A body that cannot be read as JSON cannot be masked reliably, so it is recorded as `[无法解析的 JSON 正文未记录]` (unreadable JSON body not logged). There is no regex fallback.

### Per-Endpoint Control

```csharp
// Endpoints carrying credentials: don't log bodies (path, status code and duration are still logged)
g.MapPost("login", ...).SkipBodyLogging();

// High-frequency probes: successful calls write no request log; failures (5xx or exceptions) are still logged as Error
group.MapGroup("health").SkipRequestLogging();
```

The built-in login, token refresh and change-password endpoints use `SkipBodyLogging`, and the health check endpoints use `SkipRequestLogging`.

::: warning Historical logs
Earlier versions logged bodies such as login requests in plaintext. After upgrading, new logs are masked, but old log tables may still contain plaintext passwords or tokens. In production, consider dropping old log tables and rotating the affected credentials.
:::

## Log Cleanup

Old log tables are cleaned up by the [task scheduler](/en/backend/task-scheduler): `DailyWorker.ClearLogs` runs between 2 and 3 AM and drops `logs_*` tables older than 30 days.

## Log Level Configuration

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

## Switching to Elasticsearch

For very large log volumes (millions per day), consider moving from MySQL tables to Elasticsearch:

- Install `Serilog.Sinks.Elasticsearch`
- Replace the sink configuration; structured logs fit ES naturally
- Visualize with Kibana dashboards

::: tip
For small and medium workloads, daily MySQL tables are efficient and simple to operate. Only bring in ES when you need full-text search or complex cross-day aggregation.
:::
