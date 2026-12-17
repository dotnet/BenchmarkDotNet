#if !NETFRAMEWORK
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Tests.Loggers;
using BenchmarkDotNet.Toolchains;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using BenchmarkDotNet.Toolchains.NativeAot;
using BenchmarkDotNet.Detectors;
using BenchmarkDotNet.IntegrationTests.Xunit;
using BenchmarkDotNet.Tests.XUnit;
using System.Runtime.InteropServices;

namespace BenchmarkDotNet.IntegrationTests
{
    [Collection(Constants.FlakyTests)]
    public class ThreadingDiagnoserTests
    {
        private readonly ITestOutputHelper output;

        public ThreadingDiagnoserTests(ITestOutputHelper outputHelper) => output = outputHelper;

        public static IEnumerable<object[]> GetToolchains()
        {
            yield return new object[] { InProcessEmitToolchain.Default };

            if (ContinuousIntegration.IsGitHubDraftPR())
                yield break;

            yield return new object[] { Job.Default.GetToolchain() };

            // TODO: Remove temporary workaround for `windows(arm64)`. See: https://github.com/dotnet/BenchmarkDotNet/issues/3329
            if (!OsDetector.IsWindows() || RuntimeInformation.ProcessArchitecture != Architecture.Arm64)
            {
                // TODO: Remove temporary workaround for https://github.com/dotnet/runtime/issues/135603 / https://github.com/dotnet/BenchmarkDotNet/pull/3333#issuecomment-6953337732
                var cpuName = CpuDetector.Cpu!.ProcessorName!;
                if (!cpuName.Contains("AMD EPYC 9V74")
                 && !cpuName.Contains("Platinum 8370C")
                 && !cpuName.Contains("PLATINUM 8573C"))
                    yield return new object[] { TestDefaults.CsProjNativeAotToolchain };
            }
        }
        [TheoryEnvSpecific(EnvRequirement.NonGitHubDraftPR)]
        [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void CompletedWorkItemCountIsAccurate(IToolchain toolchain)
        {
            var config = CreateConfig(toolchain);

            var summary = BenchmarkRunner.Run<CompletedWorkItemCount>(config, cancellationToken: TestContext.Current.CancellationToken);
            try
            {
                summary.CheckPlatformLinkerIssues();
            }
            catch (MisconfiguredEnvironmentException e)
            {
                if (ContinuousIntegration.IsLocalRun())
                {
                    output.WriteLine(e.SkipMessage);
                    return;
                }
                throw;
            }

            AssertStats(summary, toolchain, new Dictionary<string, (string metricName, double expectedValue)>
            {
                { nameof(CompletedWorkItemCount.DoNothing), ("CompletedWorkItemCount", 0.0) },
                { nameof(CompletedWorkItemCount.CompleteOneWorkItem), ("CompletedWorkItemCount", 1.0) }
            });
        }

        public class CompletedWorkItemCount
        {
            [Benchmark]
            public void CompleteOneWorkItem()
            {
                ManualResetEvent done = new ManualResetEvent(false);
                ThreadPool.QueueUserWorkItem(m => (m as ManualResetEvent)!.Set(), done);
                done.WaitOne();
            }

            [Benchmark]
            public void DoNothing() { }
        }

        [TheoryEnvSpecific(EnvRequirement.NonGitHubDraftPR)]
        [MemberData(nameof(GetToolchains), DisableDiscoveryEnumeration = true)]
        public void LockContentionCountIsAccurate(IToolchain toolchain)
        {
            var config = CreateConfig(toolchain);

            var summary = BenchmarkRunner.Run<LockContentionCount>(config, cancellationToken: TestContext.Current.CancellationToken);
            try
            {
                summary.CheckPlatformLinkerIssues();
            }
            catch (MisconfiguredEnvironmentException e)
            {
                if (ContinuousIntegration.IsLocalRun())
                {
                    output.WriteLine(e.SkipMessage);
                    return;
                }
                throw;
            }

            AssertStats(summary, toolchain, new Dictionary<string, (string metricName, double expectedValue)>
            {
                { nameof(LockContentionCount.DoNothing), ("LockContentionCount", 0.0) },
                { nameof(LockContentionCount.RunIntoLockContention), ("LockContentionCount", 1.0) }
            });
        }

        public class LockContentionCount
        {
            private readonly object guard = new object();

            private ManualResetEvent lockTaken = default!;
            private ManualResetEvent failedToAcquire = default!;

            [Benchmark]
            public void DoNothing() { }

            [Benchmark]
            public void RunIntoLockContention()
            {
                lockTaken = new ManualResetEvent(false);
                failedToAcquire = new ManualResetEvent(false);

                Thread first = new Thread(FirstThread);
                Thread second = new Thread(SecondThread);

                first.Start();
                second.Start();

                second.Join();
                first.Join();
            }

            private void FirstThread()
            {
                Monitor.Enter(guard);
                lockTaken.Set();

                failedToAcquire.WaitOne();
                Monitor.Exit(guard);
            }

            private void SecondThread()
            {
                lockTaken.WaitOne();

                bool taken = Monitor.TryEnter(guard, TimeSpan.FromMilliseconds(10));

                if (taken)
                {
                    throw new InvalidOperationException("Impossible!");
                }

                failedToAcquire.Set();
            }
        }

        private IConfig CreateConfig(IToolchain toolchain)
            => ManualConfig.CreateEmpty()
                .AddJob(Job.ShortRun
                    .WithEvaluateOverhead(false) // no need to run idle for this test
                    .WithWarmupCount(0) // don't run warmup to save some time for our CI runs
                    .WithIterationCount(1) // single iteration is enough for us
                    .WithGcForce(false)
                    .WithToolchain(toolchain))
                .AddColumnProvider(DefaultColumnProviders.Instance)
                .AddDiagnoser(ThreadingDiagnoser.Default)
                .AddLogger(toolchain.IsInProcess
                    ? ConsoleLogger.Default
                    : new OutputLogger(output)); // we can't use OutputLogger for the InProcess toolchains because it allocates memory on the same thread

        private void AssertStats(Summary summary, IToolchain toolchain, Dictionary<string, (string metricName, double expectedValue)> assertions)
        {
            foreach (var assertion in assertions)
            {
                var selectedReport = summary.Reports.Single(report => report.BenchmarkCase.DisplayInfo.Contains(assertion.Key));

                var metric = selectedReport.Metrics.Single(m => m.Key == assertion.Value.metricName);

                // precision is set to 2 because CoreCLR might schedule some work item on it's own and hence affect the results..
                // precision = 3 is not enough (e.g., sometimes the actual value may be equal 1.0009765625 while the expected value is 1.0)
                int precision = 2;

                // On macos, there are some additional background operations (https://github.com/dotnet/BenchmarkDotNet/issues/3098)
                if (OsDetector.IsMacOS())
                    precision = 1;

                Assert.Equal(assertion.Value.expectedValue, metric.Value.Value, precision);
            }
        }
    }
}
#endif
