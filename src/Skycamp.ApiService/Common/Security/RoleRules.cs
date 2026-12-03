using FluentValidation;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Common.Security;

public static class RoleRules
{
    private static readonly string[] _names = Enum.GetNames<Role>();

    // Enum.TryParse would also accept numbers and combinations.
    public static IRuleBuilderOptions<T, string> IsRole<T>(this IRuleBuilder<T, string> rule) => rule
        .Must(name => _names.Contains(name))
        .WithMessage("RoleName must be Owner, Admin, Member, or Viewer");
}
