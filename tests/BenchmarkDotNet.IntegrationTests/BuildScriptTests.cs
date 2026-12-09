using BenchmarkDotNet.Tests.XUnit;
using BenchmarkDotNet.Toolchains.DotNetCli;
using System.Diagnostics;
using System.Text;

namespace BenchmarkDotNet.IntegrationTests;

public class BuildScriptTests
{
    [FactEnvSpecific("The script is run by cmd.exe", EnvRequirement.WindowsOnly)]
    public void BuildScriptPausesOnlyWhenStartedByItsFullPathAndKeepsTheExitCode()
    {
        // Not the temp folder, which can be an 8.3 short path that %~f0 might not match.
        var scriptDirectory = Path.Combine(Path.GetDirectoryName(typeof(BuildScriptTests).Assembly.Location)!, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scriptDirectory);

        try
        {
            var content = new StringBuilder().AppendLine("@cmd /c exit 3");
            DotNetCliBuilder.AppendKeepWindowOpen(content);
            var scriptPath = Path.Combine(scriptDirectory, "build.bat");
            File.WriteAllText(scriptPath, content.ToString());

            // An interactive cmd session runs the script by name, without its full path in %cmdcmdline%.
            var (exitCode, output) = RunCmd(scriptDirectory, "/c build.bat");
            Assert.Equal(3, exitCode);
            Assert.Equal("", output);

            // This is how Explorer starts a script that is double-clicked. Pause prints its prompt, and returns once stdin is closed.
            (exitCode, output) = RunCmd(scriptDirectory, $"/c \"\"{scriptPath}\" \"");
            Assert.Equal(3, exitCode);
            Assert.NotEqual("", output.Trim());
        }
        finally
        {
            Directory.Delete(scriptDirectory, recursive: true);
        }
    }

    private static (int exitCode, string output) RunCmd(string workingDirectory, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", arguments)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        })!;
        process.StandardInput.Close();

        bool exited = process.WaitForExit(30_000);
        if (!exited)
            process.Kill();

        Assert.True(exited, "The build script did not exit.");
        return (process.ExitCode, process.StandardOutput.ReadToEnd());
    }
}
