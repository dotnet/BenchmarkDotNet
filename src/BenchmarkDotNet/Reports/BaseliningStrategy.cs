using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using System.Collections.Immutable;

namespace BenchmarkDotNet.Reports
{
    internal class BaseliningStrategy
    {
        private static readonly BaseliningStrategy Disabled = new BaseliningStrategy(false, false);
        private static readonly BaseliningStrategy DescriptorOnly = new BaseliningStrategy(true, false);
        private static readonly BaseliningStrategy JobOnly = new BaseliningStrategy(false, true);
        private static readonly BaseliningStrategy DescriptorAndJob = new BaseliningStrategy(true, true);

        private readonly bool useDescriptors, useJobs;
        private readonly HashSet<BenchmarkCase> singleDimensionBaselines;

        public BaseliningStrategy(bool useDescriptors, bool useJobs, IEnumerable<BenchmarkCase>? singleDimensionBaselines = null)
        {
            this.useDescriptors = useDescriptors;
            this.useJobs = useJobs;
            this.singleDimensionBaselines = [.. singleDimensionBaselines ?? []];
        }

        public static BaseliningStrategy Create(ImmutableArray<BenchmarkCase> benchmarkCases, Func<BenchmarkCase, string?> getLogicalGroupKey)
        {
            bool hasDescriptorBaselines = benchmarkCases.Any(b => b.Descriptor.Baseline);
            bool hasJobBaselines = benchmarkCases.Any(b => b.Job.Meta.Baseline);
            if (benchmarkCases.Any(DescriptorAndJob.IsBaseline))
                return new BaseliningStrategy(true, true, benchmarkCases.GroupBy(getLogicalGroupKey).SelectMany(GetSingleDimensionBaselines));
            if (hasDescriptorBaselines && hasJobBaselines)
                return DescriptorAndJob;
            if (hasDescriptorBaselines)
                return DescriptorOnly;
            if (hasJobBaselines)
                return JobOnly;
            return Disabled;
        }

        public bool IsBaseline(BenchmarkCase benchmark)
        {
            if (!useDescriptors && !useJobs)
                return false;
            if (singleDimensionBaselines.Contains(benchmark))
                return true;
            bool result = true;
            if (useDescriptors)
                result &= benchmark.Descriptor.Baseline;
            if (useJobs)
                result &= benchmark.Job.Meta.Baseline;
            return result;
        }

        private static IEnumerable<BenchmarkCase> GetSingleDimensionBaselines(IEnumerable<BenchmarkCase> logicalGroup)
        {
            var first = logicalGroup.First();
            bool hasSingleDescriptor = logicalGroup.All(b => b.Descriptor == first.Descriptor);
            bool hasSingleJob = logicalGroup.All(b => JobComparer.Default.Equals(b.Job, first.Job));
            return logicalGroup.Where(b => hasSingleDescriptor && b.Job.Meta.Baseline || hasSingleJob && b.Descriptor.Baseline);
        }
    }
}
