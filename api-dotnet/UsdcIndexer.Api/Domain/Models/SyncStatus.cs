namespace UsdcIndexer.Api.Domain.Models;

public record SyncStatus(
    string ContractAddress,
    long LastIndexedBlock,
    long TotalEvents
);