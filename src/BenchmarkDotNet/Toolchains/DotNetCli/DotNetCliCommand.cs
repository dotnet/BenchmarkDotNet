using BenchmarkDotNet.Characteristics;
using BenchmarkDotNet.Extensions;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Portability;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.CsProj;
using BenchmarkDotNet.Toolchains.Results;
using JetBrains.Annotations;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace BenchmarkDotNet.Toolchains.DotNetCli
{
    public readonly record struct DotNetCliCommand
    {
        [PublicAPI] public required FileInfo? CliPath { get; init; }

        [PublicAPI] public required string FilePath { get; init; }

        [PublicAPI] public required string TargetFrameworkMoniker { get; init; }

        [PublicAPI] public required string? Arguments { get; init; }

        [PublicAPI] public required ArtifactsPaths ArtifactsPaths { get; init; }

        [PublicAPI] public required ILogger Logger { get; init; }

        [PublicAPI] public required BuildPartition BuildPartition { get; init; }

        [PublicAPI] public required IReadOnlyList<EnvironmentVariable> EnvironmentVariables { get; init; }

        [PublicAPI] public required TimeSpan Timeout { get; init; }

        [PublicAPI] public required bool LogOutput { get; init; }

        internal bool IsDllGatherer { get; init; }

        public DotNetCliCommand() { }

        // This constructor is used by CsProjBuilder to generate restore/build/publish arguments.
        [SetsRequiredMembers]
        internal DotNetCliCommand(BuildPartition buildPartition, ArtifactsPaths artifactsPaths, string filePath, string tfm, string? arguments = null)
        {
            ArtifactsPaths = artifactsPaths;
            BuildPartition = buildPartition;
            FilePath = filePath;
            TargetFrameworkMoniker = tfm;
            Arguments = arguments;

            // Use default values for the rest of the properties.
            CliPath = null;
            Logger = NullLogger.Instance;
            EnvironmentVariables = [];
            Timeout = TimeSpan.Zero;
            LogOutput = false;
        }
    }

    public static partial class DotNetCliCommandExtensions
    {
        // For publish, --no-dependencies only keeps restore from following project references, so it still builds them.
        internal const string PublishNoDependenciesArguments = "--no-dependencies /p:BuildProjectReferences=false";

        extension(DotNetCliCommand command)
        {
            public DotNetCliCommand WithArguments(string arguments)
                => command with { Arguments = arguments };

            public DotNetCliCommand WithCliPath(FileInfo? cliPath)
                => command with { CliPath = cliPath };

            [PublicAPI]
            public async Task<BuildResult> RestoreThenBuildAsync(CancellationToken cancellationToken = default)
            {
                command.LogEnvironmentVariables();

                // there is no way to tell dotnet restore which configuration to use (https://github.com/NuGet/Home/issues/5119)
                // so when users go with custom build configuration, we must perform full build
                // which will internally restore for the right configuration
                if (command.BuildPartition.IsCustomBuildConfiguration)
                    return await command.BuildCoreAsync(cancellationToken).ConfigureAwait(false);

                // On our CI, Integration tests take too much time, because each benchmark run rebuilds BenchmarkDotNet itself.
                // To reduce the total duration of the CI workflows, we build all the projects without dependencies
                bool noDependencies = command.BuildPartition.ForcedNoDependenciesForIntegrationTests;

                string? restoreArguments = noDependencies
                    ? "--no-dependencies"
                    : null;
                string restoreSuffix = noDependencies
                    ? "restore-no-deps"
                    : "restore";
                string buildArguments = noDependencies
                    ? "--no-restore --no-dependencies"
                    : "--no-restore";
                string buildSuffix = noDependencies
                    ? "build-no-restore-no-deps"
                    : "build-no-restore";

                var restoreCommand = command.GetRestoreCommand(restoreArguments, restoreSuffix);
                var restoreResult = await command.ExecuteAsync(restoreCommand, cancellationToken).ConfigureAwait(false);
                if (!restoreResult.IsBuildSuccess)
                    return restoreResult;

                return await command.ExecuteAsync(command.GetBuildCommand(buildArguments, buildSuffix), cancellationToken).ConfigureAwait(false);
            }

            [PublicAPI]
            public async Task<BuildResult> BuildAsync(CancellationToken cancellationToken = default)
            {
                command.LogEnvironmentVariables();
                return await command.BuildCoreAsync(cancellationToken).ConfigureAwait(false);
            }

            private async Task<BuildResult> BuildCoreAsync(CancellationToken cancellationToken)
            {
                var buildCommand = command.BuildPartition.ForcedNoDependenciesForIntegrationTests
                    ? command.GetBuildCommand("--no-dependencies", "build-no-deps")
                    : command.GetBuildCommand(binLogSuffix: "build");

                return await command.ExecuteAsync(buildCommand, cancellationToken).ConfigureAwait(false);
            }

            [PublicAPI]
            public async Task<BuildResult> PublishAsync(CancellationToken cancellationToken = default)
            {
                command.LogEnvironmentVariables();

                var publishCommand = command.BuildPartition.ForcedNoDependenciesForIntegrationTests
                    ? command.GetPublishCommand(PublishNoDependenciesArguments, "publish-no-deps")
                    : command.GetPublishCommand(binLogSuffix: "publish");

                return await command.ExecuteAsync(publishCommand, cancellationToken).ConfigureAwait(false);
            }

            internal string GetRestoreCommand(string? extraArguments = null, string? binLogSuffix = null)
            {
                var filePath = command.FilePath.ToRelativePath(command.ArtifactsPaths);
                var artifactsPaths = command.ArtifactsPaths;
                var buildPartition = command.BuildPartition;

                return new StringBuilder(256)
                    .AppendArgument("restore")
                    .AppendArgument(filePath.QuoteIfNeeded())
                    // restore doesn't support -f argument.
                    .AppendArgument(GetArtifactsPathArguments(artifactsPaths, buildPartition))
                    .AppendArgument(GetPackagesPathArgument(artifactsPaths))
                    .AppendArgument(GetCustomMsBuildArguments(buildPartition.RepresentativeBenchmarkCase, buildPartition.Resolver))
                    .AppendArgument(JoinArguments(command.Arguments, extraArguments))
                    .AppendArgument(GetMandatoryMsBuildSettings(buildPartition.BuildConfiguration))
                    .AppendArgument(GetMsBuildBinLogArgument(buildPartition, filePath, binLogSuffix, command.IsDllGatherer))
                    .ToString();
            }

            internal string GetBuildCommand(string? extraArguments = null, string? binLogSuffix = null)
            {
                var filePath = command.FilePath.ToRelativePath(command.ArtifactsPaths);
                var artifactsPaths = command.ArtifactsPaths;
                var buildPartition = command.BuildPartition;
                var tfm = command.TargetFrameworkMoniker;

                return new StringBuilder(256)
                    .AppendArgument("build")
                    .AppendArgument(filePath.QuoteIfNeeded())
                    .AppendArgument($"-f {tfm}")
                    .AppendArgument($"-c {buildPartition.BuildConfiguration}")
                    .AppendArgument(GetArtifactsPathArguments(artifactsPaths, buildPartition))
                    .AppendArgument(GetCustomMsBuildArguments(buildPartition.RepresentativeBenchmarkCase, buildPartition.Resolver))
                    .AppendArgument(JoinArguments(command.Arguments, extraArguments))
                    .AppendArgument(GetMandatoryMsBuildSettings(buildPartition.BuildConfiguration))
                    .AppendArgument(GetPackagesPathArgument(artifactsPaths))
                    .AppendArgument(GetMsBuildBinLogArgument(buildPartition, filePath, binLogSuffix, command.IsDllGatherer))
                    .ToString();
            }

            internal string GetPublishCommand(string? extraArguments = null, string? binLogSuffix = null)
            {
                var filePath = command.FilePath.ToRelativePath(command.ArtifactsPaths);
                var artifactsPaths = command.ArtifactsPaths;
                var buildPartition = command.BuildPartition;
                var tfm = command.TargetFrameworkMoniker;

                return new StringBuilder(256)
                    .AppendArgument("publish")
                    .AppendArgument(filePath.QuoteIfNeeded())
                    .AppendArgument($"-f {tfm}")
                    .AppendArgument($"-c {buildPartition.BuildConfiguration}")
                    .AppendArgument(GetArtifactsPathArguments(artifactsPaths, buildPartition))
                    .AppendArgument(GetCustomMsBuildArguments(buildPartition.RepresentativeBenchmarkCase, buildPartition.Resolver))
                    .AppendArgument(JoinArguments(command.Arguments, extraArguments))
                    .AppendArgument(GetMandatoryMsBuildSettings(buildPartition.BuildConfiguration))
                    .AppendArgument(GetPackagesPathArgument(artifactsPaths))
                    .AppendArgument(GetMsBuildBinLogArgument(buildPartition, filePath, binLogSuffix, command.IsDllGatherer))
                    .ToString();
            }

            private void LogEnvironmentVariables()
                => DotNetCliCommandExecutor.LogEnvVars(command.WithArguments(""));

            private async Task<BuildResult> ExecuteAsync(string commandArguments, CancellationToken cancellationToken)
            {
                var result = await DotNetCliCommandExecutor.ExecuteAsync(command.WithArguments(commandArguments), cancellationToken).ConfigureAwait(false);
                return result.ToBuildResult(command.ArtifactsPaths);
            }
        }

        // Every command gets the same restore location, because build and publish restore implicitly, and a location given to one
        // restore only (such as with --packages) would have them restore the project graph somewhere else than the build looks.
        private static string GetPackagesPathArgument(ArtifactsPaths artifactsPaths)
            => artifactsPaths.PackagesDirectoryName.IsBlank() ? "" : $"/p:RestorePackagesPath={artifactsPaths.PackagesDirectoryName.QuoteIfNeeded()}";

        private static string GetArtifactsPathArguments(ArtifactsPaths artifactsPaths, BuildPartition buildPartition)
        {
            // ArtifactsPath is a global property, so it relocates the referenced benchmark project's output too. Integration tests build without
            // dependencies and consume the output the test run already produced, so the reference would resolve to a path nothing ever wrote.
            if (buildPartition.ForcedNoDependenciesForIntegrationTests)
                return "";

            // Absolute normalized path, because a relative one is resolved against each project's own directory rather than the working directory.
            // A subdirectory, so that DefaultItemExcludes (which the SDK sets to $(ArtifactsPath)/**) doesn't cover project-level files like wwwroot/.
            var artifactsPath = Path.GetFullPath(Path.Combine(artifactsPaths.BuildArtifactsDirectoryPath, CsProjBuilder.ArtifactsFolderName));

            // Set as a property rather than --artifacts-path, which is a .NET 8 SDK argument: an older SDK errors on the argument but simply ignores
            // the property. Those partitions get no isolated intermediate output, which is why BenchmarkRunnerClean builds them one at a time.
            return $"/p:ArtifactsPath={artifactsPath.QuoteIfNeeded()}";
        }

        private static string GetMsBuildBinLogArgument(BuildPartition buildPartition, string projectPath, string? suffix, bool isDllGatherer)
        {
            if (!buildPartition.GenerateMSBuildBinLog || suffix.IsBlank())
                return string.Empty;

            var projectName = Path.GetFileNameWithoutExtension(projectPath);


            var extraName = isDllGatherer
                ? "gather-"
                : "";

            var fileName = $"{projectName}-{extraName}{suffix}.binlog".QuoteIfNeeded();
            return $"-bl:{fileName}";
        }

        private static string GetCustomMsBuildArguments(BenchmarkCase benchmarkCase, IResolver resolver)
        {
            if (!benchmarkCase.Job.HasValue(InfrastructureMode.ArgumentsCharacteristic))
                return "";

            var msBuildArguments = benchmarkCase.Job.ResolveValue(InfrastructureMode.ArgumentsCharacteristic, resolver)!.OfType<MsBuildArgument>();

            return string.Join(" ", msBuildArguments.Select(arg => arg.TextRepresentation));
        }

        private static string GetMandatoryMsBuildSettings(string buildConfiguration)
        {
            // we use these settings to make sure that MSBuild does the job and simply quits without spawning any long living processes
            // we want to avoid "file in use" and "zombie processes" issues
            const string NoMsBuildZombieProcesses = "--nodeReuse:false /p:UseSharedCompilation=false /p:Deterministic=true";
            const string EnforceOptimizations = "/p:Optimize=true";

            if (string.Equals(buildConfiguration, RuntimeInformation.DebugConfigurationName, StringComparison.OrdinalIgnoreCase))
            {
                return NoMsBuildZombieProcesses;
            }

            return $"{NoMsBuildZombieProcesses} {EnforceOptimizations}";
        }

        private static string ToRelativePath(this string path, ArtifactsPaths artifactsPaths)
        {
            var buildArtifactsDirectoryPath = $"{artifactsPaths.BuildArtifactsDirectoryPath}{Path.DirectorySeparatorChar}";
            if (path.StartsWith(buildArtifactsDirectoryPath, StringComparison.Ordinal))
                return path.Substring(buildArtifactsDirectoryPath.Length);

            return path;
        }

        private static string QuoteIfNeeded(this string commandArg)
        {
            ArgumentNullException.ThrowIfNull(commandArg);

            if (commandArg.Length == 0)
                return "\"\"";

            if (!commandArg.Any(char.IsWhiteSpace) && !commandArg.Contains('"'))
                return commandArg;

            var builder = new StringBuilder(commandArg.Length + 2);
            builder.Append('"');

            var backslashCount = 0;
            foreach (var c in commandArg)
            {
                switch (c)
                {
                    case '\\':
                        backslashCount++;
                        continue;
                    case '"':
                        builder.Append('\\', backslashCount * 2 + 1);
                        builder.Append('"');
                        break;
                    default:
                        builder.Append('\\', backslashCount);
                        builder.Append(c);
                        break;
                }

                backslashCount = 0;
            }

            builder.Append('\\', backslashCount * 2);
            builder.Append('"');

            return builder.ToString();
        }

        private static string JoinArguments(params string?[] arguments)
            => string.Join(" ", arguments.Where(argument => argument.IsNotBlank()));
    }
}
