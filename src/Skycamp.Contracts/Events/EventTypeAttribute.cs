namespace Skycamp.Contracts.Events;

// The name is part of the wire format. Renaming or moving the CLR type is safe, changing the name is not.
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class EventTypeAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
