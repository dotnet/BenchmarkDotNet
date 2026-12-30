using BenchmarkDotNet.Analysers;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Toolchains;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Order;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Tests.XUnit;
using BenchmarkDotNet.Validators;

namespace BenchmarkDotNet.Tests.Configs
{
    public class ImmutableConfigTests
    {
        [Fact]
        public void DuplicateJobsAreExcluded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddJob(new Job());
            mutable.AddJob(new Job());

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Single(final.GetJobs());
        }

        [Fact]
        public void DuplicateColumnProvidersAreExcluded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddColumnProvider(DefaultColumnProviders.Job);
            mutable.AddColumnProvider(DefaultColumnProviders.Job);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Same(DefaultColumnProviders.Job, final.GetColumnProviders().Single());
        }

        [Fact]
        public void DuplicateLoggersAreExcluded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddLogger(ConsoleLogger.Default);
            mutable.AddLogger(ConsoleLogger.Default);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Same(ConsoleLogger.Default, final.GetLoggers().Single());
        }

        [Fact]
        public void DuplicateHardwareCountersAreExcluded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddHardwareCounters(HardwareCounter.CacheMisses);
            mutable.AddHardwareCounters(HardwareCounter.CacheMisses);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Equal(HardwareCounter.CacheMisses, final.GetHardwareCounters().Single());
        }

        [Fact]
        public void NoSetHardwareCounterIsExcluded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddHardwareCounters(HardwareCounter.NotSet);
            mutable.AddHardwareCounters(HardwareCounter.CacheMisses);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Single(final.GetHardwareCounters());
            Assert.Equal(HardwareCounter.CacheMisses, final.GetHardwareCounters().Single());
        }

        [FactEnvSpecific(
            "We have hardware counters diagnosers only for Windows. This test is disabled for .NET Core because NativeAOT compiler goes crazy when some dependency has reference to TraceEvent...",
            EnvRequirement.FullFrameworkOnly)]
        public void WhenUserDefinesHardwareCountersWeChooseTheRightDiagnoser()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddHardwareCounters(HardwareCounter.CacheMisses);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Single(final.GetDiagnosers());
            Assert.Single(final.GetDiagnosers().OfType<IHardwareCountersDiagnoser>());
        }

        [FactEnvSpecific(
            "We have hardware counters diagnosers only for Windows. This test is disabled for .NET Core because NativeAOT compiler goes crazy when some dependency has reference to TraceEvent...",
            EnvRequirement.FullFrameworkOnly)]
        public void WhenUserDefinesHardwareCountersAndUsesDisassemblyDiagnoserWeAddInstructionPointerExporter()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddHardwareCounters(HardwareCounter.CacheMisses);
            mutable.AddDiagnoser(new DisassemblyDiagnoser(new DisassemblyDiagnoserConfig()));

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Single(final.GetDiagnosers().OfType<IHardwareCountersDiagnoser>());
            Assert.Single(final.GetDiagnosers().OfType<DisassemblyDiagnoser>());
            Assert.Single(final.GetExporters().OfType<InstructionPointerExporter>());
        }

        [Fact]
        public void DuplicateDiagnosersAreExcludedBasedOnType()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddDiagnoser(new DisassemblyDiagnoser(new DisassemblyDiagnoserConfig()));
            mutable.AddDiagnoser(new DisassemblyDiagnoser(new DisassemblyDiagnoserConfig()));

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Single(final.GetDiagnosers());
        }

        [Fact]
        public void DuplicateExportersAreExcluded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddExporter(MarkdownExporter.GitHub);
            mutable.AddExporter(MarkdownExporter.GitHub);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Same(MarkdownExporter.GitHub, final.GetExporters().Single());
        }

        [Fact]
        public void MultipleExportersOfSameTypeWithDifferentNamesAreAccepted()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddExporter(MarkdownExporter.GitHub);
            mutable.AddExporter(MarkdownExporter.Atlassian);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Equal(2, final.GetExporters().Count());
        }

        [Fact]
        public void DuplicateAnalyzersAreExcluded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddAnalyser(OutliersAnalyser.Default);
            mutable.AddAnalyser(OutliersAnalyser.Default);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Same(OutliersAnalyser.Default, final.GetAnalysers().Single());
        }

        [Fact]
        public void DuplicateValidatorsAreExcludedBasedOnTreatsWarningsAsErrorsProperty()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddValidator(JitOptimizationsValidator.DontFailOnError);
            mutable.AddValidator(JitOptimizationsValidator.FailOnError);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Same(JitOptimizationsValidator.FailOnError, final.GetValidators().OfType<JitOptimizationsValidator>().Single());
        }

        [Fact]
        public void BaseLineValidatorIsMandatory()
        {
            var fromEmpty = ImmutableConfigBuilder.Create(ManualConfig.CreateEmpty());

            Assert.Contains(BaselineValidator.FailOnError, fromEmpty.GetValidators());
        }

        [Fact]
        public void JitOptimizationsValidatorIsMandatoryByDefault()
        {
            var fromEmpty = ImmutableConfigBuilder.Create(ManualConfig.CreateEmpty());
            Assert.Contains(JitOptimizationsValidator.DontFailOnError, fromEmpty.GetValidators());

#if !DEBUG
            // DefaultConfig.Instance doesn't include JitOptimizationsValidator.FailOnError in the DEBUG mode
            var fromDefault = ImmutableConfigBuilder.Create(DefaultConfig.Instance);
            Assert.Contains(JitOptimizationsValidator.FailOnError, fromDefault.GetValidators());
#endif
        }

        [Fact]
        public void JitOptimizationsValidatorIsMandatoryCanBeDisabledOnDemand()
        {
            var disabled = ImmutableConfigBuilder.Create(ManualConfig.CreateEmpty().WithOptions(ConfigOptions.DisableOptimizationsValidator));

            Assert.DoesNotContain(JitOptimizationsValidator.FailOnError, disabled.GetValidators());
            Assert.DoesNotContain(JitOptimizationsValidator.DontFailOnError, disabled.GetValidators());

            var enabledThenDisabled = ImmutableConfigBuilder.Create(ManualConfig.CreateEmpty()
                .AddValidator(JitOptimizationsValidator.FailOnError) // we enable it first (to mimic few configs merge)
                .WithOptions(ConfigOptions.DisableOptimizationsValidator)); // then disable

            Assert.DoesNotContain(JitOptimizationsValidator.FailOnError, enabledThenDisabled.GetValidators());
            Assert.DoesNotContain(JitOptimizationsValidator.DontFailOnError, enabledThenDisabled.GetValidators());
        }

        [Fact] // See https://github.com/dotnet/BenchmarkDotNet/issues/172
        public void MissingExporterDependencyIsAddedWhenNeeded()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddExporter(TestExporter.Default);

            var exporters = ImmutableConfigBuilder.Create(mutable).GetExporters().ToArray();

            Assert.Equal(2, exporters.Length);
            Assert.Equal([TestExporterDependency.Default, TestExporter.Default], exporters);
        }

        [Fact]
        public void MissingDependencyIsNotAddedWhenItIsAlreadyPresent()
        {
            var mutable = ManualConfig.CreateEmpty();

            mutable.AddExporter(TestExporter.Default);
            mutable.AddExporter(TestExporterDependency.Default);

            var exporters = ImmutableConfigBuilder.Create(mutable).GetExporters().ToArray();

            Assert.Equal(2, exporters.Length);
            Assert.Equal([TestExporterDependency.Default, TestExporter.Default], exporters);
        }

        [Fact]
        public void WhenTwoConfigsAreAddedTheRegularJobsAreJustAdded()
        {
            var configWithClrJob = CreateConfigFromJobs(Job.Default.WithRuntime(ClrRuntime.Net462));
            var configWithCoreJob = CreateConfigFromJobs(Job.Default.WithRuntime(CoreRuntime.Core80));

            foreach (var added in AddLeftToTheRightAndRightToTheLef(configWithCoreJob, configWithClrJob))
            {
                var runnableJobs = added.GetJobs();

                Assert.Equal(2, runnableJobs.Count());
                Assert.Single(runnableJobs, job => job.GetRuntime() is ClrRuntime);
                Assert.Single(runnableJobs, job => job.GetRuntime() is CoreRuntime);
            }
        }

        [Fact]
        public void WhenTwoConfigsAreAddedTheMutatorJobsAreAppliedToAllOtherJobs()
        {
            const int warmupCount = 2;
            var configWithMutatorJob = CreateConfigFromJobs(Job.Default.WithWarmupCount(warmupCount).AsMutator());
            var configWithTwoStandardJobs = CreateConfigFromJobs(
                Job.Default.WithRuntime(ClrRuntime.Net472),
                Job.Default.WithRuntime(CoreRuntime.Core80));

            foreach (var added in AddLeftToTheRightAndRightToTheLef(configWithTwoStandardJobs, configWithMutatorJob))
            {
                var runnableJobs = added.GetJobs();

                Assert.Equal(2, runnableJobs.Count());
                Assert.All(runnableJobs, job => Assert.Equal(warmupCount, job.Run.WarmupCount));
                Assert.Single(runnableJobs, job => job.GetRuntime() is ClrRuntime);
                Assert.Single(runnableJobs, job => job.GetRuntime() is CoreRuntime);
            }
        }

        [Fact]
        public void WhenTwoConfigsAreAddedTheMutatorJobsAreAppliedToCustomDefaultJobIfPresent()
        {
            const int warmupCount = 2;
            const int iterationsCount = 10;

            var configWithCustomDefaultJob = CreateConfigFromJobs(Job.Default.WithIterationCount(iterationsCount).AsDefault());
            var configWithMutatorJob = CreateConfigFromJobs(Job.Default.WithWarmupCount(warmupCount).AsMutator());

            foreach (var added in AddLeftToTheRightAndRightToTheLef(configWithCustomDefaultJob, configWithMutatorJob))
            {
                var mergedJob = added.GetJobs().Single();
                Assert.Equal(warmupCount, mergedJob.Run.WarmupCount);
                Assert.Equal(iterationsCount, mergedJob.Run.IterationCount);
                Assert.False(mergedJob.Meta.IsMutator); // after the merge the "child" job becomes a standard job
            }
        }

        [Fact]
        public void WhenTwoConfigsAreAddedTheMutatorJobsAreAppliedToDefaultJobIfCustomDefaultJobIsNotPresent()
        {
            const int warmupCount = 2;
            var configWithMutatorJob = CreateConfigFromJobs(Job.Default.WithWarmupCount(warmupCount).AsMutator());

            foreach (var added in AddLeftToTheRightAndRightToTheLef(ManualConfig.CreateEmpty(), configWithMutatorJob))
            {
                var mergedJob = added.GetJobs().Single();
                Assert.Equal(warmupCount, mergedJob.Run.WarmupCount);
                Assert.False(mergedJob.Meta.IsDefault); // after the merge the "child" job becomes a standard job
                Assert.False(mergedJob.Meta.IsMutator); // after the merge the "child" job becomes a standard job
                Assert.Single(mergedJob.GetCharacteristicsWithValues(), changedCharacteristic => ReferenceEquals(changedCharacteristic, BenchmarkDotNet.Jobs.RunMode.WarmupCountCharacteristic));
            }
        }

        [Fact]
        public void WhenArtifactsPathIsNullDefaultValueShouldBeUsed()
        {
            var mutable = ManualConfig.CreateEmpty();
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Equal(final.ArtifactsPath, DefaultConfig.Instance.ArtifactsPath);
        }

        [Fact]
        public void WhenTitleIsNullItStaysNullSoTheDefaultIsUsedLater()
        {
            var mutable = ManualConfig.CreateEmpty();
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Null(final.Title);
        }

        [Fact]
        public void CustomTitleIsPreserved()
        {
            var mutable = ManualConfig.CreateEmpty().WithTitle("MyCustomTitle");
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Equal("MyCustomTitle", final.Title);
        }

        [Fact]
        public void WhenOrdererIsNullDefaultValueShouldBeUsed()
        {
            var mutable = ManualConfig.CreateEmpty();
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Equal(final.Orderer, DefaultOrderer.Instance);
        }

        [Fact]
        public void WhenSummaryStyleIsNullDefaultValueShouldBeUsed()
        {
            var mutable = ManualConfig.CreateEmpty();
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Equal(final.SummaryStyle, SummaryStyle.Default);
        }

        [Fact]
        public void WhenTimeoutIsNotSpecifiedTheDefaultValueIsUsed()
        {
            var mutable = ManualConfig.CreateEmpty();
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Equal(DefaultConfig.Instance.BuildTimeout, final.BuildTimeout);
        }

        [Fact]
        public void CustomTimeoutHasPrecedenceOverDefaultTimeout()
        {
            TimeSpan customTimeout = TimeSpan.FromSeconds(1);
            var mutable = ManualConfig.CreateEmpty().WithBuildTimeout(customTimeout);

            var final = ImmutableConfigBuilder.Create(mutable);

            Assert.Equal(customTimeout, final.BuildTimeout);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void WhenTwoCustomTimeoutsAreProvidedTheLongerOneIsUsed(bool direction)
        {
            var oneSecond = ManualConfig.CreateEmpty().WithBuildTimeout(TimeSpan.FromSeconds(1));
            var twoSeconds = ManualConfig.CreateEmpty().WithBuildTimeout(TimeSpan.FromSeconds(2));

            if (direction)
                oneSecond.Add(twoSeconds);
            else
                twoSeconds.Add(oneSecond);

            var final = ImmutableConfigBuilder.Create(direction ? oneSecond : twoSeconds);
            Assert.Equal(TimeSpan.FromSeconds(2), final.BuildTimeout);
        }

        [Theory]
        [InlineData(30, 120, 30)]
        [InlineData(120, 30, 30)]
        [InlineData(300, 120, 300)]
        [InlineData(120, 300, 300)]
        [InlineData(30, 60, 60)]
        [InlineData(60, 30, 60)]
        [InlineData(120, 120, 120)]
        public void CustomTimeoutHasPrecedenceOverDefaultInBothDirections(int leftSeconds, int rightSeconds, int expectedSeconds)
        {
            var left = ManualConfig.CreateEmpty().WithBuildTimeout(TimeSpan.FromSeconds(leftSeconds));
            var right = ManualConfig.CreateEmpty().WithBuildTimeout(TimeSpan.FromSeconds(rightSeconds));

            left.Add(right);

            var final = ImmutableConfigBuilder.Create(left);
            Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), final.BuildTimeout);
        }

        [Fact]
        public void UnionPreservesShorterCustomBuildTimeoutWhenMergedWithDefaultConfig()
        {
            TimeSpan customTimeout = TimeSpan.FromSeconds(30);
            var globalConfig = ManualConfig.CreateEmpty().WithBuildTimeout(customTimeout);
            var localAttributeConfig = ManualConfig.CreateEmpty();

            var union = ManualConfig.Union(globalConfig, localAttributeConfig);

            Assert.Equal(customTimeout, union.BuildTimeout);
        }

        [Fact]
        public void WhenWakeLockIsNotSpecifiedTheDefaultValueIsUsed()
        {
            var mutable = ManualConfig.CreateEmpty();
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Equal(DefaultConfig.Instance.WakeLock, final.WakeLock);
        }

        [Fact]
        public void CustomWakeLockHasPrecedenceOverDefaultWakeLock()
        {
            WakeLockType customWakeLock = WakeLockType.Display;
            var mutable = ManualConfig.CreateEmpty().WithWakeLock(customWakeLock);
            var final = ImmutableConfigBuilder.Create(mutable);
            Assert.Equal(customWakeLock, final.WakeLock);
        }

        [Theory]
        [InlineData(WakeLockType.None, WakeLockType.None, WakeLockType.None)]
        [InlineData(WakeLockType.System, WakeLockType.None, WakeLockType.None)]
        [InlineData(WakeLockType.Display, WakeLockType.None, WakeLockType.Display)]
        [InlineData(WakeLockType.None, WakeLockType.System, WakeLockType.None)]
        [InlineData(WakeLockType.System, WakeLockType.System, WakeLockType.System)]
        [InlineData(WakeLockType.Display, WakeLockType.System, WakeLockType.Display)]
        [InlineData(WakeLockType.None, WakeLockType.Display, WakeLockType.Display)]
        [InlineData(WakeLockType.System, WakeLockType.Display, WakeLockType.Display)]
        [InlineData(WakeLockType.Display, WakeLockType.Display, WakeLockType.Display)]
        public void WhenTwoCustomWakeLocksAreProvidedDisplayBeatsNoneBeatsDefault(
            WakeLockType left, WakeLockType right, WakeLockType expected)
        {
            var l = ManualConfig.CreateEmpty().WithWakeLock(left);
            var r = ManualConfig.CreateEmpty().WithWakeLock(right);

            l.Add(r);

            var final = ImmutableConfigBuilder.Create(l);
            Assert.Equal(expected, final.WakeLock);
        }

        private static ManualConfig CreateConfigFromJobs(params Job[] jobs)
        {
            var config = ManualConfig.CreateEmpty();

            config.AddJob(jobs);

            return config;
        }

        private static ImmutableConfig[] AddLeftToTheRightAndRightToTheLef(ManualConfig left, ManualConfig right)
        {
            var rightAddedToLeft = ManualConfig.Create(left);
            rightAddedToLeft.Add(right);

            var leftAddedToTheRight = ManualConfig.Create(right);
            leftAddedToTheRight.Add(left);

            return [rightAddedToLeft.CreateImmutableConfig(), leftAddedToTheRight.CreateImmutableConfig()];
        }

        public class TestExporter : IExporter, IExporterDependencies
        {
            public static readonly TestExporter Default = new TestExporter();

            public IEnumerable<IExporter> Dependencies
            {
                get { yield return TestExporterDependency.Default; }
            }

            public string Name => nameof(TestExporter);
            public ValueTask ExportAsync(Summary summary, ILogger logger, CancellationToken cancellationToken) => new();
        }

        public class TestExporterDependency : IExporter
        {
            public static readonly TestExporterDependency Default = new TestExporterDependency();

            public string Name => nameof(TestExporterDependency);
            public ValueTask ExportAsync(Summary summary, ILogger logger, CancellationToken cancellationToken) => new();
        }

        [Fact]
        public void GenerateWarningWhenExporterDependencyAlreadyExistInConfig()
        {
            System.Globalization.CultureInfo? currentCulture = default;
            System.Globalization.CultureInfo? currentUICulture = default;
            {
                var ct = System.Threading.Thread.CurrentThread;
                currentCulture = ct.CurrentCulture;
                currentUICulture = ct.CurrentUICulture;
                ct.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
                ct.CurrentUICulture = System.Globalization.CultureInfo.InvariantCulture;
            }
            try
            {
                var mutable = ManualConfig.CreateEmpty();
                mutable.AddExporter(new BenchmarkDotNet.Exporters.Csv.CsvMeasurementsExporter(BenchmarkDotNet.Exporters.Csv.CsvSeparator.Comma));
                mutable.AddExporter(RPlotExporter.Default);

                var final = ImmutableConfigBuilder.Create(mutable);

                Assert.Single(final.ConfigAnalysisConclusion);
            }
            finally
            {
                var ct = System.Threading.Thread.CurrentThread;
                ct.CurrentCulture = currentCulture;
                ct.CurrentUICulture = currentUICulture;

            }

        }
    }
}
