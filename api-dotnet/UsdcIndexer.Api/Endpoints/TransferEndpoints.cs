using UsdcIndexer.Api.Application.Services;

namespace UsdcIndexer.Api.Endpoints;

public static class TransferEndpoints
{
    public static IEndpointRouteBuilder MapTransferEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/health", async (TransferQueryService service, CancellationToken ct) =>
        {
            bool ok = await service.CheckHealthAsync(ct);
            return ok
                ? Results.Ok(new { status = "healthy" })
                : Results.Problem("DuckDB indisponível em modo read-only.", statusCode: 503);
        });

        api.MapGet("/sync/status", async (TransferQueryService service, CancellationToken ct) =>
        {
            var status = await service.GetSyncStatusAsync(ct);
            return status is null
                ? Results.NotFound(new { message = "Nenhum estado de sincronização encontrado." })
                : Results.Ok(status);
        });

        api.MapGet("/transfers/summary", async (TransferQueryService service, CancellationToken ct) =>
        {
            var summary = await service.GetSummaryAsync(ct);
            return Results.Ok(summary);
        });

        api.MapGet("/transfers", async (
            TransferQueryService service,
            string? sender,
            double? minAmount,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default
        ) =>
        {
            var result = await service.GetTransfersAsync(sender, minAmount, page, pageSize, ct);
            return Results.Ok(result);
        });

        return app;
    }
}