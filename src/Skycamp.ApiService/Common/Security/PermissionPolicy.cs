using Skycamp.ApiService.Data.ProjectManagement;
using System.Collections.Frozen;

namespace Skycamp.ApiService.Common.Security;

public enum Permission
{
    ViewWorkspace,
    EditWorkspace,
    DeleteWorkspace,
    ManageWorkspaceMembers,
    CreateProjects,

    ViewProject,
    EditProject,
    DeleteProject,
    ManageProjectMembers,
    ManageBoard,
    EditTodos,
    CommentOnTodos,
    ModerateComments
}

// Workspace permissions follow the role in the workspace, project permissions the role in the project.
// DeleteWorkspace covers the projects inside as well, but only while the caller can see all of them.
public static class PermissionPolicy
{
    private static readonly Permission[] _viewer = [Permission.ViewWorkspace, Permission.ViewProject];

    private static readonly Permission[] _member = [.. _viewer, Permission.CreateProjects, Permission.EditTodos, Permission.CommentOnTodos];

    private static readonly Permission[] _admin =
    [
        .. _member,
        Permission.EditWorkspace,
        Permission.DeleteWorkspace,
        Permission.ManageWorkspaceMembers,
        Permission.EditProject,
        Permission.DeleteProject,
        Permission.ManageProjectMembers,
        Permission.ManageBoard,
        Permission.ModerateComments
    ];

    private static readonly FrozenDictionary<Role, FrozenSet<Permission>> _permissions = new Dictionary<Role, FrozenSet<Permission>>
    {
        [Role.Viewer] = _viewer.ToFrozenSet(),
        [Role.Member] = _member.ToFrozenSet(),
        [Role.Admin] = _admin.ToFrozenSet(),
        [Role.Owner] = _admin.ToFrozenSet()
    }.ToFrozenDictionary();

    public static bool Allows(Role role, Permission permission) => _permissions[role].Contains(permission);

    // Covers both the role a member holds and the role they are being given.
    public static bool CanManage(Role actor, Role target) => actor == Role.Owner || target != Role.Owner;
}
