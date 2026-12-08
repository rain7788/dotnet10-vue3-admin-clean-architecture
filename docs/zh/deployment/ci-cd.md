# 手动发布

推送到 `main` 只更新代码。维护者选择要发布的提交，手动构建镜像并更新 K3s。以下示例适用于已有的 `apps` 命名空间和 amd64 节点。

## 构建并推送镜像

在仓库根目录使用目标提交的干净检出，确保 Docker 已启动且账号有腾讯云 TCR 推送权限。下列命令以完整提交号标记镜像。请在同一个 Bash 会话中执行各步骤。

```bash
registry=ccr.ccs.tencentyun.com/rain7788
tag=sha-$(git rev-parse HEAD)
(
  set -eu
  test -z "$(git status --porcelain)"
  docker login ccr.ccs.tencentyun.com
  docker buildx build --platform linux/amd64 --push -t "$registry/art-api:$tag" backend
  docker buildx build --platform linux/amd64 --push -t "$registry/art-web-admin:$tag" web-admin
  docker buildx build --platform linux/amd64 --push -t "$registry/art-docs:$tag" docs
)
```

## 检查集群和数据库

使用指向目标集群的 kubeconfig，确认上下文并记录现有镜像和版本。通过 SSH 在 K3s 节点操作时，使用 `sudo -n k3s kubectl`，并在远端设置相同的 `registry` 和 `tag`。

```bash
kubectl config current-context
kubectl -n apps get deployments -o wide
```

检查 `database/migrations/` 中尚未应用的脚本，备份数据库，按脚本要求安排执行顺序。对照 `deploy/apps/` 检查配置变更。更新镜像只会修改镜像引用，环境变量和探针需另行同步。公开演示站应在 API 启动前设置 `Settings__DemoMode=true`。

## 滚动发布和验证

```bash
for app in art-api art-web-admin art-docs; do
  kubectl -n apps set image "deployment/$app" "$app=$registry/$app:$tag" || break
  kubectl -n apps rollout status "deployment/$app" --timeout=30m || break
done
```

确认 API 的 `/common/health/live` 和 `/common/health/ready` 都返回 HTTP 200，再验证管理端登录、退出和文档首页。若发布失败，检查 Pod 事件和日志，确认数据库兼容后，使用上一步记录的镜像恢复受影响的服务。数据库迁移需单独处理。
