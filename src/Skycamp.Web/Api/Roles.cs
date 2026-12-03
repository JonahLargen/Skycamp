namespace Skycamp.Web.Api;

// Mirrors the permissions that the API enforces, so that pages do not offer what it would refuse.
public static class Roles
{
    public const string Owner = "Owner";
    public const string Admin = "Admin";
    public const string Member = "Member";
    public const string Viewer = "Viewer";

    public static IReadOnlyList<string> All { get; } = [Owner, Admin, Member, Viewer];

    public static bool CanManage(string role) => role is Owner or Admin;

    public static bool CanContribute(string role) => role is Owner or Admin or Member;

    public static bool CanManageMember(string actor, string target) => CanManage(actor) && (actor == Owner || target != Owner);

    public static IReadOnlyList<string> AssignableBy(string actor) => actor == Owner ? All : [Admin, Member, Viewer];
}
