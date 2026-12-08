# Manual releases

Pushing to `main` updates the source only. Maintainers select a commit, build images and roll them out to K3s manually. These examples assume an existing `apps` namespace and amd64 nodes.

## Build and push images

Start at the root of a clean checkout of the release commit with Docker running and push access to Tencent Cloud TCR. The commands tag each image with the full commit SHA. Run all steps in the same Bash session.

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

## Check the cluster and database

Use a kubeconfig for the target cluster. Confirm the context and record the current images and revisions. When connected to the K3s node over SSH, use `sudo -n k3s kubectl` and set the same `registry` and `tag` on the node.

```bash
kubectl config current-context
kubectl -n apps get deployments -o wide
```

Review pending scripts in `database/migrations/`, back up the database and follow each script’s sequencing requirements. Check `deploy/apps/` for configuration changes. Image updates only change image references. Apply environment and probe changes separately. Set `Settings__DemoMode=true` before starting the API on the public demo site.

## Roll out and verify

```bash
for app in art-api art-web-admin art-docs; do
  kubectl -n apps set image "deployment/$app" "$app=$registry/$app:$tag" || break
  kubectl -n apps rollout status "deployment/$app" --timeout=30m || break
done
```

Check that both `/common/health/live` and `/common/health/ready` return HTTP 200. Verify admin sign-in, sign-out and the docs homepage. If a rollout fails, inspect Pod events and logs, check database compatibility and restore the recorded images for affected services. Handle database migrations separately.
