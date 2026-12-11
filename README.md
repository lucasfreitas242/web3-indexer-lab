# web3-indexer-lab

A hybrid on-chain data engineering laboratory that indexes Ethereum ERC-20 `Transfer` events (USDC) into an embedded **DuckDB** database using **Python (`web3.py`)** and exposes paginated and analytical queries through a layered **.NET Minimal API**.

---

## Architecture Overview

The repository separates **batch ingestion** from **HTTP serving** to avoid RPC latency inside web requests and prevent file-level write lock contention on DuckDB:

```text
Ethereum Public RPCs
        │
        ▼  (chunked eth_getLogs + exponential backoff + RPC rotation)
┌───────────────────────┐
│   indexer/ (Python)   │  ──▶ Single writer (idempotent inserts + sync_state checkpoint)
└───────────────────────┘
        │
        ▼
┌───────────────────────┐
│ onchain_events.duckdb │  ──▶ Embedded analytical storage (usdc_transfers, sync_state)
└───────────────────────┘
        ▲
        │  (ACCESS_MODE=READ_ONLY)
┌───────────────────────┐
│ api-dotnet/ (.NET)    │  ──▶ Layered Minimal API (Domain, Application, Infrastructure, Endpoints)
└───────────────────────┘
```

### Repository Structure

```text
web3-indexer-lab/
├── indexer/                     # Python ingestion pipeline (web3.py + DuckDB)
│   └── indexer.py
├── api-dotnet/                  # .NET Minimal API (read-only query layer)
│   └── UsdcIndexer.Api/
│       ├── Domain/              # Models and repository interfaces
│       ├── Application/         # Query services and input normalization
│       ├── Infrastructure/      # DuckDB read-only repository implementation
│       ├── Endpoints/           # Minimal API route mappings
│       └── Program.cs
├── docs/
│   └── adr/                     # Architecture Decision Records
├── onchain_events.duckdb        # Local embedded database (gitignored)
└── README.md
```

---

## Architecture Decision Records (ADRs)

Key design trade-offs and architectural choices are documented in [`docs/adr/`](./docs/adr/):

- **[0001 — Hybrid Architecture: Python Ingestion and .NET REST API](./docs/adr/0001-hybrid-python-dotnet-architecture.md)**
- **[0002 — Embedded DuckDB Storage with Read-Only API Access](./docs/adr/0002-duckdb-readonly-concurrency-model.md)**
- **[0003 — RPC Resilience, Block Chunking, and Idempotent Ingestion](./docs/adr/0003-rpc-resilience-and-idempotent-ingestion.md)**

---

## Prerequisites

- **Python 3.11+** (`web3`, `duckdb`)
- **.NET SDK 10.0** (or compatible target framework configured in `UsdcIndexer.Api.csproj`)
- `curl` and `jq` (optional, for testing endpoints)

---

## Getting Started

### 1. Run the Python Indexer

Create and activate a virtual environment from the repository root, install dependencies, and run the ingestion script:

```bash
python -m venv .venv
source .venv/bin/activate
pip install web3 duckdb

python indexer/indexer.py
```

The indexer will:
1. Initialize `usdc_transfers` and `sync_state` tables in `onchain_events.duckdb` if they do not exist.
2. Fetch `Transfer` logs in bounded block chunks using retry with exponential backoff and automatic RPC endpoint rotation.
3. Deduplicate events via `PRIMARY KEY (tx_hash, log_index)` (`INSERT OR IGNORE`) and update `last_indexed_block`.

*(Optional) Schedule periodic updates via `cron` using `flock` to prevent overlapping runs.*

---

### 2. Run the .NET Minimal API

Navigate to the API project directory, restore packages, and start the server:

```bash
cd api-dotnet/UsdcIndexer.Api
dotnet restore
dotnet run
```

By default, the API reads the database path from `appsettings.json` (`"DuckDbPath": "../../onchain_events.duckdb"`) and opens connections with `ACCESS_MODE=READ_ONLY`.

---

## API Endpoints

| Method | Route | Query Parameters | Description |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/health` | — | Verifies API availability and read-only connectivity to `onchain_events.duckdb`. |
| `GET` | `/api/sync/status` | — | Returns the tracked contract address, `lastIndexedBlock`, and total indexed events. |
| `GET` | `/api/transfers/summary` | — | Returns aggregate metrics (`totalEvents`, `minBlock`, `maxBlock`, `totalVolumeUsdc`, `avgAmountUsdc`). |
| `GET` | `/api/transfers` | `sender`, `minAmount`, `page` (default `1`), `pageSize` (default `20`, max `100`) | Returns paginated `Transfer` events ordered by most recent block and log index. |

### Example Requests

```bash
BASE_URL="http://localhost:5000"

# Health check
curl -s "$BASE_URL/api/health" | jq .

# Current sync checkpoint
curl -s "$BASE_URL/api/sync/status" | jq .

# Volume and block range summary
curl -s "$BASE_URL/api/transfers/summary" | jq .

# Paginated transfers filtered by minimum USDC amount
curl -s "$BASE_URL/api/transfers?minAmount=10000&page=1&pageSize=5" | jq .
```

---

## Roadmap

- [ ] Add `GET /api/transfers/top` endpoint for largest single transfers and top senders/receivers
- [ ] Add `run_indexer.sh` wrapper with `flock` for scheduled `cron` execution
- [ ] Add block timestamp enrichment cache (`block_timestamps`) and Parquet export support