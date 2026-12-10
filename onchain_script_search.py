import duckdb

con = duckdb.connect("onchain_events.duckdb", read_only=True)

print("Top 5 senders por volume USDC:")
print(con.execute("""
    SELECT sender, ROUND(SUM(amount_usdc), 2) AS total_usdc, COUNT(*) AS qtd_txs
    FROM usdc_transfers
    GROUP BY sender
    ORDER BY total_usdc DESC
    LIMIT 5
""").fetchall())
