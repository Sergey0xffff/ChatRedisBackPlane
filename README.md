# ChatRedisBackPlane

A .NET microservices solution for a real-time chat application with SignalR, Redis backplane, MongoDB persistence, OpenTelemetry tracing (Jaeger), and Prometheus/Grafana metrics. Load testing is implemented with NBomber. This repository contains:

- Chat.Auth — Auth service (JWT + refresh tokens, Argon2id password hashing)
- Chat.Server — Chat service (SignalR Hub, Orleans, Redis backplane)
- Chat.Client — Static web client (served by nginx)
- Chat.Infrastructure — Shared infrastructure utilities (Mongo, diagnostics, etc.)
- Chat.Infrastructure.Mongo — MongoDB repository base and helpers
- Chat.ServiceDefaults — Common service defaults (telemetry, health checks, etc.)
- Chat.LoadTests — NBomber scenarios for Auth and SignalR

## Contents

- docker-compose.yml — Production-like stack (Auth, Server, MongoDB, Redis, Observability)
- docker-compose.loadtest.yml — Load testing stack (adds NBomber-runner context and tuned limits)
- monitoring/ — Prometheus & Grafana configuration, dashboards, exporters
- k8s/ — Minimal Kubernetes manifests for cluster deployment (adapt to your environment)

## Prerequisites

- Docker and Docker Compose
- .NET 9 SDK (for local build/test)
- Node.js (only if you want to rebuild Chat.Client)

## Quick start (Production-like stack)

This uses `docker-compose.yml` to build and run the full stack locally.

```bash
# Build and run all services
docker compose up --build -d

# View logs (follow)
docker compose logs -f --tail=200

# Stop and remove containers
docker compose down -v
```

Default endpoints (check .env and appsettings for overrides):
- Chat.Auth: http://localhost:5003/api/auth
- Chat.Server: http://localhost:5002/chat (SignalR hub)
- MongoDB: localhost:27017
- Redis: localhost:6379
- Jaeger UI: http://localhost:16686
- Prometheus: http://localhost:9090
- Grafana: http://localhost:3000

## Load testing stack

Use `docker-compose.loadtest.yml` when you want to run NBomber-based load tests and observe metrics.

```bash
# Bring up load testing stack
docker compose -f docker-compose.loadtest.yml up --build -d

# Run load tests from your host (example: Auth lifecycle)
dotnet run -c Release --project Chat.LoadTests/Chat.LoadTests.csproj

# Or run a specific scenario via NBomber program args (if implemented)
# dotnet run --project Chat.LoadTests -- --scenario auth_full_lifecycle

# Tear down
docker compose -f docker-compose.loadtest.yml down -v
```

NBomber reports are written to `Chat.LoadTests/load_test_reports`. See test output for exact paths.

### Tuning and flags

- Tracing feature flag: set `ENABLE_JAEGER_TRACING=true` to enable OpenTelemetry tracing; otherwise a Noop tracer is used.
- Auth URL and Chat URL for load tests can be overridden via environment variables: `AUTH_URL`, `CHAT_SERVER_URL`, `CHAT_HUB_PATH`.
- To pre-seed users for Auth load tests, see `Chat.LoadTests/LoadTestSettings.cs` and enable `AuthUsePreseed`.

## Building locally

```bash
# Restore and build everything
dotnet build ChatRedisBackPlane.sln -c Release

# Run unit/integration tests
dotnet test ChatRedisBackPlane.sln -c Release
```

## Observability

- Tracing: OpenTelemetry exports to Jaeger. Enable via `ENABLE_JAEGER_TRACING=true`.
- Metrics: Prometheus endpoint exposed by services; Grafana dashboards can be imported from `monitoring/`.

## Aspire AppHost (local profiling & observability)

Use the Aspire AppHost to run services locally with integrated tracing/metrics and an optional dashboard.

```bash
# Enable tracing (optional; disables Noop tracer)
export ENABLE_JAEGER_TRACING=true

# Start Aspire AppHost
dotnet run --project Chat.AppHost/Chat.AppHost.csproj
```

While AppHost is running, execute NBomber load tests from another terminal to collect traces and metrics.

Default dashboards (if enabled in your environment):
- Aspire Dashboard: http://localhost:18888
- Jaeger: http://localhost:16686
- Prometheus: http://localhost:9090
- Grafana: http://localhost:3000

Tips:
- High CPU under heavy load? Try disabling tracing for stress runs:
  ```bash
  export ENABLE_JAEGER_TRACING=false
  ```
- Use AppHost for profiling sessions and `docker-compose.loadtest.yml` for repeatable load runs.

## Architecture notes

- SignalR with Redis backplane for horizontal scalability of Chat.Server
- Orleans used for grains to store chat state and coordinate message flow
- MongoDB for persistence (users, chat messages) with repository base in `Chat.Infrastructure.Mongo`
- Argon2id password hashing with concurrency limiting and optional in-memory cache

## Kubernetes (optional)

Minimal manifests are available under `k8s/`. They are intended as a starting point; adjust images, secrets, ingress, storage class, and replica counts for your cluster.

## Troubleshooting

- Ports busy: check for clashes with other local services; update ports in `docker-compose.yml`.
- Auth load tests time out: verify `Chat.Auth` is reachable at `AUTH_URL` and that tracing is not overloading CPU.
- SignalR tests fail to connect: confirm `CHAT_SERVER_URL` and `CHAT_HUB_PATH`; ensure Redis is up and reachable.

## License

MIT (see LICENSE if present).
