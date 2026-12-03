namespace Skycamp.ApiService.IntegrationTests.Infrastructure;

public enum Actor
{
    Anonymous,

    // Hold the named role in both the workspace and the project.
    Owner,
    Admin,
    Member,
    Viewer,

    // Owns the workspace without belonging to the project.
    Colleague,

    // Owns a different workspace and project.
    Outsider,

    // Holds the user-sync role in the identity provider, like the web app, and belongs to no workspace.
    Operator,

    // Authenticated, but not synchronized into Skycamp.
    Stranger
}
