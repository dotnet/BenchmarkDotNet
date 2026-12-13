using System.Diagnostics;
using System.Reflection;
using BenchmarkDotNet.Detectors;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Extensions;
using BenchmarkDotNet.Helpers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Toolchains.Parameters;
using BenchmarkDotNet.Toolchains.Results;

namespace BenchmarkDotNet.Toolchains.InProcess.NoEmit
{
    internal class InProcessNoEmitExecutor(bool executeOnSeparateThread, IBenchmarkActionFactory? benchmarkActionFactory) : IExecutor
    {
        public async ValueTask<ExecuteResult> ExecuteAsync(ExecuteParameters executeParameters, CancellationToken cancellationToken)
        {
            var host = new InProcessHost(executeParameters.BenchmarkCase, executeParameters.BenchmarkId, null, executeParameters.Logger, executeParameters.Diagnoser, cancellationToken);

            int exitCode = -1;
            if (executeOnSeparateThread)
            {
                var taskCompletionSource = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                Thread runThread;
                // Ensure the new thread is started with a fresh execution context.
                using (ExecutionContextHelper.SuppressFlow())
                {
                    runThread = new Thread(() =>
                    {
                        // The engine yields immediately, so we need to set the synchronization context to ensure the benchmarks are executed on this dedicated thread, and not on a ThreadPool thread.
                        using var context = BenchmarkSynchronizationContext.CreateAndSetCurrent();
                        try
                        {
                            var executeTask = ExecuteCore(host, executeParameters, benchmarkActionFactory);
                            taskCompletionSource.SetResult(context.ExecuteUntilComplete(executeTask));
                        }
                        catch (Exception ex)
                        {
                            taskCompletionSource.SetException(ex);
                        }
                    });
                    if (executeParameters.BenchmarkCase.Descriptor.WorkloadMethod.GetCustomAttributes<STAThreadAttribute>(false).Any()
                        && OsDetector.IsWindows())
                    {
                        runThread.SetApartmentState(ApartmentState.STA);
                    }

                    runThread.IsBackground = true;
                    runThread.Start();
                }

                exitCode = await taskCompletionSource.Task.ConfigureAwait();
                runThread.Join();
            }
            else
            {
                exitCode = await ExecuteCore(host, executeParameters, benchmarkActionFactory).ConfigureAwait();
            }

            host.HandleInProcessDiagnoserResults(executeParameters.BenchmarkCase, executeParameters.CompositeInProcessDiagnoser);

            return ExecuteResult.FromRunResults(host.RunResults, exitCode, host.PrefixedLines);
        }

        private async ValueTask<int> ExecuteCore(IHost host, ExecuteParameters parameters, IBenchmarkActionFactory? benchmarkActionFactory)
        {
            int exitCode = -1;
            var process = Process.GetCurrentProcess();
            var oldPriority = process.PriorityClass;
            var oldAffinity = process.TryGetAffinity();
            var thread = Thread.CurrentThread;
            var oldThreadPriority = thread.Priority;

            var affinity = parameters.BenchmarkCase.Job.ResolveValueAsNullable(EnvironmentMode.AffinityCharacteristic);
            bool processPrioritySet = false;
            bool threadPrioritySet = false;
            try
            {
                processPrioritySet = process.TrySetPriority(ProcessPriorityClass.High, parameters.Logger);
                threadPrioritySet = thread.TrySetPriority(ThreadPriority.Highest, parameters.Logger);

                if (affinity != null)
                {
                    process.TrySetAffinity(affinity.Value, parameters.Logger);
                }

                exitCode = await InProcessNoEmitRunner.Run(host, parameters, benchmarkActionFactory).ConfigureAwait(false);
            }
            catch (Exception ex) when (!ExceptionHelper.IsProperCancellation(ex, host.CancellationToken))
            {
                parameters.Logger.WriteLineError($"// ! {GetType().Name}, exception: {ex}");
            }
            finally
            {
                if (processPrioritySet)
                    process.TrySetPriority(oldPriority, parameters.Logger);
                if (threadPrioritySet)
                    thread.TrySetPriority(oldThreadPriority, parameters.Logger);

                if (affinity != null && oldAffinity != null)
                {
                    process.TrySetAffinity(oldAffinity.Value, parameters.Logger);
                }
            }

            return exitCode;
        }
    }
}
