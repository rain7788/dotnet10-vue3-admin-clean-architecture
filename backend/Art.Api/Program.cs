using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.OpenApi;
using Art.Api.Hosting;
using Art.Core.Services.Admin.System;
using Art.Core.Workers;
using Art.Domain.Constants;
using Art.Infra.Common;
using Art.Infra.Data;
using Art.Infra.Framework;
using Art.Infra.Framework.Jobs;
using Art.Infra.Framework.Middlewares;
using Art.Infra.Framework.Routes;
using Art.Infra.HealthChecks;
using Art.Infra.Logging;
using Serilog;
using Serilog.Events;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Art.Infra.Cache;
using SwaggerSloop;
using Art.Infra.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseDefaultServiceProvider((_, options) =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// ========== 日志配置 ==========
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

builder.Logging.ClearProviders();
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.DailyMySQL(connectionString!) // 按天分表写入 MySQL 数据库
    .CreateLogger();

builder.Host.UseSerilog();

// ========== 服务配置 ==========
var services = builder.Services;
var configuration = builder.Configuration;

// HttpContextAccessor（用于 DbContextPool 获取 RequestContext）
services.AddHttpContextAccessor();

// 请求上下文（Scoped）- 包含租户信息
services.AddScoped<RequestContext>();

// 数据库（使用连接池，通过 IHttpContextAccessor 延迟获取租户信息）
services.AddDbContextPool<ArtDbContext>((sp, options) =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 0)))
        .UseSnakeCaseNamingConvention()
        .EnableSensitiveDataLogging(builder.Environment.IsDevelopment())
        .ConfigureWarnings(w => w.Ignore(CoreEventId.SensitiveDataLoggingEnabledWarning)));

// 数据库工厂（用于 Worker）
services.AddDbContextFactory<ArtDbContext>((sp, options) =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 0)))
        .UseSnakeCaseNamingConvention());

// Redis + 雪花ID 初始化
// Redis 是必需依赖：登录会话缓存、登录失败计数、分布式锁、任务调度和雪花 WorkerId 分配都依赖它
var redisConnection = configuration.GetConnectionString("Redis");
if (string.IsNullOrWhiteSpace(redisConnection))
    throw new InvalidOperationException("未配置 ConnectionStrings:Redis，Redis 是必需依赖");

Redis.Initialize(redisConnection);
services.AddSingleton(_ => Redis.Client);

SnowflakeIdGenerator.Initialize(Redis.Client);
Log.Information("Redis 已初始化，雪花ID生成器已启用 (通过 Redis 分配 WorkerId)");

services.AddMemoryCache();

services.AddHostedService<EfCoreWarmup>();
services.AddHostedService<BuiltinMenuSyncHostedService>();

// 健康检查：/common/health/ready 检查 MySQL 和 Redis
services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("mysql", timeout: TimeSpan.FromSeconds(3))
    .AddCheck<RedisHealthCheck>("redis", timeout: TimeSpan.FromSeconds(3));

// 代理转发头：只信任 Settings:TrustedProxyNetworks 中的网段（默认本机和私有网段）
services.AddTrustedForwardedHeaders(configuration);

// JSON 宽容配置
services.ConfigureHttpJsonOptions(JsonConfiguration.ConfigureJsonOptions);

// 任务配置提供器
services.AddSingleton<ITaskConfigurationProvider, TaskConfiguration>();

// 自动注入带 [Service] 特性的服务
services.AutoDependencyInjection();

// 自动扫描并注册路由实现
services.AddApiRouters();

// 注册任务调度器
services.AddTaskScheduler();

// CORS 跨域配置
services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Swagger
services.AddEndpointsApiExplorer();
services.AddSwaggerGen(options =>
{
    options.SwaggerDoc(ApiGroups.Admin, new() { Title = "Art 管理端 API", Version = "v1" });
    options.SwaggerDoc(ApiGroups.App, new() { Title = "Art 应用端 API", Version = "v1" });
    options.SwaggerDoc(ApiGroups.Common, new() { Title = "Art 公共端 API", Version = "v1" });
    options.DocInclusionPredicate((docName, apiDesc) => apiDesc.GroupName == docName);
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecuritySchemeReference("Bearer", document, null),
            new List<string>()
        }
    });

    // 加载 XML 注释文档
    var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
        options.IncludeXmlComments(xmlPath);
});

// ========== 构建应用 ==========
var app = builder.Build();

// ========== Flurl HTTP 全局配置 ==========
FlurlConfiguration.Configure();

// ========== 应用生命周期管理 ==========
app.Lifetime.ApplicationStopped.Register(() =>
{
    Redis.Dispose();
    Log.CloseAndFlush();
});

// ========== 中间件配置 ==========
// 顺序：CORS -> 异常处理 -> Serilog请求日志 -> 请求响应记录 -> 鉴权 -> 路由
// 注意：UseSerilogRequestLogging 必须在 RequestResponseLoggingMiddleware 之前，
// 这样在 Serilog 写入日志时，IDiagnosticContext 中已经包含了 Request/Response

app.UseCors();
app.UseForwardedHeaders();
app.UseSerilogRequestLogging(options => options.GetLevel = RequestLogLevel.Resolve);

app.UseMiddleware<ExceptionMiddleware>();
app.UseMiddleware<RequestResponseLoggingMiddleware>();
app.UseMiddleware<AuthorizationMiddleware>();
app.UseMiddleware<DemoModeMiddleware>();

// Swagger：开发环境、演示模式或显式开启 Settings:EnableSwagger 时提供，正式生产默认关闭
var enableSwagger = app.Environment.IsDevelopment()
                    || configuration.GetValue<bool>("Settings:DemoMode")
                    || configuration.GetValue<bool>("Settings:EnableSwagger");
if (enableSwagger)
{
    app.UseSwagger();
    app.UseSwaggerSloop(options =>
    {
        options.DocumentTitle = "Art API";
        options.DefaultTheme = SwaggerSloopTheme.Auto;
        options.SwaggerEndpoint($"/swagger/{ApiGroups.Admin}/swagger.json", "管理端");
        options.SwaggerEndpoint($"/swagger/{ApiGroups.App}/swagger.json", "应用端");
        options.SwaggerEndpoint($"/swagger/{ApiGroups.Common}/swagger.json", "公共端");
    });
}

// ========== 路由配置 ==========
app.ConfigureApiGroups();

// ========== 启动 ==========
Log.Information("Art API starting...");
app.Run();
