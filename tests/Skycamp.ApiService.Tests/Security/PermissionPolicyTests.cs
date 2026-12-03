using Skycamp.ApiService.Common.Security;
using Skycamp.ApiService.Data.ProjectManagement;

namespace Skycamp.ApiService.Tests.Security;

public sealed class PermissionPolicyTests
{
    private static readonly Dictionary<Permission, Role> _lowestRole = new()
    {
        [Permission.ViewWorkspace] = Role.Viewer,
        [Permission.ViewProject] = Role.Viewer,
        [Permission.CreateProjects] = Role.Member,
        [Permission.EditTodos] = Role.Member,
        [Permission.EditWorkspace] = Role.Admin,
        [Permission.DeleteWorkspace] = Role.Admin,
        [Permission.ManageWorkspaceMembers] = Role.Admin,
        [Permission.EditProject] = Role.Admin,
        [Permission.DeleteProject] = Role.Admin,
        [Permission.ManageProjectMembers] = Role.Admin,
        [Permission.CommentOnTodos] = Role.Member,
        [Permission.ModerateComments] = Role.Admin,
        [Permission.ManageBoard] = Role.Admin
    };

    public static TheoryData<Role, Permission, bool> Matrix()
    {
        var data = new TheoryData<Role, Permission, bool>();

        foreach (var permission in Enum.GetValues<Permission>())
        {
            foreach (var role in Enum.GetValues<Role>())
            {
                data.Add(role, permission, role >= _lowestRole[permission]);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void Role_grants_permission(Role role, Permission permission, bool expected)
    {
        Assert.Equal(expected, PermissionPolicy.Allows(role, permission));
    }

    [Theory]
    [InlineData(Role.Owner, Role.Owner, true)]
    [InlineData(Role.Owner, Role.Viewer, true)]
    [InlineData(Role.Admin, Role.Owner, false)]
    [InlineData(Role.Admin, Role.Admin, true)]
    [InlineData(Role.Admin, Role.Viewer, true)]
    public void Only_owners_manage_owners(Role actor, Role target, bool expected)
    {
        Assert.Equal(expected, PermissionPolicy.CanManage(actor, target));
    }
}
