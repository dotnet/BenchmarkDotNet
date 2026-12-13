using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using BenchmarkDotNet.Helpers;
using Microsoft.Win32;
using Perfolizer.Models;

#if NETSTANDARD
using BenchmarkDotNet.Extensions;
#endif

namespace BenchmarkDotNet.Detectors;

public class OsDetector
{
    public static readonly OsDetector Instance = new();

    private OsDetector() { }

    internal static string ExecutableExtension => IsWindows() ? ".exe" : string.Empty;
    internal static string ScriptFileExtension => IsWindows() ? ".bat" : ".sh";

    private readonly Lazy<OsInfo> os = new(ResolveOs);

    public static OsInfo GetOs() => Instance.os.Value;

    private static OsInfo ResolveOs()
    {
        if (IsMacOS())
        {
            string systemVersion = ExternalToolsHelper.MacSystemProfilerData.Value.GetValueOrDefault("System Version") ?? "";
            string kernelVersion = ExternalToolsHelper.MacSystemProfilerData.Value.GetValueOrDefault("Kernel Version") ?? "";
            return new OsInfo
            {
                Name = "macOS",
                Version = systemVersion,
                KernelVersion = kernelVersion,
            };
        }

        if (IsLinux())
        {
            try
            {
                string? version = LinuxOsReleaseHelper.GetNameByOsRelease(File.ReadAllLines("/etc/os-release"));
                bool wsl = IsUnderWsl();
                return new OsInfo
                {
                    Name = "Linux",
                    Version = version,
                    Container = wsl ? "WSL" : null,
                };
            }
            catch (Exception)
            {
                // Ignore
            }
        }

        if (IsWindows())
        {
            var osVersion = RuntimeInformation.OSDescription.Split(' ').LastOrDefault() ?? ""; // `Microsoft Windows 10.0.26200`
            int? ubr = GetWindowsUbr();
            return new OsInfo
            {
                Name = "Windows",
                Version = ubr == null
                    ? osVersion
                    : $"{osVersion}.{ubr}",
            };
        }

        string operatingSystem = RuntimeInformation.OSDescription;
        string operatingSystemVersion = Environment.OSVersion.ToString();
        return new OsInfo
        {
            Name = operatingSystem,
            Version = operatingSystemVersion,
        };
    }

    private static bool IsUnderWsl()
    {
        if (!IsLinux())
            return false;
        try
        {
            return File.Exists("/proc/sys/fs/binfmt_misc/WSLInterop"); // https://superuser.com/a/1749811
        }
        catch (Exception)
        {
            return false;
        }
    }

    // TODO: Introduce a common util API for registry calls, use it also in BenchmarkDotNet.Toolchains.CsProj.GetCurrentVersionBasedOnWindowsRegistry

    /// <summary>
    /// On Windows, this method returns UBR (Update Build Revision) based on Registry.
    /// Returns null if the value is not available
    /// </summary>
    /// <returns></returns>
    private static int? GetWindowsUbr()
    {
        if (IsWindows())
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
                using (var ndpKey = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (ndpKey == null)
                        return null;

                    return Convert.ToInt32(ndpKey.GetValue("UBR"));
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        return null;
    }

    [SupportedOSPlatformGuard("windows")]
    internal static bool IsWindows() =>
#if NET6_0_OR_GREATER
        OperatingSystem.IsWindows(); // prefer linker-friendly OperatingSystem APIs
#else
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
#endif

    [SupportedOSPlatformGuard("linux")]
    internal static bool IsLinux() =>
#if NET6_0_OR_GREATER
        OperatingSystem.IsLinux();
#else
        RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
#endif

    [SupportedOSPlatformGuard("macos")]
    // ReSharper disable once InconsistentNaming
    internal static bool IsMacOS() =>
#if NET6_0_OR_GREATER
        OperatingSystem.IsMacOS();
#else
        RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
#endif

    [SupportedOSPlatformGuard("android")]
    internal static bool IsAndroid() =>
#if NET6_0_OR_GREATER
        OperatingSystem.IsAndroid();
#else
        Type.GetType("Java.Lang.Object, Mono.Android") != null;
#endif

    [SupportedOSPlatformGuard("ios")]
    // ReSharper disable once InconsistentNaming
    internal static bool IsIOS() =>
#if NET6_0_OR_GREATER
        OperatingSystem.IsIOS();
#else
        Type.GetType("Foundation.NSObject, Xamarin.iOS") != null;
#endif

    [SupportedOSPlatformGuard("tvos")]
    // ReSharper disable once InconsistentNaming
    internal static bool IsTvOS() =>
#if NET6_0_OR_GREATER
        OperatingSystem.IsTvOS();
#else
        RuntimeInformation.IsOSPlatform(OSPlatform.Create("TVOS"));
#endif

    /// <summary>
    /// Mobile OSes where BenchmarkDotNet can't spawn a child process to build/run benchmarks out of process,
    /// so benchmarks have to be executed in-process regardless of the runtime.
    /// </summary>
    internal static bool IsMobile() => IsAndroid() || IsIOS() || IsTvOS();

    [SupportedOSPlatformGuard("windows6.1")]
    internal static bool IsWindows7OrLater() =>
#if NET6_0_OR_GREATER
        OperatingSystem.IsWindows() && OperatingSystem.IsWindowsVersionAtLeast(6, 1);
#else
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && Environment.OSVersion.Version >= new Version(6, 1);
#endif
}
