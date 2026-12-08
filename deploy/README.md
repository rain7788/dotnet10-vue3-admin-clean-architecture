# K3s 手动发布

推送到 `main` 仅更新代码。构建镜像、数据库迁移和 K3s 滚动更新由维护者手动执行。详见[手动发布指南](../docs/zh/deployment/ci-cd.md)。

## 发布入口

在仓库根目录运行 `./deploy/deploy.sh docs`。可选目标为 `docs`、`frontend`、`backend`、`all`。通过 `python3 deploy/test_deploy.py` 离线验证发布选择和失败恢复。

本机需要 Bash、Git、Python 3、Docker Buildx、gzip 和 OpenSSH。连接配置见根目录 AGENTS.md。服务器需要单节点 amd64 K3s、`flock` 和免交互的 `sudo -n k3s` 权限。目标容器名与 Deployment 同名，拉取策略为 `IfNotPresent`。首次使用仓库里的初始化清单时，先检查其中的 `Always` 和 `latest` 设置。

## 安全原则

- **不把任何真实密码/PAT/密钥提交到 Git**。
- 数据库连接串等敏感配置仅存在集群 `Secret` 中（通过 `kubectl`/SSH 创建）。

## 组件

- `apps/`：应用清单（Namespace、API、管理端、文档站、Ingress）

## 依赖（本项目约定）

- 命名空间：`apps`
- 脚本使用节点本地镜像 `beauty.local/<应用名>:sha-<完整提交号>`。镜像通过 SSH 导入 containerd。节点重建或镜像被清理后，从对应提交重新运行脚本。
- Ingress 为 Traefik，证书由 cert-manager 管理。
- API 通过 `art-api-conn` 获取 MySQL 和 Redis 连接。清单中的 `tcr-registry` 用于拉取历史腾讯云镜像。

## 恢复

脚本在滚动更新失败时按逆序恢复本次变更的镜像。若连接中断或需要人工回退，先核对脚本输出中的原镜像与当前状态。在服务器上用 `sudo -n k3s kubectl -n apps rollout history deployment/art-docs` 查看历史，核对目标修订后执行 `rollout undo`，再用 `rollout status` 验证。回退前确认节点仍有对应镜像或仓库可拉取该版本。
