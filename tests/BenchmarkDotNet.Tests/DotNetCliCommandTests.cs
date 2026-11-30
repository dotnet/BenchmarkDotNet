using BenchmarkDotNet.Characteristics;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Parameters;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Tests.Mocks;
using BenchmarkDotNet.Toolchains;
using BenchmarkDotNet.Toolchains.CsProj;
using BenchmarkDotNet.Toolchains.DotNetCli;
using BenchmarkDotNet.Toolchains.NetCoreApp;

namespace BenchmarkDotNet.Tests;

public class DotNetCliCommandTests
{
    private const string ProjectFilePath = "gen.csproj";
    private const string TargetFrameworkMoniker = "net10.0";
    private static readonly ArtifactsPaths Artifacts = new(
        rootArtifactsFolderPath: "",
        buildArtifactsDirectoryPath: Path.Combine(Path.GetTempPath(), "bdn-command-tests", "1"),
        binariesDirectoryPath: Path.Combine(Path.GetTempPath(), "bdn-command-tests", "1", "b"),
        publishDirectoryPath: "",
        programCodePath: "",
        appConfigPath: "",
        nuGetConfigPath: "",
        projectFilePath: ProjectFilePath,
        buildScriptFilePath: "",
        executablePath: "",
        programName: "testProgram",
        packagesDirectoryName: "");

    [Fact]
    public void ArtifactsPathIsPassedToEveryCommandByDefault()
    {
        var buildPartition = CreateBuildPartition(Job.Dry);

        AssertTrueForAllCommands(buildPartition, command => command.Contains(OwnArtifactsPath, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/p:ArtifactsPath=")]
    [InlineData("/p:artifactsPath=")]
    [InlineData("-p:ArtifactsPath=")]
    [InlineData("/property:ArtifactsPath=")]
    [InlineData("-property:ArtifactsPath=")]
    [InlineData("--property:ArtifactsPath=")]
    public void ACustomArtifactsPathIsNotOverriddenByTheCommands(string switchWithName)
    {
        var buildPartition = CreateBuildPartition(Job.Dry.WithArguments([new MsBuildArgument(switchWithName + "/custom/artifacts")]));

        AssertTrueForAllCommands(buildPartition, command => !command.Contains(OwnArtifactsPath, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/p:DefineConstants=TEST1;TEST2")]
    [InlineData("/p:ArtifactsPathSuffix=/custom/artifacts")]
    [InlineData("/p:UseArtifactsOutput=true")]
    [InlineData("/p:MyPath=C:/custom/artifacts")]
    [InlineData("/p:ArtifactsPath")]
    public void AnArgumentThatDoesNotSetArtifactsPathLeavesTheCommandsAlone(string argument)
    {
        var buildPartition = CreateBuildPartition(Job.Dry.WithArguments([new MsBuildArgument(argument)]));

        AssertTrueForAllCommands(buildPartition, command => command.Contains(OwnArtifactsPath, StringComparison.Ordinal));
    }

    [Fact]
    public void TheLastOfSeveralCustomArtifactsPathsWins()
    {
        var buildPartition = CreateBuildPartition(Job.Dry.WithArguments([
            new MsBuildArgument("/p:ArtifactsPath=/first/artifacts"),
            new MsBuildArgument("/p:ArtifactsPath=/second/artifacts")
        ]));

        Assert.DoesNotContain(OwnArtifactsPath, DotNetCliCommand.GetBuildCommand(Artifacts, buildPartition, ProjectFilePath, TargetFrameworkMoniker), StringComparison.Ordinal);
    }

    [Fact]
    public void CustomArtifactsPathLetsTheJobKeepItsBuildsSoPartitionsAreNotBuiltConcurrently()
    {
        var builder = new CsProjBuilder(new NetCoreAppSettings { TargetFrameworkMoniker = TargetFrameworkMoniker });

        Assert.False(builder.GetSupportsConcurrency(CreateBuildPartition(Job.Dry.WithArguments([new MsBuildArgument("/p:ArtifactsPath=/custom/artifacts")]))));
        Assert.True(builder.GetSupportsConcurrency(CreateBuildPartition(Job.Dry)));
    }

    private static readonly string OwnArtifactsPath = Path.GetFullPath(Path.Combine(Artifacts.BuildArtifactsDirectoryPath, CsProjBuilder.ArtifactsFolderName));

    private static void AssertTrueForAllCommands(BuildPartition buildPartition, Func<string, bool> assertion)
    {
        Assert.True(assertion(DotNetCliCommand.GetRestoreCommand(Artifacts, buildPartition, ProjectFilePath)));
        Assert.True(assertion(DotNetCliCommand.GetBuildCommand(Artifacts, buildPartition, ProjectFilePath, TargetFrameworkMoniker)));
        Assert.True(assertion(DotNetCliCommand.GetPublishCommand(Artifacts, buildPartition, ProjectFilePath, TargetFrameworkMoniker)));
    }

    private static BuildPartition CreateBuildPartition(Job job)
    {
        var target = new Descriptor(MockFactory.MockType, MockFactory.MockMethodInfo);
        var config = ManualConfig.CreateEmpty().AddJob(job).CreateImmutableConfig();
        var benchmarkCase = BenchmarkCase.Create(target, job, ParameterInstances.Empty, config);
        return new BuildPartition([new BenchmarkBuildInfo(benchmarkCase, config, 0, new([]))], BenchmarkRunnerClean.DefaultResolver);
    }
}
