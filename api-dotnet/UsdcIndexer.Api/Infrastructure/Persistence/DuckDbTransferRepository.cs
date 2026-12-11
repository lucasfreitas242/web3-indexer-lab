using DuckDB.NET.Data;
using UsdcIndexer.Api.Domain.Models;
using UsdcIndexer.Api.Domain.Repositories;

namespace UsdcIndexer.Api.Infrastructure.Persistence;

public sealed class DuckDbTransferRepository : IUsdcTransferRepository
{
    private readonly string _dbFullPath;
    private readonly string _connectionString;

    public DuckDbTransferRepository(IConfiguration configuration, IWebHostEnvironment env)
    {
        string rawPath = configuration["DuckDbPath"] ?? "../../onchain_events.duckdb";
        _dbFullPath = Path.GetFullPath(Path.Combine(env.ContentRootPath, rawPath));
        _connectionString = $"DataSource={_dbFullPath};ACCESS_MODE=READ_ONLY";
    }

    public async Task<bool> CanConnectAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_dbFullPath))
        {
            return false;
        }

        await using var connection = new DuckDBConnection(_connectionString);
        await connection.OpenAsync(ct);
        return true;
    }

    public async Task<SyncStatus?> GetSyncStatusAsync(CancellationToken ct = default)
    {
        await using var connection = new DuckDBConnection(_connectionString);
        await connection.OpenAsync(ct);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                s.contract_address,
                s.last_indexed_block,
                (SELECT COUNT(*) FROM usdc_transfers) AS total_events
            FROM sync_state s
            LIMIT 1
        """;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return null;
        }

        return new SyncStatus(
            ContractAddress: reader.GetString(0),
            LastIndexedBlock: reader.GetInt64(1),
            TotalEvents: reader.GetInt64(2)
        );
    }

    public async Task<TransfersSummary> GetSummaryAsync(CancellationToken ct = default)
    {
        await using var connection = new DuckDBConnection(_connectionString);
        await connection.OpenAsync(ct);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT
                COUNT(*) AS total_events,
                COALESCE(MIN(block_number), 0) AS min_block,
                COALESCE(MAX(block_number), 0) AS max_block,
                COALESCE(ROUND(SUM(amount_usdc), 2), 0) AS total_volume_usdc,
                COALESCE(ROUND(AVG(amount_usdc), 2), 0) AS avg_amount_usdc
            FROM usdc_transfers
        """;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return new TransfersSummary(
            TotalEvents: reader.GetInt64(0),
            MinBlock: reader.GetInt64(1),
            MaxBlock: reader.GetInt64(2),
            TotalVolumeUsdc: reader.GetDouble(3),
            AvgAmountUsdc: reader.GetDouble(4)
        );
    }

    public async Task<PagedResult<UsdcTransfer>> GetTransfersAsync(
        string? sender,
        double? minAmount,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        await using var connection = new DuckDBConnection(_connectionString);
        await connection.OpenAsync(ct);

        var filters = new List<string>();
        await using var cmd = connection.CreateCommand();

        if (!string.IsNullOrWhiteSpace(sender))
        {
            filters.Add("LOWER(sender) = LOWER(?)");
            cmd.Parameters.Add(new DuckDBParameter { Value = sender });
        }

        if (minAmount.HasValue)
        {
            filters.Add("amount_usdc >= ?");
            cmd.Parameters.Add(new DuckDBParameter { Value = minAmount.Value });
        }

        string whereClause = filters.Count > 0 ? "WHERE " + string.Join(" AND ", filters) : "";
        int offset = (page - 1) * pageSize;

        cmd.CommandText = $"""
            SELECT tx_hash, log_index, block_number, sender, receiver, amount_usdc
            FROM usdc_transfers
            {whereClause}
            ORDER BY block_number DESC, log_index DESC
            LIMIT ? OFFSET ?
        """;

        cmd.Parameters.Add(new DuckDBParameter { Value = pageSize });
        cmd.Parameters.Add(new DuckDBParameter { Value = offset });

        var items = new List<UsdcTransfer>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            items.Add(new UsdcTransfer(
                TxHash: reader.GetString(0),
                LogIndex: reader.GetInt32(1),
                BlockNumber: reader.GetInt64(2),
                Sender: reader.GetString(3),
                Receiver: reader.GetString(4),
                AmountUsdc: reader.GetDouble(5)
            ));
        }

        return new PagedResult<UsdcTransfer>(
            Page: page,
            PageSize: pageSize,
            Count: items.Count,
            Items: items
        );
    }
}