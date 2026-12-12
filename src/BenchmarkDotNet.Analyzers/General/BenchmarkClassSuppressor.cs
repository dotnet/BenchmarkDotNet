using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;

namespace BenchmarkDotNet.Analyzers.General;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BenchmarkClassSuppressor : DiagnosticSuppressor
{
    private const string SuppressedDiagnosticId = "CA1515";

    public static readonly SuppressionDescriptor Rule = new(
        "BDNS0001",
        SuppressedDiagnosticId,
        "Benchmark classes must remain public so BenchmarkDotNet can discover and execute them");

    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } = [Rule];

    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        var benchmarkAttribute = AnalyzerHelper.GetBenchmarkAttributeTypeSymbol(context.Compilation);
        if (benchmarkAttribute == null)
        {
            return;
        }

        foreach (var diagnostic in context.ReportedDiagnostics)
        {
            if (diagnostic.Location.SourceTree is not { } tree)
            {
                continue;
            }

            var root = tree.GetRoot(context.CancellationToken);
            var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
            var typeDeclaration = node.FirstAncestorOrSelf<TypeDeclarationSyntax>();
            if (typeDeclaration == null)
            {
                continue;
            }

            var semanticModel = context.GetSemanticModel(tree);
            if (semanticModel.GetDeclaredSymbol(typeDeclaration, context.CancellationToken) is not INamedTypeSymbol { TypeKind: TypeKind.Class } type)
            {
                continue;
            }

            if (type.GetMembers().OfType<IMethodSymbol>().Any(method =>
                AnalyzerHelper.AttributeListContainsAttribute(benchmarkAttribute, method.GetAttributes())))
            {
                context.ReportSuppression(Suppression.Create(Rule, diagnostic));
            }
        }
    }
}
