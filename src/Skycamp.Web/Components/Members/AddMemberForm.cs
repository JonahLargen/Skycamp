using System.ComponentModel.DataAnnotations;

namespace Skycamp.Web.Components.Members;

public sealed record AddMemberContent(Guid WorkspaceId, string ActorRole);

public sealed class AddMemberForm
{
    [Required(ErrorMessage = "Enter a share code.")]
    public string ShareCode { get; set; } = "";

    public string RoleName { get; set; } = Api.Roles.Member;
}
