using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor.PluginManager.Core
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class InstalledPluginsManager
    {
        public const string PluginsFolderName = "Plugins";
        public const string NativeWrapperFolderName = "NativeWrapper";
        private static string _assemblyDefinitionPath;

        public static IReadOnlyList<(VAudioAssembly info, string folder, string library)> GetInstalledVariants()
        {
            var root = FindPluginRootFolder(PluginsFolderName);
            var variants = new List<(VAudioAssembly info, string folder, string library)>();
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return variants;

            var variantIndices =
                new Dictionary<(AssemblyPlatform Platform, AssemblyArchitecture Architecture, AssemblyType Type),
                    int>();
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                var assetPath = ToAssetPath(file);
                var parts = assetPath.Split('/');

                if (parts.Length < 4 || !Enum.TryParse(parts[^4], out AssemblyPlatform platform) ||
                    !Enum.TryParse(parts[^3], out AssemblyArchitecture architecture) ||
                    !Enum.TryParse(parts[^2], out AssemblyType type))
                    continue;

                var isLibrary = Path.GetFileName(file).StartsWith("vaudionative", StringComparison.OrdinalIgnoreCase) ||
                                Path.GetFileName(file)
                                    .StartsWith("libvaudionative", StringComparison.OrdinalIgnoreCase);

                var key = (platform, architecture, type);
                if (variantIndices.TryGetValue(key, out var index))
                {
                    if (isLibrary) variants[index] = (variants[index].info, variants[index].folder, assetPath);
                    continue;
                }

                var folderPath = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
                variants.Add((new VAudioAssembly { Platform = platform, Architecture = architecture, Type = type },
                    folderPath, isLibrary ? assetPath : null));
                variantIndices.Add(key, variants.Count - 1);
            }

            return variants;
        }

        public static string FindPluginRootFolder(string subfolder, bool createIfMissing = true)
        {
            if (string.IsNullOrEmpty(_assemblyDefinitionPath) || !File.Exists(_assemblyDefinitionPath))
                _assemblyDefinitionPath = Directory
                    .EnumerateFiles(Application.dataPath, "VAudioUnity.asmdef", SearchOption.AllDirectories)
                    .FirstOrDefault();

            if (_assemblyDefinitionPath == null)
            {
                if (VAPluginSettings.instance.VerboseLogging)
                    Debug.LogWarning("Unable to find VAudioUnity.asmdef under the project's Assets folder.");
                return null;
            }

            var rootDir = Directory.GetParent(_assemblyDefinitionPath)?.FullName;
            if (rootDir == null) return null;
            var pluginsFolder = Path.Combine(rootDir, subfolder);

            if (createIfMissing && !Directory.Exists(pluginsFolder)) Directory.CreateDirectory(pluginsFolder);
            return pluginsFolder;
        }

        public static string ToAssetPath(string fullPath)
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.GetRelativePath(projectRoot, fullPath).Replace('\\', '/');
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool HasImportedPlugins()
        {
            return AssetDatabase.FindAssets($"l:{PluginImporter.PluginLabel}").Length > 0;
        }

        public static bool IsNativeWrapperInstalled()
        {
            var wrapperFolder = FindPluginRootFolder(NativeWrapperFolderName, false);
            return !string.IsNullOrEmpty(wrapperFolder) &&
                   File.Exists(Path.Combine(wrapperFolder, "vaudionativewrapper.asmdef"));
        }
    }
}