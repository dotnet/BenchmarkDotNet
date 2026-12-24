using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Tests.Helpers;
using BenchmarkDotNet.Tests.Mocks;
using Perfolizer.Horology;
using System.Globalization;

namespace BenchmarkDotNet.Tests.Reports
{
    public class ColumnTests
    {
        private readonly ITestOutputHelper output;

        public ColumnTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        [Fact]
        public void UniqueIdTest()
        {
            var config = ManualConfig.Create(DefaultConfig.Instance)
                .AddColumn(StatisticColumn.Mean)
                .AddColumn(StatisticColumn.Mean)
                .AddColumn(StatisticColumn.StdDev)
                .AddColumn(StatisticColumn.Mean)
                .AddColumn(StatisticColumn.Mean)
                .AddColumn(StatisticColumn.P67);

            var summary = CreateSummary(config);
            var columns = summary.GetColumns();
            Assert.Equal(1, columns.Count(c => c.Id == StatisticColumn.Mean.Id));
            Assert.Equal(1, columns.Count(c => c.Id == StatisticColumn.StdDev.Id));
            Assert.Equal(1, columns.Count(c => c.Id == StatisticColumn.P67.Id));
        }

        [Fact]
        public void P99_9ColumnTest()
        {
            var column = StatisticColumn.P99_9;
            var config = ManualConfig.Create(DefaultConfig.Instance)
                .AddColumn(column)
                .AddColumn(column);

            var summary = CreateSummary(config);

            Assert.Equal("P99.9", column.ColumnName);
            Assert.Equal("StatisticColumn.P99.9", column.Id);
            Assert.Equal("Percentile 99.9", column.Legend);
            Assert.Equal(UnitType.Time, column.UnitType);
            Assert.Equal(1, summary.GetColumns().Count(c => c.Id == column.Id));
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("tr-TR")]
        public void P99_9ColumnValueTest(string cultureName)
        {
            var culture = new CultureInfo(cultureName);
            var summary = MockFactory.CreateSummary(MockFactory.MockType);
            var column = StatisticColumn.P99_9;
            var style = new SummaryStyle(
                culture,
                printUnitsInHeader: false,
                sizeUnit: null,
                timeUnit: TimeUnit.Nanosecond,
                printUnitsInContent: false);

            var values = ((IStatisticColumn) column).GetAllValues(summary, style);

            Assert.Equal(2, values.Count);
            var orderedValues = values.OrderBy(value => value).ToArray();

            Assert.Equal(128.971, orderedValues[0], 6);
            Assert.Equal(228.971, orderedValues[1], 6);

            var formattedValues = summary.BenchmarksCases
                .Select(benchmark => column.GetValue(summary, benchmark, style))
                .Select(value => double.Parse(value, culture))
                .OrderBy(value => value)
                .ToArray();

            Assert.Equal(2, formattedValues.Length);
            Assert.InRange(formattedValues[0], 128.471, 129.471);
            Assert.InRange(formattedValues[1], 228.471, 229.471);

            Assert.Equal("P99.9", column.ColumnName);
            Assert.Equal("Percentile 99.9", column.Legend);
        }

        private Summary CreateSummary(IConfig config)
        {
            var logger = new AccumulationLogger();
            var summary = MockFactory.CreateSummary(config);
            ((ExporterBase) MarkdownExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None).AsTask().GetAwaiter().GetResult();
            output.WriteLine(logger.GetLog());
            return summary;
        }
    }
}
