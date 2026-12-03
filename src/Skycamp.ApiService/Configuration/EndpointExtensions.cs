using FastEndpoints;
using FastEndpoints.Swagger;
using FluentValidation;
using Skycamp.ApiService.Common.Cqrs;

namespace Skycamp.ApiService.Configuration;

public static class EndpointExtensions
{
    public static IServiceCollection AddApiEndpoints(this IServiceCollection services)
    {
        services.AddProblemDetails();

        services.AddFastEndpoints()
            .SwaggerDocument(o =>
            {
                o.EndpointFilter = ep => ep.Version.Current == 1;
                o.MinEndpointVersion = 1;
                o.MaxEndpointVersion = 1;
                o.DocumentSettings = s =>
                {
                    s.Title = "Skycamp API v1";
                    s.Version = "v1";
                    s.DocumentName = "v1";
                };
                o.ShortSchemaNames = true;
            });

        services.AddValidatorsFromAssemblyContaining<Program>(ServiceLifetime.Singleton);

        services.AddCommandMiddleware(c =>
        {
            c.Register(typeof(TelemetryMiddleware<,>));
            c.Register(typeof(ValidationMiddleware<,>));
            c.Register(typeof(ReadOnlyMiddleware<,>));
            c.Register(typeof(TransactionMiddleware<,>));
        });

        return services;
    }

    public static WebApplication UseApiEndpoints(this WebApplication app)
    {
        app.UseFastEndpoints(c => c.Versioning.Prefix = "v");

        if (app.Environment.IsDevelopment())
        {
            app.UseSwaggerGen();
        }

        return app;
    }
}
