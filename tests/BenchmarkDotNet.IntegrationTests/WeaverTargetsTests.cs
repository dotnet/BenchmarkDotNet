using System.Diagnostics;
using BenchmarkDotNet.Toolchains.DotNetCli;
using Mono.Cecil;

namespace BenchmarkDotNet.IntegrationTests;

public class WeaverTargetsTests
{
    [Fact]
    public void AssemblyIsWovenWhenDirectoryBuildTargetsChangesIntermediateOutputPath()
    {
        var projectDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(projectDirectory);

        try
        {
            // The targets only look for the attribute by name, so the project does not have to reference BenchmarkDotNet.
            File.WriteAllText(Path.Combine(projectDirectory, "Benchmarks.cs"), """
                namespace BenchmarkDotNet.Attributes { public class BenchmarkAttribute : System.Attribute { } }
                public class Benchmarks { [BenchmarkDotNet.Attributes.Benchmark] public void Benchmark() { } }
                """);
            File.WriteAllText(Path.Combine(projectDirectory, "Benchmarks.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>netstandard2.0</TargetFramework>
                  </PropertyGroup>
                </Project>
                """);
            // The targets of NuGet packages are imported before the content of Directory.Build.targets too.
            File.WriteAllText(Path.Combine(projectDirectory, "Directory.Build.targets"), $"""
                <Project>
                  <Import Project="{GetWeaverTargetsPath()}" />
                  <PropertyGroup>
                    <IntermediateOutputPath>obj/redirected/</IntermediateOutputPath>
                  </PropertyGroup>
                </Project>
                """);

            var startInfo = DotNetCliCommandExecutor.BuildStartInfo(null, projectDirectory,
                "build -c Release -o out -nodeReuse:false -p:UseSharedCompilation=false", redirectStandardError: false);
            using var process = Process.Start(startInfo)!;
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output);

            using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(projectDirectory, "out", "Benchmarks.dll"));
            Assert.True(assembly.MainModule.GetType("Benchmarks").Methods.Single(method => method.Name == "Benchmark").NoInlining);
        }
        finally
        {
            Directory.Delete(projectDirectory, recursive: true);
        }
    }

    private static string GetWeaverTargetsPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(directory.FullName, "BenchmarkDotNet.slnx")))
            directory = directory.Parent!;

        return Path.Combine(directory.FullName, "src", "BenchmarkDotNet.Weaver", "buildTransitive", "netstandard2.0", "BenchmarkDotNet.Weaver.Source.targets");
    }
}
