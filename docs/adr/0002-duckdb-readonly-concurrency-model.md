# 0002. Embedded DuckDB Storage with Read-Only API Access

- **Date:** 2026-12-11
- **Status:** Accepted

## Context
The project requires fast analytical aggregations (volume summaries, block ranges, top transfers) alongside simple local setup without provisioning an external database server. However, embedded DuckDB enforces strict file-level write locks and does not safely support concurrent write access across separate OS processes.

## Decision
Use a single embedded DuckDB file (`onchain_events.duckdb`) with strict role separation:
1. **Single Writer (`indexer/`):** Only the Python ingestion job opens the database in read-write mode (protected by an OS-level `flock` when scheduled via cron).
2. **Read-Only Consumers (`api-dotnet/`):** The .NET API opens short-lived connections configured with `ACCESS_MODE=READ_ONLY` per query and never mutates database state.

## Consequences
- **Positive:** Zero external database infrastructure to deploy; analytical queries run fast locally; the .NET API cannot accidentally corrupt or block ingestion state.
- **Negative / Trade-offs:** Horizontal scaling across multiple nodes or high-concurrency write workloads would later require migrating storage to a client-server database (e.g., PostgreSQL/TimescaleDB or ClickHouse) or serving immutable Parquet snapshots.