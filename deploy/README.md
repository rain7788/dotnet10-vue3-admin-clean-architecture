# K3s 手动发布

推送到 `main` 仅更新代码。构建镜像、数据库迁移和 K3s 滚动更新由维护者手动执行。详见[手动发布指南](../docs/zh/deployment/ci-cd.md)。

## 安全原则

- **不把任何真实密码/PAT/密钥提交到 Git**。
- 数据库连接串等敏感配置仅存在集群 `Secret` 中（通过 `kubectl`/SSH 创建）。

## 组件

- `apps/`：应用清单（Namespace、API、管理端、文档站、Ingress）

## 依赖（本项目约定）

- 命名空间：`apps`
- 生产镜像：
  - `ccr.ccs.tencentyun.com/rain7788/art-api:{latest|sha-...}`
  - `ccr.ccs.tencentyun.com/rain7788/art-web-admin:{latest|sha-...}`
  - `ccr.ccs.tencentyun.com/rain7788/art-docs:{latest|sha-...}`
- 发布时使用 `sha-<完整提交号>` 标签，记录上一版镜像以便回滚。
- Ingress：Traefik
- 证书：cert-manager + `ClusterIssuer/letsencrypt-prod`

## 集群侧 Secrets（不在 Git）

本仓库清单假设集群里已存在：

- `Secret/mysql-secret`（键：`MYSQL_ROOT_PASSWORD`、`MYSQL_DATABASE`）
- `Secret/art-api-conn`（键：`ConnectionStrings__DefaultConnection`、`ConnectionStrings__Redis`）
- `Secret/tcr-registry`（腾讯云 TCR 的 `kubernetes.io/dockerconfigjson` 拉取凭据）

你可以用：

```bash
kubectl -n apps get secret mysql-secret art-api-conn tcr-registry
```
