#!/bin/sh
set -e

CONFIG_FILE="/usr/share/nginx/html/config.js"

# 使用 envsubst 替换占位符（VITE_API_URL 默认为空，使用构建时的值）
export VITE_API_URL="${VITE_API_URL:-}"
# 登录页演示账号，默认为空（不预填），公开演示站点按需设置
export VITE_DEMO_USERNAME="${VITE_DEMO_USERNAME:-}"
export VITE_DEMO_PASSWORD="${VITE_DEMO_PASSWORD:-}"

if [ -f "$CONFIG_FILE" ]; then
    envsubst '${VITE_API_URL} ${VITE_DEMO_USERNAME} ${VITE_DEMO_PASSWORD}' < "$CONFIG_FILE" > "$CONFIG_FILE.tmp"
    mv "$CONFIG_FILE.tmp" "$CONFIG_FILE"
    echo "✅ VITE_API_URL: ${VITE_API_URL:-<使用构建时默认值>}"
fi

exec "$@"
