using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Extensions;
using BenchmarkDotNet.Helpers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Mathematics;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace BenchmarkDotNet.Exporters.OpenMetrics;

public class OpenMetricsExporter : ExporterBase
{
    private const string MetricPrefix = "benchmark_";
    protected override string FileExtension => "metrics";
    protected override string FileCaption => "openmetrics";

    public static readonly IExporter Default = new OpenMetricsExporter();

    public override async ValueTask ExportAsync(Summary summary, CancelableStreamWriter writer, CancellationToken cancellationToken)
    {
        var metricsSet = new HashSet<OpenMetric>();
        var sharedJobIds = GetSharedJobIds(summary);

        foreach (var report in summary.Reports)
        {
            var benchmark = report.BenchmarkCase;
            var gcStats = report.GcStats;
            bool hasMemoryDiagnoser = benchmark.Config.HasMemoryDiagnoser();
            double? allocatedBytesPerOperation = hasMemoryDiagnoser
                ? gcStats.GetBytesAllocatedPerOperation(benchmark)
                : null;
            if (hasMemoryDiagnoser && !allocatedBytesPerOperation.HasValue)
            {
                allocatedBytesPerOperation = double.NaN;
            }

            var stats = report.ResultStatistics;
            var metrics = report.Metrics;
            if (stats == null)
                continue;

            var labels = OpenMetric.BuildLabelDict(benchmark, GetJobLabel(benchmark.Job, sharedJobIds));
            AddCommonMetrics(metricsSet, labels, stats, gcStats, allocatedBytesPerOperation);
            AddAdditionalMetrics(metricsSet, metrics, labels, skipAllocatedMemoryMetric: hasMemoryDiagnoser, reserveMemoryMetricNames: hasMemoryDiagnoser);
        }

        await WriteMetricsAsync(writer, metricsSet, cancellationToken).ConfigureAwait(false);
    }

    private static void AddCommonMetrics(HashSet<OpenMetric> metricsSet, ImmutableSortedDictionary<string, string> labels, Statistics stats, GcStats gcStats, double? allocatedBytesPerOperation)
    {
        metricsSet.AddRange([
            // Mean
            OpenMetric.FromStatistics(
                $"{MetricPrefix}execution_time_nanoseconds",
                "Mean execution time in nanoseconds.",
                "gauge",
                "nanoseconds",
                labels,
                stats.Mean),
            // Error
            OpenMetric.FromStatistics(
                $"{MetricPrefix}error_nanoseconds",
                "Standard error of the mean execution time in nanoseconds.",
                "gauge",
                "nanoseconds",
                labels,
                stats.StandardError),
            // Standard Deviation
            OpenMetric.FromStatistics(
                $"{MetricPrefix}stddev_nanoseconds",
                "Standard deviation of execution time in nanoseconds.",
                "gauge",
                "nanoseconds",
                labels,
                stats.StandardDeviation),
            // P90 - in nanoseconds
            OpenMetric.FromStatistics(
                $"{MetricPrefix}p90_nanoseconds",
                "90th percentile execution time in nanoseconds.",
                "gauge",
                "nanoseconds",
                labels,
                stats.Percentiles.P90),
            // P95 - in nanoseconds
            OpenMetric.FromStatistics(
                $"{MetricPrefix}p95_nanoseconds",
                "95th percentile execution time in nanoseconds.",
                "gauge",
                "nanoseconds",
                labels,
                stats.Percentiles.P95)
        ]);

        if (allocatedBytesPerOperation.HasValue)
        {
            // GC Stats Gen0 - these are counters, not gauges
            metricsSet.Add(OpenMetric.FromStatistics(
                $"{MetricPrefix}gc_gen0_collections_total",
                "Total number of Gen 0 garbage collections during the benchmark execution.",
                "counter",
                "",
                labels,
                gcStats.Gen0Collections));

            // GC Stats Gen1
            metricsSet.Add(OpenMetric.FromStatistics(
                $"{MetricPrefix}gc_gen1_collections_total",
                "Total number of Gen 1 garbage collections during the benchmark execution.",
                "counter",
                "",
                labels,
                gcStats.Gen1Collections));

            // GC Stats Gen2
            metricsSet.Add(OpenMetric.FromStatistics(
                $"{MetricPrefix}gc_gen2_collections_total",
                "Total number of Gen 2 garbage collections during the benchmark execution.",
                "counter",
                "",
                labels,
                gcStats.Gen2Collections));

            // Total GC Operations
            metricsSet.Add(OpenMetric.FromStatistics(
                $"{MetricPrefix}gc_total_operations_total",
                "Total number of garbage collection operations during the benchmark execution.",
                "counter",
                "",
                labels,
                gcStats.TotalOperations));

            metricsSet.Add(OpenMetric.FromStatistics(
                $"{MetricPrefix}allocated_bytes",
                "Allocated managed memory per single benchmark operation.",
                "gauge",
                "bytes",
                labels,
                allocatedBytesPerOperation.Value));
        }
    }

    private static void AddAdditionalMetrics(HashSet<OpenMetric> metricsSet, IReadOnlyDictionary<string, Metric> metrics, ImmutableSortedDictionary<string, string> labels, bool skipAllocatedMemoryMetric, bool reserveMemoryMetricNames)
    {
        var reservedMetricNames = new HashSet<string>
        {
            $"{MetricPrefix}execution_time_nanoseconds",
            $"{MetricPrefix}error_nanoseconds",
            $"{MetricPrefix}stddev_nanoseconds",
            $"{MetricPrefix}p90_nanoseconds",
            $"{MetricPrefix}p95_nanoseconds"
        };

        if (reserveMemoryMetricNames)
        {
            reservedMetricNames.Add($"{MetricPrefix}gc_gen0_collections_total");
            reservedMetricNames.Add($"{MetricPrefix}gc_gen1_collections_total");
            reservedMetricNames.Add($"{MetricPrefix}gc_gen2_collections_total");
            reservedMetricNames.Add($"{MetricPrefix}gc_total_operations_total");
            reservedMetricNames.Add($"{MetricPrefix}allocated_bytes");
        }

        foreach (var metric in metrics)
        {
            if (skipAllocatedMemoryMetric && metric.Value.Descriptor is AllocatedMemoryMetricDescriptor)
                continue;

            string metricName = SanitizeMetricName(metric.Key);
            string fullMetricName = $"{MetricPrefix}{metricName}";

            if (reservedMetricNames.Contains(fullMetricName))
                continue;

            metricsSet.Add(OpenMetric.FromMetric(
                fullMetricName,
                metric,
                "gauge", // Assuming all additional metrics are of type "gauge"
                labels));
        }
    }

    private static async ValueTask WriteMetricsAsync(CancelableStreamWriter writer, HashSet<OpenMetric> metricsSet, CancellationToken cancellationToken)
    {
        var emittedHelpType = new HashSet<string>();

        foreach (var metric in metricsSet.OrderBy(m => m.Name))
        {
            if (!emittedHelpType.Contains(metric.Name))
            {
                await writer.WriteLineAsync($"# HELP {metric.Name} {metric.Help}", cancellationToken).ConfigureAwait(false);
                await writer.WriteLineAsync($"# TYPE {metric.Name} {metric.Type}", cancellationToken).ConfigureAwait(false);
                if (metric.Unit.IsNotBlank())
                {
                    await writer.WriteLineAsync($"# UNIT {metric.Name} {metric.Unit}", cancellationToken).ConfigureAwait(false);
                }
                emittedHelpType.Add(metric.Name);
            }

            await writer.WriteLineAsync(metric.ToString(), cancellationToken).ConfigureAwait(false);
        }

        await writer.WriteLineAsync("# EOF", cancellationToken).ConfigureAwait(false);
    }

    private static string SanitizeMetricName(string name)
    {
        var builder = new StringBuilder();
        bool lastWasUnderscore = false;

        foreach (char c in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || c == '_')
            {
                builder.Append(c);
                lastWasUnderscore = false;
            }
            else if (!lastWasUnderscore)
            {
                builder.Append('_');
                lastWasUnderscore = true;
            }
        }

        string? result = builder.ToString().Trim('_'); // <-- Trim here

        if (result.Length > 0 && char.IsDigit(result[0]))
            result = "_" + result;

        return result;
    }

    // Jobs that differ but have the same id, e.g. Job.ShortRun with two runtimes.
    private static HashSet<string> GetSharedJobIds(Summary summary) =>
        new(summary.Reports
            .Select(report => report.BenchmarkCase.Job)
            .GroupBy(job => job.ResolvedId)
            .Where(group => group.Select(JobIdGenerator.GenerateRandomId).Distinct().Count() > 1)
            .Select(group => group.Key));

    private static string GetJobLabel(Job job, HashSet<string> sharedJobIds) =>
        sharedJobIds.Contains(job.ResolvedId)
            ? $"{job.ResolvedId}-{JobIdGenerator.GenerateRandomId(job)}"
            : job.ResolvedId;

    private class OpenMetric : IEquatable<OpenMetric>
    {
        internal string Name { get; }
        internal string Help { get; }
        internal string Type { get; }
        internal string Unit { get; }
        private readonly ImmutableSortedDictionary<string, string> labels;
        private readonly double value;

        private OpenMetric(string name, string help, string type, string unit, ImmutableSortedDictionary<string, string> labels, double value)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Metric name cannot be null or empty.");
            if (string.IsNullOrWhiteSpace(type)) throw new ArgumentException("Metric type cannot be null or empty.");

            Name = name;
            Help = help;
            Type = type;
            Unit = unit ?? "";
            this.labels = labels ?? throw new ArgumentNullException(nameof(labels));
            this.value = value;
        }

        public static OpenMetric FromStatistics(string name, string help, string type, string unit, ImmutableSortedDictionary<string, string> labels, double value)
        {
            return new OpenMetric(name, help, type, unit, labels, value);
        }

        public static OpenMetric FromMetric(string fullMetricName, KeyValuePair<string, Metric> metric, string type, ImmutableSortedDictionary<string, string> labels)
        {
            string help = $"Additional metric {metric.Key}";
            return new OpenMetric(fullMetricName, help, type, "", labels, metric.Value.Value);
        }

        private static string NormalizeLabelKey(string key)
        {
            string normalized = new(key
                .ToLowerInvariant()
                .Select(c => char.IsLetterOrDigit(c) ? c : '_')
                .ToArray());
            return normalized;
        }

        public static ImmutableSortedDictionary<string, string> BuildLabelDict(BenchmarkCase benchmark, string jobLabel)
        {
            var dict = new SortedDictionary<string, string>
            {
                ["benchmark_job"] = EscapeLabelValue(jobLabel),
                ["method"] = benchmark.Descriptor.WorkloadMethod.Name,
                ["type"] = benchmark.Descriptor.TypeInfo
            };
            foreach (var param in benchmark.Parameters.Items)
            {
                string key = (param.IsArgument ? "arg_" : "param_") + NormalizeLabelKey(param.Name);
                string value = EscapeLabelValue(param.Value?.ToString() ?? "");
                dict[key] = value;
            }
            return dict.ToImmutableSortedDictionary();
        }

        private static string EscapeLabelValue(string value)
        {
            return value.Replace("\\", @"\\")
                        .Replace("\"", "\\\"")
                        .Replace("\n", "\\n")
                        .Replace("\r", "\\r")
                        .Replace("\t", "\\t");
        }

        public override bool Equals(object? obj) => Equals(obj as OpenMetric);

        public bool Equals(OpenMetric? other)
        {
            if (other is null)
                return false;

            return Name == other.Name
                && value.Equals(other.value)
                && labels.Count == other.labels.Count
                && labels.All(kv => other.labels.TryGetValue(kv.Key, out string? otherValue) && kv.Value == otherValue);
        }

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(Name);
            hash.Add(value);

            foreach (var kv in labels)
            {
                hash.Add(kv.Key);
                hash.Add(kv.Value);
            }

            return hash.ToHashCode();
        }

        public override string ToString()
        {
            string labelStr = labels.Count > 0
                ? $"{{{string.Join(", ", labels.Select(kvp => $"{kvp.Key}=\"{kvp.Value}\""))}}}"
                : string.Empty;
            return $"{Name}{labelStr} {value.ToString(CultureInfo.InvariantCulture)}";
        }
    }
}
