using BenchmarkDotNet.Detectors.Cpu;
using BenchmarkDotNet.Jobs;

namespace BenchmarkDotNet.Tests.Detectors.Cpu;

public class PerformanceCoresDetectorTests
{
    private static (int Group, int Processor, int Rank)[] Cores(params (int Processor, int Rank)[] cores)
        => cores.Select(c => (0, c.Processor, c.Rank)).ToArray();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoTierCpuKeepsOnlyThePerformanceCores(bool topRankOnly)
    {
        // 4 P-cores with hyper-threading (0-7) and 4 E-cores (8-11), like an Intel hybrid CPU
        var cores = Cores([.. Enumerable.Range(0, 8).Select(cpu => (cpu, 1)), .. Enumerable.Range(8, 4).Select(cpu => (cpu, 0))]);

        var result = PerformanceCoresDetector.Classify(cores, topRankOnly, processAffinity: null, pointerSize: 8);

        Assert.Equal(new PerformanceCoresResult(PerformanceCoresStatus.Detected, 0xFFUL), result);
    }

    [Fact]
    public void ThreeTierX86CpuKeepsOnlyTheTopRank()
    {
        // Intel Meteor Lake: P-cores (0-3), E-cores (4-7) and LP-E-cores (8-9)
        var cores = Cores((0, 2), (1, 2), (2, 2), (3, 2), (4, 1), (5, 1), (6, 1), (7, 1), (8, 0), (9, 0));

        var result = PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 8);

        Assert.Equal(new PerformanceCoresResult(PerformanceCoresStatus.Detected, 0b1111UL), result);
    }

    [Fact]
    public void ThreeTierArmCpuExcludesOnlyTheLowestRank()
    {
        // Arm DynamIQ: little (0-3), big (4-6) and prime (7) cores
        var cores = Cores((0, 160), (1, 160), (2, 160), (3, 160), (4, 768), (5, 768), (6, 768), (7, 1024));

        var result = PerformanceCoresDetector.Classify(cores, topRankOnly: false, processAffinity: null, pointerSize: 8);

        Assert.Equal(new PerformanceCoresResult(PerformanceCoresStatus.Detected, 0b1111_0000UL), result);
    }

    [Theory]
    [InlineData(null, 8, 0xFFUL)]
    [InlineData(0xF0FUL, 8, 0x0FUL)] // partial overlap with the process affinity (e.g. taskset)
    public void MaskIsRestrictedToTheProcessAffinity(ulong? processAffinity, int pointerSize, ulong expected)
    {
        var cores = Cores([.. Enumerable.Range(0, 8).Select(cpu => (cpu, 1)), .. Enumerable.Range(8, 4).Select(cpu => (cpu, 0))]);

        var result = PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity, pointerSize);

        Assert.Equal(new PerformanceCoresResult(PerformanceCoresStatus.Detected, expected), result);
    }

    [Fact]
    public void ThirtyTwoBitProcessOnlyReachesTheFirstThirtyTwoProcessors()
    {
        // P-cores 28-35, E-cores 0-27
        var cores = Cores([.. Enumerable.Range(0, 28).Select(cpu => (cpu, 0)), .. Enumerable.Range(28, 8).Select(cpu => (cpu, 1))]);

        Assert.Equal(new PerformanceCoresResult(PerformanceCoresStatus.Detected, 0xFUL << 28),
            PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 4));
    }

    [Theory]
    [InlineData(0xF00UL, 8)] // only efficiency cores are available (e.g. docker --cpuset-cpus=8-11)
    public void PerformanceCoresOutsideOfTheProcessAffinityAreUnavailable(ulong processAffinity, int pointerSize)
    {
        var cores = Cores([.. Enumerable.Range(0, 8).Select(cpu => (cpu, 1)), .. Enumerable.Range(8, 4).Select(cpu => (cpu, 0))]);

        var result = PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity, pointerSize);

        Assert.Equal(PerformanceCoresStatus.Unavailable, result.Status);
        Assert.Equal("none of the performance cores is available to the process", result.Reason);
    }

    [Fact]
    public void PerformanceCoresBeyondTheThirtySecondProcessorAreUnavailableToAThirtyTwoBitProcess()
    {
        var cores = Cores([.. Enumerable.Range(0, 32).Select(cpu => (cpu, 0)), .. Enumerable.Range(32, 8).Select(cpu => (cpu, 1))]);

        Assert.Equal(PerformanceCoresStatus.Unavailable, PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 4).Status);
    }

    [Fact]
    public void MaskSupportsTheSixtyFourthProcessorAndIgnoresTheOnesBeyond()
    {
        var cores = Cores((0, 0), (63, 1), (64, 1), (100, 1));

        Assert.Equal(new PerformanceCoresResult(PerformanceCoresStatus.Detected, 1UL << 63),
            PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 8));
    }

    [Fact]
    public void HomogeneousCpuIsClassifiedAsHomogeneous()
    {
        var cores = Cores([.. Enumerable.Range(0, 8).Select(cpu => (cpu, 1024))]);

        Assert.Equal(PerformanceCoresStatus.Homogeneous, PerformanceCoresDetector.Classify(cores, topRankOnly: false, processAffinity: null, pointerSize: 8).Status);
    }

    [Fact]
    public void NoCoresMeansUnknown()
    {
        Assert.Equal(PerformanceCoresStatus.Unknown, PerformanceCoresDetector.Classify([], topRankOnly: false, processAffinity: null, pointerSize: 8).Status);
    }

    [Theory]
    [InlineData("0-3", new[] { 0, 1, 2, 3 })]
    [InlineData("0-3,8,10-11\n", new[] { 0, 1, 2, 3, 8, 10, 11 })]
    [InlineData("5", new[] { 5 })]
    [InlineData("", new int[0])]
    [InlineData("3-1", new int[0])]
    [InlineData("a-b", new int[0])]
    [InlineData("0-2147483647", new int[0])] // would never terminate without an upper bound
    [InlineData("8192", new int[0])]
    [InlineData("8190-8191", new[] { 8190, 8191 })]
    public void LinuxCpuListIsParsed(string cpuList, int[] expected)
    {
        Assert.Equal(expected, PerformanceCoresDetector.ParseCpuList(cpuList));
    }

    [Fact]
    public void WindowsProcessorCoresAreParsed()
    {
        // P-cores with hyper-threading (0-1, 2-3) and an E-core (4)
        var buffer = CreateProcessorCore(efficiencyClass: 1, group: 0, mask: 0b11)
            .Concat(CreateProcessorCore(efficiencyClass: 1, group: 0, mask: 0b1100))
            .Concat(CreateProcessorCore(efficiencyClass: 0, group: 0, mask: 0b10000))
            .ToArray();

        var cores = PerformanceCoresDetector.ParseWindowsProcessorCores(buffer);

        Assert.Equal([(0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1), (0, 4, 0)], cores);
        Assert.Equal(new PerformanceCoresResult(PerformanceCoresStatus.Detected, 0b1111UL),
            PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 8));
    }

    [Fact]
    public void HeterogeneousWindowsMachinesWithMoreThanOneProcessorGroupAreUnavailable()
    {
        // the benchmark process may be assigned to group 1, where the group 0 mask means arbitrary cores
        var buffer = CreateProcessorCore(efficiencyClass: 1, group: 0, mask: 0b11)
            .Concat(CreateProcessorCore(efficiencyClass: 0, group: 0, mask: 0b100))
            .Concat(CreateProcessorCore(efficiencyClass: 1, group: 1, mask: 0b1))
            .ToArray();

        var cores = PerformanceCoresDetector.ParseWindowsProcessorCores(buffer);
        var result = PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 8);

        Assert.Equal([(0, 0, 1), (0, 1, 1), (0, 2, 0), (1, 0, 1)], cores);
        Assert.Equal(PerformanceCoresStatus.Unavailable, result.Status);
        Assert.Equal("the machine has more than one processor group", result.Reason);
    }

    [Fact]
    public void HomogeneousWindowsMachinesWithMoreThanOneProcessorGroupAreHomogeneous()
    {
        var buffer = CreateProcessorCore(efficiencyClass: 0, group: 0, mask: 0b11)
            .Concat(CreateProcessorCore(efficiencyClass: 0, group: 1, mask: 0b11))
            .ToArray();

        var cores = PerformanceCoresDetector.ParseWindowsProcessorCores(buffer);

        Assert.Equal(PerformanceCoresStatus.Homogeneous, PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 8).Status);
    }

    [Fact]
    public void WindowsEntryWithGroupCountBeyondItsSizeIsIgnored()
    {
        var buffer = CreateProcessorCore(efficiencyClass: 1, group: 0, mask: 0b1);
        BitConverter.GetBytes((ushort) 2).CopyTo(buffer, 30); // GroupCount

        Assert.Empty(PerformanceCoresDetector.ParseWindowsProcessorCores(buffer));
    }

    [Fact]
    public void WindowsProcessorCoresWithoutEfficiencyClassAreHomogeneous()
    {
        // before Windows 10 the efficiency class is always 0
        var buffer = CreateProcessorCore(efficiencyClass: 0, group: 0, mask: 0b11)
            .Concat(CreateProcessorCore(efficiencyClass: 0, group: 0, mask: 0b1100))
            .ToArray();

        var cores = PerformanceCoresDetector.ParseWindowsProcessorCores(buffer);

        Assert.Equal(PerformanceCoresStatus.Homogeneous, PerformanceCoresDetector.Classify(cores, topRankOnly: true, processAffinity: null, pointerSize: 8).Status);
    }

    [Fact]
    public void TruncatedWindowsBufferIsIgnored()
    {
        var buffer = CreateProcessorCore(efficiencyClass: 1, group: 0, mask: 0b1);

        Assert.Empty(PerformanceCoresDetector.ParseWindowsProcessorCores(buffer.Take(buffer.Length - 1).ToArray()));
        Assert.Empty(PerformanceCoresDetector.ParseWindowsProcessorCores(buffer.Take(4).ToArray())); // not even a complete header
    }

    [Fact]
    public void PerformanceCoresAffinityIsAppliedToTheJobWhenDetected()
    {
        var job = Job.Dry.WithPerformanceCoresAffinity();

        if (PerformanceCoresDetector.TryGetPerformanceCoresAffinity(out var affinity))
            Assert.Equal(affinity, job.Environment.Affinity);
        else // the CPU has homogeneous cores, the OS is not supported or the performance cores are unavailable
            Assert.False(job.HasValue(EnvironmentMode.AffinityCharacteristic));
    }

    [Theory]
    [InlineData(0b0011UL, 0UL)]
    [InlineData(0b1111UL, 0UL)]
    [InlineData(0b1_0011UL, 0b1_0000UL)]
    [InlineData(0b1111_0000UL, 0b1111_0000UL)]
    public void AffinityIsCheckedAgainstTheDetectedPerformanceCores(ulong affinity, ulong expectedNonPerformanceCores)
    {
        var result = new PerformanceCoresResult(PerformanceCoresStatus.Detected, 0b1111UL);

        Assert.Equal(expectedNonPerformanceCores, PerformanceCoresDetector.GetNonPerformanceCores(affinity, result));
    }

    [Theory]
    [InlineData((int) PerformanceCoresStatus.Homogeneous)]
    [InlineData((int) PerformanceCoresStatus.Unavailable)]
    [InlineData((int) PerformanceCoresStatus.Unknown)]
    public void AffinityIsNotRejectedWhenThePerformanceCoresAreNotDetected(int statusValue)
    {
        var status = (PerformanceCoresStatus) statusValue; // the enum is internal, so it can't be a parameter of a public test
        var result = new PerformanceCoresResult(status, Reason: status == PerformanceCoresStatus.Unavailable ? "reason" : null);

        Assert.Equal(0UL, PerformanceCoresDetector.GetNonPerformanceCores(0b1111_0000UL, result));
    }

    /// <summary>
    /// Creates a SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX entry of type RelationProcessorCore with a single GROUP_AFFINITY.
    /// </summary>
    private static byte[] CreateProcessorCore(byte efficiencyClass, ushort group, ulong mask)
    {
        // Relationship (4) + Size (4) + PROCESSOR_RELATIONSHIP { Flags (1), EfficiencyClass (1), Reserved (20), GroupCount (2), GROUP_AFFINITY[] }
        // GROUP_AFFINITY { KAFFINITY Mask (pointer sized), WORD Group, WORD Reserved[3] }
        const int groupMaskOffset = 32;
        int size = groupMaskOffset + IntPtr.Size + (4 * sizeof(ushort));
        var entry = new byte[size];
        BitConverter.GetBytes(0).CopyTo(entry, 0); // RelationProcessorCore
        BitConverter.GetBytes(size).CopyTo(entry, 4);
        entry[9] = efficiencyClass;
        BitConverter.GetBytes((ushort) 1).CopyTo(entry, 30); // GroupCount
        if (IntPtr.Size == 8)
            BitConverter.GetBytes(mask).CopyTo(entry, groupMaskOffset);
        else
            BitConverter.GetBytes((uint) mask).CopyTo(entry, groupMaskOffset);
        BitConverter.GetBytes(group).CopyTo(entry, groupMaskOffset + IntPtr.Size);
        return entry;
    }
}
