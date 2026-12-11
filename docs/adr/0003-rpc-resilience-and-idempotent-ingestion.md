# 0003. RPC Resilience, Block Chunking, and Idempotent Ingestion

- **Date:** 2026-12-11
- **Status:** Accepted

## Context
Public Ethereum RPC nodes frequently enforce strict `eth_getLogs` block-range limits, throttle requests (`HTTP 429`), or fail intermittently with connection/timeout errors. Additionally, scheduled batch runs may overlap or retry partially completed windows.

## Decision
Implement three defensive patterns in `indexer/indexer.py`:
1. **Block Chunking:** Query event logs in bounded block ranges (`step` size) rather than requesting large unpartitioned windows.
2. **Retry with Exponential Backoff and RPC Rotation:** Wrap `get_logs` calls in a retry loop that cycles across a list of fallback RPC endpoints (`RPC_URLS`) while backing off exponentially between failures.
3. **Deterministic Idempotency & Checkpointing:** Enforce a composite primary key `PRIMARY KEY (tx_hash, log_index)` with `INSERT OR IGNORE` on `usdc_transfers`, and persist `last_indexed_block` in `sync_state` so subsequent runs resume safely from the last committed block.

## Consequences
- **Positive:** Safe to re-run or schedule via cron without duplicate event records; resilient against transient public RPC outages and block-range errors.
- **Negative / Trade-offs:** Small fixed block windows increase total RPC round-trips during large historical backfills compared to adaptive range sizing.