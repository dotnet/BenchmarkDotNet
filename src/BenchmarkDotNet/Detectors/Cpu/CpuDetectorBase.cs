using BenchmarkDotNet.Detectors.Cpu.Windows;
using BenchmarkDotNet.Detectors.Smbios;
using BenchmarkDotNet.Extensions;
using Perfolizer.Models;
using System.Diagnostics.CodeAnalysis;

namespace BenchmarkDotNet.Detectors.Cpu;

internal abstract class CpuDetectorBase : ICpuDetector
{
    public abstract bool IsApplicable();

    public abstract CpuInfo? Detect();

    protected static bool TryGetSmbiosCpuInfo([NotNullWhen(true)] out CpuInfo? cpuInfo)
    {
        if (!SmbiosDataAccessor.TryGetSmbiosData(out _, out var smbiosData))
        {
            cpuInfo = null;
            return false;
        }

        var processors = SmbiosDataParser.ParseProcessorInfoTable(smbiosData);
        cpuInfo = SmbiosCpuDetector.FromProcessorInfo(processors);

        if (cpuInfo == null)
            return false;

        // On some virtualized environment(e.g. macos(x64)) frequency information is not available.
        if (cpuInfo.MaxFrequencyHz <= 0 || cpuInfo.NominalFrequencyHz <= 0)
        {
            cpuInfo = null;
            return false;
        }

        return true;
    }

    internal static CpuInfo ApplySmbiosNameAndFrequency(CpuInfo cpuInfo, CpuInfo smbiosCpuInfo)
    {
        // Only the name and the frequencies come from SMBIOS.
        if (IsValidProcessorName(smbiosCpuInfo.ProcessorName))
            cpuInfo.ProcessorName = smbiosCpuInfo.ProcessorName;

        if (IsValidFrequency(smbiosCpuInfo.MaxFrequencyHz))
            cpuInfo.MaxFrequencyHz = smbiosCpuInfo.MaxFrequencyHz;

        if (IsValidFrequency(smbiosCpuInfo.NominalFrequencyHz))
            cpuInfo.NominalFrequencyHz = smbiosCpuInfo.NominalFrequencyHz;

        return cpuInfo;
    }

    private static bool IsValidProcessorName(string? value)
    {
        if (value == null)
            return false;

        // Virtual machine identifiers
        if (value.StartsWith("pc-i440fx-", StringComparison.OrdinalIgnoreCase)
         || value.StartsWith("pc-q35-", StringComparison.OrdinalIgnoreCase)
         || value.StartsWith("Not Specified", StringComparison.OrdinalIgnoreCase)
         || value.StartsWith("To Be Filled By O.E.M.", StringComparison.OrdinalIgnoreCase))
            return false;

        return false;
    }

    private static bool IsValidFrequency(long? value)
    {
        if (value == null)
            return false;

        return value > 0;
    }
}
