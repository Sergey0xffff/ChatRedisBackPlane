# Chat Application – Kubernetes Manifests

> ⚠️ The files in the `k8s/` directory are a minimal baseline for deploying the stack to a Kubernetes cluster. Be sure to adapt values to your environment (storage class, container registry, ingress, etc.).

## Contents

- `namespace.yaml` — the `chat-app` namespace.
- `configmap.yaml` — non-secret environment variables.
- `secrets-sample.yaml` — a sample secret (encode values with `base64` and store in a Kubernetes Secret).
- `mongodb.yaml`, `redis.yaml` — databases and backplane.
- `chat-auth.yaml`, `chat-server.yaml` — .NET applications (2 replicas by default).
- `otel-collector.yaml`, `jaeger.yaml`, `prometheus.yaml`, `grafana.yaml` — observability stack.
- `ingress.yaml` — example routing via NGINX ingress.

## Building and Publishing Images

1. Build and push images to your registry:
   ```bash
   docker build -t <registry>/chat-auth:latest -f Chat.Auth/Dockerfile .
   docker build -t <registry>/chat-server:latest -f Chat.Server/Dockerfile .
   docker push <registry>/chat-auth:latest
   docker push <registry>/chat-server:latest
   ```
2. Update the `image` fields in `chat-auth.yaml` and `chat-server.yaml` to use your published tags.

## Creating Secrets

1. Prepare values in base64, for example:
   ```bash
   echo -n 'your-jwt-secret' | base64
   ```
2. Update `secrets-sample.yaml` and apply it as a Secret (or use `kubectl create secret generic`).

## Applying Manifests

```bash
kubectl apply -f k8s/namespace.yaml
kubectl apply -f k8s/secrets.yaml        # your secret
kubectl apply -f k8s/configmap.yaml
kubectl apply -f k8s/mongodb.yaml
kubectl apply -f k8s/redis.yaml
kubectl apply -f k8s/jaeger.yaml
kubectl apply -f k8s/otel-collector.yaml
kubectl apply -f k8s/prometheus.yaml
kubectl apply -f k8s/grafana.yaml
kubectl apply -f k8s/chat-auth.yaml
kubectl apply -f k8s/chat-server.yaml
kubectl apply -f k8s/ingress.yaml
```

## Next steps

- Configure PersistentVolume / StorageClass for your cluster.
- Enable Kubernetes monitoring (ServiceMonitor, Prometheus Operator).
- For production consider Helm/Kustomize, secrets via External Secrets/Key Vault, and a CI/CD pipeline with `kubectl apply`/`helm upgrade`.
