using FastEndpoints;
using FastEndpoints.Swagger;
using FluentValidation;
using Skycamp.ApiService.Common.Boards;
using Skycamp.ApiService.Common.Comments;
using Skycamp.ApiService.Common.Cqrs;
using Skycamp.ApiService.Common.Errors;
using Skycamp.ApiService.Common.Paging;
using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Common.Tracing;

namespace Skycamp.ApiService.Configuration;

public static class EndpointExtensions
{
    public static IServiceCollection AddApiEndpoints(this IServiceCollection services)
    {
        services.AddProblemDetails(o => o.CustomizeProblemDetails = c => Problems.Complete(c.HttpContext, c.ProblemDetails));
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped<AccessGuard>();
        services.AddScoped<CardPlacement>();
        services.AddOptions<CommentOptions>()
            .BindConfiguration(CommentOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<CursorProtector>();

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

        services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddMeter(TelemetryConstants.MeterName));

        services.AddCommandMiddleware(c =>
        {
            c.Register(typeof(TelemetryMiddleware<,>));
            c.Register(typeof(ValidationMiddleware<,>));
            c.Register(typeof(ReadOnlyMiddleware<,>));
            c.Register(typeof(TransactionMiddleware<,>));
            c.Register(typeof(IdempotencyMiddleware<,>));
        });

        return services;
    }

    public static WebApplication UseApiEndpoints(this WebApplication app)
    {
        app.UseFastEndpoints(c =>
        {
            c.Versioning.Prefix = "v";
            c.Errors.ContentType = Problems.ContentType;
            c.Errors.ProducesMetadataType = typeof(HttpValidationProblemDetails);

            // Covers requests that cannot be bound. Everything else reaches the exception handler.
            c.Errors.ResponseBuilder = (failures, httpContext, status) =>
            {
                var problem = Problems.Validation(failures, status);
                Problems.Complete(httpContext, problem);

                return problem;
            };
        });

        if (app.Environment.IsDevelopment())
        {
            app.UseSwaggerGen();
        }

        return app;
    }
}
