using UsdcIndexer.Api.Application.Services;
using UsdcIndexer.Api.Domain.Repositories;
using UsdcIndexer.Api.Endpoints;
using UsdcIndexer.Api.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddScoped<IUsdcTransferRepository, DuckDbTransferRepository>();
builder.Services.AddScoped<TransferQueryService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapTransferEndpoints();

app.Run();