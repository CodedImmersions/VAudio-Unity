using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor.PluginManager.Core
{
    public static class PluginRemover
    {
        public static PluginRemovalResult RemoveImportedPlugins()
        {
            var pluginsFolder =
                InstalledPluginsManager.FindPluginRootFolder(InstalledPluginsManager.PluginsFolderName, false);
            if (string.IsNullOrEmpty(pluginsFolder)) return PluginRemovalResult.Empty;

            var containsCSharpSdk = ContainsCSharpSdk(pluginsFolder);
            var variantsRemoved = CountVariants(pluginsFolder);
            EditorSdkSelector.Select(string.Empty);
            EditorSdkSelector.Unload();

            (int filesRemoved, int variantsRemoved, bool containsCSharpSdk) removal;
            AssetDatabase.StartAssetEditing();

            try
            {
                removal = RemoveFolder(pluginsFolder, InstalledPluginsManager.PluginsFolderName);
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
            {
                return new PluginRemovalResult(0, variantsRemoved, containsCSharpSdk, true);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.Refresh();
            }

            if (removal.containsCSharpSdk) PluginDefineSymbols.RemoveDefineSymbol();
            return new PluginRemovalResult(removal.filesRemoved, removal.variantsRemoved, removal.containsCSharpSdk,
                false);
        }

        public static void ScheduleImportedPluginsRemoval(bool containsCSharpSdk)
        {
            var pluginsFolder =
                InstalledPluginsManager.FindPluginRootFolder(InstalledPluginsManager.PluginsFolderName, false);
            if (string.IsNullOrEmpty(pluginsFolder))
                throw new InvalidOperationException("Could not locate the imported Plugins folder.");

            EditorSdkSelector.ScheduleAssetFolderDeletion(pluginsFolder, () =>
            {
                EditorSdkSelector.Select(string.Empty);
                EditorSdkSelector.Unload();
                if (containsCSharpSdk) PluginDefineSymbols.RemoveDefineSymbol();
            });
        }

        public static (int filesRemoved, int variantsRemoved, bool containsCSharpSdk) RemoveFolder(string folderPath,
            string expectedFolderName)
        {
            if (string.IsNullOrEmpty(folderPath))
                throw new ArgumentException("A folder path is required.", nameof(folderPath));
            if (string.IsNullOrEmpty(expectedFolderName))
                throw new ArgumentException("An expected folder name is required.", nameof(expectedFolderName));

            var assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var targetFolder = Path.GetFullPath(folderPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var relativePath = Path.GetRelativePath(assetsRoot, targetFolder);

            if (Path.IsPathRooted(relativePath) || relativePath == "." || relativePath == ".." ||
                relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("The folder to remove must be inside the project's Assets folder.");
            if (!string.Equals(Path.GetFileName(targetFolder), expectedFolderName, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Only the expected '{expectedFolderName}' folder can be removed.");

            var filesRemoved = 0;
            var containsCSharpSdk = false;
            var variants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(targetFolder))
                foreach (var file in Directory.EnumerateFiles(targetFolder, "*", SearchOption.AllDirectories))
                {
                    if (!file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) filesRemoved++;
                    if (!containsCSharpSdk)
                        containsCSharpSdk = HasPathSegment(file, targetFolder, nameof(AssemblyPlatform.DotNet));
                    var parts = Path.GetRelativePath(targetFolder, file)
                        .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (parts.Length >= 4 &&
                        Enum.TryParse(parts[0], out AssemblyPlatform _) &&
                        Enum.TryParse(parts[1], out AssemblyArchitecture _) &&
                        Enum.TryParse(parts[2], out AssemblyType _))
                        variants.Add(Path.Combine(parts[0], parts[1], parts[2]));
                }

            if (Directory.Exists(targetFolder)) Directory.Delete(targetFolder, true);
            var folderMeta = targetFolder + ".meta";
            if (File.Exists(folderMeta)) File.Delete(folderMeta);

            return (filesRemoved, variants.Count, containsCSharpSdk);
        }

        private static int CountVariants(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return 0;
            var variants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories))
            {
                var parts = Path.GetRelativePath(folderPath, file)
                    .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (parts.Length >= 4 &&
                    Enum.TryParse(parts[0], out AssemblyPlatform _) &&
                    Enum.TryParse(parts[1], out AssemblyArchitecture _) &&
                    Enum.TryParse(parts[2], out AssemblyType _))
                    variants.Add(Path.Combine(parts[0], parts[1], parts[2]));
            }

            return variants.Count;
        }

        public static bool ContainsCSharpSdk(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return false;
            var root = Path.GetFullPath(folderPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Any(file => HasPathSegment(file, root, nameof(AssemblyPlatform.DotNet)));
        }

        public static void RemoveVariant(string assetFolder)
        {
            if (string.IsNullOrEmpty(assetFolder) ||
                !assetFolder.Replace('\\', '/').StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException("The SDK variant must be an asset folder under Assets.");

            var pluginsRoot = InstalledPluginsManager.FindPluginRootFolder(
                InstalledPluginsManager.PluginsFolderName, false);
            if (string.IsNullOrEmpty(pluginsRoot))
                throw new InvalidOperationException("Could not locate the imported Plugins folder.");

            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var targetFolder = Path.GetFullPath(Path.Combine(projectRoot, assetFolder));
            var relativePath = Path.GetRelativePath(Path.GetFullPath(pluginsRoot), targetFolder);
            var parts = relativePath.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);
            if (Path.IsPathRooted(relativePath) || parts.Length != 3 ||
                !Enum.TryParse(parts[0], out AssemblyPlatform platform) ||
                !Enum.TryParse(parts[1], out AssemblyArchitecture architecture) ||
                !Enum.TryParse(parts[2], out AssemblyType type) ||
                platform == AssemblyPlatform.Unknown || !Enum.IsDefined(typeof(AssemblyPlatform), platform) ||
                architecture == AssemblyArchitecture.Unknown ||
                !Enum.IsDefined(typeof(AssemblyArchitecture), architecture) ||
                type == AssemblyType.Unknown || !Enum.IsDefined(typeof(AssemblyType), type))
                throw new InvalidOperationException("The path is not a recognized SDK variant folder.");

            EditorSdkSelector.ClearSelectionIfInsideFolder(assetFolder);
            if (!AssetDatabase.DeleteAsset(assetFolder))
                throw new IOException($"Could not remove SDK variant folder '{assetFolder}'.");
        }

        public static void RemoveNativeWrapper()
        {
            var wrapperFolder =
                InstalledPluginsManager.FindPluginRootFolder(InstalledPluginsManager.NativeWrapperFolderName, false);
            if (string.IsNullOrEmpty(wrapperFolder) ||
                (!Directory.Exists(wrapperFolder) &&
                 !File.Exists(Path.Combine(wrapperFolder, "vaudionativewrapper.asmdef"))))
                throw new DirectoryNotFoundException("The NativeWrapper folder was not found.");

            RemoveFolder(wrapperFolder, InstalledPluginsManager.NativeWrapperFolderName);
            PluginDefineSymbols.RemoveDefineSymbol();
        }

        public static void SchedulePackageRemoval()
        {
            var packageFolder = InstalledPluginsManager.FindPluginRootFolder(string.Empty, false);
            if (string.IsNullOrEmpty(packageFolder) || !Directory.Exists(packageFolder))
                throw new InvalidOperationException("Could not find the Vercidium Audio package folder.");

            var assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var targetFolder = Directory.GetParent(Path.GetFullPath(packageFolder)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                ?.FullName;

            if (targetFolder != null)
            {
                var relativePath = Path.GetRelativePath(assetsRoot, targetFolder);
                if (Path.IsPathRooted(relativePath) || relativePath == "." || relativePath == ".." ||
                    relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    relativePath.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                    throw new InvalidOperationException("The Vercidium Audio folder must be inside Assets.");
            }

            if (!string.Equals(Path.GetFileName(targetFolder), "Vercidium Audio", StringComparison.Ordinal) ||
                !string.Equals(Path.GetFileName(Path.GetDirectoryName(targetFolder)), "Plugins",
                    StringComparison.Ordinal))
                throw new InvalidOperationException("The Vercidium Audio package folder could not be verified.");

            EditorSdkSelector.ScheduleAssetFolderDeletion(targetFolder, () =>
            {
                EditorSdkSelector.Select(string.Empty);
                EditorSdkSelector.Unload();
                PluginDefineSymbols.RemoveDefineSymbol();

                var projectRoot = Directory.GetParent(assetsRoot)?.FullName;
                if (projectRoot == null) return;
                var settingsPath = Path.Combine(projectRoot, "ProjectSettings", "VAPluginSettings.asset");
                if (File.Exists(settingsPath)) File.Delete(settingsPath);
                else
                    Debug.LogWarning(
                        "Could not delete the VA project settings at 'ProjectSettings/VAPluginSettings.asset'.");
            });
        }

        private static bool HasPathSegment(string path, string root, string expectedSegment)
        {
            var start = root.Length;
            while (start < path.Length)
            {
                while (start < path.Length && (path[start] == Path.DirectorySeparatorChar ||
                                               path[start] == Path.AltDirectorySeparatorChar)) start++;
                var end = start;
                while (end < path.Length && path[end] != Path.DirectorySeparatorChar &&
                       path[end] != Path.AltDirectorySeparatorChar) end++;

                if (end - start == expectedSegment.Length &&
                    string.Compare(path, start, expectedSegment, 0, expectedSegment.Length,
                        StringComparison.OrdinalIgnoreCase) == 0) return true;
                start = end + 1;
            }

            return false;
        }

#if UNITY_6000_5_OR_NEWER
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public sealed class PluginRemovalResult
        {
            internal PluginRemovalResult(int filesRemoved, int variantsRemoved, bool containsCSharpSdk,
                bool restartRequired)
            {
                FilesRemoved = filesRemoved;
                VariantsRemoved = variantsRemoved;
                ContainsCSharpSdk = containsCSharpSdk;
                RestartRequired = restartRequired;
            }

            internal static PluginRemovalResult Empty { get; } = new(0, 0, false, false);

            public int FilesRemoved { get; }
            public int VariantsRemoved { get; }
            public bool ContainsCSharpSdk { get; }
            public bool RestartRequired { get; }
        }
    }
}