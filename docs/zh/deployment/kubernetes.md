# Kubernetes 部署

Art Admin 提供完整的 K8s 部署清单，使用 Namespace 隔离 + Secret 管理敏感配置。

## 部署架构

```
Ingress (Host 路由)
├── admin.aftbay.com → art-web-admin Service → Nginx Pod
└── api.aftbay.com   → art-api Service       → .NET Pod
```

## 资源文件

```
deploy/apps/
├── 00-namespace.yaml      # 命名空间
├── 20-art-api.yaml         # 后端 API
├── 21-art-web-admin.yaml   # 前端 Admin
└── 30-ingress.yaml         # Ingress 路由
```

## 后端 Deployment

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: art-api
  namespace: apps
spec:
  replicas: 1
  selector:
    matchLabels:
      app: art-api
  template:
    spec:
      containers:
        - name: art-api
          image: ghcr.io/rain7788/art-api:latest
          ports:
            - containerPort: 80
          env:
            - name: ASPNETCORE_ENVIRONMENT
              value: Production
            - name: ConnectionStrings__DefaultConnection
              valueFrom:
                secretKeyRef:
                  name: art-api-conn
                  key: ConnectionStrings__DefaultConnection
            - name: ConnectionStrings__Redis
              valueFrom:
                secretKeyRef:
                  name: art-api-conn
                  key: ConnectionStrings__Redis
          readinessProbe:
            httpGet:
              path: /common/health/ready
              port: 80
            initialDelaySeconds: 10
            timeoutSeconds: 5
          livenessProbe:
            httpGet:
              path: /common/health/live
              port: 80
            initialDelaySeconds: 30
            timeoutSeconds: 3
          resources:
            requests:
              cpu: 50m
              memory: 128Mi
            limits:
              cpu: 300m
              memory: 512Mi
```

### 健康检查

| 接口 | 用途 | 检查内容 |
| --- | --- | --- |
| `GET /common/health/live` | livenessProbe | 只确认进程存活，不检查外部依赖，避免数据库或 Redis 故障时反复重启 Pod |
| `GET /common/health/ready` | readinessProbe | 检查 MySQL 和 Redis（各 3 秒超时），任一不可用返回 503，Pod 被摘除流量 |

`ready` 只返回各依赖的状态，不返回异常详情。健康检查接口成功时不写请求日志，失败时按 Error 记录。

### 反向代理网段

服务只信任 `Settings:TrustedProxyNetworks` 中网段发来的 `X-Forwarded-For`，默认是本机和私有网段。Ingress Controller 的 Pod 网段不在其中时，需要通过环境变量配置，否则日志和登录失败计数拿到的是代理 IP：

```yaml
            - name: Settings__TrustedProxyNetworks__0
              value: 10.42.0.0/16
```

## 创建 Secret

```bash
kubectl create secret generic art-api-conn -n apps \
  --from-literal=ConnectionStrings__DefaultConnection="server=mysql;..." \
  --from-literal=ConnectionStrings__Redis="redis:6379"
```

## 部署步骤

```bash
# 1. 创建命名空间
kubectl apply -f deploy/apps/00-namespace.yaml

# 2. 创建 Secret（连接字符串）
kubectl create secret generic art-api-conn -n apps ...

# 3. 部署后端 + 前端
kubectl apply -f deploy/apps/20-art-api.yaml
kubectl apply -f deploy/apps/21-art-web-admin.yaml

# 4. 配置 Ingress
kubectl apply -f deploy/apps/30-ingress.yaml
```

## 多 Pod 注意事项

当 `replicas > 1` 时：

- **定时任务** — 通过分布式锁确保只有一个 Pod 执行
- **消息队列消费** — `BRPOP` 原子性保证不会重复消费
- **延迟队列** — `ZREM` 原子操作，不会重复处理
- **WorkerId** — 启动时由 Redis 自动分配，每个 Pod 不同，无需手动配置

## 前端运行时配置

前端镜像启动时通过 `docker-entrypoint.sh` 把环境变量写入 `config.js`：

| 环境变量 | 说明 |
| --- | --- |
| `VITE_API_URL` | 后端 API 地址 |
| `VITE_DEMO_USERNAME` / `VITE_DEMO_PASSWORD` | 登录页预填的演示账号，只用于公开演示站点；不设置则不预填 |

## 滚动更新

```bash
# 更新镜像触发滚动更新
kubectl set image deployment/art-api art-api=ghcr.io/rain7788/art-api:v2.0 -n apps
```
