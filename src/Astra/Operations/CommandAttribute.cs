namespace Astra.Operations;

/// <summary>
/// Marks a method of a component as a change, such as a save. It takes its input and then a CancellationToken. A
/// command is never cached and never shared between inputs.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CommandAttribute : Attribute;
