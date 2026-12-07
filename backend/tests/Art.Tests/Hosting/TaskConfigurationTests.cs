using Art.Api.Hosting;
using Art.Core.Workers;
using Art.Infra.Framework.Jobs;
using Art.Tests.TestSupport;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Art.Tests.Hosting;

public class TaskConfigurationTests
{
    [Fact]
    public void Production_DoesNotScheduleGracefulShutdownTestTask()
    {
        var scheduler = Configure(Environments.Production);

        Assert.DoesNotContain(nameof(DailyWorker.TestGracefulShutdown), scheduler.Recurring);
        Assert.Contains(nameof(DailyWorker.ClearLogs), scheduler.Recurring);
        Assert.Contains(nameof(DailyWorker.ClearExpiredTokens), scheduler.Recurring);
    }

    [Fact]
    public void Development_SchedulesGracefulShutdownTestTask()
    {
        var scheduler = Configure(Environments.Development);

        Assert.Contains(nameof(DailyWorker.TestGracefulShutdown), scheduler.Recurring);
    }

    [Fact]
    public void DemoWorkers_EnabledByDefault()
    {
        var scheduler = Configure(Environments.Production);

        Assert.Equal(["demo.queue.consume", "demo.delay-queue.consume"], scheduler.LongRunning);
    }

    [Fact]
    public void DemoWorkers_CanBeDisabled()
    {
        var scheduler = Configure(Environments.Production, new() { [TaskConfiguration.EnableDemoWorkersKey] = "false" });

        Assert.Empty(scheduler.LongRunning);
        Assert.Contains(nameof(DailyWorker.ClearLogs), scheduler.Recurring);
    }

    private static RecordingScheduler Configure(string environmentName, Dictionary<string, string?>? settings = null)
    {
        using var db = new TestDatabase();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings ?? []).Build();
        var provider = new TaskConfiguration(
            new DailyWorker(db, NullLogger<DailyWorker>.Instance),
            new DemoMessageQueueWorker(null!, NullLogger<DemoMessageQueueWorker>.Instance),
            new DemoDelayQueueWorker(null!, NullLogger<DemoDelayQueueWorker>.Instance),
            new TestHostEnvironment(environmentName),
            configuration);

        var scheduler = new RecordingScheduler();
        provider.ConfigureTasks(scheduler);
        return scheduler;
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Art.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class RecordingScheduler : ITaskScheduler
    {
        public List<string> Recurring { get; } = [];
        public List<string?> LongRunning { get; } = [];

        public void AddRecurringTask(Func<CancellationToken, Task> taskAction, TimeSpan interval, int[]? allowedHours = null,
            TimeSpan? preventDuplicateInterval = null, bool useDistributedLock = true, string? taskName = null)
            => Recurring.Add(taskName ?? taskAction.Method.Name);

        public void AddLongRunningTask(Func<CancellationToken, Task> taskAction, TimeSpan interval, TimeSpan? processingInterval = null,
            TimeSpan? runDuration = null, bool useDistributedLock = true, string? taskName = null)
            => LongRunning.Add(taskName);

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
