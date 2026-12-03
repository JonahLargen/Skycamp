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
    public static readonly DomainError HiddenProjects = new("workspace-hidden-projects", ErrorKind.Conflict, "The workspace contains projects that you cannot see. Their members have to delete them or add you first.");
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

public static class BoardErrors
{
    public static readonly DomainError ColumnNotFound = new("board-column-not-found", ErrorKind.NotFound, "Column does not exist.");
    public static readonly DomainError WipLimitReached = new("board-wip-limit-reached", ErrorKind.Conflict, "The column's work in progress limit does not allow more todos.");
    public static readonly DomainError NeighborMoved = new("board-neighbor-moved", ErrorKind.Conflict, "The neighboring todos are no longer in this column. Reload the board and try again.");
    public static readonly DomainError TooManyColumns = new("board-too-many-columns", ErrorKind.Conflict, "A board can have at most 20 columns.");
    public static readonly DomainError ColumnsChanged = new("board-columns-changed", ErrorKind.Conflict, "The order must name every column of the board once. Reload the board and try again.");
    public static readonly DomainError DoneColumnProtected = new("board-done-column-protected", ErrorKind.Conflict, "The done column cannot be deleted or limited.");
    public static readonly DomainError OpenColumnRequired = new("board-open-column-required", ErrorKind.Invalid, "The column must not be the done column.");
    public static readonly DomainError OtherColumnRequired = new("board-other-column-required", ErrorKind.Invalid, "The todos must go to another column.");
}

public static class CommentErrors
{
    public static readonly DomainError NotFound = new("comment-not-found", ErrorKind.NotFound, "Comment does not exist.");
    public static readonly DomainError NotAuthor = new("comment-not-author", ErrorKind.Forbidden, "Only the author can change a comment.");
    public static readonly DomainError EditExpired = new("comment-edit-expired", ErrorKind.Conflict, "The comment is too old to be changed.");
    public static readonly DomainError MentionNotMember = new("comment-mention-not-member", ErrorKind.Invalid, "Only members of the project can be mentioned.");
}

public static class NotificationErrors
{
    public static readonly DomainError NotFound = new("notification-not-found", ErrorKind.NotFound, "Notification does not exist.");
}

public static class VersionErrors
{
    public static readonly DomainError Required = new("version-required", ErrorKind.PreconditionRequired, "Send the version the change is based on in If-Match.");
    public static readonly DomainError Malformed = new("version-malformed", ErrorKind.Invalid, "If-Match must contain entity tags or an asterisk.");
    public static readonly DomainError Mismatch = new("version-mismatch", ErrorKind.PreconditionFailed, "The data was changed by someone else. Reload and try again.");
}

public static class IdempotencyErrors
{
    public static readonly DomainError InvalidKey = new("idempotency-key-invalid", ErrorKind.Invalid, "Idempotency-Key must be 1 to 128 visible ASCII characters.");
    public static readonly DomainError KeyReused = new("idempotency-key-reused", ErrorKind.Unprocessable, "Idempotency-Key was already used for a different request.");
    public static readonly DomainError InProgress = new("idempotency-in-progress", ErrorKind.Conflict, "A request with this Idempotency-Key is still in progress.");
}

public static class PagingErrors
{
    public static readonly DomainError InvalidCursor = new("cursor-invalid", ErrorKind.Invalid, "The cursor is invalid or belongs to a different list or filter.");
}
