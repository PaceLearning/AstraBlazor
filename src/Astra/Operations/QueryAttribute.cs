namespace Astra.Operations;

/// <summary>
/// Marks a method of a component as a read. It returns <c>Task&lt;TResult&gt;</c>. Its parameters, apart from the
/// CancellationToken that comes last, are the arguments of the read: the same arguments are the same entry.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class QueryAttribute : Attribute
{
    /// <summary>The handle's name. The method's own name unless said otherwise.</summary>
    public string? Name { get; set; }
}
