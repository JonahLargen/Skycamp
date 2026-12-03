using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Skycamp.ApiService.Data;

namespace Skycamp.MigrationService;

public sealed partial class DatabaseInitializer(
    IServiceScopeFactory scopeFactory,
    IHostEnvironment environment,
    ILogger<DatabaseInitializer> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var pending = (await dbContext.Database.GetPendingMigrationsAsync(cancellationToken)).Count();
        LogApplyingMigrations(pending);
        await dbContext.Database.MigrateAsync(cancellationToken);

        if (environment.IsDevelopment())
        {
            await scope.ServiceProvider.GetRequiredService<DevelopmentDataSeeder>().SeedAsync(cancellationToken);
        }
    }

    [LoggerMessage(LogLevel.Information, "Applying {Count} pending migrations")]
    private partial void LogApplyingMigrations(int count);
}
