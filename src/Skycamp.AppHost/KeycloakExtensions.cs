namespace Skycamp.AppHost;

internal static class KeycloakExtensions
{
    public const string ApiAudience = "skycamp-api";
    public const string WebClientId = "skycamp-web";
    public const string DashboardClientId = "skycamp-dashboard";
    public const string UserSyncClientId = "skycamp-user-sync";

    // The issuer contains the port, so sessions stored in Redis only survive a restart when it stays the same.
    public const int FixedPort = 8180;

    private const string Image = "quay.io/keycloak/keycloak";
    private const string Tag = "26.7.5";
    private const string Realm = "skycamp";
    private const string HttpEndpoint = "http";

    // The realm has no data volume. It is imported from JSON whenever the container is created, which keeps the
    // checked-in file the only source of clients and users.
    public static IResourceBuilder<ContainerResource> AddSkycampKeycloak(
        this IDistributedApplicationBuilder builder,
        string name,
        IResourceBuilder<ParameterResource> webClientSecret,
        IResourceBuilder<ParameterResource> userSyncClientSecret,
        int? port)
    {
        var adminPassword = builder.AddParameter(
            $"{name}-admin-password",
            new GenerateParameterDefault { MinLength = 22, Special = false },
            secret: true,
            persist: true);

        return builder.AddContainer(name, Image, Tag)
            .WithArgs("start-dev", "--import-realm")
            .WithHttpEndpoint(port: port, targetPort: 8080, name: HttpEndpoint)
            .WithHttpHealthCheck($"/realms/{Realm}/.well-known/openid-configuration", endpointName: HttpEndpoint)
            .WithContainerFiles("/opt/keycloak/data/import", Path.Combine(builder.AppHostDirectory, "Keycloak"))
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", adminPassword)
            .WithEnvironment("SKYCAMP_WEB_CLIENT_SECRET", webClientSecret)
            .WithEnvironment("SKYCAMP_USER_SYNC_CLIENT_SECRET", userSyncClientSecret);
    }

    public static ReferenceExpression GetAuthority(this IResourceBuilder<ContainerResource> keycloak) =>
        ReferenceExpression.Create($"{keycloak.GetEndpoint(HttpEndpoint)}/realms/{Realm}");

    // Fills in the redirect URIs of a client. An endpoint reference would resolve to a container network address,
    // but the browser follows these URIs, so run mode needs the address on the host.
    public static void WithClientUrl(this IResourceBuilder<ContainerResource> keycloak, string variable, IResourceBuilder<ProjectResource> client)
    {
        keycloak.WithEnvironment(context =>
        {
            var endpoint = client.GetBrowserEndpoint();

            context.EnvironmentVariables[variable] = context.ExecutionContext.IsRunMode ? endpoint.Url : endpoint;
        });
    }

    public static EndpointReference GetBrowserEndpoint(this IResourceBuilder<ProjectResource> project)
    {
        var https = project.GetEndpoint("https");

        return https.Exists ? https : project.GetEndpoint("http");
    }
}
