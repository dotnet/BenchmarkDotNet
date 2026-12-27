using BenchmarkDotNet.Characteristics;
using BenchmarkDotNet.Detectors;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Extensions;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.DotNetCli;
using BenchmarkDotNet.Validators;

namespace BenchmarkDotNet.Toolchains.CoreRun
{
    public sealed class CoreRunToolchain : IToolchain, IHasSettings
    {
        private const string DefaultTargetFrameworkMoniker = "net12.0";

        private CoreRunToolchain(CoreRunSettings settings)
        {
            if (!settings.SourceCoreRun.Exists)
                throw new FileNotFoundException("Provided CoreRun path does not exist. Please remember that BDN expects path to CoreRun.exe (corerun on Unix), not to Core_Root folder.");

            Settings = settings;
            SourceCoreRun = settings.SourceCoreRun;
            CopyCoreRun = settings.CreateCopy ? GetShadowCopyPath(settings.SourceCoreRun) : settings.SourceCoreRun;

            // The build components receive the resolved settings (target framework moniker filled in); the original
            // `settings` is stored in Settings for equality and the settings column.
            var resolvedSettings = Resolve(settings, DefaultTargetFrameworkMoniker);
            // Parsed rather than picked apart by hand: neither a platform suffix (net10.0-windows) nor a
            // netcoreappX.Y survives stripping "net" and calling Version.Parse.
            Runtime = Environments.Runtime.TryParse(resolvedSettings.TargetFrameworkMoniker, out var parsed) && parsed is CoreRuntime coreRuntime
                ? coreRuntime
                : throw new NotSupportedException(
                    $"CoreRun can only run .NET (Core) benchmarks, but '{resolvedSettings.TargetFrameworkMoniker}' does not describe a .NET (Core) target framework.");
            Builder = new CoreRunBuilder(SourceCoreRun, CopyCoreRun, resolvedSettings);
            Executor = new DotNetCliExecutor(customDotNetCliPath: CopyCoreRun); // instead of executing "dotnet $pathToDll" we do "CoreRun $pathToDll"
        }

        /// <summary>Returns a toolchain that uses the provided CoreRun to execute .NET Core apps.</summary>
        public static CoreRunToolchain From(CoreRunSettings settings) => new(settings);

        // Fills the target framework moniker in with the default only when the user left it unset, avoiding the
        // settings copy otherwise. CoreRun has no runtime to derive it from - it parses the runtime out of the moniker.
        private static CoreRunSettings Resolve(CoreRunSettings settings, string fallbackTfm)
            => settings.TargetFrameworkMoniker.IsNotBlank() ? settings : settings with { TargetFrameworkMoniker = fallbackTfm };

        internal CoreRunSettings Settings { get; }

        ISettings IHasSettings.Settings => Settings;

        public Runtime Runtime { get; }

        public IBuilder Builder { get; }

        public IExecutor Executor { get; }

        public bool IsInProcess => false;

        public FileInfo SourceCoreRun { get; }

        public FileInfo CopyCoreRun { get; }

        public override string ToString() => $"{Settings.DisplayName} {Runtime.Version}";

        public override bool Equals(object? obj)
            => obj is CoreRunToolchain other
            && Runtime.Equals(other.Runtime)
            && Settings.Equals(other.Settings);

        public override int GetHashCode() => HashCode.Combine(Runtime, Settings);

        public async IAsyncEnumerable<ValidationError> ValidateAsync(BenchmarkCase benchmarkCase, IResolver resolver)
        {
            if (!SourceCoreRun.Exists)
            {
                yield return new ValidationError(true,
                    $"Provided CoreRun path does not exist, benchmark '{benchmarkCase.DisplayInfo}' will not be executed. Please remember that BDN expects path to CoreRun.exe (corerun on Unix), not to Core_Root folder.",
                    benchmarkCase);
            }
            else if (!HasFrameworkLibraries(benchmarkCase))
            {
                yield return new ValidationError(true,
                    $"There is no System.Runtime.dll next to the provided CoreRun ({SourceCoreRun.FullName}), benchmark '{benchmarkCase.DisplayInfo}' will not be executed. " +
                    "The CoreRun in artifacts/bin/coreclr/<os>.<arch>.<config> comes without the libraries, please use the one in " +
                    "artifacts/bin/testhost/<tfm>-<os>-<config>-<arch>/shared/Microsoft.NETCore.App/<version> instead.",
                    benchmarkCase);
            }
            else if (DotNetSdkValidator.IsCliPathInvalid(Settings.CliPath, benchmarkCase, out var invalidCliError))
            {
                yield return invalidCliError;
            }
        }

        // CoreRun loads the framework from its own folder, unless CORE_ROOT or CORE_LIBRARIES point somewhere else.
        private bool HasFrameworkLibraries(BenchmarkCase benchmarkCase)
        {
            return File.Exists(Path.Combine(SourceCoreRun.DirectoryName!, "System.Runtime.dll"))
                || IsSet("CORE_ROOT")
                || IsSet("CORE_LIBRARIES");

            // Env var names are case-insensitive on Windows, so corerun would see a job's Core_Root there too.
            bool IsSet(string name)
                => Environment.GetEnvironmentVariable(name).IsNotBlank()
                || benchmarkCase.Job.Environment.EnvironmentVariables.Any(variable =>
                    string.Equals(variable.Key, name, OsDetector.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
                    && variable.Value.IsNotBlank());
        }

        private static FileInfo GetShadowCopyPath(FileInfo coreRunPath)
        {
            string randomSubfolderName = Guid.NewGuid().ToString();

            FileInfo coreRunCopy = coreRunPath.Directory!.Parent != null
                ? new FileInfo(Path.Combine(coreRunPath.Directory.Parent.FullName, randomSubfolderName, coreRunPath.Name))
                : new FileInfo(Path.Combine(coreRunPath.Directory.FullName, randomSubfolderName, coreRunPath.Name)); // C:\CoreRun.exe case

            if (!TryToCreateSubfolder(coreRunCopy.Directory!))
            {
                // we are most likely missing permissions to write to given folder (it can be readonly etc)
                // in such case, CoreRun copy is going to be stored in TEMP
                coreRunCopy = new FileInfo(Path.Combine(Path.GetTempPath(), randomSubfolderName, coreRunPath.Name));

                if (!TryToCreateSubfolder(coreRunCopy.Directory!))
                {
                    // if even that is impossible, we return the original path and nothing is going to be copied
                    return coreRunPath;
                }
            }

            return coreRunCopy;

            static bool TryToCreateSubfolder(DirectoryInfo directory)
            {
                try
                {
                    if (!directory.Exists)
                    {
                        directory.Create();
                    }

                    return true;
                }
                catch
                {
                    return false;
                }
            }
        }
    }
}
