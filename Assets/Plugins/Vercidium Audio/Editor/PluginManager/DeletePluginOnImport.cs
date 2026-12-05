#if !VAUDIO_DISABLE_PLUGIN_DELETE
using System.IO;
using UnityEditor;
using VAudioUnity.Editor.PluginManager.Core.Importer;

namespace VAudioUnity.Editor.PluginManager
{
    public static class DeletePluginOnImport
    {
        [InitializeOnLoadMethod]
        private static void Init()
        {
            EditorApplication.delayCall += () =>
            {
                try
                {
                    var pluginsFolder = InstalledPluginsManager.FindPluginRootFolder(
                        InstalledPluginsManager.PluginsFolderName);
                    if (Directory.Exists(pluginsFolder)) Directory.Delete(pluginsFolder, true);

                    var nativeWrapperFolder = InstalledPluginsManager.FindPluginRootFolder(
                        InstalledPluginsManager.NativeWrapperFolderName);
                    if (Directory.Exists(nativeWrapperFolder)) Directory.Delete(nativeWrapperFolder, true);
                    
                    PluginDefineSymbols.RemoveDefineSymbol();
                }
                finally
                {
                    AssetDatabase.DeleteAsset(GetCurrentScriptPath());
                    AssetDatabase.Refresh();
                }
            };
        }
        
        private static string GetCurrentScriptPath()
        {
            var guids = AssetDatabase.FindAssets($"{nameof(DeletePluginOnImport)} t:script");
        
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == nameof(DeletePluginOnImport)) return path;
            }
        
            return string.Empty;
        }
    }
}
#endif