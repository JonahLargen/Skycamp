namespace Skycamp.Web.Components.Forms;

public sealed record ConflictField(string Label, string? Theirs, string? Yours)
{
    public bool Differs => (Theirs ?? "") != (Yours ?? "");
}

public enum ConflictChoice
{
    KeepEditing,
    UseTheirs,
    KeepMine
}
