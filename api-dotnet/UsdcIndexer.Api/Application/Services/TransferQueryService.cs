using UsdcIndexer.Api.Domain.Models;
using UsdcIndexer.Api.Domain.Repositories;

namespace UsdcIndexer.Api.Application.Services;

public sealed class TransferQueryService(IUsdcTransferRepository repository)
{
    public Task<bool> CheckHealthAsync(CancellationToken ct = default)
        => repository.CanConnectAsync(ct);

    public Task<SyncStatus?> GetSyncStatusAsync(CancellationToken ct = default)
        => repository.GetSyncStatusAsync(ct);

    public Task<TransfersSummary> GetSummaryAsync(CancellationToken ct = default)
        => repository.GetSummaryAsync(ct);

    public Task<PagedResult<UsdcTransfer>> GetTransfersAsync(
        string? sender,
        double? minAmount,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        int normalizedPage = Math.Max(page, 1);
        int normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        string? normalizedSender = string.IsNullOrWhiteSpace(sender) ? null : sender.Trim();

        return repository.GetTransfersAsync(
            normalizedSender,
            minAmount,
            normalizedPage,
            normalizedPageSize,
            ct
        );
    }
}