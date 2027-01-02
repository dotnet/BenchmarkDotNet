using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

namespace BenchmarkDotNet.Tests.Running
{
    public class DescriptorTests
    {
        private class Benchmarks
        {
            [Benchmark(Description = "new (value, unit)")]
            public void WithSpaces() { }

            [Benchmark(Description = "Quantity<Q,U>.From(value, unit)")]
            public void WithBrackets() { }

            [Benchmark(Description = "It's fine")]
            public void WithApostrophe() { }
        }

        [Theory]
        [InlineData(nameof(Benchmarks.WithSpaces), "new (value, unit)")]
        [InlineData(nameof(Benchmarks.WithBrackets), "Quantity<Q,U>.From(value, unit)")]
        [InlineData(nameof(Benchmarks.WithApostrophe), "It's fine")]
        public void DescriptionIsDisplayedVerbatim(string methodName, string expected)
        {
            var benchmarkCase = BenchmarkConverter.TypeToBenchmarks(typeof(Benchmarks)).BenchmarksCases
                .Single(benchmarkCase => benchmarkCase.Descriptor.WorkloadMethod.Name == methodName);

            Assert.Equal(expected, benchmarkCase.Descriptor.WorkloadMethodDisplayInfo);
        }
    }
}
