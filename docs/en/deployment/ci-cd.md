# Manual releases

Pushing to `main` updates the source only. Check the local commit at the repository root and select a service. The script builds from HEAD with `git archive`, excluding uncommitted changes.

## Release targets

```bash
git status --short
git log -1 --oneline
./deploy/deploy.sh docs
```

| Argument | Deployment |
| --- | --- |
| `docs` | Website and documentation, `art-docs` |
| `frontend` | Admin UI, `art-web-admin` |
| `backend` | API, `art-api` |
| `all` | API, admin UI and docs in order |

## Prerequisites

Install Bash, Git, Python 3, Docker Buildx, gzip and OpenSSH locally. Configure the SSH key and host verification file as described in the repository’s `AGENTS.md`. The script targets a single amd64 K3s node with existing Deployments in `apps` using `IfNotPresent`. The server requires `flock` and permission to run `sudo -n k3s`.

Review environment variables and probes against `deploy/apps/`. Set `Settings__DemoMode=true` on the public demo site. Review `database/migrations/`, back up the database and follow the instructions for pending migrations. Apply configuration changes and migrations separately.

## Release and verification

The script builds Linux amd64 images locally, transfers them over SSH and imports them into containerd. The node stores images tagged with the full commit SHA. A release lock serializes updates. Rollouts start after all selected images are ready. Repeated releases reuse the node’s images for the same commit.

Check `/common/health/live` and `/common/health/ready` for API releases, sign in and out for admin releases, and check both localized homepages and static assets for docs releases. If a rollout fails, the script attempts to restore changed images in reverse order. After a disconnect, check the running versions and replica counts. If the node is rebuilt or images are garbage collected, redeploy from the corresponding commit.
