using ErpMini.Accounting.Api;
using ErpMini.Infrastructure;
using ErpMini.Infrastructure.Countries;
using ErpMini.Platform.Identity;
using Scalar.AspNetCore;

// All-in-one host: platform identity (issues tokens) + every enabled module.
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddErpPlatformCore(builder.Configuration);
builder.Services.AddPlatformIdentity(builder.Configuration);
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
    await app.Services.MigratePlatformIdentityAsync();
    await app.Services.MigrateAccountingAsync();
}

app.MapErpPlatformEndpoints();
app.MapPlatformIdentity();
app.MapAccountingEndpoints();

await app.RunAsync();

/// <summary>Exposed for WebApplicationFactory in integration tests.</summary>
public partial class Program;
