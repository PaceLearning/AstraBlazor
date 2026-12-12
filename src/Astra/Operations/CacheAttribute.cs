namespace Astra.Operations;

/// <summary>
/// Put on a [Query] method to keep its result as an entry of the cache. Without it a query is a plain read that
/// keeps nothing when its page leaves.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class CacheAttribute : Attribute
{
    /// <summary>The entry's name. The method's own name unless said otherwise. With it written out, the app can invalidate the entry by name from anywhere.</summary>
    public string? Key { get; set; }

    /// <summary>Where the entry lives. InMemory unless said otherwise.</summary>
    public CacheType Type { get; set; } = CacheType.InMemory;
}
