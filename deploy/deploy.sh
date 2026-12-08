#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

case "$*" in
  backend) apps=(art-api) ;;
  frontend) apps=(art-web-admin) ;;
  docs) apps=(art-docs) ;;
  all) apps=(art-api art-web-admin art-docs) ;;
  *) echo "Usage: $0 {backend|frontend|docs|all}" >&2; exit 2 ;;
esac

revision=$(git rev-parse --verify HEAD)
host=$(python3 -c 'import json, pathlib, ipaddress
path = pathlib.Path.home() / ".config/hanghai/tencent-k3s-access.json"
print(ipaddress.IPv4Address(json.loads(path.read_text())["host"]))')
options=(-i "$HOME/.ssh/hanghai_github_actions" -o IdentitiesOnly=yes
  -o "UserKnownHostsFile=$HOME/.ssh/hanghai_github_known_hosts"
  -o StrictHostKeyChecking=yes -o BatchMode=yes -o ConnectTimeout=10
  -o ServerAliveInterval=15)
target="ubuntu@$host"
remote() { ssh "${options[@]}" "$target" "$@"; }

echo "Deploying committed sources at $revision to apps: ${apps[*]}"
remote "sudo -n k3s kubectl -n apps get deploy ${apps[*]} -o wide"
tmp=$(mktemp -d)
stage=
cleanup() {
  if [[ -n "$stage" ]]; then
    remote "rm -- '$stage'/*.tar.gz 2>/dev/null || true; rmdir -- '$stage'" || true
  fi
  rm -r -- "$tmp"
}
trap cleanup EXIT

for app in "${apps[@]}"; do
  case "$app" in
    art-api) context=backend ;;
    art-web-admin) context=web-admin ;;
    art-docs) context=docs ;;
  esac
  git archive "$revision:$context" | docker buildx build --platform linux/amd64 \
    --provenance=false --label "org.opencontainers.image.revision=$revision" \
    -t "beauty.local/$app:sha-$revision" --output "type=docker,dest=$tmp/$app.tar" -
  gzip -1 "$tmp/$app.tar"
done

directory=$(remote 'mktemp -d /tmp/beauty-release.XXXXXXXX')
[[ "$directory" =~ ^/tmp/beauty-release\.[a-zA-Z0-9]{8}$ ]] || exit 1
stage=$directory
scp "${options[@]}" "$tmp"/*.tar.gz "$target:$stage/"
remote "bash -s -- $stage $revision ${apps[*]}" <<'REMOTE'
set -euo pipefail
cd "$1"
revision=$2
shift 2
mkdir -p "$HOME/.local/state/beauty"
exec 9>"$HOME/.local/state/beauty/release.lock"
flock -n 9 || { echo "Another beauty release is running" >&2; exit 1; }
k() { sudo -n k3s kubectl -n apps "$@"; }
nodes=$(sudo -n k3s kubectl get nodes -o name)
[[ "$nodes" == node/* && "$nodes" != *$'\n'* ]] || { echo "Requires single-node K3s" >&2; exit 1; }

for app in "$@"; do
  policy=$(k get deploy "$app" -o "jsonpath={.spec.template.spec.containers[?(@.name=='$app')].imagePullPolicy}")
  [[ "$policy" == IfNotPresent ]] || {
    echo "Check $app container name and imagePullPolicy (expected IfNotPresent)" >&2
    exit 1
  }
  image="beauty.local/$app:sha-$revision"
  if ! sudo -n k3s crictl inspecti "$image" >/dev/null 2>&1; then
    gzip -dc "$app.tar.gz" | sudo -n k3s ctr -n k8s.io images import --platform linux/amd64 -
  fi
  sudo -n k3s crictl inspecti "$image" >/dev/null
done

changed=()
previous=()
count=0
rollback() {
  trap - EXIT
  set +e
  for ((i=count-1; i>=0; i--)); do
    app=${changed[i]}
    echo "Restoring $app to ${previous[$i]}" >&2
    k set image "deployment/$app" "$app=${previous[$i]}" &&
      k rollout status "deployment/$app" --timeout=5m || echo "Rollback failed for $app" >&2
  done
  exit 1
}
trap rollback EXIT
for app in "$@"; do
  image="beauty.local/$app:sha-$revision"
  old=$(k get deploy "$app" -o "jsonpath={.spec.template.spec.containers[?(@.name=='$app')].image}")
  [[ -n "$old" ]] || exit 1
  echo "$app: $old -> $image"
  if [[ "$old" != "$image" ]]; then
    changed+=("$app")
    previous+=("$old")
    count=$((count + 1))
    k set image "deployment/$app" "$app=$image"
  fi
  k rollout status "deployment/$app" --timeout=5m
done
trap - EXIT
REMOTE
