using System.Diagnostics;
using BenchmarkDotNet.Characteristics;
using BenchmarkDotNet.Detectors;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Helpers;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Portability;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.CoreRun;

namespace BenchmarkDotNet.Extensions
{
    internal static class ProcessExtensions
    {
        private static readonly TimeSpan DefaultKillTimeout = TimeSpan.FromSeconds(30);

        public static void EnsureHighPriority(this Process process, ILogger logger)
        {
            try
            {
                process.PriorityClass = ProcessPriorityClass.High;
            }
            catch (Exception ex)
            {
                logger.WriteLineInfo($"// Failed to set up high priority ({ex.Message}). In order to run benchmarks with high priority, make sure you have the right permissions.");
            }
        }

        internal static string ToPresentation(this IntPtr processorAffinity, int processorCount)
            => (RuntimeInformation.Is64BitPlatform()
                    ? Convert.ToString(processorAffinity.ToInt64(), 2)
                    : Convert.ToString(processorAffinity.ToInt32(), 2))
                .PadLeft(processorCount, '0');

        // ProcessorCount isn't a bit-index bound: the affinity can have gaps (cpuset, taskset)
        // and a CPU quota lowers the count without removing processors.
        // Captured before the first change: in-process toolchains pin the host process itself,
        // so reading it later would stop the old affinity from being restored.
        // Windows reports 0 when the process has threads in more than one processor group.
        private static readonly Lazy<long?> InitialHostAffinity = new(() =>
        {
            using var current = Process.GetCurrentProcess();
            return current.TryGetAffinity() is IntPtr affinity && affinity != IntPtr.Zero ? affinity.ToInt64() : null;
        });

        private static IntPtr FixAffinity(IntPtr processorAffinity)
        {
            long available = InitialHostAffinity.Value
                ?? (Environment.ProcessorCount >= 64 ? -1L : (1L << Environment.ProcessorCount) - 1); // Max supported affinity without CPU groups is 64

            return RuntimeInformation.Is64BitPlatform()
                ? new IntPtr(processorAffinity.ToInt64() & available)
                : new IntPtr(processorAffinity.ToInt32() & unchecked((int) available));
        }

        // a 32 bit process only reaches the first 32 processors and new IntPtr(long) throws there instead of truncating
        internal static bool TryConvertAffinity(ulong mask, int pointerSize, out IntPtr affinity)
        {
            if (pointerSize >= 8)
            {
                affinity = new IntPtr(unchecked((long) mask));
                return true;
            }

            affinity = new IntPtr(unchecked((int) mask));
            return mask <= uint.MaxValue;
        }

        public static bool TrySetPriority(
            this Process process,
            ProcessPriorityClass priority,
            ILogger logger)
        {
            try
            {
                process.PriorityClass = priority;
                return true;
            }
            catch (Exception ex)
            {
                logger.WriteLineError(
                    $"// ! Failed to set up priority {priority} for process {process}. Make sure you have the right permissions. Message: {ex.Message}");
            }

            return false;
        }

        public static bool TrySetAffinity(
            this Process process,
            IntPtr processorAffinity,
            ILogger logger)
        {
            if (!OsDetector.IsWindows() && !OsDetector.IsLinux())
                return false;

            try
            {
                process.ProcessorAffinity = FixAffinity(processorAffinity);
                return true;
            }
            catch (Exception ex)
            {
                logger.WriteLineError(
                    $"// ! Failed to set up processor affinity 0x{(long) processorAffinity:X} for process {process}. Make sure you have the right permissions. Message: {ex.Message}");
            }

            return false;
        }

        public static IntPtr? TryGetAffinity(this Process process)
        {
            if (!OsDetector.IsWindows() && !OsDetector.IsLinux())
                return null;

            try
            {
                return process.ProcessorAffinity;
            }
            catch (PlatformNotSupportedException)
            {
                return null;
            }
        }

        internal static void SetEnvironmentVariables(this ProcessStartInfo start, BenchmarkCase benchmarkCase, IResolver resolver)
        {
            if (benchmarkCase.Config.HasPerfCollectProfiler())
            {
                // enable tracing configuration inside of CoreCLR (https://github.com/dotnet/coreclr/blob/master/Documentation/project-docs/linux-performance-tracing.md#collecting-a-trace)
                SetClrEnvironmentVariables(start, "PerfMapEnabled", "1");
                SetClrEnvironmentVariables(start, "EnableEventLog", "1");
                // enable BDN Event Source (https://github.com/dotnet/coreclr/blob/master/Documentation/project-docs/linux-performance-tracing.md#filtering)
                SetClrEnvironmentVariables(start, "EventSourceFilter", EngineEventSource.SourceName);
                // workaround for https://github.com/dotnet/runtime/issues/71786, will be solved by next perf version
                start.Environment["DOTNET_EnableWriteXorExecute"] = "0";
            }

            // corerun does not understand runtimeconfig.json files;
            // we have to set "COMPlus_GC*" environment variables as documented in
            // https://docs.microsoft.com/en-us/dotnet/core/run-time-config/garbage-collector
            if (benchmarkCase.Job.Infrastructure.Toolchain is CoreRunToolchain)
                start.SetCoreRunEnvironmentVariables(benchmarkCase, resolver);

            // disable ReSharper's Dynamic Program Analysis (see https://github.com/dotnet/BenchmarkDotNet/issues/1871 for details)
            start.Environment["JETBRAINS_DPA_AGENT_ENABLE"] = "0";

            if (benchmarkCase.Job.ResolveValueAsNullable(RunMode.RunStrategyCharacteristic) != RunStrategy.ColdStart)
            {
                SetClrEnvironmentVariables(start, JitInfo.EnvCallCountingDelayMs, "0");
            }

            if (!benchmarkCase.Job.HasValue(EnvironmentMode.EnvironmentVariablesCharacteristic))
                return;

            foreach (var environmentVariable in benchmarkCase.Job.Environment.EnvironmentVariables ?? [])
                start.Environment[environmentVariable.Key] = environmentVariable.Value;
        }

        // the code below was copy-pasted from https://github.com/dotnet/cli/blob/0bc24bff775e22352c2309ef990281280f92dbaa/test/Microsoft.DotNet.Tools.Tests.Utilities/Extensions/ProcessExtensions.cs#L13

        public static void KillTree(this Process process) => process.KillTree(DefaultKillTimeout);

        public static void KillTree(this Process process, TimeSpan timeout)
        {
            if (OsDetector.IsWindows())
            {
                RunProcessAndIgnoreOutput("taskkill", $"/T /F /PID {process.Id}", timeout);
            }
            else
            {
                var children = new HashSet<int>();
                GetAllChildIdsUnix(process.Id, children, timeout);
                foreach (var childId in children)
                {
                    KillProcessUnix(childId, timeout);
                }

                KillProcessUnix(process.Id, timeout);
            }
        }

        private static void KillProcessUnix(int processId, TimeSpan timeout)
            => RunProcessAndIgnoreOutput("kill", $"-TERM {processId}", timeout);

        private static void GetAllChildIdsUnix(int parentId, HashSet<int> children, TimeSpan timeout)
        {
            var (exitCode, stdout) = RunProcessAndReadOutput("pgrep", $"-P {parentId}", timeout);

            if (exitCode == 0 && !string.IsNullOrEmpty(stdout))
            {
                using (var reader = new StringReader(stdout))
                {
                    while (true)
                    {
                        var text = reader.ReadLine();
                        if (text == null)
                            return;

                        if (int.TryParse(text, out int id) && !children.Contains(id))
                        {
                            children.Add(id);
                            // Recursively get the children
                            GetAllChildIdsUnix(id, children, timeout);
                        }
                    }
                }
            }
        }

        private static (int exitCode, string output) RunProcessAndReadOutput(string fileName, string arguments, TimeSpan timeout)
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = false,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                },
                EnableRaisingEvents = true,
            };
            using var processOutputReader = new AsyncProcessOutputReader(process, readStandardError: false);
            using (new ProcessCleanupHelper(process, processOutputReader, NullLogger.Instance))
            {
                process.Start();
                processOutputReader.BeginRead();
                process.WaitForExit((int) timeout.TotalMilliseconds);
            }

            return (process.HasExited ? process.ExitCode : -1, processOutputReader.GetOutputText());
        }

        private static int RunProcessAndIgnoreOutput(string fileName, string arguments, TimeSpan timeout)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = false,
                RedirectStandardError = false,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using (var process = Process.Start(startInfo)!)
            {
                if (!process.WaitForExit((int) timeout.TotalMilliseconds))
                    process.Kill();

                return process.ExitCode;
            }
        }

        private static void SetCoreRunEnvironmentVariables(this ProcessStartInfo start, BenchmarkCase benchmarkCase, IResolver resolver)
        {
            var gcMode = benchmarkCase.Job.Environment.Gc;

            SetClrEnvironmentVariables(start, "gcServer", gcMode.ResolveValue(GcMode.ServerCharacteristic, resolver) ? "1" : "0");
            SetClrEnvironmentVariables(start, "gcConcurrent", gcMode.ResolveValue(GcMode.ConcurrentCharacteristic, resolver) ? "1" : "0");

            if (gcMode.HasValue(GcMode.CpuGroupsCharacteristic))
                SetClrEnvironmentVariables(start, "GCCpuGroup", gcMode.ResolveValue(GcMode.CpuGroupsCharacteristic, resolver) ? "1" : "0");
            if (gcMode.HasValue(GcMode.AllowVeryLargeObjectsCharacteristic))
                SetClrEnvironmentVariables(start, "gcAllowVeryLargeObjects", gcMode.ResolveValue(GcMode.AllowVeryLargeObjectsCharacteristic, resolver) ? "1" : "0");
            if (gcMode.HasValue(GcMode.RetainVmCharacteristic))
                SetClrEnvironmentVariables(start, "GCRetainVM", gcMode.ResolveValue(GcMode.RetainVmCharacteristic, resolver) ? "1" : "0");
            if (gcMode.HasValue(GcMode.NoAffinitizeCharacteristic))
                SetClrEnvironmentVariables(start, "GCNoAffinitize", gcMode.ResolveValue(GcMode.NoAffinitizeCharacteristic, resolver) ? "1" : "0");
            if (gcMode.HasValue(GcMode.HeapAffinitizeMaskCharacteristic))
                SetClrEnvironmentVariables(start, "GCHeapAffinitizeMask", gcMode.HeapAffinitizeMask.ToString("X"));
            if (gcMode.HasValue(GcMode.HeapCountCharacteristic))
                SetClrEnvironmentVariables(start, "GCHeapCount", gcMode.HeapCount.ToString("X"));
        }

        internal static void SetClrEnvironmentVariables(this ProcessStartInfo start, string suffix, string value)
        {
            start.Environment[$"DOTNET_{suffix}"] = value;
            start.Environment[$"COMPlus_{suffix}"] = value;
        }

#if !NET5_0_OR_GREATER
        public static async Task WaitForExitAsync(this Process process, CancellationToken cancellationToken = default)
        {
            if (!process.HasExited)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            try
            {
                process.EnableRaisingEvents = true;
            }
            catch (InvalidOperationException)
            {
                if (process.HasExited)
                {
                    // BCL waits for output streams to be drained here, but we don't have access to the internal EOF streams.
                    // Callers use AsyncProcessOutputReader, so it's not really necessary anyway.
                    return;
                }

                throw;
            }

            var tcs = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);

            EventHandler handler = (_, _) => tcs.TrySetResult(null);
            process.Exited += handler;

            try
            {
                if (!process.HasExited)
                {
                    using (cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken), false))
                    {
                        await tcs.Task.ConfigureAwait(false);
                    }
                }

                // BCL waits for output streams to be drained here, but we don't have access to the internal EOF streams.
                // Callers use AsyncProcessOutputReader, so it's not really necessary anyway.
            }
            finally
            {
                process.Exited -= handler;
            }
        }
#endif
    }
}
