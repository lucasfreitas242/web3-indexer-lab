# 0001. Hybrid Architecture: Python Ingestion and .NET REST API

- **Date:** 2026-12-11
- **Status:** Accepted

## Context
We need to index ERC-20 `Transfer` events from the Ethereum USDC contract using public RPC endpoints and expose paginated, filterable, and analytical queries over HTTP. Putting blockchain RPC polling directly inside HTTP request handlers introduces latency, rate-limit failures, and tight coupling between ingestion and serving workloads.

## Decision
Split the system into two decoupled components within the same repository:
1. **`indexer/` (Python + `web3.py` + `DuckDB`):** A batch-oriented ingestion pipeline designed to run on demand or via scheduled cron jobs. It fetches event logs, enforces idempotency, and updates the synchronization checkpoint.
2. **`api-dotnet/` (.NET Minimal API):** A layered REST API (`Domain`, `Application`, `Infrastructure`, `Endpoints`) responsible exclusively for querying indexed data and exposing HTTP endpoints.

## Consequences
- **Positive:** Each stack operates in its strongest domain (`web3.py` for EVM log extraction and .NET for structured REST APIs); ingestion can run independently via cron without affecting API availability.
- **Negative / Trade-offs:** Both components must share a consistent DuckDB schema contract and coordinate file access to the embedded database.