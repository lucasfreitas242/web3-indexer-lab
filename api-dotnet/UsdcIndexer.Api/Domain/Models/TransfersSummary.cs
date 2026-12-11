namespace UsdcIndexer.Api.Domain.Models;

public record TransfersSummary(
    long TotalEvents,
    long MinBlock,
    long MaxBlock,
    double TotalVolumeUsdc,
    double AvgAmountUsdc
);