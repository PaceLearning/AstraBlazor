namespace Astra.Operations;

/// <summary>Where a cached entry lives.</summary>
public enum CacheType
{
    /// <summary>A dictionary in the scope: one per circuit on Blazor Server, one for the tab on WebAssembly. Gone on reload.</summary>
    InMemory,

    /// <summary>The browser's localStorage, as JSON. Survives reload.</summary>
    LocalStorage,
}
