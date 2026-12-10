import duckdb
from web3 import Web3

RPC_URLS = [
    "https://ethereum-rpc.publicnode.com",
    "https://rpc.ankr.com/eth",
    "https://1rpc.io/eth",
    "https://eth.llamarpc.com",
]

def get_connected_w3():
    for url in RPC_URLS:
        provider = Web3(Web3.HTTPProvider(url, request_kwargs={"timeout": 10}))
        try:
            if provider.is_connected():
                print(f"Conectado via: {url}")
                return provider
        except Exception:
            continue
    raise ConnectionError("Nenhum RPC público respondeu")

w3 = get_connected_w3()
ERC20_TRANSFER_ABI = [
    {
        "anonymous": False,
        "inputs": [
            {"indexed": True, "name": "from", "type": "address"},
            {"indexed": True, "name": "to", "type": "address"},
            {"indexed": False, "name": "value", "type": "uint256"},
        ],
        "name": "Transfer",
        "type": "event",
    }
]

USDC_ADDRESS = Web3.to_checksum_address("0xA0b86991c6218b36c1d19D4a2e9Eb0cE3606eB48")

def init_db():
    con = duckdb.connect("onchain_events.duckdb")
    con.execute("""
        CREATE TABLE IF NOT EXISTS usdc_transfers (
            tx_hash VARCHAR,
            log_index INTEGER,
            block_number BIGINT,
            sender VARCHAR,
            receiver VARCHAR,
            amount_usdc DOUBLE,
            PRIMARY KEY (tx_hash, log_index)
        )
    """)

    con.execute("""
        CREATE TABLE IF NOT EXISTS sync_state (
            contract_address VARCHAR PRIMARY KEY,
            last_indexed_block BIGINT
        )
    """)

    return con

def run_ingestion():
    assert w3.is_connected(), "Falha ao conectar no RPC"
    con = init_db()
    contract = w3.eth.contract(address=USDC_ADDRESS, abi=ERC20_TRANSFER_ABI)

    row = con.execute(
        "SELECT last_indexed_block FROM sync_state WHERE contract_address = ?",
        [USDC_ADDRESS],
    ).fetchone()

    latest_block = w3.eth.block_number
    from_block = (row[0] + 1) if row else (latest_block - 50)
    to_block = latest_block

    if from_block > to_block:
        print("Já sincronizado com o bloco mais recente!")
        return

    print(f"Buscando eventos Transfer do bloco {from_block} até {to_block}...")

    step = 25  # lê de 25 em 25 blocos por vez
    total_events = 0

    for start in range(from_block, to_block + 1, step):
        end = min(start + step - 1, to_block)
        print(f"Lote {start} -> {end}...")
        batch_events = contract.events.Transfer.get_logs(from_block=start, to_block=end)
        total_events += len(batch_events)

        for ev in batch_events:
            tx_hash = ev["transactionHash"].hex()
            log_index = ev["logIndex"]
            block_num = ev["blockNumber"]
            sender = ev["args"]["from"]
            receiver = ev["args"]["to"]
            amount = ev["args"]["value"] / 10**6

            con.execute(
                "INSERT OR IGNORE INTO usdc_transfers VALUES (?, ?, ?, ?, ?, ?)",
                [tx_hash, log_index, block_num, sender, receiver, amount],
            )

        con.execute(
            "INSERT OR REPLACE INTO sync_state VALUES (?, ?)",
            [USDC_ADDRESS, end],
        )

    print(f"Lote concluído! Eventos lidos na janela: {total_events}")

    total = con.execute("SELECT COUNT(*) FROM usdc_transfers").fetchone()[0]
    print(f"Total de registros únicos salvos no DuckDB: {total}")

if __name__ == "__main__":
    run_ingestion()
