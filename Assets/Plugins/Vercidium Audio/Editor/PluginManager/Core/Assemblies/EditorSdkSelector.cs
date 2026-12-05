using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor.PluginManager.Core
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static partial class EditorSdkSelector
#else
    public static class EditorSdkSelector
#endif
    {
        private static readonly string PreferenceKey =
            $"VAudio.EditorPluginUtility.{Path.GetFullPath(Directory.GetCurrentDirectory())}";

        private static readonly string PendingDeleteKey = $"{PreferenceKey}.PendingPluginFolderDeletion";

        private static readonly List<IntPtr> LoadedHandles = new();

        private static string StartupSessionKey => $"{PreferenceKey}.PreloadedThisEditorSession";

        public static string SelectedPath => EditorPrefs.GetString(PreferenceKey, string.Empty);
        public static string LoadedPath { get; private set; }

#if UNITY_6000_5_OR_NEWER
        [Unity.Scripting.LifecycleManagement.OnCodeInitializing]
#else
        [InitializeOnLoadMethod]
#endif
        private static void Init()
        {
            if (SessionState.GetBool(StartupSessionKey, false)) return;
            SessionState.SetBool(StartupSessionKey, true);

            CompletePendingPluginFolderDeletion();

            var selected = SelectedPath;
            if (string.IsNullOrEmpty(selected) || !File.Exists(ToFullPath(selected)) || !IsCurrentEditorSdk(selected))
            {
                selected = FindDefaultHostSdk();
                EditorPrefs.SetString(PreferenceKey, selected ?? string.Empty);
            }

            if (!string.IsNullOrEmpty(selected)) Load(selected);
        }

        public static void Select(string assetPath)
        {
            if (!string.IsNullOrEmpty(assetPath) && !IsCurrentEditorSdk(assetPath))
                throw new ArgumentException("The SDK variant does not match this Editor's platform and architecture.",
                    nameof(assetPath));
            EditorPrefs.SetString(PreferenceKey, assetPath ?? string.Empty);
            if (string.IsNullOrEmpty(assetPath)) return;

            if (!string.Equals(LoadedPath, assetPath, StringComparison.OrdinalIgnoreCase))
                RestartEditor();
        }

        public static void ClearSelectionIfInsideFolder(string assetFolder)
        {
            var normalizedFolder = assetFolder.Replace('\\', '/').TrimEnd('/');
            var normalizedSelection = SelectedPath.Replace('\\', '/');
            if (normalizedSelection.StartsWith(normalizedFolder + "/", StringComparison.OrdinalIgnoreCase))
                Select(string.Empty);

            var normalizedLoadedPath = LoadedPath?.Replace('\\', '/');
            if (normalizedLoadedPath != null &&
                normalizedLoadedPath.StartsWith(normalizedFolder + "/", StringComparison.OrdinalIgnoreCase))
                Unload();
        }

        public static void Unload()
        {
            for (var i = LoadedHandles.Count - 1; i >= 0; i--)
                if (!ReleaseNative(LoadedHandles[i]))
                    Debug.LogWarning("Could not release a preloaded VAudio SDK library handle.");

            LoadedHandles.Clear();
            LoadedPath = null;
        }

        public static void ScheduleAssetFolderDeletion(string folderPath, Action beforeRestart = null)
        {
            var assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var targetFolder = Path.GetFullPath(folderPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var relativePath = Path.GetRelativePath(assetsRoot, targetFolder);
            if (Path.IsPathRooted(relativePath) || relativePath == "." || relativePath == ".." ||
                relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("The folder to delete must be inside the project's Assets folder.");

            beforeRestart?.Invoke();
            EditorPrefs.SetString(PendingDeleteKey, targetFolder);
            EditorApplication.OpenProject(Directory.GetCurrentDirectory(), Environment.GetCommandLineArgs());
        }

        private static void CompletePendingPluginFolderDeletion()
        {
            var folderPath = EditorPrefs.GetString(PendingDeleteKey, string.Empty);
            if (string.IsNullOrEmpty(folderPath)) return;

            try
            {
                var assetsRoot = Path.GetFullPath(Application.dataPath)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var targetFolder = Path.GetFullPath(folderPath)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var relativePath = Path.GetRelativePath(assetsRoot, targetFolder);

                if (Path.IsPathRooted(relativePath) || relativePath == "." || relativePath == ".." ||
                    relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "The pending folder deletion is outside the project's Assets folder.");

                if (Directory.Exists(targetFolder)) Directory.Delete(targetFolder, true);

                var folderMeta = targetFolder + ".meta";
                if (File.Exists(folderMeta)) File.Delete(folderMeta);
                EditorPrefs.DeleteKey(PendingDeleteKey);
            }
            catch (Exception ex)
            {
                Debug.LogError(
                    $"Could not finish deleting the pending Vercidium Audio folder after Editor restart: {ex.Message}");
            }
        }

        private static bool IsCurrentEditorSdk(string assetPath)
        {
            var parts = assetPath.Replace('\\', '/').Split('/');
            if (parts.Length < 4 || !Enum.TryParse(parts[^4], out AssemblyPlatform platform) ||
                !Enum.TryParse(parts[^3], out AssemblyArchitecture architecture)) return false;
            var hostPlatform = Application.platform switch
            {
                RuntimePlatform.WindowsEditor => AssemblyPlatform.Windows,
                RuntimePlatform.OSXEditor => AssemblyPlatform.MacOS,
                RuntimePlatform.LinuxEditor => AssemblyPlatform.Linux,
                _ => AssemblyPlatform.Unknown
            };
            var hostArchitecture = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X86 => AssemblyArchitecture.X86,
                Architecture.X64 => AssemblyArchitecture.X64,
                Architecture.Arm64 => AssemblyArchitecture.ARM64,
                Architecture.Arm => AssemblyArchitecture.ARM32,
                _ => AssemblyArchitecture.Unknown
            };
            var matchesHost = platform == hostPlatform && (architecture == hostArchitecture ||
                                                           (hostPlatform == AssemblyPlatform.MacOS &&
                                                            architecture == AssemblyArchitecture.AnyCPU));
            if (!matchesHost) return false;

            return !assetPath.Replace('\\', '/').Contains($"/{AssemblyType.Dev}/") ||
                   HasProductionCounterpart(assetPath);
        }

        public static bool IsCurrentEditorVariant(VAudioAssembly variant)
        {
            var hostPlatform = Application.platform switch
            {
                RuntimePlatform.WindowsEditor => AssemblyPlatform.Windows,
                RuntimePlatform.OSXEditor => AssemblyPlatform.MacOS,
                RuntimePlatform.LinuxEditor => AssemblyPlatform.Linux,
                _ => AssemblyPlatform.Unknown
            };
            var hostArchitecture = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X86 => AssemblyArchitecture.X86,
                Architecture.X64 => AssemblyArchitecture.X64,
                Architecture.Arm64 => AssemblyArchitecture.ARM64,
                Architecture.Arm => AssemblyArchitecture.ARM32,
                _ => AssemblyArchitecture.Unknown
            };
            return variant.Platform == hostPlatform &&
                   (variant.Architecture == hostArchitecture ||
                    (hostPlatform == AssemblyPlatform.MacOS &&
                     variant.Architecture == AssemblyArchitecture.AnyCPU));
        }

        private static bool HasProductionCounterpart(string devAssetPath)
        {
            var productionAssetPath = devAssetPath.Replace($"/{AssemblyType.Dev}/", $"/{AssemblyType.Production}/");
            return productionAssetPath != devAssetPath && File.Exists(ToFullPath(productionAssetPath));
        }

        private static string FindDefaultHostSdk()
        {
            var platform = Application.platform switch
            {
                RuntimePlatform.WindowsEditor => AssemblyPlatform.Windows,
                RuntimePlatform.OSXEditor => AssemblyPlatform.MacOS,
                RuntimePlatform.LinuxEditor => AssemblyPlatform.Linux,
                _ => AssemblyPlatform.Unknown
            };
            var arch = RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X86 => AssemblyArchitecture.X86,
                Architecture.X64 => AssemblyArchitecture.X64,
                Architecture.Arm64 => AssemblyArchitecture.ARM64,
                Architecture.Arm => AssemblyArchitecture.ARM32,
                _ => AssemblyArchitecture.Unknown
            };
            var pluginsRoot = InstalledPluginsManager.FindPluginRootFolder(InstalledPluginsManager.PluginsFolderName);
            if (string.IsNullOrEmpty(pluginsRoot)) return null;
            var architectures = platform == AssemblyPlatform.MacOS
                ? new[] { arch, AssemblyArchitecture.AnyCPU, AssemblyArchitecture.X64 }
                : new[] { arch };
            foreach (var architecture in architectures.Distinct())
            {
                var folder = Path.Combine(pluginsRoot, platform.ToString(), architecture.ToString());
                foreach (var type in new[] { AssemblyType.Dev, AssemblyType.Production })
                {
                    var expected = Path.Combine(folder, type.ToString(), GetLibraryFileName(platform));
                    if (type == AssemblyType.Dev && !File.Exists(Path.Combine(folder, nameof(AssemblyType.Production),
                            GetLibraryFileName(platform))))
                        continue;
                    if (File.Exists(expected)) return ToAssetPath(expected);
                }
            }

            return !Directory.Exists(pluginsRoot)
                ? null
                : (from candidate in Directory.GetFiles(pluginsRoot, GetLibraryFileName(platform),
                        SearchOption.AllDirectories)
                    let normalized = candidate.Replace('\\', '/')
                    where normalized.Contains($"/{platform}/{arch}/") || (platform == AssemblyPlatform.MacOS &&
                                                                          normalized.Contains($"/{platform}/AnyCPU/"))
                    select ToAssetPath(candidate)).FirstOrDefault(IsCurrentEditorSdk);
        }

        private static string GetLibraryFileName(AssemblyPlatform platform)
        {
            return platform switch
            {
                AssemblyPlatform.Windows => "vaudionative.dll",
                AssemblyPlatform.MacOS => "libvaudionative.dylib",
                AssemblyPlatform.Linux => "libvaudionative.so",
                _ => "vaudionative"
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static string ToAssetPath(string fullPath)
        {
            return InstalledPluginsManager.ToAssetPath(fullPath);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static string ToFullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                assetPath));
        }

        private static void Load(string assetPath)
        {
            var fullPath = ToFullPath(assetPath);
            if (!File.Exists(fullPath)) return;

            try
            {
                var directory = Path.GetDirectoryName(fullPath);
                foreach (var companion in new[] { "glfw3.dll", "libglfw.3.dylib", "libglfw.so.3" })
                {
                    var companionPath = Path.Combine(directory ?? string.Empty, companion);
                    if (!File.Exists(companionPath)) continue;
                    var companionHandle = LoadNative(companionPath);
                    if (companionHandle != IntPtr.Zero) LoadedHandles.Add(companionHandle);
                }

                var handle = LoadNative(fullPath);
                if (handle == IntPtr.Zero)
                    throw new InvalidOperationException("The platform loader returned a null handle.");
                LoadedHandles.Add(handle);
                LoadedPath = assetPath;
                if (VAPluginSettings.instance.VerboseLogging) Debug.Log($"Loaded VAudio Editor SDK: {assetPath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"Could not preload VAudio Editor SDK '{assetPath}': {e.Message}");
            }
        }

        internal static void RestartEditor()
        {
            if (EditorUtility.DisplayDialog("Editor Restart", "The editor must restart to apply your changes.",
                    "Restart"))
                EditorApplication.OpenProject(Directory.GetCurrentDirectory(), Environment.GetCommandLineArgs());
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static IntPtr LoadNative(string path)
        {
#if UNITY_EDITOR_WIN
            return LoadLibrary(path);
#elif UNITY_EDITOR_OSX
            return dlopen(path, 2 | 0x8);
#elif UNITY_EDITOR_LINUX
            return dlopen(path, 2 | 0x100);
#else
            #error This platform isn't supported for loading SDKs!
            return IntPtr.Zero;
#endif
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool ReleaseNative(IntPtr handle)
        {
#if UNITY_EDITOR_WIN
            return FreeLibrary(handle);
#elif UNITY_EDITOR_OSX || UNITY_EDITOR_LINUX
            return dlclose(handle) == 0;
#else
            return false;
#endif
        }

#if UNITY_EDITOR_WIN
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibrary(string fileName);

        [DllImport("kernel32", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FreeLibrary(IntPtr module);
#elif UNITY_EDITOR_OSX
        [DllImport("/usr/lib/libSystem.B.dylib")]
        private static extern IntPtr dlopen(string fileName, int flags);
        [DllImport("/usr/lib/libSystem.B.dylib")]
        private static extern int dlclose(IntPtr handle);
#elif UNITY_EDITOR_LINUX
        [DllImport("libdl.so.2")]
        private static extern IntPtr dlopen(string fileName, int flags);
        [DllImport("libdl.so.2")]
        private static extern int dlclose(IntPtr handle);
#else
        #error This platform isn't supported for loading SDKs!
#endif
    }
}