using Skycamp.Web.Api.Projects;
using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Projects;

public sealed record ProjectScheduleContent(Guid WorkspaceId, ProjectDetails Project);

public sealed class ProjectScheduleForm : IValidatableObject
{
    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public static ProjectScheduleForm From(ProjectDetails project) => new() { StartDate = project.StartDate, EndDate = project.EndDate };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate is null != EndDate is null)
        {
            yield return new ValidationResult("Enter both dates, or neither.", [StartDate is null ? nameof(StartDate) : nameof(EndDate)]);
        }
        else if (EndDate < StartDate)
        {
            yield return new ValidationResult("The end must not be before the start.", [nameof(EndDate)]);
        }
    }
}
