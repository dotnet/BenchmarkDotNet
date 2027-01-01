using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Exporters.OpenMetrics;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Parameters;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Tests.Helpers;
using BenchmarkDotNet.Tests.Infra;
using BenchmarkDotNet.Tests.Mocks;
using BenchmarkDotNet.Tests.Reports;
using BenchmarkDotNet.Toolchains.Results;
using System.Globalization;

namespace BenchmarkDotNet.Tests.Exporters
{
    [Collection("VerifyTests")]
    public class OpenMetricsExporterTests
    {
        [Fact]
        public async Task SingleBenchmark_ProducesHelpAndTypeOnce()
        {
            var summary = new Summary(
                "SingleBenchmarkSummary",
                [
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            new ParameterInstances([
                                new ParameterInstance(new ParameterDefinition("param1", isStatic: false, isArgument: true, typeof(string), 0), "value1", SummaryStyle.Default),
                            ]),
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 10, 1)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("label", "label"), 42.0)
                        ]),
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            new ParameterInstances([
                                new ParameterInstance(new ParameterDefinition("param1", isStatic: false, isArgument: true, typeof(string), 0), "value2", SummaryStyle.Default),
                            ]),
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 10, 1)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("label", "label"), 42.0)
                        ]),
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            new ParameterInstances([
                                new ParameterInstance(new ParameterDefinition("param1", isStatic: false, isArgument: true, typeof(string), 0), "value3", SummaryStyle.Default),
                            ]),
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 10, 1)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("label", "label"), 42.0)
                        ])
                ],
                HostEnvironmentInfo.GetCurrent(),
                "",
                "",
                TimeSpan.Zero,
                CultureInfo.InvariantCulture,
                [],
                []);

            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var settings = VerifyHelper.Create();
            await Verifier.Verify(logger.GetLog(), settings);
        }

        [Fact]
        public async Task ParametrizedBenchmarks_LabelExpansion()
        {
            var summary = new Summary(
                            "SingleBenchmarkSummary",
                            [
                                new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            new ParameterInstances([
                                new ParameterInstance(new ParameterDefinition("param1", isStatic: false, isArgument: true, typeof(string), 0), "value1", SummaryStyle.Default),
                                new ParameterInstance(new ParameterDefinition("param2", isStatic: false, isArgument: true, typeof(string), 0), "value1", SummaryStyle.Default),
                                new ParameterInstance(new ParameterDefinition("param3", isStatic: false, isArgument: true, typeof(string), 0), "value1", SummaryStyle.Default)
                            ]),
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 10, 1)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("label", "label"), 42.0)
                        ]),
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            new ParameterInstances([
                                new ParameterInstance(new ParameterDefinition("param1", isStatic: false, isArgument: true, typeof(string), 0), "value2", SummaryStyle.Default),
                                new ParameterInstance(new ParameterDefinition("param2", isStatic: false, isArgument: true, typeof(string), 0), "value2", SummaryStyle.Default),
                                new ParameterInstance(new ParameterDefinition("param3", isStatic: false, isArgument: true, typeof(string), 0), "value2", SummaryStyle.Default)                            ]),
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 10, 1)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("label", "label"), 42.0)
                        ]),
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            new ParameterInstances([
                                new ParameterInstance(new ParameterDefinition("param1", isStatic: false, isArgument: true, typeof(string), 0), "value3", SummaryStyle.Default),
                                new ParameterInstance(new ParameterDefinition("param2", isStatic: false, isArgument: true, typeof(string), 0), "value3", SummaryStyle.Default),
                                new ParameterInstance(new ParameterDefinition("param3", isStatic: false, isArgument: true, typeof(string), 0), "value3", SummaryStyle.Default)                            ]),
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 10, 1)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("label", "label"), 42.0)
                        ])
                            ],
                            HostEnvironmentInfo.GetCurrent(),
                            "",
                            "",
                            TimeSpan.Zero,
                            CultureInfo.InvariantCulture,
                            [],
                            []);
            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var settings = VerifyHelper.Create();
            await Verifier.Verify(logger.GetLog(), settings);
        }

        [Fact]
        public async Task MultipleJobs_AreDistinguishedByLabel()
        {
            var summary = CreateSummary(CreateReport(Job.Dry, 10), CreateReport(Job.ShortRun, 20));

            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var log = logger.GetLog();
            Assert.Contains("benchmark_execution_time_nanoseconds{benchmark_job=\"Dry\", method=\"Foo\", type=\"MockBenchmarkClass\"} 10", log);
            Assert.Contains("benchmark_execution_time_nanoseconds{benchmark_job=\"ShortRun\", method=\"Foo\", type=\"MockBenchmarkClass\"} 20", log);
        }

        [Fact]
        public async Task JobsWithTheSameId_AreDistinguishedByLabel()
        {
            var job80 = Job.ShortRun.WithRuntime(CoreRuntime.Core80);
            var job90 = Job.ShortRun.WithRuntime(CoreRuntime.Core90);
            var summary = CreateSummary(
                CreateReport(job80, 10),
                CreateReport(job90, 20),
                CreateReport(Job.Dry, 30));

            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var log = logger.GetLog();
            Assert.Contains($"benchmark_execution_time_nanoseconds{{benchmark_job=\"ShortRun-{JobIdGenerator.GenerateRandomId(job80)}\", method=\"Foo\", type=\"MockBenchmarkClass\"}} 10", log);
            Assert.Contains($"benchmark_execution_time_nanoseconds{{benchmark_job=\"ShortRun-{JobIdGenerator.GenerateRandomId(job90)}\", method=\"Foo\", type=\"MockBenchmarkClass\"}} 20", log);
            Assert.Contains("benchmark_execution_time_nanoseconds{benchmark_job=\"Dry\", method=\"Foo\", type=\"MockBenchmarkClass\"} 30", log);
        }

        [Fact]
        public async Task ParametersAndArguments_DoNotOverwriteBuiltInLabels()
        {
            var summary = CreateSummary(CreateReport(Job.Dry, 10,
                new ParameterInstance(new ParameterDefinition("Type", isStatic: false, isArgument: false, typeof(string), 0), "value1", SummaryStyle.Default),
                new ParameterInstance(new ParameterDefinition("type", isStatic: false, isArgument: true, typeof(string), 0), "value2", SummaryStyle.Default)));

            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            Assert.Contains(
                "benchmark_execution_time_nanoseconds{arg_type=\"value2\", benchmark_job=\"Dry\", method=\"Foo\", param_type=\"value1\", type=\"MockBenchmarkClass\"} 10",
                logger.GetLog());
        }

        [Fact]
        public async Task LabelsAreEscapedCorrectly()
        {
            var summary = new Summary(
                "",
                [
                    new BenchmarkReport(
                        true,
                        new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry.WithId("job \"with\" quotes"),
                            ParameterInstances.Empty,
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 10, 1)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("label_with_underscore", "label with underscore"), 42.0),
                            new(new FakeMetricDescriptor("label_with-dash", "label with dash"), 84.0),
                            new(new FakeMetricDescriptor("label with space", "label with space"), 126.0),
                            new(new FakeMetricDescriptor("label.with.dot", "label with dot"), 168.0),
                            new(new FakeMetricDescriptor("label with special chars !@#$%^&*()", "label with special chars !@#$%^&*()"), 210.0),
                            new(new FakeMetricDescriptor("label with special !@#$%^&*() chars", "label with special !@#$%^&*() chars"), 210.0),
                            new(new FakeMetricDescriptor("label with special !@#$%^&*()chars in the middle", "label with special !@#$%^&*()chars in the middle"), 210.0)
                        ])
                ],
                HostEnvironmentInfo.GetCurrent(),
                "",
                "",
                TimeSpan.Zero,
                CultureInfo.InvariantCulture,
                [],
                []);
            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var settings = VerifyHelper.Create();
            await Verifier.Verify(logger.GetLog(), settings);
        }

        [Fact]
        public async Task DecimalSeparator_UsesInvariantCulture()
        {
            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE"); // Uses comma as decimal separator

                var summary = new Summary(
                    "DecimalSeparatorTest",
                    [
                        new BenchmarkReport(
                            success: true,
                            benchmarkCase: new BenchmarkCase(
                                new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                                Job.Dry,
                                ParameterInstances.Empty,
                                ImmutableConfigBuilder.Create(new ManualConfig())),
                            null!,
                            [
                                new ExecuteResult([
                                    new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 1, 10.5)
                                ])
                            ],
                            [])
                    ],
                    HostEnvironmentInfo.GetCurrent(),
                    "",
                    "",
                    TimeSpan.Zero,
                    CultureInfo.InvariantCulture,
                    [],
                    []);

                var logger = new AccumulationLogger();

                await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

                var log = logger.GetLog();
                // Verify that the value uses a period, not a comma
                Assert.Contains("10.5", log);
                Assert.DoesNotContain("10,5", log);
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }

            return;
        }

        [Fact]
        public async Task MemoryDiagnoser_ExportsAllocatedBytesPerOperation()
        {
            var config = new ManualConfig().AddDiagnoser(MemoryDiagnoser.Default);
            var summary = new Summary(
                "MemoryDiagnoserSummary",
                [
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            ParameterInstances.Empty,
                            ImmutableConfigBuilder.Create(config)),
                        null!,
                        [
                            new ExecuteResult(
                                [
                                    new Measurement(0, IterationMode.Workload, IterationStage.Result, 4, 4, 40)
                                ],
                                GcStats.Parse("// GC: 1 2 3 65536 4"))
                        ],
                        [
                            new Metric(AllocatedMemoryMetricDescriptor.Instance, 16384),
                            new(new FakeMetricDescriptor("label", "label"), 42.0)
                        ])
                ],
                HostEnvironmentInfo.GetCurrent(),
                "",
                "",
                TimeSpan.Zero,
                CultureInfo.InvariantCulture,
                [],
                []);

            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var settings = VerifyHelper.Create();
            await Verifier.Verify(logger.GetLog(), settings);
        }

        [Fact]
        public async Task MemoryDiagnoser_WithoutAllocationData_ExportsAllocatedBytesAsNaN()
        {
            var config = new ManualConfig().AddDiagnoser(MemoryDiagnoser.Default);
            var summary = new Summary(
                "MemoryDiagnoserNoAllocationDataSummary",
                [
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            ParameterInstances.Empty,
                            ImmutableConfigBuilder.Create(config)),
                        null!,
                        [
                            new ExecuteResult(
                                [
                                    new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 1, 10)
                                ],
                                GcStats.Empty)
                        ],
                        [
                            new Metric(AllocatedMemoryMetricDescriptor.Instance, double.NaN)
                        ])
                ],
                HostEnvironmentInfo.GetCurrent(),
                "",
                "",
                TimeSpan.Zero,
                CultureInfo.InvariantCulture,
                [],
                []);

            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var log = logger.GetLog();
            Assert.Contains("# HELP benchmark_allocated_bytes Allocated managed memory per single benchmark operation.", log);
            Assert.Contains("benchmark_allocated_bytes{benchmark_job=\"Dry\", method=\"Foo\", type=\"MockBenchmarkClass\"} NaN", log);
        }

        [Fact]
        public async Task WithoutMemoryDiagnoser_CustomAllocatedBytesMetricIsNotSuppressed()
        {
            var summary = new Summary(
                "CustomAllocatedBytesMetricSummary",
                [
                    new BenchmarkReport(
                        success: true,
                        benchmarkCase: new BenchmarkCase(
                            new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                            Job.Dry,
                            ParameterInstances.Empty,
                            ImmutableConfigBuilder.Create(new ManualConfig())),
                        null!,
                        [
                            new ExecuteResult([
                                new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 1, 10)
                            ])
                        ],
                        [
                            new(new FakeMetricDescriptor("allocated_bytes", "allocated bytes"), 42.0)
                        ])
                ],
                HostEnvironmentInfo.GetCurrent(),
                "",
                "",
                TimeSpan.Zero,
                CultureInfo.InvariantCulture,
                [],
                []);

            var logger = new AccumulationLogger();

            await ((ExporterBase) OpenMetricsExporter.Default).ExportToLogAsync(summary, logger, CancellationToken.None);

            var log = logger.GetLog();
            Assert.Contains("# HELP benchmark_allocated_bytes Additional metric allocated_bytes", log);
            Assert.Contains("benchmark_allocated_bytes{benchmark_job=\"Dry\", method=\"Foo\", type=\"MockBenchmarkClass\"} 42", log);
        }

        private static Summary CreateSummary(params BenchmarkReport[] reports) =>
            new(
                "Summary",
                [.. reports],
                HostEnvironmentInfo.GetCurrent(),
                "",
                "",
                TimeSpan.Zero,
                CultureInfo.InvariantCulture,
                [],
                []);

        private static BenchmarkReport CreateReport(Job job, double nanoseconds, params ParameterInstance[] parameters) =>
            new(
                success: true,
                benchmarkCase: new BenchmarkCase(
                    new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo),
                    job,
                    new ParameterInstances(parameters),
                    ImmutableConfigBuilder.Create(new ManualConfig())),
                null!,
                [
                    new ExecuteResult([
                        new Measurement(0, IterationMode.Workload, IterationStage.Result, 1, 1, nanoseconds)
                    ])
                ],
                []);
    }
}
