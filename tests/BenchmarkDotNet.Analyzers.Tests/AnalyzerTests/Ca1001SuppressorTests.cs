using BenchmarkDotNet.Analyzers.Tests.Fixtures;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeQuality.Analyzers.ApiDesignGuidelines;

namespace BenchmarkDotNet.Analyzers.Tests.AnalyzerTests;

public class Ca1001SuppressorTests
{
    private static readonly DiagnosticDescriptor Ca1001Rule =
        new TypesThatOwnDisposableFieldsShouldBeDisposableAnalyzer().SupportedDiagnostics.Single();

    public class Suppressed : SuppressorTestFixture
    {
        [Fact]
        public async Task Benchmark_class_that_owns_a_disposable_field_has_ca1001_suppressed()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;

                using BenchmarkDotNet.Attributes;

                public class {|#0:MemoryStreamBenchmarks|}
                {
                    private MemoryStream _memoryStream;

                    [GlobalSetup]
                    public void GlobalSetup()
                    {
                        _memoryStream = new MemoryStream();
                    }

                    [GlobalCleanup]
                    public void GlobalCleanup()
                    {
                        _memoryStream?.Dispose();
                    }

                    [Benchmark]
                    public void WriteByte()
                    {
                        _memoryStream.WriteByte(0x05);
                    }
                }
                """;

            ExpectCa1001(suppressed: true, "MemoryStreamBenchmarks", "_memoryStream");

            await RunAsync();
        }

        [Fact]
        public async Task Class_whose_base_declares_a_benchmark_method_has_ca1001_suppressed()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;

                public class {|#0:DerivedBenchmarks|} : Middle
                {
                    private MemoryStream _memoryStream = new MemoryStream();
                }
                """;

            AddSource(/* lang=c#-test */ """
                public class Middle : BenchmarkBase
                {
                }
                """);

            AddSource(/* lang=c#-test */ """
                using BenchmarkDotNet.Attributes;

                public abstract class BenchmarkBase
                {
                    [Benchmark]
                    public void Bench()
                    {
                    }
                }
                """);

            ExpectCa1001(suppressed: true, "DerivedBenchmarks", "_memoryStream");

            await RunAsync();
        }

        [Fact]
        public async Task Base_class_that_owns_a_disposable_field_has_ca1001_suppressed_when_derived_is_a_benchmark_class()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;
                using BenchmarkDotNet.Attributes;

                public class {|#0:BenchmarkBaseWithDisposable|}
                {
                    private MemoryStream _memoryStream = new MemoryStream();
                }

                public class DerivedBenchmarks : BenchmarkBaseWithDisposable
                {
                    [Benchmark]
                    public void Bench()
                    {
                    }
                }
                """;

            ExpectCa1001(suppressed: true, "BenchmarkBaseWithDisposable", "_memoryStream");

            await RunAsync();
        }

        [Fact]
        public async Task Class_with_global_setup_and_cleanup_but_no_benchmark_method_has_ca1001_suppressed()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;
                using BenchmarkDotNet.Attributes;

                public class {|#0:SetupOnly|}
                {
                    private MemoryStream _memoryStream;

                    [GlobalSetup]
                    public void GlobalSetup()
                    {
                        _memoryStream = new MemoryStream();
                    }

                    [GlobalCleanup]
                    public void GlobalCleanup()
                    {
                        _memoryStream?.Dispose();
                    }
                }
                """;

            ExpectCa1001(suppressed: true, "SetupOnly", "_memoryStream");

            await RunAsync();
        }

        [Fact]
        public async Task Class_with_iteration_setup_and_cleanup_but_no_benchmark_method_has_ca1001_suppressed()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;
                using BenchmarkDotNet.Attributes;

                public class {|#0:IterationSetupOnly|}
                {
                    private MemoryStream _memoryStream;

                    [IterationSetup]
                    public void IterationSetup()
                    {
                        _memoryStream = new MemoryStream();
                    }

                    [IterationCleanup]
                    public void IterationCleanup()
                    {
                        _memoryStream?.Dispose();
                    }
                }
                """;

            ExpectCa1001(suppressed: true, "IterationSetupOnly", "_memoryStream");

            await RunAsync();
        }

        [Fact]
        public async Task Only_the_benchmark_class_is_suppressed_when_another_class_also_owns_a_disposable_field()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;
                using BenchmarkDotNet.Attributes;

                public class {|#0:NotABenchmark|}
                {
                    private MemoryStream _stream = new MemoryStream();
                }

                public class {|#1:Benchmarks|}
                {
                    private MemoryStream _stream = new MemoryStream();

                    [Benchmark]
                    public void Bench()
                    {
                    }
                }
                """;

            ExpectCa1001(0, suppressed: false, "NotABenchmark", "_stream");
            ExpectCa1001(1, suppressed: true, "Benchmarks", "_stream");

            await RunAsync();
        }
    }

    public class NotSuppressed : SuppressorTestFixture
    {
        [Fact]
        public async Task Class_without_a_benchmark_method_is_not_suppressed()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;

                public class {|#0:NotABenchmark|}
                {
                    private MemoryStream _memoryStream = new MemoryStream();
                }
                """;

            ExpectCa1001(suppressed: false, "NotABenchmark", "_memoryStream");

            await RunAsync();
        }

        [Fact]
        public async Task Nested_class_is_not_suppressed_when_only_the_outer_class_declares_a_benchmark_method()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;
                using BenchmarkDotNet.Attributes;

                public class Outer
                {
                    [Benchmark]
                    public void Bench()
                    {
                    }

                    public class {|#0:Inner|}
                    {
                        private MemoryStream _memoryStream = new MemoryStream();
                    }
                }
                """;

            ExpectCa1001(suppressed: false, "Inner", "_memoryStream");

            await RunAsync();
        }
    }

    public class WithoutBenchmarkDotNetReference : SuppressorTestFixture
    {
        public WithoutBenchmarkDotNetReference()
            : base(referenceBenchmarkDotNet: false)
        {
        }

        [Fact]
        public async Task Ca1001_is_not_suppressed_when_benchmarkdotnet_is_not_referenced()
        {
            TestCode = /* lang=c#-test */ """
                using System.IO;

                public class {|#0:MemoryStreamHolder|}
                {
                    private MemoryStream _memoryStream = new MemoryStream();
                }
                """;

            ExpectCa1001(suppressed: false, "MemoryStreamHolder", "_memoryStream");

            await RunAsync();
        }
    }

    public class SuppressorTestFixture : TestFixtureBase
    {
        private readonly CSharpAnalyzerTest<Ca1001Suppressor, DefaultVerifier> _test;

        public SuppressorTestFixture(bool referenceBenchmarkDotNet = true)
        {
            _test = new InternalTest
            {
                ReferenceAssemblies = GetReferenceAssemblies(),
            };

            if (referenceBenchmarkDotNet)
            {
                AddAdditionalReferences(_test.TestState);
            }
        }

        protected string TestCode
        {
            set => _test.TestCode = value;
        }

        protected void AddSource(string content)
            => _test.TestState.Sources.Add(content);

        protected void ExpectCa1001(bool suppressed, string typeName, string fieldNames)
            => ExpectCa1001(0, suppressed, typeName, fieldNames);

        protected void ExpectCa1001(int markupKey, bool suppressed, string typeName, string fieldNames)
        {
            _test.ExpectedDiagnostics.Add(
                new DiagnosticResult(Ca1001Rule)
                    .WithLocation(markupKey)
                    .WithArguments(typeName, fieldNames)
                    .WithIsSuppressed(suppressed));
        }

        protected Task RunAsync()
            => _test.RunAsync(CancellationToken.None);

        private sealed class InternalTest : CSharpAnalyzerTest<Ca1001Suppressor, DefaultVerifier>
        {
            protected override string DefaultTestProjectName => "BenchmarksAssemblyUnderAnalysis";

            protected override IEnumerable<DiagnosticAnalyzer> GetDiagnosticAnalyzers()
                => base.GetDiagnosticAnalyzers().Append(new TypesThatOwnDisposableFieldsShouldBeDisposableAnalyzer());
        }
    }
}
