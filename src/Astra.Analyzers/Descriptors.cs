using Microsoft.CodeAnalysis;

namespace Astra.Analyzers;

/// <summary>
/// Every mistake Astra reports, with its id. A number means the same thing here and in the docs.
/// </summary>
internal static class Descriptors
{
    const string Category = "Astra";

    public static readonly DiagnosticDescriptor QueryReturn = Error(
        "ASTRA008",
        "[Query] return type",
        "Method '{0}' must return Task<T> to be a query");

    public static readonly DiagnosticDescriptor QueryParameters = Error(
        "ASTRA009",
        "[Query] parameters",
        "Query '{0}' must take its arguments, if any, and then one CancellationToken last");

    static DiagnosticDescriptor Error(string id, string title, string message)
        => new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
