using Skycamp.Web.Api;
using Skycamp.Web.Api.Activities;
using Skycamp.Web.Api.Projects;
using Skycamp.Web.Api.Todos;

namespace Skycamp.Web.Services;

public sealed record Dashboard(
    List<ProjectItem> Projects,
    List<DashboardTodo> Todos,
    List<DashboardActivity> Activities,
    bool IsPartial);

public sealed record DashboardTodo(Guid ProjectId, string ProjectName, string ProjectRole, TodoItem Todo);

public sealed record DashboardActivity(Guid ProjectId, string ProjectName, ActivityItem Activity);

// The API lists todos and activity per project, so this asks for each of the projects that changed last.
public sealed class DashboardLoader(ProjectsApiClient projectsClient, TodosApiClient todosClient, ActivitiesApiClient activitiesClient)
{
    private const int MaxProjects = 12;
    private const int MaxConcurrentProjects = 4;
    private const int ActivitiesPerProject = 8;
    private const int MaxActivities = 8;
    private const int DaysAhead = 7;

    public async Task<ApiResult<Dashboard>> LoadAsync(Guid workspaceId, string userId, DateOnly today, CancellationToken cancellationToken)
    {
        var projects = await projectsClient.ListAsync(workspaceId, new ProjectQuery { Sort = ProjectSort.LastUpdated }, cancellationToken);

        if (!projects.IsSuccess)
        {
            return projects.Error;
        }

        var query = new TodoQuery
        {
            Status = TodoStatus.Open,
            Sort = TodoSort.DueDate,
            AssigneeId = userId,
            DueTo = today.AddDays(DaysAhead),
            Limit = 20
        };

        using var slots = new SemaphoreSlim(MaxConcurrentProjects);
        var parts = await Task.WhenAll(projects.Data.Take(MaxProjects).Select(LoadProjectAsync));

        return new Dashboard(
            projects.Data,
            [.. parts.SelectMany(part => part.Todos).OrderBy(item => item.Todo.DueDate).ThenBy(item => item.Todo.Text)],
            [.. parts.SelectMany(part => part.Activities).OrderByDescending(item => item.Activity.Timestamp).Take(MaxActivities)],
            parts.Any(part => part.Failed));

        async Task<Part> LoadProjectAsync(ProjectItem project)
        {
            await slots.WaitAsync(cancellationToken);

            try
            {
                var todos = await todosClient.ListAsync(project.Id, query, cancellationToken: cancellationToken);
                var activities = await activitiesClient.ListAsync(project.Id, ActivitiesPerProject, cancellationToken: cancellationToken);

                return new Part(
                    todos.Data?.Todos.Select(todo => new DashboardTodo(project.Id, project.Name, project.RoleName, todo)) ?? [],
                    activities.Data?.Activities.Select(activity => new DashboardActivity(project.Id, project.Name, activity)) ?? [],
                    !todos.IsSuccess || !activities.IsSuccess);
            }
            finally
            {
                slots.Release();
            }
        }
    }

    private sealed record Part(IEnumerable<DashboardTodo> Todos, IEnumerable<DashboardActivity> Activities, bool Failed);
}
