# Web3 Indexer Lab (USDC + DuckDB)

Indexador incremental de eventos `Transfer` do USDC na Ethereum Mainnet usando `web3.py` e `DuckDB`.

## Arquitetura atual
- **Fallback de RPC:** rotação inicial entre endpoints públicos.
- **Chunking:** leitura paginada em lotes de 25 blocos.
- **Idempotência:** chave primária composta `(tx_hash, log_index)` com `INSERT OR IGNORE`.
- **Checkpointing:** estado persistido em `sync_state` (`last_indexed_block`).

## Próximos passos
- [ ] Retry com backoff exponencial e rotação de RPC dentro do loop de lotes
- [ ] Script analítico (`analytics.py`) com queries de volume, baleias e exportação Parquet
- [ ] Enriquecimento com `timestamp` dos blocos e classificação EOA vs. Contrato (com cache local)
