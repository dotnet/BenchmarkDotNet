using BenchmarkDotNet.Analyzers.General;
using BenchmarkDotNet.Analyzers.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace BenchmarkDotNet.Analyzers.Tests.AnalyzerTests.General;

public class BenchmarkClassSuppressorTests : TestFixtureBase
{
    [Fact]
    public async Task Suppresses_CA1515_only_for_benchmark_classes()
    {
        var test = CreateTest("""
            using BenchmarkDotNet.Attributes;

            public class {|#0:Benchmarks|}
            {
                [Benchmark]
                public void Run() { }
            }

            public class {|#1:Helper|} { }
            """);

        test.ExpectedDiagnostics.Add(Diagnostic(0, isSuppressed: true));
        test.ExpectedDiagnostics.Add(Diagnostic(1, isSuppressed: false));

        await test.RunAsync();
    }

    [Fact]
    public async Task Suppresses_CA1515_for_partial_class_with_benchmark_in_another_declaration()
    {
        var test = CreateTest("public partial class {|#0:Benchmarks|} { }");
        test.TestState.Sources.Add("""
            using BenchmarkDotNet.Attributes;

            public partial class Benchmarks
            {
                [Benchmark]
                public void Run() { }
            }
            """);
        test.ExpectedDiagnostics.Add(Diagnostic(0, isSuppressed: true));

        await test.RunAsync();
    }

    [Fact]
    public async Task Suppresses_CA1515_for_derived_benchmark_attribute()
    {
        var test = CreateTest("""
            using BenchmarkDotNet.Attributes;

            internal sealed class CustomBenchmarkAttribute : BenchmarkAttribute { }

            public class {|#0:Benchmarks|}
            {
                [CustomBenchmark]
                public void Run() { }
            }
            """);
        test.ExpectedDiagnostics.Add(Diagnostic(0, isSuppressed: true));

        await test.RunAsync();
    }

    [Fact]
    public async Task Does_not_suppress_lookalike_benchmark_attributes()
    {
        var test = CreateTest("""
            using System;

            internal sealed class BenchmarkAttribute : Attribute { }

            public class {|#0:NotBenchmarks|}
            {
                [Benchmark]
                public void Run() { }
            }
            """);
        test.ExpectedDiagnostics.Add(Diagnostic(0, isSuppressed: false));

        await test.RunAsync();
    }

    private static TestWithSuppressor CreateTest(string source)
    {
        var test = new TestWithSuppressor
        {
            TestCode = source,
            ReferenceAssemblies = GetReferenceAssemblies()
        };
        AddAdditionalReferences(test.TestState);
        return test;
    }

    private static DiagnosticResult Diagnostic(int markupKey, bool isSuppressed)
        => new DiagnosticResult(WarnForPublicTypes.Rule)
            .WithLocation(markupKey)
            .WithIsSuppressed(isSuppressed);

    private sealed class TestWithSuppressor : CSharpAnalyzerTest<WarnForPublicTypes, DefaultVerifier>
    {
        protected override string DefaultTestProjectName => "BenchmarksAssemblyUnderAnalysis";

        protected override IEnumerable<DiagnosticAnalyzer> GetDiagnosticAnalyzers()
        {
            foreach (var analyzer in base.GetDiagnosticAnalyzers())
            {
                yield return analyzer;
            }

            yield return new BenchmarkClassSuppressor();
        }
    }

    [SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1038:Compiler extensions should be implemented in assemblies with compiler-provided references", Justification = "For suppression test only.")]
    [SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1036:Specify analyzer banned API enforcement setting", Justification = "For suppression test only.")]
    [SuppressMessage("MicrosoftCodeAnalysisCorrectness", "RS1041:Compiler extensions should be implemented in assemblies targeting netstandard2.0", Justification = "For suppression test only.")]
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class WarnForPublicTypes : DiagnosticAnalyzer
    {
        [SuppressMessage("MicrosoftCodeAnalysisDesign", "RS1029:Do not use reserved diagnostic IDs", Justification = "Emulates CA1515 for suppression tests.")]
        [SuppressMessage("MicrosoftCodeAnalysisReleaseTracking", "RS2008:Enable analyzer release tracking", Justification = "For suppression test only.")]
        public static readonly DiagnosticDescriptor Rule = new(
            "CA1515",
            "Consider making public types internal",
            "Because an application's API isn't typically referenced from outside the assembly, types can be made internal",
            "Maintainability",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(symbolContext =>
            {
                if (symbolContext.Symbol is INamedTypeSymbol { DeclaredAccessibility: Accessibility.Public } type)
                {
                    symbolContext.ReportDiagnostic(Microsoft.CodeAnalysis.Diagnostic.Create(Rule, type.Locations[0]));
                }
            }, SymbolKind.NamedType);
        }
    }
}
