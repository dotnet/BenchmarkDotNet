using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using BenchmarkDotNet.Analysers;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Portability;
using BenchmarkDotNet.Reports;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Validators;
using JetBrains.Annotations;

namespace BenchmarkDotNet.Diagnosers
{
    public class ExceptionDiagnoser(ExceptionDiagnoserConfig config) : IInProcessDiagnoser
    {
        public static readonly ExceptionDiagnoser Default = new(new ExceptionDiagnoserConfig(displayExceptionsIfZeroValue: true));

        private readonly Dictionary<BenchmarkCase, long> results = [];

        public ExceptionDiagnoserConfig Config { get; } = config;

        public IEnumerable<string> Ids => [nameof(ExceptionDiagnoser)];

        public IEnumerable<IExporter> Exporters => [];

        public IEnumerable<IAnalyser> Analysers => [];

        public void DisplayResults(ILogger logger) { }

        public RunMode GetRunMode(BenchmarkCase benchmarkCase) => RunMode.ExtraIteration;

        [MethodImpl(CodeGenHelper.AggressiveOptimizationOption)]
        public ValueTask HandleAsync(HostSignal signal, DiagnoserActionParameters parameters, CancellationToken cancellationToken) => default;

        public IEnumerable<Metric> ProcessResults(DiagnoserResults results)
        {
            if (this.results.TryGetValue(results.BenchmarkCase, out var exceptionsCount))
            {
                double totalOperations = results.Measurements.First(m => m.IterationStage == IterationStage.Extra).Operations;
                yield return new Metric(new ExceptionsFrequencyMetricDescriptor(Config), exceptionsCount / totalOperations);
            }
        }

        public IAsyncEnumerable<ValidationError> ValidateAsync(ValidationParameters validationParameters) => AsyncEnumerable.Empty<ValidationError>();

        void IInProcessDiagnoser.DeserializeResults(BenchmarkCase benchmarkCase, string serializedResults)
            => results.Add(benchmarkCase, long.Parse(serializedResults));

        InProcessDiagnoserHandlerData IInProcessDiagnoser.GetHandlerData(BenchmarkCase benchmarkCase)
            => new(typeof(ExceptionDiagnoserInProcessHandler), null);

        internal class ExceptionsFrequencyMetricDescriptor(ExceptionDiagnoserConfig config) : IMetricDescriptor
        {
            public string Id => "ExceptionFrequency";
            public string DisplayName => Column.Exceptions;
            public string Legend => "Exceptions thrown per single operation";
            public string NumberFormat => "#0.0000";
            public UnitType UnitType => UnitType.Dimensionless;
            public string Unit => "Count";
            public bool TheGreaterTheBetter => false;
            public int PriorityInCategory => 0;

            public bool GetIsAvailable(Metric metric)
                => config?.DisplayExceptionsIfZeroValue == true || metric.Value > 0;
        }
    }

    [UsedImplicitly]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public sealed class ExceptionDiagnoserInProcessHandler : IInProcessDiagnoserHandler
    {
        private long exceptionsCount;

        [MethodImpl(CodeGenHelper.AggressiveOptimizationOption)]
        ValueTask IInProcessDiagnoserHandler.HandleAsync(BenchmarkSignal signal, InProcessDiagnoserActionArgs args, CancellationToken cancellationToken)
        {
            switch (signal)
            {
                case BenchmarkSignal.BeforeExtraIteration:
                    AppDomain.CurrentDomain.FirstChanceException += OnFirstChanceException;
                    break;
                case BenchmarkSignal.AfterExtraIteration:
                    AppDomain.CurrentDomain.FirstChanceException -= OnFirstChanceException;
                    break;
            }

            return default;
        }

        void IInProcessDiagnoserHandler.Initialize(string? serializedConfig) { }

        string IInProcessDiagnoserHandler.SerializeResults()
            => exceptionsCount.ToString();

        [MethodImpl(CodeGenHelper.AggressiveOptimizationOption)]
        private void OnFirstChanceException(object? sender, FirstChanceExceptionEventArgs e)
        {
            Interlocked.Increment(ref exceptionsCount);
        }
    }
}
