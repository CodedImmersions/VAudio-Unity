using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static VAudioUnity.Helpers;

#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
using vaudionativewrapper.managed;
#endif

namespace VAudioUnity.Editor
{
    [CustomEditor(typeof(VADefaultMaterial))]
    public class VADefaultMaterialEditor : UnityEditor.Editor
    {
        private int _lastMaterialType;

        private void OnEnable()
        {
            var material = (VADefaultMaterial)target;
            if (!material.initializedFromDefaults)
            {
                var existingTypes = Resources.FindObjectsOfTypeAll<VADefaultMaterial>()
                    .Where(x => x != material).Select(x => x.materialType).ToArray();
                if (Array.IndexOf(existingTypes, material.materialType) >= 0)
                    foreach (MaterialType type in Enum.GetValues(typeof(MaterialType)))
                    {
                        if (Array.IndexOf(existingTypes, type) >= 0) continue;
                        material.materialType = type;
                        break;
                    }
            }

            _lastMaterialType = (int)material.materialType;
            if (!material.initializedFromDefaults) ReadDefaults(material);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var typeProperty = serializedObject.FindProperty("materialType");
            var previousType = typeProperty.intValue;

            DrawPropertiesExcluding(serializedObject, "m_Script", "id", "initializedFromDefaults");
            serializedObject.ApplyModifiedProperties();

            var material = (VADefaultMaterial)target;
            var currentType = (int)material.materialType;
            if (currentType != previousType || currentType != _lastMaterialType)
            {
                var duplicateAfterChange = Resources.FindObjectsOfTypeAll<VADefaultMaterial>()
                    .FirstOrDefault(x => x != material && x.materialType == material.materialType);
                if (duplicateAfterChange)
                {
                    material.materialType = (MaterialType)_lastMaterialType;
                    EditorUtility.SetDirty(material);
                    serializedObject.Update();
                    EditorGUILayout.HelpBox(
                        $"'{duplicateAfterChange.name}' already overrides that default material. Each default material can have one override asset.",
                        MessageType.Error);
                    return;
                }

                ReadDefaults(material);
                _lastMaterialType = currentType;
            }

            var duplicate = Resources.FindObjectsOfTypeAll<VADefaultMaterial>()
                .FirstOrDefault(x => x != material && x.materialType == material.materialType);
            if (duplicate)
                EditorGUILayout.HelpBox(
                    $"'{duplicate.name}' already overrides {material.materialType}. Only one default override per material can be used in a world.",
                    MessageType.Warning);
        }

        private static void ReadDefaults(VADefaultMaterial material)
        {
            World temporaryWorld = null;
            try
            {
                temporaryWorld = new World();
                if (!temporaryWorld.HasMaterial(material.materialType))
                {
                    Debug.LogError($"Could not read native defaults for {material.materialType}.", material);
                    return;
                }

                var defaults = temporaryWorld.GetMaterial(material.materialType);
                Undo.RecordObject(material, "Read VAudio Material Defaults");
                material.absorptionLF = defaults.AbsorptionLF;
                material.absorptionHF = defaults.AbsorptionHF;
                material.scattering = defaults.Scattering;
                material.transmissionLF = defaults.TransmissionLF;
                material.transmissionHF = defaults.TransmissionHF;
                material.flatTransmissionLF = defaults.FlatTransmissionLF;
                material.flatTransmissionHF = defaults.FlatTransmissionHF;

#if VAUDIO_C_SDK_IMPORTED
                material.color = ToUnity(defaults.Color);
#else
                material.color = ToUnity(temporaryWorld.GetMaterialColor(material.materialType));
#endif

                material.initializedFromDefaults = true;
                EditorUtility.SetDirty(material);
            }
            finally
            {
#if VAUDIO_C_SDK_IMPORTED
                temporaryWorld?.Destroy();
#else
                temporaryWorld?.Dispose();
#endif
            }
        }
    }
}