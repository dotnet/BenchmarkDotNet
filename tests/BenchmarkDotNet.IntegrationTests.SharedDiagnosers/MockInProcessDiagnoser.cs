using BenchmarkDotNet.Analysers;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Validators;

// Lives in the SharedDiagnosers project (not the main test project) so the in-process diagnoser handler is reachable
// when building benchmarks that live in their own projects (Mono, Wasm). The namespace is kept as-is so consumers
// don't need to change their usings.
namespace BenchmarkDotNet.IntegrationTests.Diagnosers;

public abstract class BaseMockInProcessDiagnoser(RunMode runMode) : IInProcessDiagnoser
{
    public static Queue<(RunMode runMode, int order, string result)> s_completedResults = new();

    public Dictionary<BenchmarkCase, string> Results { get; } = [];

    public RunMode RunMode { get; } = runMode;
    public string ExpectedResult => $"MockResult-{RunMode}";

    public IEnumerable<string> Ids => [GetType().Name];

    public IEnumerable<IExporter> Exporters => [];

    public IEnumerable<IAnalyser> Analysers => [];

    public void DisplayResults(ILogger logger) => logger.WriteLine($"{GetType().Name} results: [{string.Join(", ", Results.Values)}]");

    public RunMode GetRunMode(BenchmarkCase benchmarkCase) => RunMode;

    public ValueTask HandleAsync(HostSignal signal, DiagnoserActionParameters parameters, CancellationToken cancellationToken) => default;

    public IEnumerable<Metric> ProcessResults(DiagnoserResults results) => [];

    // Iterated here rather than through BenchmarkDotNet's AsyncEnumerable polyfill: that one is internal to
    // BenchmarkDotNet and compiled out of its .NET 10 asset, while this assembly is netstandard2.0 and would
    // bind the netstandard asset's copy - which a .NET 10 host then cannot load.
#pragma warning disable CS1998 // async method lacks await operators
    public async IAsyncEnumerable<ValidationError> ValidateAsync(ValidationParameters validationParameters)
    {
        yield break;
    }
#pragma warning restore CS1998

    InProcessDiagnoserHandlerData IInProcessDiagnoser.GetHandlerData(BenchmarkCase benchmarkCase)
        => RunMode == RunMode.None
            ? default
            : new(typeof(MockInProcessDiagnoserHandler), $"{GetSignal()} {ExpectedResult}");

    private BenchmarkSignal GetSignal() => RunMode switch
    {
        RunMode.NoOverhead => BenchmarkSignal.AfterActualRun,
        RunMode.ExtraIteration => BenchmarkSignal.AfterExtraIteration,
        RunMode.ExtraRun => BenchmarkSignal.AfterActualRun,
        _ => BenchmarkSignal.SeparateLogic,
    };

    public void DeserializeResults(BenchmarkCase benchmarkCase, string serializedResults)
    {
        var split = serializedResults.Split(' ');
        int order = int.Parse(split[0]);
        string result = split[1];
        Results.Add(benchmarkCase, result);
        s_completedResults.Enqueue((RunMode, order, result));
    }
}

public sealed class MockInProcessDiagnoserHandler : IInProcessDiagnoserHandler
{
    private static int s_order;

    private BenchmarkSignal _signal;
    private string _result = default!;

    public void Initialize(string? serializedConfig)
    {
        var split = serializedConfig!.Split(' ');
        _signal = (BenchmarkSignal) Enum.Parse(typeof(BenchmarkSignal), split[0]);
        _result = split[1];
    }

    public ValueTask HandleAsync(BenchmarkSignal signal, InProcessDiagnoserActionArgs args, CancellationToken cancellationToken)
    {
        if (signal == _signal)
        {
            _result = $"{Interlocked.Increment(ref s_order)} {_result}";
        }

        return default;
    }

    public string SerializeResults() => _result;
}

// Diagnosers are made unique per-type rather than per-instance, so we have to create separate types to test multiple.
public sealed class MockInProcessDiagnoser1(RunMode runMode) : BaseMockInProcessDiagnoser(runMode) { }

public sealed class MockInProcessDiagnoser2(RunMode runMode) : BaseMockInProcessDiagnoser(runMode) { }

public sealed class MockInProcessDiagnoser3(RunMode runMode) : BaseMockInProcessDiagnoser(runMode) { }
