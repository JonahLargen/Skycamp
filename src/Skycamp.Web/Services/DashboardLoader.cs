using Skycamp.Web.Api;
using Skycamp.Web.Api.Activities;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;

namespace Skycamp.Web.Services;

public sealed record Dashboard(List<ProjectItem> Projects, List<DashboardTodo> Todos, RecentActivity Activity);

public sealed record DashboardTodo(Guid ProjectId, string ProjectName, string ProjectRole, TodoItem Todo);

public sealed class DashboardLoader(ProjectsApiClient projectsClient, TodosApiClient todosClient, RecentActivityLoader activityLoader)
{
    private const int MaxActivities = 8;
    private const int DaysAhead = 7;

    public async Task<ApiResult<Dashboard>> LoadAsync(Guid workspaceId, DateOnly today, CancellationToken cancellationToken)
    {
        var todosTask = todosClient.ListMineAsync(workspaceId, today.AddDays(DaysAhead), cancellationToken);
        var projects = await projectsClient.ListAsync(workspaceId, new ProjectQuery { Sort = ProjectSort.LastUpdated }, cancellationToken);
        var todos = await todosTask;

        if ((projects.Error ?? todos.Error) is { } error)
        {
            return error;
        }

        return new Dashboard(
            projects.Data!,
            [.. todos.Data!.Select(todo => new DashboardTodo(todo.ProjectId, todo.ProjectName, todo.ProjectRoleName, todo.ToTodo()))],
            await activityLoader.LoadAsync(projects.Data!, MaxActivities, cancellationToken));
    }
}
