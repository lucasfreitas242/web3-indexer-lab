import duckdb
import time 
from web3 import Web3

RPC_URLS = [
    "https://ethereum-rpc.publicnode.com",
    "https://rpc.ankr.com/eth",
    "https://1rpc.io/eth",
    "https://eth.llamarpc.com",
]

def get_connected_w3():
    errors = []
    for url in RPC_URLS:
        provider = Web3(Web3.HTTPProvider(url, request_kwargs={"timeout": 10}))
        try:
            block = provider.eth.block_number
            print(f"Conectado via: {url} (bloco {block})")
            return provider
        except Exception as exc:
            errors.append(f"{url} -> {type(exc).__name__}: {exc}")
    raise ConnectionError("Nenhum RPC público respondeu:\n  " + "\n  ".join(errors))

def make_w3(url: str) -> web3:
    return Web3(Web3.HTTPProvider(url, request_kwargs={"timeout": 10}))

def fetch_logs_with_retry(contract, start: int, end: int, max_attempts: int = 6):
    delay = 1.0
    for attempt in range(1, max_attempts + 1):
        url = RPC_URLS[(attempt - 1) % len(RPC_URLS)]
        w3_current = make_w3(url)
        try:
            current_contract = w3_current.eth.contract(
                address=contract.address, abi=contract.abi
            )
            logs = current_contract.events.Transfer.get_logs(
                from_block=start, to_block=end
            )
            if attempt > 1:
                print(f"  ↳ Recuperado na tentativa {attempt} via {url} ({len(logs)} eventos)")
            else:
                print(f"  ↳ {len(logs)} eventos via {url}")
            return logs
        except Exception as exc:
            err_short = type(exc).__name__
            print(
                f"  ! [{attempt}/{max_attempts}] Falha em {url} ({err_short}) "
                f"-> aguardando {delay:.1f}s"
            )
            if attempt == max_attempts:
                raise
            time.sleep(delay)
            delay = min(delay * 2, 16.0)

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
    w3 = get_connected_w3()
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
        batch_events = fetch_logs_with_retry(contract, start, end)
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
