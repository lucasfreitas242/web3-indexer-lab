namespace UsdcIndexer.Api.Domain.Models;

public record PagedResult<T>(
    int Page,
    int PageSize,
    int Count,
    IReadOnlyList<T> Items
);