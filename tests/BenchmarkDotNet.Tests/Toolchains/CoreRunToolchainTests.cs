using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Detectors;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.CoreRun;
using BenchmarkDotNet.Validators;

namespace BenchmarkDotNet.Tests.Toolchains
{
    [CollectionDefinition(nameof(CoreRunToolchainTests), DisableParallelization = true)]
    public class CoreRunToolchainTestsCollection { }

    // The validator reads CORE_ROOT and CORE_LIBRARIES from the process too, so they're cleared for these tests.
    [Collection(nameof(CoreRunToolchainTests))]
    public class CoreRunToolchainTests : IDisposable
    {
        private static readonly string[] Variables = ["CORE_ROOT", "CORE_LIBRARIES"];

        private readonly DirectoryInfo directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "BDN_CoreRunToolchainTests_" + Guid.NewGuid()));
        private readonly Dictionary<string, string?> saved = Variables.ToDictionary(v => v, Environment.GetEnvironmentVariable);

        public CoreRunToolchainTests()
        {
            foreach (var variable in Variables)
                Environment.SetEnvironmentVariable(variable, null);
        }

        public void Dispose()
        {
            foreach (var (variable, value) in saved)
                Environment.SetEnvironmentVariable(variable, value);
            directory.Delete(recursive: true);
        }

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

        [Theory]
        [InlineData("CORE_ROOT")]
        [InlineData("CORE_LIBRARIES")]
        public async Task CoreRunWithLibrariesFromProcessEnvironmentIsAccepted(string variable)
        {
            Environment.SetEnvironmentVariable(variable, directory.FullName);

            Assert.Empty(await ValidateAsync(Job.Dry));
        }

        [Fact]
        public async Task BlankJobVariableDoesNotCount()
        {
            var job = Job.Dry.WithEnvironmentVariable("CORE_ROOT", "");

            Assert.Single(await ValidateAsync(job));
        }

        [Fact]
        public async Task JobVariableNameCaseMatchesTheOs()
        {
            var job = Job.Dry.WithEnvironmentVariable("Core_Root", directory.FullName);

            var errors = await ValidateAsync(job);

            if (OsDetector.IsWindows())
                Assert.Empty(errors);
            else
                Assert.Single(errors);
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
