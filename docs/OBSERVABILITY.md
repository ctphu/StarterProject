# Observability Guide

This service exposes **structured JSON logs**, **correlation IDs**, **Prometheus metrics**, and a **Grafana Golden Signals dashboard** so incidents can be diagnosed in seconds.

## 1. Where the logs live & how to query them

Every container writes one JSON object per line to `stdout` with consistent field names:
`timestamp`, `level`, `message`, `exception`, `service`, `version`, `environment`, `colour`, `correlationId`, `endpoint`, `method`, `path`, `statusCode`, `durationMs`.

Use `scripts/logs.sh` (which merges both Blue and Green colours sorted by timestamp via `scripts/logq.py`):

```bash
bash scripts/logs.sh staging --since 5m
bash scripts/logs.sh staging --id <correlation-id>
bash scripts/logs.sh staging --status 5xx --since 1h
bash scripts/logs.sh staging --raw --since 1h | grep -i -E 'password|pwd=|secret|token' || echo "nothing found"
```

## 2. The Four Golden Signals (PromQL)

Prometheus scrapes each colour directly on the internal network (`devopslab-staging_backend`, `devopslab-production_backend`) every 5 seconds. `/metrics` is blocked (`404`) at the public Nginx proxy.

| Signal | PromQL query | What it answers |
|---|---|---|
| **Traffic** | `sum by (colour) (rate(http_requests_received_total{environment="staging", endpoint=~"/api.*"}[1m]))` | How many API requests/s each colour is serving |
| **Errors** | `sum(rate(http_requests_received_total{environment="staging", endpoint=~"/api.*", code=~"5.."}[1m])) / sum(rate(http_requests_received_total{environment="staging", endpoint=~"/api.*"}[1m]))` | Share of API requests returning 5xx |
| **Latency (p95)** | `histogram_quantile(0.95, sum by (le) (rate(http_request_duration_seconds_bucket{environment="staging", endpoint=~"/api.*"}[1m])))` | Tail latency experienced by 1 in 20 users |
| **Saturation** | `sum by (colour) (http_requests_in_progress{environment="staging"})` | Concurrent requests currently in flight per colour |

Version tracking uses the constant gauge `devopslab_build_info{version="..."}` (always `1`), and business rule rejections are counted with `devopslab_business_rule_violations_total{rule="..."}` (fixed rule codes only — never user input as label values).

## 3. The Golden Signals Dashboard & 10-Second Row

Dashboard source file (provisioned automatically by Grafana): `observability/grafana/dashboards/golden-signals.json`.

**Row 1 — *"Is it broken right now?"* (10-second test):**
1. Errors (5xx share)
2. Latency p95
3. Traffic (req/s)
4. **Serving now** (active colour + version)

Rows 2–4 break down Traffic by colour, Average vs p50/p95/p99 latency, 5xx by colour, business-rule rejections, in-flight requests, CPU/memory, and Prometheus target health.

## 4. What must never be logged

- Passwords, connection strings, API keys, webhook URLs, or bearer tokens
- Whole destructured request/entity objects (`{@Request}`)
- `EnableSensitiveDataLogging()` outside local developer debugging
- Personal data (email, phone, full name) — log identifiers instead
