using Microsoft.EntityFrameworkCore;
using Skycamp.ApiService.Data;

namespace Skycamp.ApiService.Configuration;

public static class PersistenceExtensions
{
    public static IHostApplicationBuilder AddPersistence(this IHostApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ReadOnlyInterceptor>();
        builder.Services.AddDbContext<ApplicationDbContext>((provider, options) => options
            .UseSqlServer(builder.Configuration.GetConnectionString("sqldb"), sql => sql.EnableRetryOnFailure())
            .AddInterceptors(provider.GetRequiredService<ReadOnlyInterceptor>()));

        return builder;
    }
}
