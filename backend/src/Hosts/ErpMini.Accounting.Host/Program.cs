using ErpMini.Accounting.Api;
using ErpMini.Infrastructure;
using ErpMini.Infrastructure.Countries;
using Scalar.AspNetCore;

// Standalone accounting host. It validates tokens issued by the platform identity
// (same Jwt settings) and runs only the accounting module.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddErpPlatformCore(builder.Configuration);
builder.Services.AddAccountingModule(builder.Configuration);

var app = builder.Build();

app.UseErpPlatformCore();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Refuses to start when the database belongs to an instance of another country (ADR 0005).
await app.EnsureInstanceCountryAsync();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.Services.MigrateAccountingAsync();
}

app.MapErpPlatformEndpoints();
app.MapAccountingEndpoints();

await app.RunAsync();
