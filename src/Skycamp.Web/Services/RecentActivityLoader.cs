using Skycamp.Web.Api;
using Skycamp.Web.Api.Activities;
using Skycamp.Web.Api.Projects;

namespace Skycamp.Web.Services;

// Partial when the activity of some projects could not be loaded.
public sealed record RecentActivity(List<RecentActivityItem> Items, bool IsPartial);

public sealed record RecentActivityItem(Guid ProjectId, string ProjectName, ActivityItem Activity);

// The API lists activity per project, so this asks for each of the projects that changed last.
public sealed class RecentActivityLoader(ProjectsApiClient projectsClient, ActivitiesApiClient activitiesClient)
{
    private const int MaxProjects = 12;
    private const int MaxConcurrentRequests = 4;

    public async Task<ApiResult<RecentActivity>> LoadAsync(Guid workspaceId, int count, CancellationToken cancellationToken)
    {
        var projects = await projectsClient.ListAsync(workspaceId, new ProjectQuery { Sort = ProjectSort.LastUpdated }, cancellationToken);

        return projects.IsSuccess ? await LoadAsync(projects.Data, count, cancellationToken) : projects.Error;
    }

    public async Task<RecentActivity> LoadAsync(IEnumerable<ProjectItem> projects, int count, CancellationToken cancellationToken)
    {
        using var slots = new SemaphoreSlim(MaxConcurrentRequests);
        var parts = await Task.WhenAll(projects.Take(MaxProjects).Select(LoadProjectAsync));

        return new RecentActivity(
            [.. parts.SelectMany(part => part ?? []).OrderByDescending(item => item.Activity.Timestamp).Take(count)],
            parts.Contains(null));

        async Task<IEnumerable<RecentActivityItem>?> LoadProjectAsync(ProjectItem project)
        {
            await slots.WaitAsync(cancellationToken);

            try
            {
                var page = await activitiesClient.ListAsync(project.Id, count, cancellationToken: cancellationToken);

                return page.Data?.Activities.Select(activity => new RecentActivityItem(project.Id, project.Name, activity));
            }
            finally
            {
                slots.Release();
            }
        }
    }
}
