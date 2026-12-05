using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityPluginImporter = UnityEditor.PluginImporter;

namespace VAudioUnity.Editor.PluginManager.Core
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class PluginImporter
    {
        public const string PluginLabel = "VAudioPlugin";
        private const string WinGlfwName = "glfw3.dll";
        private const string WinDebugWindowName = "vaudio-debug-window.exe";
        private const string UnixDebugWindowName = "vaudio-debug-window";

        private const string NativeWrapperAssemblyDefContents = @"{
    ""name"": ""vaudionativewrapper"",
    ""rootNamespace"": ""vaudionativewrapper"",
    ""references"": [],
    ""includePlatforms"": [],
    ""excludePlatforms"": [],
    ""allowUnsafeCode"": true,
    ""overrideReferences"": false,
    ""precompiledReferences"": [],
    ""autoReferenced"": false,
    ""defineConstraints"": [],
    ""versionDefines"": [],
    ""noEngineReferences"": true
}";

        private static bool _hasNormalizedExistingPlugins;

        public static SdkZipPreview PreviewSDKZip(string zipPath)
        {
            var extractPath = Path.Combine(Path.GetTempPath(), "Vercidium Audio",
                Path.GetFileNameWithoutExtension(zipPath));
            if (Directory.Exists(extractPath)) Directory.Delete(extractPath, true);
            ZipFile.ExtractToDirectory(zipPath, extractPath);

            string headerPath = null;
            var assemblies = new List<VAudioAssembly>();
            foreach (var path in Directory.EnumerateFiles(extractPath, "*", SearchOption.AllDirectories))
            {
                var fileName = Path.GetFileName(path);
                if (headerPath == null && string.Equals(fileName, "vaudio.h", StringComparison.OrdinalIgnoreCase))
                    headerPath = path;

                if (fileName.IndexOf("vaudio", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var extension = Path.GetExtension(fileName);
                if (!string.Equals(extension, ".dll", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(extension, ".dylib", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(extension, ".so", StringComparison.OrdinalIgnoreCase)) continue;
                if (!IsNotBlacklistedSdkPath(path)) continue;

                var assembly = AssemblyTypeParser.ParseAssembly(path);
                if (assembly.Platform == AssemblyPlatform.Unknown) continue;
                if (assembly.Platform == AssemblyPlatform.DotNet &&
                    assembly.Architecture != AssemblyArchitecture.AnyCPU) continue;

#if UNITY_6000_5_OR_NEWER
                if (assembly is { Platform: AssemblyPlatform.Android, Architecture: AssemblyArchitecture.X86 or AssemblyArchitecture.X64 }) continue;
#elif UNITY_6000_0_OR_NEWER
                if (assembly is { Platform: AssemblyPlatform.Android, Architecture: AssemblyArchitecture.X86 })
                    continue;
#endif

                assemblies.Add(assembly);
            }

            Version sdkVersion = null;
            if (headerPath != null && VAWrapperDownloader.TryParseVersionFromHeader(headerPath, out var parsedVersion))
                sdkVersion = parsedVersion;

            var isSupported = VAWrapperDownloader.IsSdkVersionSupported(sdkVersion);
            var duplicateGroup = assemblies
                .GroupBy(assembly => (assembly.Platform, assembly.Architecture, assembly.Type))
                .FirstOrDefault(group => group.Count() > 1);
            var duplicateVariant = duplicateGroup?.First();
            var duplicatePaths = duplicateGroup?.Select(assembly => assembly.Path).ToArray() ?? Array.Empty<string>();

            if (!isSupported && Directory.Exists(extractPath)) Directory.Delete(extractPath, true);

            return new SdkZipPreview(assemblies, sdkVersion, isSupported, duplicateVariant, duplicatePaths);
        }

        public static IReadOnlyList<string> ImportAssemblies(IEnumerable<VAudioAssembly> assemblies,
            VAGameType gameType, VASdkType sdkType)
        {
            if (assemblies == null) throw new ArgumentNullException(nameof(assemblies));
            if (sdkType != VASdkType.C && sdkType != VASdkType.CSharp)
                throw new ArgumentOutOfRangeException(nameof(sdkType), sdkType, "A supported SDK type is required.");
            if (!Enum.IsDefined(typeof(VAGameType), gameType))
                throw new ArgumentOutOfRangeException(nameof(gameType), gameType, "A supported game type is required.");

            var selectedAssemblies = assemblies.ToList();
            if (selectedAssemblies.Count == 0)
                throw new ArgumentException("At least one SDK assembly must be selected.", nameof(assemblies));

            var variants =
                new HashSet<(AssemblyPlatform Platform, AssemblyArchitecture Architecture, AssemblyType Type)>();
            foreach (var assembly in selectedAssemblies)
            {
                if (string.IsNullOrWhiteSpace(assembly.Path) || !File.Exists(assembly.Path))
                    throw new ArgumentException(
                        $"The SDK assembly path is missing or does not exist: '{assembly.Path}'.",
                        nameof(assemblies));
                if (assembly.Platform == AssemblyPlatform.Unknown ||
                    !Enum.IsDefined(typeof(AssemblyPlatform), assembly.Platform))
                    throw new ArgumentException(
                        $"The SDK assembly has an unsupported platform: {assembly.Platform}.",
                        nameof(assemblies));
                if (assembly.Architecture == AssemblyArchitecture.Unknown ||
                    !Enum.IsDefined(typeof(AssemblyArchitecture), assembly.Architecture))
                    throw new ArgumentException(
                        $"The SDK assembly has an unsupported architecture: {assembly.Architecture}.",
                        nameof(assemblies));
                if (assembly.Type == AssemblyType.Unknown || !Enum.IsDefined(typeof(AssemblyType), assembly.Type))
                    throw new ArgumentException($"The SDK assembly has an unsupported type: {assembly.Type}.",
                        nameof(assemblies));

                var isDotNet = assembly.Platform == AssemblyPlatform.DotNet;
                if (isDotNet != (sdkType == VASdkType.CSharp))
                    throw new ArgumentException(
                        $"The selected {sdkType} SDK cannot import a {assembly.Platform} assembly.",
                        nameof(assemblies));
                if (isDotNet && assembly.Architecture != AssemblyArchitecture.AnyCPU)
                    throw new ArgumentException("C# SDK assemblies must use the AnyCPU architecture.",
                        nameof(assemblies));
                if (!variants.Add((assembly.Platform, assembly.Architecture, assembly.Type)))
                    throw new ArgumentException(
                        $"More than one assembly was selected for {assembly.Platform} {assembly.Architecture} {assembly.Type}.",
                        nameof(assemblies));
            }

            var pluginsFolder = InstalledPluginsManager.FindPluginRootFolder(InstalledPluginsManager.PluginsFolderName);
            if (string.IsNullOrEmpty(pluginsFolder))
                throw new InvalidOperationException(
                    "Could not find the Vercidium Audio plugins folder in the project.");

            var importList = new Dictionary<string, VAudioAssembly>();
            foreach (var assembly in selectedAssemblies)
                CopyAssembly(assembly, pluginsFolder, importList);

            ConfigureImportedPlugins(importList);
            if (sdkType == VASdkType.CSharp) PluginDefineSymbols.AddDefineSymbol(gameType, sdkType);
            return importList.Keys.ToList().AsReadOnly();
        }

        public static async Task<string> ImportNativeWrapperAsync(Version sdkVersion, VAGameType gameType,
            VASdkType sdkType, Action<string> reportProgress = null)
        {
            if (sdkVersion == null) throw new ArgumentNullException(nameof(sdkVersion));
            if (!VAWrapperDownloader.IsSdkVersionSupported(sdkVersion))
                throw new InvalidOperationException(
                    $"Native wrapper branches are available for the {VAWrapperDownloader.SupportedSdkMinorVersion}.x SDK series.");

            var variantFolderName = gameType switch
            {
                VAGameType.TwoD => "2D",
                VAGameType.ThreeD => "3D",
                _ => throw new InvalidOperationException($"Unsupported game type: {gameType}.")
            };
            var wrapperRootPath =
                InstalledPluginsManager.FindPluginRootFolder(InstalledPluginsManager.NativeWrapperFolderName);
            if (string.IsNullOrEmpty(wrapperRootPath))
                throw new InvalidOperationException("Could not locate the NativeWrapper destination folder.");

            reportProgress?.Invoke("Preparing wrapper destination...");
            if (Directory.Exists(wrapperRootPath))
                PluginRemover.RemoveFolder(wrapperRootPath, InstalledPluginsManager.NativeWrapperFolderName);
            Directory.CreateDirectory(wrapperRootPath);

            reportProgress?.Invoke("Fetching GitHub branches...");
            var branches = await VAWrapperDownloader.GetAllBranchesAsync(VAWrapperDownloader.Repository);
            var branchName = VAWrapperDownloader.ResolveBestBranch(branches, sdkVersion);
            if (branchName == null)
                throw new InvalidOperationException(
                    $"No supported branch in {VAWrapperDownloader.Repository} matches VAudio v{sdkVersion}.");

            var zipBytes = await VAWrapperDownloader.DownloadBranchZipAsync(VAWrapperDownloader.Repository, branchName);
            var tempRoot = Path.Combine(Path.GetTempPath(), "Vercidium Audio");
            var tempZipPath = Path.Combine(tempRoot, $"{VAWrapperDownloader.Repository}-{branchName}.zip");
            Directory.CreateDirectory(tempRoot);
            await File.WriteAllBytesAsync(tempZipPath, zipBytes);

            var tempExtractPath =
                Path.Combine(tempRoot, $"{VAWrapperDownloader.Repository}-{branchName}-wrapper");
            if (Directory.Exists(tempExtractPath)) Directory.Delete(tempExtractPath, true);

#if VAUDIO_CSHARP_SDK_IMPORTED
            await ZipFile.ExtractToDirectoryAsync(tempZipPath, tempExtractPath);
#else
            ZipFile.ExtractToDirectory(tempZipPath, tempExtractPath);
#endif

            var repoRoot = Directory.GetDirectories(tempExtractPath).FirstOrDefault();
            if (repoRoot == null)
                throw new InvalidOperationException("The downloaded wrapper archive was empty.");

            var commonSource = Path.Combine(repoRoot, "common");
            var variantSource = Path.Combine(repoRoot, variantFolderName.ToLowerInvariant());
            if (!Directory.Exists(commonSource) || !Directory.Exists(variantSource))
                throw new InvalidOperationException(
                    $"The downloaded wrapper .zip is missing common or {variantFolderName} folders.");

            CopyDirectoryContents(commonSource, Path.Combine(wrapperRootPath, "Common"));
            CopyDirectoryContents(variantSource, Path.Combine(wrapperRootPath, variantFolderName));
            EnsureAsmdef(wrapperRootPath);

            AssetDatabase.Refresh();
            PluginDefineSymbols.AddDefineSymbol(gameType, sdkType);
            return variantFolderName;
        }

        private static bool IsNotBlacklistedSdkPath(string fullPath)
        {
            var tempPath = Path.GetTempPath();
            var relativePath = fullPath;
            if (fullPath.StartsWith(tempPath, StringComparison.OrdinalIgnoreCase))
                relativePath = fullPath[tempPath.Length..];
            return !relativePath.Contains("-double", StringComparison.OrdinalIgnoreCase) &&
                   !relativePath.Contains("2d", StringComparison.OrdinalIgnoreCase);
        }

        private static void CopyAssembly(VAudioAssembly assembly, string pluginsFolder,
            Dictionary<string, VAudioAssembly> importList)
        {
            if (string.IsNullOrEmpty(assembly.Path))
                throw new InvalidOperationException("Cannot copy an assembly with an empty source path.");

            var dir = Path.Combine(pluginsFolder, assembly.Platform.ToString(), assembly.Architecture.ToString(),
                assembly.Type.ToString());
            Directory.CreateDirectory(dir);

            var fileName = Path.GetFileName(assembly.Path);
            var filePath = Path.Combine(dir, fileName);
            File.Copy(assembly.Path, filePath, true);
            importList[filePath] = assembly;
            ImportAndDisableEditorCompatibility(filePath);

            if (assembly.Type != AssemblyType.Dev || assembly.Platform == AssemblyPlatform.DotNet) return;

            var sourceDirectory = Path.GetDirectoryName(assembly.Path);
            if (string.IsNullOrEmpty(sourceDirectory))
                throw new InvalidOperationException("Assembly directory cannot be null.");

            var glfwName = assembly.Platform switch
            {
                AssemblyPlatform.Windows => WinGlfwName,
                AssemblyPlatform.MacOS => "libglfw.3.dylib",
                AssemblyPlatform.Linux => "libglfw.so.3",
                _ => throw new NotSupportedException()
            };
            CopyDevCompanion(glfwName, "glfw3", sourceDirectory, dir, assembly, importList);

            var debugWindowName = assembly.Platform switch
            {
                AssemblyPlatform.Windows => WinDebugWindowName,
                AssemblyPlatform.MacOS or AssemblyPlatform.Linux => UnixDebugWindowName,
                _ => throw new NotSupportedException($"Dev SDKs are not supported on {assembly.Platform}.")
            };
            CopyDevCompanion(debugWindowName, "Debug Window", sourceDirectory, dir, assembly, importList);
        }

        private static void CopyDevCompanion(string fileName, string description, string sourceDirectory,
            string destinationDirectory, VAudioAssembly parent, Dictionary<string, VAudioAssembly> importList)
        {
            var source = Path.Combine(sourceDirectory, fileName);
            if (!File.Exists(source))
            {
                Debug.LogWarning($"Expected {description} file next to {parent.Path}, but it was not found.");
                return;
            }

            var destination = Path.Combine(destinationDirectory, fileName);
            File.Copy(source, destination, true);
            importList[destination] = new VAudioAssembly
            {
                Path = destination,
                Platform = parent.Platform,
                Architecture = parent.Architecture,
                Type = AssemblyType.Dev
            };
            ImportAndDisableEditorCompatibility(destination);
        }

        private static void ImportAndDisableEditorCompatibility(string absolutePath)
        {
            var assetPath = InstalledPluginsManager.ToAssetPath(absolutePath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            if (AssetImporter.GetAtPath(assetPath) is not UnityPluginImporter importer) return;

            importer.SetCompatibleWithEditor(false);
            AssetDatabase.SetLabels(importer, new[] { PluginLabel });
            importer.SaveAndReimport();
        }

        private static void CopyDirectoryContents(string sourceDir, string destDir)
        {
            foreach (var file in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
            {
                if (Path.GetExtension(file) is ".gitignore" or ".gitattributes" or ".csproj" or ".sln" or ".slnx")
                    continue;

                var relative = Path.GetRelativePath(sourceDir, file);
                var destPath = Path.Combine(destDir, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destPath) ??
                                          throw new InvalidOperationException("Directory cannot be null"));
                File.Copy(file, destPath, true);
            }
        }

        private static void EnsureAsmdef(string wrapperRootPath)
        {
            var asmdefPath = Path.Combine(wrapperRootPath, "vaudionativewrapper.asmdef");
            if (File.Exists(asmdefPath)) return;
            File.WriteAllText(asmdefPath, NativeWrapperAssemblyDefContents);
        }

        internal static void NormalizeExistingEditorCompatibility()
        {
            if (_hasNormalizedExistingPlugins) return;

            var plugins = AssetDatabase.FindAssets($"l:{PluginLabel}").Select(AssetDatabase.GUIDToAssetPath)
                .Select(path => (path, importer: AssetImporter.GetAtPath(path) as UnityPluginImporter))
                .Where(item => item.importer != null).ToList();

            var dotNetDevVariants = new HashSet<(AssemblyPlatform Platform, AssemblyArchitecture Architecture)>();
            foreach (var item in plugins)
                if (TryGetVariant(item.path, out var variant) && variant is
                        { Platform: AssemblyPlatform.DotNet, Type: AssemblyType.Dev })
                    dotNetDevVariants.Add((variant.Platform, variant.Architecture));

            foreach (var item in plugins)
            {
                if (!TryGetVariant(item.path, out var variant))
                {
                    if (!item.importer.GetCompatibleWithEditor()) continue;
                    item.importer.SetCompatibleWithEditor(false);
                    item.importer.SaveAndReimport();
                    continue;
                }

                var hasDotNetDev = variant.Platform == AssemblyPlatform.DotNet &&
                                   dotNetDevVariants.Contains((variant.Platform, variant.Architecture));
                if (!NeedsConfiguration(item.importer, variant, hasDotNetDev)) continue;
                ConfigureSingleImportedPlugin(item.importer, variant, hasDotNetDev);
                item.importer.SaveAndReimport();
            }

            _hasNormalizedExistingPlugins = true;
        }

        private static bool NeedsConfiguration(UnityPluginImporter importer, VAudioAssembly info, bool hasDotNetDev)
        {
            if (info.Platform == AssemblyPlatform.DotNet)
            {
                var isProduction = info.Type == AssemblyType.Production;
                var shouldBeEditorCompatible = info.Type == AssemblyType.Dev || !hasDotNetDev;
                return importer.GetCompatibleWithAnyPlatform() != isProduction ||
                       importer.GetCompatibleWithEditor() != shouldBeEditorCompatible;
            }

            if (importer.GetCompatibleWithEditor() || importer.GetCompatibleWithAnyPlatform()) return true;
            var expectedWindows32 = IsProduction(info, AssemblyPlatform.Windows, AssemblyArchitecture.X86);
            var expectedWindows64 = IsProduction(info, AssemblyPlatform.Windows, AssemblyArchitecture.X64) ||
                                    IsProduction(info, AssemblyPlatform.Windows, AssemblyArchitecture.ARM64);
            var expectedMac = info is { Platform: AssemblyPlatform.MacOS, Type: AssemblyType.Production };
            var expectedLinux = info is { Platform: AssemblyPlatform.Linux, Type: AssemblyType.Production };
            var expectedAndroid = info is { Platform: AssemblyPlatform.Android, Type: AssemblyType.Production };

            if (importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows) != expectedWindows32 ||
                importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64) != expectedWindows64 ||
                importer.GetCompatibleWithPlatform(BuildTarget.StandaloneOSX) != expectedMac ||
                importer.GetCompatibleWithPlatform(BuildTarget.StandaloneLinux64) != expectedLinux ||
                importer.GetCompatibleWithPlatform(BuildTarget.Android) != expectedAndroid) return true;

            if (expectedWindows32 && importer.GetPlatformData(BuildTarget.StandaloneWindows, "CPU") != "x86")
                return true;
            if (expectedWindows64 && importer.GetPlatformData(BuildTarget.StandaloneWindows64, "CPU") !=
                GetUnityCpuName(info.Architecture)) return true;
            if (expectedLinux && importer.GetPlatformData(BuildTarget.StandaloneLinux64, "CPU") !=
                GetUnityCpuName(info.Architecture)) return true;
            var androidCpu = info.Architecture switch
            {
                AssemblyArchitecture.ARM64 => "ARM64",
                AssemblyArchitecture.ARM32 => "ARMv7",
                AssemblyArchitecture.X86 => "X86",
                AssemblyArchitecture.X64 => "X86_64",
                _ => "AnyCPU"
            };
            return expectedAndroid && importer.GetPlatformData(BuildTarget.Android, "CPU") != androidCpu;
        }

        private static bool IsProduction(VAudioAssembly info, AssemblyPlatform platform,
            AssemblyArchitecture architecture)
        {
            return info.Platform == platform && info.Architecture == architecture &&
                   info.Type == AssemblyType.Production;
        }

        public static void ConfigureImportedPlugins(Dictionary<string, VAudioAssembly> assemblies)
        {
            var dotNetDevVariants = new HashSet<(AssemblyPlatform Platform, AssemblyArchitecture Architecture)>();
            foreach (var info in assemblies.Values.Where(info =>
                         info is { Platform: AssemblyPlatform.DotNet, Type: AssemblyType.Dev }))
                dotNetDevVariants.Add((info.Platform, info.Architecture));

            foreach (var kvp in assemblies)
            {
                var importer = GetImporter(kvp.Key);
                if (importer == null) continue;
                var hasDotNetDev = kvp.Value.Platform == AssemblyPlatform.DotNet &&
                                   dotNetDevVariants.Contains((kvp.Value.Platform, kvp.Value.Architecture));
                ConfigureSingleImportedPlugin(importer, kvp.Value, hasDotNetDev);
                importer.SaveAndReimport();
            }

            AssetDatabase.Refresh();
            _hasNormalizedExistingPlugins = false;
            NormalizeExistingEditorCompatibility();
        }

        internal static void ConfigureSingleImportedPlugin(UnityPluginImporter importer, VAudioAssembly info,
            bool hasDotNetDev = false)
        {
            AssetDatabase.SetLabels(importer, new[] { PluginLabel });
            if (info.Platform == AssemblyPlatform.DotNet)
            {
                var isProduction = info.Type == AssemblyType.Production;
                var shouldBeEditorCompatible = info.Type == AssemblyType.Dev || !hasDotNetDev;
                importer.SetCompatibleWithAnyPlatform(isProduction);
                importer.SetCompatibleWithEditor(shouldBeEditorCompatible);
                if (isProduction)
                {
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows, true);
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, true);
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, true);
                    importer.SetCompatibleWithPlatform(BuildTarget.Android, true);
                }
                else
                {
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows, false);
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, false);
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, false);
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, false);
                    importer.SetCompatibleWithPlatform(BuildTarget.Android, false);
                }

                return;
            }

            importer.SetCompatibleWithEditor(false);
            SetNativePlatformCompatibility(importer, info.Platform, info.Architecture,
                info.Type == AssemblyType.Production);
        }

        private static UnityPluginImporter GetImporter(string absolutePath)
        {
            if (absolutePath.Contains("vaudio-debug-window", StringComparison.OrdinalIgnoreCase)) return null;

            var relativePath = InstalledPluginsManager.ToAssetPath(absolutePath);
            var importer = AssetImporter.GetAtPath(relativePath) as UnityPluginImporter;
            if (importer == null) Debug.LogWarning($"Could not find PluginImporter at {relativePath}.");

            return importer;
        }

        private static bool TryGetVariant(string path, out VAudioAssembly variant)
        {
            var parts = path.Replace('\\', '/').Split('/');
            if (parts.Length >= 4 && Enum.TryParse(parts[^4], out AssemblyPlatform platform) &&
                Enum.TryParse(parts[^3], out AssemblyArchitecture architecture) &&
                Enum.TryParse(parts[^2], out AssemblyType type))
            {
                variant = new VAudioAssembly { Platform = platform, Architecture = architecture, Type = type };
                return true;
            }

            variant = default;
            return false;
        }

        private static void SetNativePlatformCompatibility(UnityPluginImporter importer, AssemblyPlatform platform,
            AssemblyArchitecture architecture, bool isProduction)
        {
            importer.SetCompatibleWithAnyPlatform(false);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows, false);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, false);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, false);
            importer.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, false);
            importer.SetCompatibleWithPlatform(BuildTarget.Android, false);

            if (!isProduction) return;

            switch (platform)
            {
                case AssemblyPlatform.Windows:
                    var windowsTarget = architecture == AssemblyArchitecture.X86
                        ? BuildTarget.StandaloneWindows
                        : BuildTarget.StandaloneWindows64;
                    importer.SetCompatibleWithPlatform(windowsTarget, true);
                    importer.SetPlatformData(windowsTarget, "CPU", GetUnityCpuName(architecture));
                    break;

                case AssemblyPlatform.MacOS:
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, true);
                    break;

                case AssemblyPlatform.Linux:
                    importer.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, true);
                    importer.SetPlatformData(BuildTarget.StandaloneLinux64, "CPU", GetUnityCpuName(architecture));
                    break;

                case AssemblyPlatform.Android:
                    importer.SetCompatibleWithPlatform(BuildTarget.Android, true);
                    importer.SetPlatformData(BuildTarget.Android, "CPU", architecture switch
                    {
                        AssemblyArchitecture.ARM64 => "ARM64",
                        AssemblyArchitecture.ARM32 => "ARMv7",
                        AssemblyArchitecture.X86 => "X86",
                        AssemblyArchitecture.X64 => "X86_64",
                        _ => "AnyCPU"
                    });
                    break;

                case AssemblyPlatform.DotNet:
                    throw new InvalidOperationException(
                        $".NET assemblies may not be configured with {nameof(ConfigureSingleImportedPlugin)}().");

                case AssemblyPlatform.Unknown:
                default:
                    throw new InvalidOperationException("Setting a plugin as 'Unknown' is not allowed.");
            }
        }

        private static string GetUnityCpuName(AssemblyArchitecture architecture)
        {
            return architecture switch
            {
                AssemblyArchitecture.X86 => "x86",
                AssemblyArchitecture.X64 => "x86_64",
                AssemblyArchitecture.ARM32 => "ARMv7",
                AssemblyArchitecture.ARM64 => "ARM64",
                _ => "AnyCPU"
            };
        }
    }

    public sealed class SdkZipPreview
    {
        internal SdkZipPreview(List<VAudioAssembly> assemblies, Version sdkVersion, bool isSupported,
            VAudioAssembly? duplicateVariant, string[] duplicatePaths)
        {
            Assemblies = assemblies.AsReadOnly();
            SdkVersion = sdkVersion;
            IsSupported = isSupported;
            DuplicateVariant = duplicateVariant;
            DuplicatePaths = Array.AsReadOnly(duplicatePaths);
        }

        public IReadOnlyList<VAudioAssembly> Assemblies { get; }
        public Version SdkVersion { get; }
        public bool IsSupported { get; }
        public VAudioAssembly? DuplicateVariant { get; }
        public IReadOnlyList<string> DuplicatePaths { get; }
    }
}