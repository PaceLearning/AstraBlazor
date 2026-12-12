namespace Astra.Components;

/// <summary>
/// Marks a method of a component as the handler of the event its one parameter names. The method returns void, Task
/// or ValueTask.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class OnEventAttribute : Attribute
{
    /// <summary>
    /// Draw the component after the handler ran, as Blazor does after its own events. False for a body that only
    /// touches handles, because the handles draw their readers on their own.
    /// </summary>
    public bool Redraw { get; set; } = true;
}
