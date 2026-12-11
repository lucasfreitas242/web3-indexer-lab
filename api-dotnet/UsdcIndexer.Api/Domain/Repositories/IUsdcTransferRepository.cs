using UsdcIndexer.Api.Domain.Models;

namespace UsdcIndexer.Api.Domain.Repositories;

public interface IUsdcTransferRepository
{
    Task<bool> CanConnectAsync(CancellationToken ct = default);
    Task<SyncStatus?> GetSyncStatusAsync(CancellationToken ct = default);
    Task<TransfersSummary> GetSummaryAsync(CancellationToken ct = default);
    Task<PagedResult<UsdcTransfer>> GetTransfersAsync(
        string? sender,
        double? minAmount,
        int page,
        int pageSize,
        CancellationToken ct = default
    );
}