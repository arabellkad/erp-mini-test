namespace ErpMini.SharedKernel;

/// <summary>
/// Marks a static class whose <c>const string</c> fields are permission names, e.g.
/// <c>accounting.journal.post</c>. Each module declares its own; the platform discovers them.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class PermissionSetAttribute(string module) : Attribute
{
    public string Module { get; } = module;
}
