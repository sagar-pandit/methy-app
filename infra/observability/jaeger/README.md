# Jaeger Configuration

Jaeger all-in-one tracing backend for the Methy platform.

Services send traces to it over OTLP (port 4317) when `OTEL_EXPORTER_OTLP_ENDPOINT` is set, which
`docker-compose.yml` does for all seven services.

Currently runs with default settings via `docker-compose --profile observability up`.

> Custom configuration (sampling strategies, storage backends) will be added in Phase 7.
