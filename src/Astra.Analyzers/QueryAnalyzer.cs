using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Astra.Analyzers;

/// <summary>
/// Checks the shape of a [Query] method: it returns Task of something, and it takes its arguments, if any, and then
/// one CancellationToken last.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class QueryAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; }
        = ImmutableArray.Create(Descriptors.QueryReturn, Descriptors.QueryParameters);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    static void Start(CompilationStartAnalysisContext start)
    {
        var query = start.Compilation.GetTypeByMetadataName("Astra.Operations.QueryAttribute");
        var taskOf = start.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task`1");
        var token = start.Compilation.GetTypeByMetadataName("System.Threading.CancellationToken");
        if (query is null || taskOf is null || token is null)
            return;

        start.RegisterSymbolAction(context => Check(context, query, taskOf, token), SymbolKind.Method);
    }

    static void Check(SymbolAnalysisContext context, INamedTypeSymbol query, INamedTypeSymbol taskOf, INamedTypeSymbol token)
    {
        var method = (IMethodSymbol)context.Symbol;
        var marked = method.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, query));
        if (!marked)
            return;

        var location = method.Locations[0];
        if (!SymbolEqualityComparer.Default.Equals(method.ReturnType.OriginalDefinition, taskOf))
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.QueryReturn, location, method.Name));

        var parameters = method.Parameters;
        var tokens = parameters.Count(parameter => SymbolEqualityComparer.Default.Equals(parameter.Type, token));
        var tokenLast = parameters.Length > 0 && SymbolEqualityComparer.Default.Equals(parameters[parameters.Length - 1].Type, token);
        if (tokens != 1 || !tokenLast)
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.QueryParameters, location, method.Name));
    }
}
