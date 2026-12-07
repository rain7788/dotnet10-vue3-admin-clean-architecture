# Task Scheduler

Art Admin uses a custom task scheduler supporting **recurring tasks** and **long-running tasks**, with built-in distributed lock deduplication.

## Two Task Types

| Type | Method | Use Case |
| --- | --- | --- |
| Recurring | `AddRecurringTask` | Periodic execution (log cleanup, data aggregation) |
| LongRunning | `AddLongRunningTask` | Continuous running (message queue consumer, delay queue) |

## Recurring Tasks

```csharp
taskScheduler.AddRecurringTask(
    _dailyWorker.ClearLogs,
    interval: TimeSpan.FromMinutes(21),  // Check every 21 minutes
    allowedHours: [2, 3],                // Only run at 2-3 AM
    preventDuplicateInterval: TimeSpan.FromHours(12), // No repeats within 12h
    useDistributedLock: true             // Only one Pod executes
);
```

### Parameters

| Parameter | Description |
| --- | --- |
| `interval` | Scheduling interval (how often to check) |
| `allowedHours` | Allowed execution hours (skipped outside range) |
| `preventDuplicateInterval` | Deduplication interval (Redis dedup key) |
| `useDistributedLock` | Enable distributed lock (multi-Pod mutex) |

## Long-Running Tasks

```csharp
taskScheduler.AddLongRunningTask(
    _demoMessageQueueWorker.ProcessQueue,
    interval: TimeSpan.FromSeconds(1),             // Cooldown after a window or failed lock attempt
    processingInterval: TimeSpan.FromMilliseconds(100), // Interval within processing window
    runDuration: TimeSpan.FromSeconds(30),          // Processing window duration
    taskName: "demo.queue.consume"
);
```

### Two-Level Rhythm

```
Initial jitter → acquire →│←── runDuration ──────────→│release│← interval →│acquire again
                           │ process → wait → process → │
                           │    ↑                 ↑     │
                           │    └ processingInterval ┘  │
```

A Pod that fails to acquire the lock also waits one `interval` before retrying. The interval starts after the current attempt completes, so timer ticks cannot accumulate. After releasing the lock, the previous owner observes the full cooldown, giving other Pods a real opportunity to take over. `runDuration` is enforced through the CancellationToken, so workers should honor cancellation at batch boundaries.

## Writing Workers

```csharp
[TaskWorker]
public class DailyWorker
{
    // Workers use IDbContextFactory, NOT direct ArtDbContext injection
    private readonly IDbContextFactory<ArtDbContext> _contextFactory;

    public DailyWorker(IDbContextFactory<ArtDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task ClearLogs(CancellationToken cancel)
    {
        using var context = _contextFactory.CreateDbContext();
        // Cleanup logic...
    }
}
```

::: warning Important
`TaskWorker` instances are singletons. They must remain stateless and thread-safe, may only inject singleton services, and must use `IDbContextFactory` to create DbContext. Direct `ArtDbContext` injection is rejected by DI validation and architecture tests.
:::

## Task Configuration

All tasks are configured centrally in `TaskConfiguration.cs`:

```csharp
public class TaskConfiguration : ITaskConfigurationProvider
{
    public void ConfigureTasks(ITaskScheduler taskScheduler)
    {
        taskScheduler.AddRecurringTask(...);
        taskScheduler.AddLongRunningTask(...);
    }
}
```

Built-in tasks:

| Task | Type | Schedule | Notes |
| --- | --- | --- | --- |
| `DailyWorker.ClearLogs` | Recurring | Daily, 2–3 AM | Drops log tables older than 30 days |
| `DailyWorker.ClearExpiredTokens` | Recurring | Daily, 3–4 AM | Deletes tokens expired for more than 7 days |
| `DailyWorker.TestGracefulShutdown` | Recurring | Every 15s | Verifies graceful shutdown; **registered only in Development** |
| `demo.queue.consume` | LongRunning | Continuous | Demo message queue consumer |
| `demo.delay-queue.consume` | LongRunning | Continuous | Demo delay queue consumer |

The demo queue consumers start by default to support the demo pages. Turn them off in real projects with `Settings:EnableDemoWorkers = false` (or the env var `Settings__EnableDemoWorkers=false`).

## Core Features

### Distributed Lock Deduplication

In multi-Pod deployments, each task runs on only one Pod. Redis distributed locks handle the coordination.

Tasks run without a lock when Redis is not configured. If configured Redis becomes temporarily unavailable at runtime, the current execution is skipped and retried on the next interval so multiple Pods do not run unlocked.

### Staggered Initial Delay

Each task computes an initial delay (0-30s) from a hash of `taskName + PodId`, preventing all tasks from starting simultaneously after restart.

### Graceful Shutdown

```
Stop signal → Cancel task loop and business task → Worker exits at a safe boundary → Host waits for completion
```

The scheduler passes the same stop `CancellationToken` to the loop and the business task. Workers should honor cancellation at batch or transaction boundaries; the Host shutdown timeout controls the maximum wait.
