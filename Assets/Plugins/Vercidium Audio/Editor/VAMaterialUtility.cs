using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor
{
    public static class VAMaterialUtility
    {
        private const string ResourcesRoot = "Assets/Resources";
        private const string ResourcesFolder = ResourcesRoot + "/Vercidium Audio";

        [MenuItem("Assets/Create/Vercidium Audio/Custom Material")]
        private static void CreateCustomMaterialMenu()
        {
            CreateCustomMaterial();
        }

        [MenuItem("Assets/Create/Vercidium Audio/Default Material")]
        private static void CreateDefaultMaterialMenu()
        {
            CreateDefaultMaterial();
        }

        public static void CreateCustomMaterial(string name = null)
        {
            var resourcesFolder = GetResourcesFolder();
            if (resourcesFolder == null) return;

            var usedIds =
                new HashSet<int>(Resources.LoadAll<VACustomMaterial>(string.Empty).Select(material => material.Id));
            var id = 1000;
            while (usedIds.Contains(id)) id++;

            var asset = ScriptableObject.CreateInstance<VACustomMaterial>();
            asset.id = id;
            var assetName = string.IsNullOrEmpty(name) ? id.ToString() : name;
            asset.materialName = assetName;

            var assetPath =
                AssetDatabase.GenerateUniqueAssetPath($"{resourcesFolder}/{SanitizeFileName(assetName)}.asset");
            AssetDatabase.CreateAsset(asset, assetPath);
            SelectCreatedAsset(asset);
        }

        public static void CreateDefaultMaterial(string name = null)
        {
            var resourcesFolder = GetResourcesFolder();
            if (resourcesFolder == null) return;

            var asset = ScriptableObject.CreateInstance<VADefaultMaterial>();
            var assetName = string.IsNullOrEmpty(name) ? "VA Default Material" : name;

            var assetPath =
                AssetDatabase.GenerateUniqueAssetPath($"{resourcesFolder}/{SanitizeFileName(assetName)}.asset");
            AssetDatabase.CreateAsset(asset, assetPath);
            SelectCreatedAsset(asset);
        }

        #region Helpers

        private static string GetResourcesFolder()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesRoot))
            {
                var resourcesGuid = AssetDatabase.CreateFolder("Assets", "Resources");
                if (string.IsNullOrEmpty(resourcesGuid))
                {
                    Debug.LogError($"Could not create Resources folder at '{ResourcesRoot}'.");
                    return null;
                }
            }

            if (AssetDatabase.IsValidFolder(ResourcesFolder)) return ResourcesFolder;
            var folderGuid = AssetDatabase.CreateFolder(ResourcesRoot, "Vercidium Audio");
            if (!string.IsNullOrEmpty(folderGuid)) return ResourcesFolder;

            Debug.LogError($"Could not create Resources folder at '{ResourcesFolder}'.");

            return null;
        }

        private static string SanitizeFileName(string fileName)
        {
            fileName = Path.GetInvalidFileNameChars().Aggregate(fileName,
                (current, invalidCharacter) => current.Replace(invalidCharacter, '_'));
            return string.IsNullOrWhiteSpace(fileName) ? "VA Material" : fileName;
        }

        private static void SelectCreatedAsset(Object asset)
        {
            AssetDatabase.SaveAssets();
            EditorUtility.FocusProjectWindow();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        #endregion
    }
}