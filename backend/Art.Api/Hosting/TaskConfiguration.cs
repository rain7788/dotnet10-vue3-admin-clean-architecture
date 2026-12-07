using Art.Core.Workers;
using Art.Infra.Framework.Jobs;

namespace Art.Api.Hosting;

/// <summary>
/// 后台任务配置
/// </summary>
public class TaskConfiguration : ITaskConfigurationProvider
{
    /// <summary>
    /// 是否启动 Demo 队列消费者（默认启动，生产环境不需要 Demo 时设为 false）
    /// </summary>
    public const string EnableDemoWorkersKey = "Settings:EnableDemoWorkers";

    private readonly DailyWorker _dailyWorker;
    private readonly DemoMessageQueueWorker _demoMessageQueueWorker;
    private readonly DemoDelayQueueWorker _demoDelayQueueWorker;
    private readonly IHostEnvironment _environment;
    private readonly bool _enableDemoWorkers;

    public TaskConfiguration(
        DailyWorker dailyWorker,
        DemoMessageQueueWorker demoMessageQueueWorker,
        DemoDelayQueueWorker demoDelayQueueWorker,
        IHostEnvironment environment,
        IConfiguration configuration)
    {
        _dailyWorker = dailyWorker;
        _demoMessageQueueWorker = demoMessageQueueWorker;
        _demoDelayQueueWorker = demoDelayQueueWorker;
        _environment = environment;
        _enableDemoWorkers = configuration.GetValue(EnableDemoWorkersKey, true);
    }

    /// <summary>
    /// 配置后台任务
    /// </summary>
    public void ConfigureTasks(ITaskScheduler taskScheduler)
    {
        // 配置每日日志清理任务
        // - 每 21 分钟检查一次
        // - 只在凌晨 2-3 点执行
        // - 12 小时内不重复执行
        taskScheduler.AddRecurringTask(
            _dailyWorker.ClearLogs,
            TimeSpan.FromMinutes(21),
            allowedHours: [2, 3],
            preventDuplicateInterval: TimeSpan.FromHours(12));

        // 过期令牌清理
        // - 每 23 分钟检查一次，只在凌晨 3-4 点执行，12 小时内不重复执行
        taskScheduler.AddRecurringTask(
            _dailyWorker.ClearExpiredTokens,
            TimeSpan.FromMinutes(23),
            allowedHours: [3, 4],
            preventDuplicateInterval: TimeSpan.FromHours(12));

        // 测试任务：用于验证优雅退出（等待几秒），只在开发环境运行
        if (_environment.IsDevelopment())
        {
            taskScheduler.AddRecurringTask(
                _dailyWorker.TestGracefulShutdown,
                TimeSpan.FromSeconds(15));
        }

        if (!_enableDemoWorkers)
            return;

        // Demo：Redis List 消息队列消费（RPOP）
        // 参数说明：
        // - interval：本轮结束或抢锁失败后，等待多久再尝试下一轮
        // - runDuration：单轮运行窗口时长（到点通知 Worker 退出并释放锁）
        // - processingInterval：窗口内每次处理后的延迟（避免空队列 CPU 空转 + 控制节奏）
        taskScheduler.AddLongRunningTask(
            _demoMessageQueueWorker.ProcessQueue,
            interval: TimeSpan.FromSeconds(1),
            processingInterval: TimeSpan.FromMilliseconds(100),
            runDuration: TimeSpan.FromSeconds(30),
            taskName: "demo.queue.consume");

        // Demo：Redis 延迟队列消费（Sorted Set ZRANGEBYSCORE + ZREM）
        taskScheduler.AddLongRunningTask(
            _demoDelayQueueWorker.ProcessQueue,
            interval: TimeSpan.FromSeconds(1),
            processingInterval: TimeSpan.FromMilliseconds(500),
            runDuration: TimeSpan.FromSeconds(30),
            taskName: "demo.delay-queue.consume");
    }
}
