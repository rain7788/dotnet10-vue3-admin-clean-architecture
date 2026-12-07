# Kubernetes Deployment

Art Admin provides complete K8s manifests with Namespace isolation and Secret management.

## Architecture

```
Ingress (Host routing)
├── admin.aftbay.com → art-web-admin Service → Nginx Pod
└── api.aftbay.com   → art-api Service       → .NET Pod
```

## Manifest Files

```
deploy/apps/
├── 00-namespace.yaml      # Namespace
├── 20-art-api.yaml         # Backend API
├── 21-art-web-admin.yaml   # Frontend Admin
└── 30-ingress.yaml         # Ingress routing
```

## Backend Deployment

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: art-api
  namespace: apps
spec:
  replicas: 1
  template:
    spec:
      containers:
        - name: art-api
          image: ghcr.io/rain7788/art-api:latest
          ports:
            - containerPort: 80
          env:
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
            requests: { cpu: 50m, memory: 128Mi }
            limits: { cpu: 300m, memory: 512Mi }
```

### Health Checks

| Endpoint | Used by | Checks |
| --- | --- | --- |
| `GET /common/health/live` | livenessProbe | Only that the process is alive; no external dependencies, so a database or Redis outage doesn't cause restart loops |
| `GET /common/health/ready` | readinessProbe | MySQL and Redis (3s timeout each); returns 503 if either is down, so the Pod is taken out of rotation |

`ready` only reports each dependency's status, never exception details. Successful health checks write no request logs; failures are logged as Error.

### Reverse Proxy Networks

The service only trusts `X-Forwarded-For` from networks in `Settings:TrustedProxyNetworks`, which defaults to localhost and the private ranges. If your Ingress Controller's Pod network is elsewhere, configure it through an env var, otherwise logs and login failure counting see the proxy IP:

```yaml
            - name: Settings__TrustedProxyNetworks__0
              value: 10.42.0.0/16
```

## Deploy Steps

```bash
# 1. Create namespace
kubectl apply -f deploy/apps/00-namespace.yaml

# 2. Create secrets
kubectl create secret generic art-api-conn -n apps \
  --from-literal=ConnectionStrings__DefaultConnection="server=mysql;..." \
  --from-literal=ConnectionStrings__Redis="redis:6379"

# 3. Deploy services
kubectl apply -f deploy/apps/

# 4. Verify
kubectl get pods -n apps
```

## Multi-Pod Considerations

When `replicas > 1`:

- **Scheduled tasks** — Distributed lock ensures single-Pod execution
- **Message queue** — `BRPOP` atomicity prevents duplicate consumption
- **Delay queue** — `ZREM` atomic operation prevents duplicate processing
- **WorkerId** — Allocated automatically from Redis at startup, unique per Pod, no manual config

## Frontend Runtime Config

At startup, the frontend image's `docker-entrypoint.sh` writes env vars into `config.js`:

| Env var | Notes |
| --- | --- |
| `VITE_API_URL` | Backend API URL |
| `VITE_DEMO_USERNAME` / `VITE_DEMO_PASSWORD` | Demo account prefilled on the login page, for public demo sites only; not prefilled when unset |

## Rolling Updates

```bash
kubectl set image deployment/art-api \
  art-api=ghcr.io/rain7788/art-api:v2.0 -n apps
```
