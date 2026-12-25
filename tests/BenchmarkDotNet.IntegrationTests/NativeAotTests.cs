using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Detectors;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.IntegrationTests.Diagnosers;
using BenchmarkDotNet.IntegrationTests.Xunit;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Tests.XUnit;
using BenchmarkDotNet.Toolchains.NativeAot;

namespace BenchmarkDotNet.IntegrationTests
{
    public class NativeAotTests(ITestOutputHelper outputHelper) : BenchmarkTestExecutor(outputHelper)
    {
        private bool IsAvx2Supported()
        {
#if NET6_0_OR_GREATER
            return System.Runtime.Intrinsics.X86.Avx2.IsSupported;
#else
            return false;
#endif
        }

        private ManualConfig GetConfig()
        {
            // we test against latest version for current TFM to make sure we avoid issues like #1055
            var toolchain = CsProjNativeAotToolchain.From(NativeAotRuntime.GetCurrentVersion(),
                new NativeAotSettings { InstructionSet = IsAvx2Supported() ? "avx2" : "" });

            return ManualConfig.CreateEmpty()
                .AddJob(Job.Dry
                    .WithToolchain(toolchain)
                    .WithEnvironmentVariable(NativeAotBenchmark.EnvVarKey, IsAvx2Supported().ToString().ToLower()));
        }

        // BenchmarkDotNet itself is not trim or AOT safe, so publishing reports IL2104 and IL3053 for its assembly.
        private const bool AllowWarnings = true;

        [FactEnvSpecific("It's impossible to reliably detect the version of NativeAOT if the process is not a .NET Core or NativeAOT process", EnvRequirement.DotNetCoreOnly, EnvRequirement.NonGitHubDraftPR)]
        public void LatestNativeAotVersionIsSupported()
        {
            // TODO: Remove temporary workaround for `windows(arm64)`. See: https://github.com/dotnet/BenchmarkDotNet/issues/3329
            if (OsDetector.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
                return;

            try
            {
                CanExecute<NativeAotBenchmark>(GetConfig(), allowWarnings: AllowWarnings);
            }
            catch (MisconfiguredEnvironmentException e)
            {
                if (ContinuousIntegration.IsLocalRun())
                    Output.WriteLine(e.SkipMessage);
                else
                    throw;
            }
        }

        [FactEnvSpecific("It's impossible to reliably detect the version of NativeAOT if the process is not a .NET Core or NativeAOT process", EnvRequirement.DotNetCoreOnly, EnvRequirement.NonGitHubDraftPR)]
        public void NativeAotSupportsInProcessDiagnosers()
        {
            // TODO: Remove temporary workaround for `windows(arm64)`. See: https://github.com/dotnet/BenchmarkDotNet/issues/3329
            if (OsDetector.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
                return;

            try
            {
                var diagnoser = new MockInProcessDiagnoser1(BenchmarkDotNet.Diagnosers.RunMode.NoOverhead);
                var config = GetConfig().AddDiagnoser(diagnoser);

                try
                {
                    CanExecute<NativeAotBenchmark>(config, allowWarnings: AllowWarnings);
                }
                catch (MisconfiguredEnvironmentException e)
                {
                    if (ContinuousIntegration.IsLocalRun())
                    {
                        Output.WriteLine(e.SkipMessage);
                        return;
                    }

                    throw;
                }

                Assert.Equal([diagnoser.ExpectedResult], diagnoser.Results.Values);
                Assert.Equal([diagnoser.ExpectedResult], BaseMockInProcessDiagnoser.s_completedResults.Select(t => t.result));
            }
            finally
            {
                BaseMockInProcessDiagnoser.s_completedResults.Clear();
            }
        }
    }

    public class NativeAotBenchmark
    {
        internal const string EnvVarKey = "AVX2_IsSupported";

        [Benchmark]
        public void Check()
        {
            if (!Portability.RuntimeInformation.IsNativeAOT)
                throw new Exception("This is NOT NativeAOT");
#if NET6_0_OR_GREATER
            if (System.Runtime.Intrinsics.X86.Avx2.IsSupported != bool.Parse(Environment.GetEnvironmentVariable(EnvVarKey)!))
                throw new Exception("Unexpected Instruction Set");
#endif
        }
    }
}
