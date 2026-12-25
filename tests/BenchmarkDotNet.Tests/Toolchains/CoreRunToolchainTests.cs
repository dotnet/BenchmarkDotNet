using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.CoreRun;
using BenchmarkDotNet.Validators;

namespace BenchmarkDotNet.Tests.Toolchains
{
    public class CoreRunToolchainTests : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BDN_CoreRunToolchainTests_" + Guid.NewGuid()));

        public void Dispose() => directory.Delete(recursive: true);

        [Fact]
        public async Task CoreRunWithoutLibrariesIsRejected()
        {
            var errors = await ValidateAsync(Job.Dry);

            var error = Assert.Single(errors);
            Assert.True(error.IsCritical);
            Assert.Contains("System.Runtime.dll", error.Message);
            Assert.Contains("testhost", error.Message);
        }

        [Fact]
        public async Task CoreRunNextToLibrariesIsAccepted()
        {
            File.WriteAllText(Path.Combine(directory.FullName, "System.Runtime.dll"), "");

            Assert.Empty(await ValidateAsync(Job.Dry));
        }

        [Theory]
        [InlineData("CORE_ROOT")]
        [InlineData("CORE_LIBRARIES")]
        public async Task CoreRunWithLibrariesFromEnvironmentIsAccepted(string variable)
        {
            var job = Job.Dry.WithEnvironmentVariable(variable, directory.FullName);

            Assert.Empty(await ValidateAsync(job));
        }

        private async Task<ValidationError[]> ValidateAsync(Job job)
        {
            var coreRun = new FileInfo(Path.Combine(directory.FullName, "corerun"));
            File.WriteAllText(coreRun.FullName, "");
            var toolchain = CoreRunToolchain.From(new CoreRunSettings
            {
                SourceCoreRun = coreRun,
                CreateCopy = false,
                TargetFrameworkMoniker = "net11.0"
            });
            var config = ManualConfig.CreateEmpty().AddJob(job.WithToolchain(toolchain));
            var benchmarkCase = BenchmarkConverter.TypeToBenchmarks(typeof(Benchmarks), config).BenchmarksCases.Single();

            return await toolchain.ValidateAsync(benchmarkCase, BenchmarkRunnerClean.DefaultResolver).ToArrayAsync();
        }

        public class Benchmarks
        {
            [Benchmark] public void Benchmark() { }
        }
    }
}
