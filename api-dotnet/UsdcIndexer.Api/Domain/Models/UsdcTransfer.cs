namespace UsdcIndexer.Api.Domain.Models;

public record UsdcTransfer(
    string TxHash,
    int LogIndex,
    long BlockNumber,
    string Sender,
    string Receiver,
    double AmountUsdc
);