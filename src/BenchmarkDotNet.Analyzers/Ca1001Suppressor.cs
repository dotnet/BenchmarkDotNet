using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace BenchmarkDotNet.Analyzers;

/// <summary>
/// Suppresses CA1001 ("Types that own disposable fields should be disposable") on benchmark classes.
/// BenchmarkDotNet does not support <see cref="System.IDisposable"/> on a benchmark class, so the diagnostic is not actionable:
/// owned resources are released from a [GlobalCleanup] method instead.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class Ca1001Suppressor : DiagnosticSuppressor
{
    internal const string SuppressedDiagnosticId = "CA1001";

    internal static readonly SuppressionDescriptor Rule = new(
        DiagnosticIds.Ca1001_BenchmarkClassOwnsDisposableFields,
        SuppressedDiagnosticId,
        AnalyzerHelper.GetResourceString(nameof(BenchmarkDotNetAnalyzerResources.Ca1001_BenchmarkClassOwnsDisposableFields_Justification)));

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } = ImmutableArray.Create(Rule);

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        // No BenchmarkAttribute in this compilation means this is not a BenchmarkDotNet project. Leave CA1001 alone.
        var benchmarkAttributeTypeSymbol = AnalyzerHelper.GetBenchmarkAttributeTypeSymbol(context.Compilation);
        if (benchmarkAttributeTypeSymbol == null)
        {
            return;
        }

        var setupCleanupAttributeTypes = AnalyzerHelper.GetSetupCleanupAttributeTypeSymbols(context.Compilation);
        var baseTypesOfBenchmarkClasses =
            AnalyzerHelper.GetBaseTypesOfBenchmarkClasses(context.Compilation, benchmarkAttributeTypeSymbol);

        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            var typeSymbol = GetDeclaredType(context, diagnostic);
            if (typeSymbol == null)
            {
                continue;
            }

            if (AnalyzerHelper.HasBenchmarkMethod(typeSymbol, benchmarkAttributeTypeSymbol)
                || AnalyzerHelper.HasSetupOrCleanupMethod(typeSymbol, setupCleanupAttributeTypes)
                || baseTypesOfBenchmarkClasses.Contains(typeSymbol.OriginalDefinition))
            {
                context.ReportSuppression(Suppression.Create(Rule, diagnostic));
            }
        }
    }

    /// <summary>
    /// The named type CA1001 was reported against. The diagnostic's primary location is that type's name, so the
    /// declared symbol at the span is the type; walking parents covers a diagnostic anchored on a member instead.
    /// </summary>
    private static INamedTypeSymbol? GetDeclaredType(SuppressionAnalysisContext context, Diagnostic diagnostic)
    {
        var location = diagnostic.Location;
        if (location.SourceTree is not { } syntaxTree || !context.Compilation.ContainsSyntaxTree(syntaxTree))
        {
            return null;
        }

        var semanticModel = context.GetSemanticModel(syntaxTree);
        var node = syntaxTree.GetRoot(context.CancellationToken).FindNode(location.SourceSpan, getInnermostNodeForTie: true);

        for (SyntaxNode? current = node; current != null; current = current.Parent)
        {
            if (semanticModel.GetDeclaredSymbol(current, context.CancellationToken) is INamedTypeSymbol
                {
                    TypeKind: TypeKind.Class or TypeKind.Struct,
                } namedType)
            {
                return namedType;
            }
        }

        return null;
    }
}
