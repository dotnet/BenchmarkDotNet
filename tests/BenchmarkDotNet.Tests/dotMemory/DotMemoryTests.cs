using System.Reflection;
using BenchmarkDotNet.Diagnostics.dotMemory;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Jobs;

#pragma warning disable SA1300 // SA1300: Element should begin with upper-case letter
namespace BenchmarkDotNet.Tests.dotMemory;
#pragma warning restore SA1300

public class DotMemoryTests
{
    [Fact]
    public void AllRuntimeMonikersAreKnown()
    {
        var diagnoser = new DotMemoryDiagnoser();
        foreach (var field in typeof(RuntimeMoniker).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var moniker = (string) field.GetValue(null)!;
            diagnoser.IsSupported(Runtime.Parse(moniker)); // Just check that it doesn't throw exceptions
        }
    }
}
