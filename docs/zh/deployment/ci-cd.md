# 手动发布

推送到 `main` 只更新代码。在仓库根目录核对本地提交，选择要发布的服务。脚本通过 `git archive` 从当前 HEAD 构建，工作区中未提交的修改不会进入镜像。

## 发布目标

```bash
git status --short
git log -1 --oneline
./deploy/deploy.sh docs
```

| 参数 | 更新的 Deployment |
| --- | --- |
| `docs` | 官网与文档站 `art-docs` |
| `frontend` | 管理端 `art-web-admin` |
| `backend` | API `art-api` |
| `all` | 依次更新 API、管理端和文档站 |

## 准备环境

本机需要 Bash、Git、Python 3、Docker Buildx、gzip 和 OpenSSH。按仓库根目录的 `AGENTS.md` 配置本机 SSH 密钥和主机校验文件。目标环境为单节点 amd64 K3s，已有 `apps` 命名空间和使用 `IfNotPresent` 的 Deployment。服务器需要 `flock` 和 `sudo -n k3s` 权限。

发布前对照 `deploy/apps/` 检查环境变量和探针，公开演示站应设置 `Settings__DemoMode=true`。核对 `database/migrations/`，备份数据库后按脚本要求执行待应用的迁移。配置和数据库变更需单独执行。

## 发布和验证

脚本在本机构建 Linux amd64 镜像，经 SSH 传到节点并导入 containerd，以完整提交号标记版本。镜像只保存在节点上。脚本使用发布锁，等所有目标镜像就绪后再逐个滚动更新。重复发布会复用节点上同一提交的镜像。

API 发布后检查 `/common/health/live` 和 `/common/health/ready`，管理端验证登录和退出，官网验证中英文首页及静态资源。滚动更新失败时脚本尝试逆序恢复本次修改的镜像。连接中断后应核对线上版本和副本状态。节点重建或本地镜像被回收后，可从相应提交重新发布。
