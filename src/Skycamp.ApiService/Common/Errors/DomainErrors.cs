namespace Skycamp.ApiService.Common.Errors;

public static class UserErrors
{
    public static readonly DomainError NotSynced = new("user-not-synced", ErrorKind.Forbidden, "The caller has no Skycamp user yet.");
    public static readonly DomainError NotFound = new("user-not-found", ErrorKind.NotFound, "User does not exist.");
    public static readonly DomainError SyncFailed = new("user-sync-failed", ErrorKind.Invalid, "The user could not be saved.");
}

public static class WorkspaceErrors
{
    public static readonly DomainError NotFound = new("workspace-not-found", ErrorKind.NotFound, "Workspace does not exist.");
    public static readonly DomainError Forbidden = new("workspace-forbidden", ErrorKind.Forbidden, "Your role in this workspace does not allow this.");
    public static readonly DomainError MemberNotFound = new("workspace-member-not-found", ErrorKind.NotFound, "User is not a member of this workspace.");
    public static readonly DomainError AlreadyMember = new("workspace-member-exists", ErrorKind.Conflict, "User is already a member of this workspace.");
    public static readonly DomainError OwnerProtected = new("workspace-owner-protected", ErrorKind.Forbidden, "Only an Owner can add, change or remove workspace Owners.");
    public static readonly DomainError LastOwner = new("workspace-last-owner", ErrorKind.Conflict, "A workspace must have at least one Owner.");
    public static readonly DomainError SoleProjectOwner = new("workspace-sole-project-owner", ErrorKind.Conflict, "User is the only Owner of a project in this workspace.");
}

public static class ProjectErrors
{
    public static readonly DomainError NotFound = new("project-not-found", ErrorKind.NotFound, "Project does not exist.");
    public static readonly DomainError Forbidden = new("project-forbidden", ErrorKind.Forbidden, "Your role in this project does not allow this.");
    public static readonly DomainError Archived = new("project-archived", ErrorKind.Invalid, "Project is archived.");
    public static readonly DomainError NotArchived = new("project-not-archived", ErrorKind.Invalid, "Project is not archived.");
    public static readonly DomainError MemberNotFound = new("project-member-not-found", ErrorKind.NotFound, "User is not a member of this project.");
    public static readonly DomainError AlreadyMember = new("project-member-exists", ErrorKind.Conflict, "User is already a member of this project.");
    public static readonly DomainError WorkspaceMembershipRequired = new("workspace-membership-required", ErrorKind.Invalid, "User must be a member of the workspace before being added to a project.");
    public static readonly DomainError OwnerProtected = new("project-owner-protected", ErrorKind.Forbidden, "Only an Owner can add, change or remove project Owners.");
    public static readonly DomainError LastOwner = new("project-last-owner", ErrorKind.Conflict, "A project must have at least one Owner.");
}

public static class TodoErrors
{
    public static readonly DomainError NotFound = new("todo-not-found", ErrorKind.NotFound, "Todo does not exist.");
    public static readonly DomainError AssigneeNotMember = new("todo-assignee-not-member", ErrorKind.Invalid, "Assignee must be a member of the project.");
}
