using Skycamp.Web.Api.Projects;

namespace Skycamp.Web.Components.Comments;

public sealed record CommentsContent(ProjectDetails Project, Guid TodoId, string TodoText, string? TodoNotes);
