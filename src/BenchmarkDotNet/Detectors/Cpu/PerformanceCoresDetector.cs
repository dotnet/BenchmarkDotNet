using System.Diagnostics;
using System.Runtime.Versioning;
using BenchmarkDotNet.Detectors.Cpu.Windows;
using BenchmarkDotNet.Extensions;
using BenchmarkDotNet.Loggers;
using Windows.Win32.System.SystemInformation;

namespace BenchmarkDotNet.Detectors.Cpu;

/// <summary>
/// Detects the performance cores (P-cores) of CPUs with heterogeneous core configurations
/// (e.g. Intel hybrid architectures or Arm big.LITTLE) and builds an affinity mask that contains only them.
/// Windows and Linux only.
/// </summary>
internal static class PerformanceCoresDetector
{
    // An affinity mask can describe at most 64 processors (Windows processor group 0).
    private const int MaxMaskProcessorCount = 64;

    // SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX header, then
    // PROCESSOR_RELATIONSHIP { BYTE Flags; BYTE EfficiencyClass; BYTE Reserved[20]; WORD GroupCount; GROUP_AFFINITY GroupMask[]; }
    private const int GroupMaskOffset = LogicalProcessorInformation.HeaderSize + 2 + 20 + sizeof(ushort);

    // Linux's NR_CPUS can't exceed 8192, so a larger index means the list isn't what we expect.
    private const int MaxLinuxCpuIndex = 8191;

    // The hardware does not change while the process is running, so it is probed only once.
    private static readonly Lazy<PerformanceCoresResult> CachedResult = new(DetectCore);

    private static int unavailableWarningWritten;

    /// <summary>
    /// On x86 hybrid CPUs every tier below the P-cores (E, LP-E) is an efficiency core.
    /// On Arm, tiers below the top (big under prime) are still performance cores; only the little cores are excluded.
    /// </summary>
    private static bool IsX86 => System.Runtime.InteropServices.RuntimeInformation.OSArchitecture
        is System.Runtime.InteropServices.Architecture.X64 or System.Runtime.InteropServices.Architecture.X86;

    /// <summary>
    /// Returns the performance cores of the current machine that the current process may run on (cached).
    /// </summary>
    internal static PerformanceCoresResult Detect() => CachedResult.Value;

    /// <summary>
    /// Returns the affinity of the performance cores that can be applied to the current process,
    /// or <c>false</c> when <see cref="Detect"/> does not return <see cref="PerformanceCoresStatus.Detected"/>.
    /// </summary>
    internal static bool TryGetPerformanceCoresAffinity(out IntPtr affinity)
    {
        affinity = default;
        var result = Detect();
        return result.Status == PerformanceCoresStatus.Detected && ProcessExtensions.TryConvertAffinity(result.Mask, IntPtr.Size, out affinity);
    }

    /// <summary>
    /// Writes (once per process) why the performance cores affinity could not be applied.
    /// Nothing is written for a homogeneous CPU (every core is a performance core, so no affinity is needed)
    /// or when the cores can't be detected at all.
    /// </summary>
    internal static void WarnIfUnavailableOnce(ILogger logger)
    {
        var result = Detect();
        if (result.Status == PerformanceCoresStatus.Unavailable && Interlocked.Exchange(ref unavailableWarningWritten, 1) == 0)
            logger.WriteLineWarning(GetUnavailableMessage(result));
    }

    internal static string GetUnavailableMessage(PerformanceCoresResult result, string consequence = "No affinity is going to be set.")
        => $"// The CPU has performance and efficiency cores, but {result.Reason}. {consequence}";

    /// <summary>
    /// Returns the processors of <paramref name="affinity"/> that are not performance cores available to the process.
    /// Returns 0 unless the performance cores were <see cref="PerformanceCoresStatus.Detected"/>:
    /// on a homogeneous CPU every core is a performance core, otherwise the mask can't be checked.
    /// </summary>
    internal static ulong GetNonPerformanceCores(ulong affinity, PerformanceCoresResult result)
        => result.Status == PerformanceCoresStatus.Detected ? affinity & ~result.Mask : 0;

    private static PerformanceCoresResult DetectCore()
    {
        try
        {
            if (OsDetector.IsWindows7OrLater() && !Portability.RuntimeInformation.IsMono)
                return Classify(GetWindowsCores(), topRankOnly: IsX86, GetCurrentProcessAffinity(), IntPtr.Size);
            if (OsDetector.IsLinux())
            {
                var (cores, topRankOnly) = GetLinuxCores();
                return Classify(cores, topRankOnly, GetCurrentProcessAffinity(), IntPtr.Size);
            }
        }
        catch
        {
            // This is a best-effort probe, any failure means "unknown".
        }

        return new(PerformanceCoresStatus.Unknown);
    }

    /// <summary>
    /// Classifies the cores and builds the affinity mask of the performance cores that the process can use.
    /// With <paramref name="topRankOnly"/> only the cores with the highest rank are kept, otherwise only the ones with the lowest rank are excluded.
    /// The mask is restricted to processor group 0, to the first 32 processors in a 32 bit process
    /// and to the affinity of the current process (cgroup cpuset, taskset, job object...).
    /// </summary>
    internal static PerformanceCoresResult Classify(
        IReadOnlyList<(int Group, int Processor, int Rank)> cores, bool topRankOnly, ulong? processAffinity, int pointerSize)
    {
        if (cores.Count == 0)
            return new(PerformanceCoresStatus.Unknown);

        int minRank = cores.Min(c => c.Rank);
        int maxRank = cores.Max(c => c.Rank);
        if (minRank == maxRank)
            return new(PerformanceCoresStatus.Homogeneous);

        // The affinity mask applies to the primary group of the benchmark process, which isn't necessarily group 0.
        if (cores.Any(c => c.Group != 0))
            return new(PerformanceCoresStatus.Unavailable, Reason: "the machine has more than one processor group");

        int threshold = topRankOnly ? maxRank : minRank + 1;
        ulong mask = 0;
        foreach (var core in cores)
            if (core.Rank >= threshold && core.Processor >= 0 && core.Processor < MaxMaskProcessorCount)
                mask |= 1UL << core.Processor;

        if (pointerSize < 8)
            mask &= uint.MaxValue;
        if (processAffinity.HasValue)
            mask &= processAffinity.Value;

        return mask == 0
            ? new(PerformanceCoresStatus.Unavailable, Reason: "none of the performance cores is available to the process")
            : new(PerformanceCoresStatus.Detected, mask);
    }

    private static ulong? GetCurrentProcessAffinity()
    {
        using var process = Process.GetCurrentProcess();
        if (process.TryGetAffinity() is not IntPtr affinity)
            return null;

        return IntPtr.Size >= 8 ? unchecked((ulong) affinity.ToInt64()) : unchecked((uint) affinity.ToInt32());
    }

    /// <summary>
    /// Parses the Linux cpu list format, e.g. "0-3,8,10-11".
    /// </summary>
    internal static IReadOnlyList<int> ParseCpuList(string? cpuList)
    {
        var result = new List<int>();
        if (string.IsNullOrWhiteSpace(cpuList))
            return result;

        foreach (string part in cpuList!.Trim().Split([','], StringSplitOptions.RemoveEmptyEntries))
        {
            string[] range = part.Trim().Split('-');
            if (range.Length == 1 && int.TryParse(range[0], out int single) && single <= MaxLinuxCpuIndex)
            {
                result.Add(single);
            }
            else if (range.Length == 2 && int.TryParse(range[0], out int start) && int.TryParse(range[1], out int end)
                && start <= end && end <= MaxLinuxCpuIndex)
            {
                for (int cpu = start; cpu <= end; cpu++)
                    result.Add(cpu);
            }
            else
            {
                return []; // unexpected format, don't guess
            }
        }

        return result;
    }

    private static (List<(int Group, int Processor, int Rank)> Cores, bool TopRankOnly) GetLinuxCores()
    {
        // Intel hybrid CPUs expose the P-cores and the E-cores (including LP-E-cores) as separate PMUs.
        const string intelCoreCpus = "/sys/devices/cpu_core/cpus";
        const string intelAtomCpus = "/sys/devices/cpu_atom/cpus";
        if (File.Exists(intelCoreCpus) && File.Exists(intelAtomCpus))
        {
            var performance = ParseCpuList(File.ReadAllText(intelCoreCpus));
            var efficiency = ParseCpuList(File.ReadAllText(intelAtomCpus));
            if (performance.Count > 0 && efficiency.Count > 0)
                return (performance.Select(cpu => (0, cpu, 1)).Concat(efficiency.Select(cpu => (0, cpu, 0))).ToList(), true);
        }

        // On x86 cpu_capacity reflects the favored-core ranking, not the core type.
        const string cpuRoot = "/sys/devices/system/cpu";
        if (IsX86 || !Directory.Exists(cpuRoot))
            return ([], false);

        // Arm (big.LITTLE/DynamIQ) exposes the relative capacity of each cpu.
        var capacities = new List<(int, int, int)>();
        foreach (string directory in Directory.GetDirectories(cpuRoot, "cpu*"))
        {
            string name = Path.GetFileName(directory);
            if (!int.TryParse(name.Substring("cpu".Length), out int cpu))
                continue;

            string capacityFile = Path.Combine(directory, "cpu_capacity");
            if (File.Exists(capacityFile) && int.TryParse(File.ReadAllText(capacityFile).Trim(), out int capacity))
                capacities.Add((0, cpu, capacity));
        }

        return (capacities, false);
    }

    /// <summary>
    /// Returns the logical processors of all the processor groups together with the efficiency class of their core
    /// (a higher efficiency class means a more performant core).
    /// </summary>
    [SupportedOSPlatform("windows6.1")]
    private static List<(int Group, int Processor, int Rank)> GetWindowsCores()
    {
        var buffer = LogicalProcessorInformation.Read(LOGICAL_PROCESSOR_RELATIONSHIP.RelationProcessorCore);
        return buffer == null ? [] : ParseWindowsProcessorCores(buffer);
    }

    /// <summary>
    /// Parses the buffer returned by GetLogicalProcessorInformationEx(RelationProcessorCore).
    /// The efficiency class is reported per core, so all the logical processors of a core get the same rank.
    /// Before Windows 10 it's always 0, which is treated as a homogeneous CPU.
    /// </summary>
    internal static unsafe List<(int Group, int Processor, int Rank)> ParseWindowsProcessorCores(byte[] buffer)
    {
        var result = new List<(int, int, int)>();

        LogicalProcessorInformation.ForEachEntry(buffer, info =>
        {
            if (info->Relationship != LOGICAL_PROCESSOR_RELATIONSHIP.RelationProcessorCore || info->Size < GroupMaskOffset)
                return;

            ref PROCESSOR_RELATIONSHIP core = ref info->Processor;
            if (info->Size < GroupMaskOffset + (core.GroupCount * sizeof(GROUP_AFFINITY)))
                return; // malformed entry

            var groups = (GROUP_AFFINITY*) ((byte*) info + GroupMaskOffset);
            for (int i = 0; i < core.GroupCount; i++)
            {
                ulong mask = groups[i].Mask;
                for (int processor = 0; processor < MaxMaskProcessorCount; processor++)
                    if ((mask & (1UL << processor)) != 0)
                        result.Add((groups[i].Group, processor, core.EfficiencyClass));
            }
        });

        return result;
    }
}

internal enum PerformanceCoresStatus
{
    /// <summary>The CPU has performance and efficiency cores and the performance cores can be used.</summary>
    Detected,

    /// <summary>All the cores are of the same type, so every core is a performance core.</summary>
    Homogeneous,

    /// <summary>The CPU has performance and efficiency cores, but the performance cores can't be used.</summary>
    Unavailable,

    /// <summary>The OS is not supported or the probe failed.</summary>
    Unknown,
}

internal readonly record struct PerformanceCoresResult(PerformanceCoresStatus Status, ulong Mask = 0, string? Reason = null);
