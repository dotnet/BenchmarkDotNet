using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Mathematics;
using BenchmarkDotNet.Parameters;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Tests.Builders;
using BenchmarkDotNet.Tests.Mocks;
using BenchmarkDotNet.Toolchains;
using BenchmarkDotNet.Toolchains.Results;
using Perfolizer.Horology;
using Perfolizer.Mathematics.Common;
using System.Globalization;
using Measurement = BenchmarkDotNet.Reports.Measurement;

namespace BenchmarkDotNet.Tests.Columns
{
    public class StatisticColumnTests
    {
        [Theory]
        [InlineData(0.95)]
        [InlineData(0.99)]
        [InlineData(0.999)]
        public void ConfidenceIntervalColumnsMatchStatisticsConfidenceInterval(double confidenceLevel)
        {
            var level = new ConfidenceLevel(confidenceLevel);
            double[] values = Enumerable.Range(1, 30).Select(i => (double) i).ToArray();
            var summary = CreateSummary(values);
            var benchmarkCase = summary.BenchmarksCases[0];
            var expected = new Statistics(values).GetConfidenceInterval(level);

            var ciLower = (IStatisticColumn) StatisticColumn.CiLower(level);
            var ciUpper = (IStatisticColumn) StatisticColumn.CiUpper(level);
            var ciError = (IStatisticColumn) StatisticColumn.CiError(level);

            Assert.Equal(expected.Lower, Assert.Single(ciLower.GetAllValues(summary, summary.Style)), precision: 10);
            Assert.Equal(expected.Upper, Assert.Single(ciUpper.GetAllValues(summary, summary.Style)), precision: 10);
            Assert.Equal(expected.Margin, Assert.Single(ciError.GetAllValues(summary, summary.Style)), precision: 10);

            Assert.Equal(FormatExpected(summary, ciLower, expected.Lower), ciLower.GetValue(summary, benchmarkCase, summary.Style));
            Assert.Equal(FormatExpected(summary, ciUpper, expected.Upper), ciUpper.GetValue(summary, benchmarkCase, summary.Style));
            Assert.Equal(FormatExpected(summary, ciError, expected.Margin), ciError.GetValue(summary, benchmarkCase, summary.Style));
        }

        private static string FormatExpected(Summary summary, IStatisticColumn column, double value)
        {
            int precision = summary.DisplayPrecisionManager.GetPrecision(summary.Style, column);
            return $"{value.ToString("N" + precision, TestCultureInfo.Instance)} ns";
        }

        [Fact]
        public void CiErrorWithLargeStandardErrorIsPositiveAndMatchesErrorColumn()
        {
            // StandardError (~50,000 ns) >> N (15), which previously produced a negative margin (N - StdErr) / 2.
            double[] values = Enumerable.Range(0, 15).Select(i => 10_000_000.0 + (i % 2 == 0 ? -190_000.0 : 190_000.0)).ToArray();
            var summary = CreateSummary(values);
            var expected = new Statistics(values).GetConfidenceInterval(ConfidenceLevel.L999);

            var errorColumn = (IStatisticColumn) StatisticColumn.Error;
            var ciErrorColumn = (IStatisticColumn) StatisticColumn.CiError(ConfidenceLevel.L999);

            double errorValue = Assert.Single(errorColumn.GetAllValues(summary, summary.Style));
            double ciErrorValue = Assert.Single(ciErrorColumn.GetAllValues(summary, summary.Style));

            Assert.True(ciErrorValue > 0);
            Assert.Equal(expected.Margin, ciErrorValue, precision: 10);
            Assert.Equal(errorValue, ciErrorValue, precision: 10);
        }

        [Fact]
        public void ConfidenceIntervalErrorColumnAttributeUsesCorrectMargin()
        {
            double[] values = [1000.0, 2000.0, 3000.0, 4000.0, 5000.0];
            var summary = CreateSummary(values);
            var expected = new Statistics(values).GetConfidenceInterval(ConfidenceLevel.L99);

            var attribute = new ConfidenceIntervalErrorColumnAttribute(ConfidenceLevel.L99);
            var column = (IStatisticColumn) attribute.Config.GetColumnProviders().Single().GetColumns(summary).Single();

            Assert.Equal(expected.Margin, Assert.Single(column.GetAllValues(summary, summary.Style)), precision: 10);
        }

        [Fact]
        public void ConfidenceIntervalColumnsHandleZeroVariance()
        {
            double[] values = [100.0, 100.0, 100.0, 100.0, 100.0];
            var summary = CreateSummary(values);

            var ciLower = (IStatisticColumn) StatisticColumn.CiLower(ConfidenceLevel.L999);
            var ciUpper = (IStatisticColumn) StatisticColumn.CiUpper(ConfidenceLevel.L999);
            var ciError = (IStatisticColumn) StatisticColumn.CiError(ConfidenceLevel.L999);

            Assert.Equal(100.0, Assert.Single(ciLower.GetAllValues(summary, summary.Style)), precision: 10);
            Assert.Equal(100.0, Assert.Single(ciUpper.GetAllValues(summary, summary.Style)), precision: 10);
            Assert.Equal(0.0, Assert.Single(ciError.GetAllValues(summary, summary.Style)), precision: 10);
        }

        [Fact]
        public void ConfidenceIntervalColumnsReturnNaForSingleMeasurement()
        {
            double[] values = [100.0];
            var summary = CreateSummary(values);
            var benchmarkCase = summary.BenchmarksCases[0];

            var ciLower = (IStatisticColumn) StatisticColumn.CiLower(ConfidenceLevel.L999);
            var ciUpper = (IStatisticColumn) StatisticColumn.CiUpper(ConfidenceLevel.L999);
            var ciError = (IStatisticColumn) StatisticColumn.CiError(ConfidenceLevel.L999);

            Assert.Equal("NA", ciLower.GetValue(summary, benchmarkCase, summary.Style));
            Assert.Equal("NA", ciUpper.GetValue(summary, benchmarkCase, summary.Style));
            Assert.Equal("NA", ciError.GetValue(summary, benchmarkCase, summary.Style));
            Assert.Empty(ciLower.GetAllValues(summary, summary.Style));
            Assert.Empty(ciUpper.GetAllValues(summary, summary.Style));
            Assert.Empty(ciError.GetAllValues(summary, summary.Style));
        }

        private static Summary CreateSummary(double[] nanoseconds)
        {
            var summaryStyle = new SummaryStyle(TestCultureInfo.Instance, printUnitsInHeader: false, null, TimeUnit.Nanosecond, printUnitsInContent: true);
            var config = ManualConfig.CreateEmpty().WithSummaryStyle(summaryStyle);
            var benchmarkCase = new BenchmarkCase(
                new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                Job.Dry,
                ParameterInstances.Empty,
                ImmutableConfigBuilder.Create(config));

            var measurements = nanoseconds
                .Select((ns, index) => new Measurement(1, IterationMode.Workload, IterationStage.Result, index + 1, 1, ns))
                .ToList();
            var executeResult = new ExecuteResult(measurements, default);
            var report = new BenchmarkReport(true, benchmarkCase, BuildResult.Success(ArtifactsPaths.Empty), [executeResult], []);

            return new Summary(
                "MockSummary",
                [report],
                new HostEnvironmentInfoBuilder().WithoutDotNetSdkVersion().Build(),
                string.Empty,
                string.Empty,
                TimeSpan.Zero,
                CultureInfo.InvariantCulture,
                [],
                [],
                summaryStyle);
        }
    }
}
