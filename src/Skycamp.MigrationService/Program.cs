using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Skycamp.ApiService.Data;
using Skycamp.MigrationService;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("sqldb"),
        sqlServer => sqlServer.EnableRetryOnFailure()));
builder.Services.AddScoped<DevelopmentDataSeeder>();
builder.Services.AddSingleton<DatabaseInitializer>();

using var host = builder.Build();

await host.StartAsync();

// Runs here instead of in a hosted service so that a failure becomes a non-zero exit code, which the services waiting
// for completion depend on.
await host.Services.GetRequiredService<DatabaseInitializer>()
    .RunAsync(host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);

await host.StopAsync();
