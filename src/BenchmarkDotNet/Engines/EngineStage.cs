using System.Runtime.CompilerServices;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Reports;

namespace BenchmarkDotNet.Engines
{
    internal abstract class EngineStage(IterationStage stage, IterationMode mode, EngineParameters parameters) : IDisposable
    {
        internal readonly IterationStage Stage = stage;
        internal readonly IterationMode Mode = mode;
        protected readonly EngineParameters parameters = parameters;
        protected int iterationIndex;

        internal abstract List<Measurement> GetMeasurementList();

        internal abstract bool GetShouldRunIteration(List<Measurement> measurements, out IterationData iterationData);

        public virtual void Dispose() { }

        [MethodImpl(MethodImplOptions.NoInlining)]
        // skipJitDelays is used by EnumerateStagesTests to skip waiting when it's only testing the stage logic, not real JIT compilation.
        // Real JIT compilation is tested in JitListenerTests.
        internal static IEnumerable<EngineStage> EnumerateStages(EngineParameters parameters, bool skipJitDelays = false)
        {
            var strategy = parameters.TargetJob.ResolveValue(RunMode.RunStrategyCharacteristic, parameters.Resolver);
            var invokeCount = parameters.TargetJob.ResolveValue(RunMode.InvocationCountCharacteristic, parameters.Resolver, 1);
            var unrollFactor = parameters.TargetJob.ResolveValue(RunMode.UnrollFactorCharacteristic, parameters.Resolver);

            if (strategy != RunStrategy.ColdStart)
            {
                if (strategy != RunStrategy.Monitoring)
                {
                    // If InvocationCount is specified, pilot stage should be skipped
                    bool skipPilotStage = parameters.TargetJob.HasValue(RunMode.InvocationCountCharacteristic);
                    bool evaluateOverhead = parameters.TargetJob.ResolveValue(AccuracyMode.EvaluateOverheadCharacteristic, parameters.Resolver);
                    int minInvokeCount = parameters.TargetJob.ResolveValue(AccuracyMode.MinInvokeCountCharacteristic, parameters.Resolver);

                    // AOT technically doesn't have a JIT, but we run jit stage regardless because of static constructors. #2004
                    var jitStage = new EngineJitStage(evaluateOverhead, parameters, skipJitDelays);
                    yield return jitStage;

                    bool hasUnrollFactor = parameters.TargetJob.HasValue(RunMode.UnrollFactorCharacteristic);
                    if (!hasUnrollFactor && !skipPilotStage)
                    {
                        // Initial pilot stage adjusts unrollFactor from a single invocation.
                        var pilotStage = new EnginePilotStageInitial(invokeCount, unrollFactor, minInvokeCount, parameters);
                        // If the jit invocation was too time consuming, just correct the values without running another invocation.
                        if (jitStage.didStopEarly)
                        {
                            pilotStage.CorrectValues(jitStage.lastMeasurement);
                        }
                        else
                        {
                            yield return pilotStage;
                        }

                        invokeCount = pilotStage.invokeCount;
                        unrollFactor = pilotStage.unrollFactor;
                        minInvokeCount = pilotStage.minInvokeCount;
                        evaluateOverhead &= pilotStage.evaluateOverhead;
                        skipPilotStage = !pilotStage.needsFurtherPilot;
                    }

                    if (!skipPilotStage)
                    {
                        var pilotStage = EnginePilotStage.GetStage(invokeCount, unrollFactor, minInvokeCount, parameters);
                        yield return pilotStage;

                        invokeCount = pilotStage.invokeCount;
                    }

                    if (evaluateOverhead)
                    {
                        yield return EngineWarmupStage.GetOverhead(invokeCount, unrollFactor, parameters);
                        yield return EngineActualStage.GetOverhead(invokeCount, unrollFactor, parameters);
                    }
                }

                yield return EngineWarmupStage.GetWorkload(strategy, invokeCount, unrollFactor, parameters);

                // TODO: restart pilot/warmup stages if some heuristic determines it's necessary (#2787, #1210).
            }

            yield return EngineActualStage.GetWorkload(strategy, invokeCount, unrollFactor, parameters);
        }
    }
}
