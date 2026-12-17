using BenchmarkDotNet.Configs;

#pragma warning disable SA1300 // Element should begin with upper-case letter
namespace BenchmarkDotNet.Diagnostics.dotMemory;
#pragma warning restore SA1300

[AttributeUsage(AttributeTargets.Class)]
public class DotMemoryDiagnoserAttribute : Attribute, IConfigSource
{
    public IConfig Config { get; }

    public DotMemoryDiagnoserAttribute()
    {
        var diagnoser = new DotMemoryDiagnoser();
        Config = ManualConfig.CreateEmpty().AddDiagnoser(diagnoser);
    }

    public DotMemoryDiagnoserAttribute(bool profileSingleIteration, Uri? nugetUrl = null, string? downloadTo = null)
    {
        var diagnoser = new DotMemoryDiagnoser(nugetUrl, downloadTo, profileSingleIteration);
        Config = ManualConfig.CreateEmpty().AddDiagnoser(diagnoser);
    }

    public DotMemoryDiagnoserAttribute(Uri? nugetUrl, string? downloadTo = null)
    {
        var diagnoser = new DotMemoryDiagnoser(nugetUrl, downloadTo);
        Config = ManualConfig.CreateEmpty().AddDiagnoser(diagnoser);
    }
}
