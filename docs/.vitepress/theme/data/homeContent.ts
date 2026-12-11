export type LocaleKey = 'zh' | 'en'

export interface CodeTab {
  id: string
  filename: string
  layer: string
  badge: string
  summary: string
  docLink: string
  docLabel: string
  code: string
}

export interface ArchLayer {
  id: string
  name: string
  role: string
  detail: string
  tabId: string
  accent: string
}

export interface PhilosophyItem {
  versus: string
  title: string
  detail: string
}

export interface TechItem {
  name: string
  version: string
  role: string
}

export interface QuickStep {
  step: string
  title: string
  command: string
  note: string
}

export interface HomeLocaleContent {
  hero: {
    badge: string
    badgeLink: string
    titlePrefix: string
    titleHighlight: string
    subtitle: string
    primaryCta: { text: string; link: string }
    secondaryCta: { text: string; link: string }
    githubCta: { text: string; link: string }
    cloneCmd: string
    copiedText: string
    copyText: string
    specs: Array<{ label: string; value: string }>
    visualCaption: string
    visualAlt: string
  }
  bento: {
    eyebrow: string
    title: string
    subtitle: string
    aiCard: {
      tag: string
      title: string
      details: string
      pills: string[]
      linkText: string
      link: string
    }
    uiCard: {
      tag: string
      title: string
      details: string
      demoLabel: string
      demoAccount: string
      linkText: string
      link: string
    }
    minimalApiCard: {
      title: string
      details: string
      highlights: string[]
      link: string
    }
    authCard: {
      title: string
      details: string
      routes: Array<{ prefix: string; scope: string }>
      link: string
    }
    tenantCard: {
      title: string
      details: string
      codeLine: string
      note: string
      link: string
    }
    infraCard: {
      tag: string
      title: string
      details: string
      items: Array<{ name: string; desc: string }>
      linkText: string
      link: string
    }
  }
  architecture: {
    eyebrow: string
    title: string
    subtitle: string
    layers: ArchLayer[]
    tabs: CodeTab[]
    copyLabel: string
    copiedLabel: string
  }
  engineering: {
    eyebrow: string
    title: string
    subtitle: string
    items: PhilosophyItem[]
    docLinkText: string
    docLink: string
    swaggerCard: {
      badge: string
      title: string
      details: string
      primaryText: string
      primaryLink: string
      secondaryText: string
      secondaryLink: string
      alt: string
    }
  }
  techStack: {
    eyebrow: string
    title: string
    subtitle: string
    backendTitle: string
    backendSub: string
    frontendTitle: string
    frontendSub: string
    backend: TechItem[]
    frontend: TechItem[]
  }
  quickStart: {
    eyebrow: string
    title: string
    subtitle: string
    steps: QuickStep[]
    ctaTitle: string
    ctaSubtitle: string
    demoHint: string
    primaryCta: { text: string; link: string }
    secondaryCta: { text: string; link: string }
    swaggerCta: { text: string; link: string }
  }
}

const SHARED_CODE_ROUTER = `public class SysRoleRouter : IAdminRouterBase
{
    public void AddRoutes(RouteGroupBuilder group)
    {
        var roleGroup = group.MapGroup("system/role")
            .WithGroupName(ApiGroups.Admin)
            .WithTags("角色管理");

        roleGroup.MapPost("list", async (RoleListRequest req, SysRoleService svc) =>
            await svc.GetRoleListAsync(req))
            .RequireMenu(PermissionCodes.RolePage)
            .WithSummary("获取角色列表");

        roleGroup.MapPost("update", async (UpdateRoleRequest req, SysRoleService svc) =>
            await svc.UpdateRoleAsync(req))
            .RequirePermission(PermissionCodes.RoleAdd, PermissionCodes.RoleEdit)
            .WithSummary("新增/更新角色");
    }
}`

const SHARED_CODE_SERVICE = `[Service(ServiceLifetime.Scoped)]
public class SysRoleService(ArtDbContext context)
{
    public async Task<RoleListResponse> GetRoleListAsync(RoleListRequest req)
    {
        var predicate = PredicateBuilder.New<SysRole>(true);

        if (!string.IsNullOrWhiteSpace(req.Name))
            predicate = predicate.And(x => x.Name.Contains(req.Name));

        if (req.Status.HasValue)
            predicate = predicate.And(x => x.Status == req.Status.Value);

        var query = context.SysRole.AsExpandable()
            .Where(predicate)
            .OrderByDescending(x => x.CreatedTime)
            .ThenByDescending(x => x.Id);

        var total = await query.CountAsync();
        var (page, size) = Paging.Normalize(req.PageIndex, req.PageSize);
        var list = await query
            .Skip(Paging.Skip(page, size))
            .Take(size)
            .ToListAsync();
        return new RoleListResponse { Total = total, List = list };
    }
}`

const SHARED_CODE_DOMAIN = `public abstract class EntityBase
{
    [Key]
    public long Id { get; set; } = IdGen.NextId();

    public DateTime CreatedTime { get; set; } = DateTime.Now;
}

// 实现 ITenantEntity 即自动开启 EF Core 租户过滤与写入填充
public class BizOrder : EntityBaseWithUpdate, ITenantEntity
{
    public long TenantId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}`

const SHARED_CODE_INFRA = `public void ConfigureTasks(ITaskScheduler taskScheduler)
{
    // 定时任务：凌晨 2-3 点运行，分布式锁防重
    taskScheduler.AddRecurringTask(
        _dailyWorker.ClearLogs,
        TimeSpan.FromMinutes(21),
        allowedHours: [2, 3],
        preventDuplicateInterval: TimeSpan.FromHours(12),
        useDistributedLock: true);

    // 持续长任务：抢锁消费 + 优雅退出
    taskScheduler.AddLongRunningTask(
        _worker.ProcessMessages,
        TimeSpan.FromSeconds(1),
        processingInterval: TimeSpan.FromMilliseconds(100),
        runDuration: TimeSpan.FromMinutes(1));
}`

const SHARED_CODE_ROUTER_EN = `public class SysRoleRouter : IAdminRouterBase
{
    public void AddRoutes(RouteGroupBuilder group)
    {
        var roleGroup = group.MapGroup("system/role")
            .WithGroupName(ApiGroups.Admin)
            .WithTags("Role Management");

        roleGroup.MapPost("list", async (RoleListRequest req, SysRoleService svc) =>
            await svc.GetRoleListAsync(req))
            .RequireMenu(PermissionCodes.RolePage)
            .WithSummary("Get role list");

        roleGroup.MapPost("update", async (UpdateRoleRequest req, SysRoleService svc) =>
            await svc.UpdateRoleAsync(req))
            .RequirePermission(PermissionCodes.RoleAdd, PermissionCodes.RoleEdit)
            .WithSummary("Create or update role");
    }
}`

const SHARED_CODE_DOMAIN_EN = `public abstract class EntityBase
{
    [Key]
    public long Id { get; set; } = IdGen.NextId();

    public DateTime CreatedTime { get; set; } = DateTime.Now;
}

// Implement ITenantEntity for automatic EF Core QueryFilter & TenantId fill
public class BizOrder : EntityBaseWithUpdate, ITenantEntity
{
    public long TenantId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}`

const SHARED_CODE_INFRA_EN = `public void ConfigureTasks(ITaskScheduler taskScheduler)
{
    // Recurring job: 2-3 AM window with Redis distributed lock deduplication
    taskScheduler.AddRecurringTask(
        _dailyWorker.ClearLogs,
        TimeSpan.FromMinutes(21),
        allowedHours: [2, 3],
        preventDuplicateInterval: TimeSpan.FromHours(12),
        useDistributedLock: true);

    // Long-running worker: lock-guarded batch loop + graceful shutdown
    taskScheduler.AddLongRunningTask(
        _worker.ProcessMessages,
        TimeSpan.FromSeconds(1),
        processingInterval: TimeSpan.FromMilliseconds(100),
        runDuration: TimeSpan.FromMinutes(1));
}`

export const homeContent: Record<LocaleKey, HomeLocaleContent> = {
  zh: {
    hero: {
      badge: '.NET 10 Minimal API + Vue 3 · MIT 开源',
      badgeLink: '/zh/guide/introduction',
      titlePrefix: '为 AI 协作而生的',
      titleHighlight: '全栈后台框架',
      subtitle:
        '基于 .NET 10 Minimal API、EF Core 9 与 Vue 3 构建。四层清洁架构、约定优于配置、开箱即用的 Redis 分布式基础设施与松林青石全幅工作台，让团队与 AI 助手都能写出一致、可维护的生产级代码。',
      primaryCta: { text: '快速开始', link: '/zh/guide/quick-start' },
      secondaryCta: { text: '在线演示', link: 'https://admin.aftbay.com' },
      githubCta: { text: 'GitHub', link: 'https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture' },
      cloneCmd: 'git clone https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture.git',
      copiedText: '已复制',
      copyText: '复制命令',
      specs: [
        { label: '后端运行时', value: '.NET 10 Minimal API' },
        { label: '前端界面', value: 'Vue 3 + Element Plus' },
        { label: '演示账号', value: 'admin / 123456' },
        { label: '开源协议', value: 'MIT 免费商用' },
      ],
      visualCaption: '四层清洁架构 · Api → Core → Domain ← Infra',
      visualAlt: 'Art Admin 四层清洁架构 3D 光学玻璃分层示意',
    },
    bento: {
      eyebrow: '核心能力',
      title: '每一层，都为工程确定性而设计',
      subtitle: '摒弃冗长样板与隐式黑魔法，把 AI 协作规范、权限安全与分布式基础设施做成开箱即用的标准件。',
      aiCard: {
        tag: 'AI-NATIVE',
        title: 'AI 友好架构，上下文零负担',
        details:
          '内置完整 AGENTS.md 工程指令，所有 Router、Service、Entity 遵循高度一致的显式约定。无论是 Claude、Cursor 还是 Antigravity，都能直接读懂并生成符合项目规范的生产代码。',
        pills: ['内置 AGENTS.md 规范', '约定优于配置', '显式 [Service] 生命周期', '无隐式魔法字符串'],
        linkText: '阅读设计理念',
        link: '/zh/guide/design-philosophy',
      },
      uiCard: {
        tag: 'NORDIC EMERALD SLATE',
        title: '松林青石全幅工作台',
        details:
          '轻量化自研全幅无框发丝线中后台界面，基于 Vue 3、Element Plus 与 TailwindCSS 4 构建。内置真实遥测总览指挥舱、Code-First 菜单编排、按需筛选芯片与发版无感更新能力。',
        demoLabel: '在线体验（Demo 只读保护）',
        demoAccount: 'admin / 123456',
        linkText: '打开管理后台',
        link: 'https://admin.aftbay.com',
      },
      minimalApiCard: {
        title: '.NET 10 Minimal API',
        details: '自研四层分层（Api → Core → Domain ← Infra），自动扫描注入服务与自动路由注册，告别冗长 Controller 样板。',
        highlights: ['[Service] 自动 DI', '接口自动发现路由', '全局异常自动转 JSON'],
        link: '/zh/backend/architecture',
      },
      authCard: {
        title: '多端 API 隔离与 RBAC',
        details: 'Reference Token + Redis 实时会话，支持即时吊销与菜单/按钮级细粒度权限，天然支持多端扩展。',
        routes: [
          { prefix: '/admin/*', scope: '管理端 Token' },
          { prefix: '/app/*', scope: '应用端 Token' },
          { prefix: '/common/*', scope: '公开无鉴权' },
        ],
        link: '/zh/backend/authentication',
      },
      tenantCard: {
        title: '零侵入多租户',
        details: '实体只需实现 ITenantEntity 接口，查询自动注入 TenantId 过滤条件，SaveChanges 自动填充租户归属。',
        codeLine: 'class Order : EntityBase, ITenantEntity',
        note: '自动 QueryFilter · 自动填充 TenantId',
        link: '/zh/backend/multi-tenancy',
      },
      infraCard: {
        tag: 'REDIS INFRASTRUCTURE',
        title: '开箱即用的企业级基础设施',
        details: '无需额外引入繁重中间件，全部基于 Redis 与 .NET 原生能力深度打磨，覆盖高并发业务核心场景，并内置容器优雅退出机制。',
        items: [
          { name: '分布式锁', desc: 'SetNx + 看门狗自动续期' },
          { name: '消息队列', desc: 'Redis List 轻量异步削峰' },
          { name: '延迟队列', desc: 'Sorted Set + Lua 原子消费' },
          { name: '雪花 ID', desc: 'Yitter + Redis 自动分配 WorkerId' },
          { name: '任务调度', desc: '定时任务 / 长任务 + 集群防重' },
          { name: '按天分表日志', desc: 'Serilog 结构化自动写入 MySQL' },
        ],
        linkText: '探索后端能力',
        link: '/zh/backend/cache',
      },
    },
    architecture: {
      eyebrow: '真实代码 · 零样板',
      title: '清晰的四层边界，一眼看懂全貌',
      subtitle: '点击左侧架构层或右侧代码标签，直接预览仓库中的真实生产代码。',
      layers: [
        {
          id: 'api',
          name: 'Art.Api',
          role: 'API 入口层',
          detail: '极薄路由映射与中间件编排，实现 IAdminRouterBase 自动注册，无业务逻辑侵入。',
          tabId: 'router',
          accent: '#3b82f6',
        },
        {
          id: 'core',
          name: 'Art.Core',
          role: '核心业务层',
          detail: '专注纯业务编排，[Service] 自动注入，PredicateBuilder 动态构建类型安全查询。',
          tabId: 'service',
          accent: '#06b6d4',
        },
        {
          id: 'domain',
          name: 'Art.Domain',
          role: '领域模型层',
          detail: '零外部框架依赖，沉淀实体基类、雪花 ID、多租户接口、枚举与业务异常定义。',
          tabId: 'domain',
          accent: '#6366f1',
        },
        {
          id: 'infra',
          name: 'Art.Infra',
          role: '基础设施层',
          detail: '封装 DbContext、Redis 缓存/锁/队列、后台任务调度器与 Serilog 分表日志。',
          tabId: 'infra',
          accent: '#10b981',
        },
      ],
      tabs: [
        {
          id: 'router',
          filename: 'SysRoleRouter.cs',
          layer: 'Art.Api',
          badge: '自动路由 + 权限',
          summary: '实现 IAdminRouterBase 自动挂载至 /admin/*，链式声明接口权限与 Swagger 摘要。',
          docLink: '/zh/backend/routing',
          docLabel: '查看路由系统文档',
          code: SHARED_CODE_ROUTER,
        },
        {
          id: 'service',
          filename: 'SysRoleService.cs',
          layer: 'Art.Core',
          badge: '自动 DI + 动态查询',
          summary: '[Service] 自动完成依赖注入，PredicateBuilder 让复杂条件分页查询保持极简清晰。',
          docLink: '/zh/backend/ef-core/dynamic-query',
          docLabel: '查看动态查询文档',
          code: SHARED_CODE_SERVICE,
        },
        {
          id: 'domain',
          filename: 'EntityBase.cs',
          layer: 'Art.Domain',
          badge: '雪花 ID + 多租户',
          summary: '继承 EntityBase 即享分布式雪花主键；附加 ITenantEntity 零侵入开启多租户隔离。',
          docLink: '/zh/backend/multi-tenancy',
          docLabel: '查看多租户文档',
          code: SHARED_CODE_DOMAIN,
        },
        {
          id: 'infra',
          filename: 'TaskConfiguration.cs',
          layer: 'Art.Infra',
          badge: '分布式任务调度',
          summary: '原生支持周期性定时任务与持续消费长任务，内置分布式锁防重与容器优雅停机。',
          docLink: '/zh/backend/task-scheduler',
          docLabel: '查看任务调度文档',
          code: SHARED_CODE_INFRA,
        },
      ],
      copyLabel: '复制',
      copiedLabel: '已复制',
    },
    engineering: {
      eyebrow: '务实工程哲学',
      title: '克制选型，拒绝为复杂度买单',
      subtitle: '不盲目堆砌“简历驱动”的重型组件，每一项技术取舍都围绕真实交付效率与长期可维护性。',
      items: [
        {
          versus: 'Reference Token > JWT',
          title: '服务端可控会话，随时即时吊销',
          detail: 'Token 存于 Redis，踢人下线、禁用账号与权限变更立即生效，兼顾安全与多端隔离。',
        },
        {
          versus: 'Direct Service > MediatR',
          title: '去掉冗余间接层，调用链直达核心',
          detail: 'Router 直接注入 Service，IDE 跳转与 AI 上下文检索一步到位，告别满屏 Handler 样板。',
        },
        {
          versus: 'Modular Monolith > Microservices',
          title: '先赢交付速度，保留随时拆分能力',
          detail: '四层清洁架构让业务域边界清晰，验证期免于分布式事务内耗，高增长期平滑拆服务。',
        },
      ],
      docLinkText: '了解为什么不用微服务',
      docLink: '/zh/guide/why-not-microservices',
      swaggerCard: {
        badge: '自研开源 · SwaggerSloop',
        title: '高颜值 API 文档与在线调试',
        details:
          '深度集成作者自研开源项目 SwaggerSloop，支持管理端 / 应用端 / 公共端多分组切换、快捷键全局搜索、请求响应结构预览与 Token 一键鉴权调试。',
        primaryText: '在线体验 Swagger',
        primaryLink: 'https://api.aftbay.com/swagger',
        secondaryText: 'SwaggerSloop 仓库',
        secondaryLink: 'https://github.com/rain7788/SwaggerSloop',
        alt: 'Art Admin 集成的 SwaggerSloop 在线 API 文档界面预览',
      },
    },
    techStack: {
      eyebrow: '现代技术栈',
      title: '经受生产验证的前后端核心组合',
      subtitle: '拥抱最新 LTS 与社区主流生态，升级路径清晰、社区资料完善、招聘与协作零门槛。',
      backendTitle: '后端技术栈',
      backendSub: '.NET 10 Clean Architecture',
      frontendTitle: '前端与工程栈',
      frontendSub: 'Vue 3 · Obsidian Precision',
      backend: [
        { name: '.NET 10', version: '10.0', role: 'Minimal API 高性能运行时' },
        { name: 'EF Core + MySQL', version: '9.0', role: 'Pomelo ORM 与迁移体系' },
        { name: 'FreeRedis', version: '1.5', role: '缓存 / 分布式锁 / 队列' },
        { name: 'Serilog', version: '4.3', role: '结构化日志按天分表入库' },
        { name: 'LinqKit', version: 'Predicate', role: '类型安全动态条件构建' },
        { name: 'Yitter Snowflake', version: '1.0', role: 'Redis 分布式雪花 ID' },
      ],
      frontend: [
        { name: 'Vue 3', version: '3.5', role: 'Composition API + TypeScript' },
        { name: 'Element Plus', version: '2.11', role: '成熟企业级中后台组件库' },
        { name: 'TailwindCSS', version: '4.1', role: '新一代高性能原子化 CSS' },
        { name: 'Vite', version: '7.x', role: '毫秒级冷启动与极速热更新' },
        { name: 'Pinia', version: 'Store', role: '类型安全状态管理与持久化' },
        { name: 'Axios + useTable', version: 'Custom', role: '统一拦截器与列表表格方案' },
      ],
    },
    quickStart: {
      eyebrow: '5 分钟上手',
      title: '三步在本地跑起完整全栈环境',
      subtitle: '只需准备好 .NET 10 SDK、Node.js 20+、MySQL 8.0 与 Redis 6.0+，即可开箱运行。',
      steps: [
        {
          step: '01',
          title: '克隆仓库并初始化数据库',
          command:
            'git clone https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture.git\nmysql -u root -p art < database/schemas/01_core_tables.sql\nmysql -u root -p art < database/seeds/01_sys_user.sql',
          note: 'schemas/ 与 seeds/ 始终保持最新全量结构',
        },
        {
          step: '02',
          title: '启动 .NET 10 后端服务',
          command: 'cd backend/Art.Api\nASPNETCORE_ENVIRONMENT=Development dotnet run',
          note: 'API 运行于 :5055 · Swagger 地址 /swagger',
        },
        {
          step: '03',
          title: '启动 Vue 3 管理后台',
          command: 'cd web-admin\npnpm install && pnpm dev',
          note: '前端运行于 :5173 · 默认账号 admin / 123456',
        },
      ],
      ctaTitle: '准备好用更优雅的方式构建后台了吗？',
      ctaSubtitle: 'MIT 开源协议，免费用于个人与商业项目。提供完整 Docker 与 Kubernetes 生产部署配置。',
      demoHint: '公开演示站已开启 Demo 模式只读保护 · 登录账号 admin / 123456',
      primaryCta: { text: '阅读完整文档', link: '/zh/guide/quick-start' },
      secondaryCta: { text: '体验在线后台', link: 'https://admin.aftbay.com' },
      swaggerCta: { text: '浏览 Swagger API', link: 'https://api.aftbay.com/swagger' },
    },
  },
  en: {
    hero: {
      badge: '.NET 10 Minimal API + Vue 3 · MIT Open Source',
      badgeLink: '/en/guide/introduction',
      titlePrefix: 'The AI-Native',
      titleHighlight: 'Full-Stack Admin Framework',
      subtitle:
        'Built with .NET 10 Minimal API, EF Core 9, and Vue 3. Clean 4-layer architecture, convention over configuration, Redis-powered infrastructure, and a lightweight full-bleed admin workspace designed for both senior engineers and AI coding agents.',
      primaryCta: { text: 'Get Started', link: '/en/guide/quick-start' },
      secondaryCta: { text: 'Live Demo', link: 'https://admin.aftbay.com' },
      githubCta: { text: 'GitHub', link: 'https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture' },
      cloneCmd: 'git clone https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture.git',
      copiedText: 'Copied',
      copyText: 'Copy',
      specs: [
        { label: 'Backend Runtime', value: '.NET 10 Minimal API' },
        { label: 'Frontend UI', value: 'Vue 3 + Element Plus' },
        { label: 'Demo Login', value: 'admin / 123456' },
        { label: 'License', value: 'MIT Commercial-Free' },
      ],
      visualCaption: '4-Layer Clean Architecture · Api → Core → Domain ← Infra',
      visualAlt: 'Art Admin 4-layer clean architecture 3D optical glass illustration',
    },
    bento: {
      eyebrow: 'Core Capabilities',
      title: 'Engineered for clarity across every layer',
      subtitle: 'Zero boilerplate and zero hidden magic — combining AI-ready conventions, fine-grained RBAC, and production Redis primitives out of the box.',
      aiCard: {
        tag: 'AI-NATIVE',
        title: 'AI-Friendly Architecture with Zero Ambiguity',
        details:
          'Ships with structured AGENTS.md conventions and uniform Router, Service, and Entity patterns. AI coding assistants understand the codebase immediately and ship framework-compliant features on the first pass.',
        pills: ['Built-in AGENTS.md', 'Convention over Config', 'Explicit [Service] DI', 'Consistent Code Patterns'],
        linkText: 'Design Philosophy',
        link: '/en/guide/design-philosophy',
      },
      uiCard: {
        tag: 'NORDIC EMERALD SLATE',
        title: 'Full-Bleed Admin Workspace',
        details:
          'Lightweight full-bleed hairline admin UI built with Vue 3, Element Plus, and TailwindCSS 4. Features a live engineering cockpit, Code-First menu orchestration, on-demand filter chips, and seamless release updates.',
        demoLabel: 'Live Sandbox (Read-Only Demo Mode)',
        demoAccount: 'admin / 123456',
        linkText: 'Launch Live Demo',
        link: 'https://admin.aftbay.com',
      },
      minimalApiCard: {
        title: '.NET 10 Minimal API',
        details: 'Custom 4-layer separation (Api → Core → Domain ← Infra) with automatic DI scanning and interface-driven route registration.',
        highlights: ['[Service] Auto DI', 'Auto Route Discovery', 'Exception-to-JSON Middleware'],
        link: '/en/backend/architecture',
      },
      authCard: {
        title: 'Multi-Client API & RBAC',
        details: 'Redis-backed Reference Tokens with instant revocation, button-level RBAC permissions, and cleanly isolated API groups.',
        routes: [
          { prefix: '/admin/*', scope: 'Admin Token' },
          { prefix: '/app/*', scope: 'App Client Token' },
          { prefix: '/common/*', scope: 'Public Endpoints' },
        ],
        link: '/en/backend/authentication',
      },
      tenantCard: {
        title: 'Zero-Intrusion Multi-Tenancy',
        details: 'Simply implement ITenantEntity on any entity to auto-apply EF Core query filters and auto-populate TenantId on SaveChanges.',
        codeLine: 'class Order : EntityBase, ITenantEntity',
        note: 'Auto QueryFilter · Auto TenantId Fill',
        link: '/en/backend/multi-tenancy',
      },
      infraCard: {
        tag: 'REDIS INFRASTRUCTURE',
        title: 'Batteries-Included Production Infrastructure',
        details: 'No heavy extra brokers required. Built natively on Redis and .NET 10 with graceful container shutdown so background workloads finish cleanly.',
        items: [
          { name: 'Distributed Lock', desc: 'SetNx + Watchdog auto-renewal' },
          { name: 'Message Queue', desc: 'Lightweight Redis List async pipeline' },
          { name: 'Delay Queue', desc: 'Sorted Set + atomic Lua consumption' },
          { name: 'Snowflake ID', desc: 'Yitter + Redis WorkerId allocation' },
          { name: 'Task Scheduler', desc: 'Recurring & long-running locked jobs' },
          { name: 'Daily Log Sharding', desc: 'Serilog structured logs into MySQL' },
        ],
        linkText: 'Explore Backend Docs',
        link: '/en/backend/cache',
      },
    },
    architecture: {
      eyebrow: 'Real Production Code',
      title: 'Clean boundaries you can read in seconds',
      subtitle: 'Select an architectural layer or code tab to inspect authentic production code straight from the repository.',
      layers: [
        {
          id: 'api',
          name: 'Art.Api',
          role: 'API Entry Layer',
          detail: 'Ultra-thin Minimal API route mapping and middleware. Implement IAdminRouterBase for automatic registration.',
          tabId: 'router',
          accent: '#3b82f6',
        },
        {
          id: 'core',
          name: 'Art.Core',
          role: 'Core Business Layer',
          detail: 'Pure domain workflows with [Service] auto DI and type-safe PredicateBuilder dynamic queries.',
          tabId: 'service',
          accent: '#06b6d4',
        },
        {
          id: 'domain',
          name: 'Art.Domain',
          role: 'Domain Layer',
          detail: 'Zero framework dependencies. Houses EntityBase, Snowflake IDs, multi-tenancy contracts, enums, and exceptions.',
          tabId: 'domain',
          accent: '#6366f1',
        },
        {
          id: 'infra',
          name: 'Art.Infra',
          role: 'Infrastructure Layer',
          detail: 'Encapsulates EF Core DbContext, Redis cache/lock/queues, background scheduler, and Serilog sharding.',
          tabId: 'infra',
          accent: '#10b981',
        },
      ],
      tabs: [
        {
          id: 'router',
          filename: 'SysRoleRouter.cs',
          layer: 'Art.Api',
          badge: 'Auto Routing + RBAC',
          summary: 'Implementing IAdminRouterBase auto-mounts endpoints under /admin/* with declarative permission checks.',
          docLink: '/en/backend/routing',
          docLabel: 'Routing Docs',
          code: SHARED_CODE_ROUTER_EN,
        },
        {
          id: 'service',
          filename: 'SysRoleService.cs',
          layer: 'Art.Core',
          badge: 'Auto DI + Dynamic Query',
          summary: '[Service] wires DI automatically while PredicateBuilder keeps multi-filter pagination concise and readable.',
          docLink: '/en/backend/ef-core/dynamic-query',
          docLabel: 'Dynamic Query Docs',
          code: SHARED_CODE_SERVICE,
        },
        {
          id: 'domain',
          filename: 'EntityBase.cs',
          layer: 'Art.Domain',
          badge: 'Snowflake ID + Tenant',
          summary: 'Inherit EntityBase for distributed Snowflake keys and add ITenantEntity for automatic tenant isolation.',
          docLink: '/en/backend/multi-tenancy',
          docLabel: 'Multi-Tenancy Docs',
          code: SHARED_CODE_DOMAIN_EN,
        },
        {
          id: 'infra',
          filename: 'TaskConfiguration.cs',
          layer: 'Art.Infra',
          badge: 'Distributed Scheduler',
          summary: 'First-class recurring and long-running workers with distributed lock deduplication and graceful shutdown.',
          docLink: '/en/backend/task-scheduler',
          docLabel: 'Scheduler Docs',
          code: SHARED_CODE_INFRA_EN,
        },
      ],
      copyLabel: 'Copy',
      copiedLabel: 'Copied',
    },
    engineering: {
      eyebrow: 'Pragmatic Engineering',
      title: 'Opinionated choices without over-engineering',
      subtitle: 'Every architectural decision prioritizes delivery speed, operational clarity, and effortless AI collaboration.',
      items: [
        {
          versus: 'Reference Token > JWT',
          title: 'Server-controlled sessions with instant revocation',
          detail: 'Redis-backed tokens make forced logout, account bans, and role updates take effect immediately.',
        },
        {
          versus: 'Direct Service > MediatR',
          title: 'Zero indirection tax in your call graph',
          detail: 'Routers inject Services directly — instant Go-to-Definition for humans and crystal-clear context for AI.',
        },
        {
          versus: 'Modular Monolith > Microservices',
          title: 'Ship fast today, split cleanly tomorrow',
          detail: 'Strict four-layer boundaries keep domain modules decoupled without paying distributed-system overhead early.',
        },
      ],
      docLinkText: 'Why Not Microservices',
      docLink: '/en/guide/why-not-microservices',
      swaggerCard: {
        badge: 'Open Source · SwaggerSloop',
        title: 'High-Craft API Docs & Live Debugger',
        details:
          'Powered by our open-source SwaggerSloop UI: multi-group switching (Admin / App / Common), keyboard search, clean schema inspection, and built-in Token auth debugging.',
        primaryText: 'Open Live Swagger',
        primaryLink: 'https://api.aftbay.com/swagger',
        secondaryText: 'SwaggerSloop Repo',
        secondaryLink: 'https://github.com/rain7788/SwaggerSloop',
        alt: 'SwaggerSloop live API documentation interface preview for Art Admin',
      },
    },
    techStack: {
      eyebrow: 'Modern Stack',
      title: 'Battle-tested technologies across the stack',
      subtitle: 'Built on current LTS runtimes and mature ecosystems with clean upgrade paths and zero exotic lock-in.',
      backendTitle: 'Backend Core',
      backendSub: '.NET 10 Clean Architecture',
      frontendTitle: 'Frontend & Tooling',
      frontendSub: 'Vue 3 · Obsidian Precision',
      backend: [
        { name: '.NET 10', version: '10.0', role: 'High-throughput Minimal API runtime' },
        { name: 'EF Core + MySQL', version: '9.0', role: 'Pomelo ORM & SQL migrations' },
        { name: 'FreeRedis', version: '1.5', role: 'Cache, locks & queue primitives' },
        { name: 'Serilog', version: '4.3', role: 'Daily-sharded structured MySQL logs' },
        { name: 'LinqKit', version: 'Predicate', role: 'Composable type-safe dynamic queries' },
        { name: 'Yitter Snowflake', version: '1.0', role: 'Redis-assigned distributed IDs' },
      ],
      frontend: [
        { name: 'Vue 3', version: '3.5', role: 'Composition API + TypeScript' },
        { name: 'Element Plus', version: '2.11', role: 'Enterprise admin UI components' },
        { name: 'TailwindCSS', version: '4.1', role: 'Next-gen utility-first styling' },
        { name: 'Vite', version: '7.x', role: 'Instant dev server & fast builds' },
        { name: 'Pinia', version: 'Store', role: 'Typed reactive state management' },
        { name: 'Axios + useTable', version: 'Custom', role: 'Unified HTTP client & table workflow' },
      ],
    },
    quickStart: {
      eyebrow: '5-Minute Setup',
      title: 'Launch the full stack locally in three steps',
      subtitle: 'Requires .NET 10 SDK, Node.js 20+, MySQL 8.0, and Redis 6.0+. Docker and Kubernetes manifests included.',
      steps: [
        {
          step: '01',
          title: 'Clone & initialize MySQL',
          command:
            'git clone https://github.com/rain7788/dotnet10-vue3-admin-clean-architecture.git\nmysql -u root -p art < database/schemas/01_core_tables.sql\nmysql -u root -p art < database/seeds/01_sys_user.sql',
          note: 'schemas/ & seeds/ always reflect the latest full schema',
        },
        {
          step: '02',
          title: 'Run the .NET 10 API',
          command: 'cd backend/Art.Api\nASPNETCORE_ENVIRONMENT=Development dotnet run',
          note: 'Runs on :5055 · Swagger UI at /swagger',
        },
        {
          step: '03',
          title: 'Start the Vue 3 Admin UI',
          command: 'cd web-admin\npnpm install && pnpm dev',
          note: 'Runs on :5173 · Default login admin / 123456',
        },
      ],
      ctaTitle: 'Ready to ship your next admin platform faster?',
      ctaSubtitle: 'MIT licensed and free for commercial use. Includes ready-to-deploy Docker and Kubernetes templates.',
      demoHint: 'Public demo runs with read-only Demo Mode enabled · Account: admin / 123456',
      primaryCta: { text: 'Read Full Docs', link: '/en/guide/quick-start' },
      secondaryCta: { text: 'Try Live Demo', link: 'https://admin.aftbay.com' },
      swaggerCta: { text: 'Explore Swagger API', link: 'https://api.aftbay.com/swagger' },
    },
  },
}
