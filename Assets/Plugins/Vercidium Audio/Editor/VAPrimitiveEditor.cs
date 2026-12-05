using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
#endif

namespace VAudioUnity.Editor
{
    [CanEditMultipleObjects]
    [CustomEditor(typeof(VAPrimitive))]
    public class VAPrimitiveEditor : UnityEditor.Editor
    {
        private const float VoxelCellWidth = 64f;
        private VAPrimitive _script;

        private bool _voxelFoldout;
        private Vector2 _voxelScroll;

        private void OnEnable()
        {
            _script = target as VAPrimitive;
        }

        private void OnDisable()
        {
            _script = null;
        }

        public override void OnInspectorGUI()
        {
            _script.ValidatePrimitive(false);

            if (_script.type == PrimitiveType.Mesh && _script.TryGetComponent(out MeshFilter meshFilter) &&
                meshFilter.sharedMesh && !meshFilter.sharedMesh.isReadable)
            {
                EditorGUILayout.HelpBox("You are using the mesh primitive type without Mesh Read/Write enabled.\n" +
                                        "Please go to the mesh, and check the Read/Write box in the inspector.\n\n" +
                                        "Note that this duplicates the mesh in memory, so only use this if absolutely necessary.",
                    MessageType.Error);

                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Fix Now", GUILayout.Width(90)))
                {
                    var obj = AssetDatabase.LoadAssetAtPath<GameObject>(
                        AssetDatabase.GetAssetPath(meshFilter.sharedMesh));
                    EditorGUIUtility.PingObject(obj);
                    Selection.activeObject = obj;
                }

                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();

                GUILayout.Space(20);
            }

            serializedObject.Update();
            DrawMaterialDropdown();
            var shapeDetectionProperty = serializedObject.FindProperty("shapeDetection");
            EditorGUILayout.PropertyField(shapeDetectionProperty);
            DrawPrimitiveTypeDropdown();
            DrawPropertiesExcluding(serializedObject, "m_Script", "material", "shapeDetection", "type",
                "primitiveData", "voxelData");
            serializedObject.ApplyModifiedProperties();

            if (_script.type != PrimitiveType.Voxel && VAPrimitive.GetSizeFields(_script.type).Length > 0)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Size", EditorStyles.boldLabel);

                using (new EditorGUI.DisabledScope(_script.sizeDetection == PrimitiveDetection.Auto))
                {
                    VAPrimitive.GetSizeFields(_script.type)
                        .Aggregate(0, (current, field) => DrawSizeField(field, current));
                }
            }
            else if (_script.type == PrimitiveType.Voxel)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Voxel Grid", EditorStyles.boldLabel);

                var vd = _script.voxelData;

                EditorGUI.BeginChangeCheck();
                var scale = EditorGUILayout.FloatField("Voxel Scale", vd.voxelScale);
                var dims = EditorGUILayout.Vector3IntField("Dimensions", new Vector3Int(vd.width, vd.height, vd.depth));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(_script, "Edit Voxel Grid");
                    vd.voxelScale = Mathf.Max(0.001f, scale);
                    if (dims.x != vd.width || dims.y != vd.height || dims.z != vd.depth)
                        vd.Resize(dims.x, dims.y, dims.z);
                }

                _voxelFoldout = EditorGUILayout.Foldout(_voxelFoldout, $"Voxels ({vd.width}×{vd.height}×{vd.depth})");
                if (_voxelFoldout)
                {
                    EditorGUI.indentLevel++;

                    var contentWidth = vd.width * VoxelCellWidth;
                    var viewWidth = EditorGUIUtility.currentViewWidth - 40f;
                    var rowHeight = EditorGUIUtility.singleLineHeight + 4f;
                    var contentHeight = vd.depth * (rowHeight + vd.height * rowHeight);

                    var needsHorizontalScroll = contentWidth > viewWidth;
                    var needsVerticalScroll = contentHeight > 500f;

                    if (needsHorizontalScroll || needsVerticalScroll)
                        _voxelScroll = EditorGUILayout.BeginScrollView(_voxelScroll, needsHorizontalScroll,
                            needsVerticalScroll, GUILayout.Height(needsVerticalScroll ? 500f : contentHeight));

                    for (var z = 0; z < vd.depth; z++)
                    {
                        EditorGUILayout.LabelField($"Layer {z + 1}");
                        for (var y = 0; y < vd.height; y++)
                        {
                            EditorGUILayout.BeginHorizontal(needsHorizontalScroll
                                ? GUILayout.Width(contentWidth)
                                : GUILayout.ExpandWidth(false));
                            for (var x = 0; x < vd.width; x++)
                            {
                                var idx = z * vd.height * vd.width + y * vd.width + x;
                                var v = vd.voxels[idx];

                                EditorGUI.BeginChangeCheck();

                                v.material = (MaterialType)EditorGUILayout.EnumPopup(v.material, GUILayout.Width(60));
                                var cellRect = GUILayoutUtility.GetLastRect();
                                GUI.Label(cellRect, new GUIContent("", $"({x + 1}, {y + 1}, {z + 1}): {v.material}"));

                                if (!EditorGUI.EndChangeCheck()) continue;

                                Undo.RecordObject(_script, "Edit Voxel");
                                vd.voxels[idx] = v;
                            }

                            EditorGUILayout.EndHorizontal();
                        }
                    }

                    if (needsHorizontalScroll || needsVerticalScroll) EditorGUILayout.EndScrollView();
                    EditorGUI.indentLevel--;
                }
            }
        }

        private void DrawPrimitiveTypeDropdown()
        {
            var property = serializedObject.FindProperty("type");
            var availableTypes = VAPrimitive.AvailableTypes.ToArray();
            var names = availableTypes.Select(type => ObjectNames.NicifyVariableName(type.ToString())).ToArray();
            var currentIndex = Array.FindIndex(availableTypes, type => (int)type == property.intValue);

            int selectedIndex;
            bool changed;
            using (new EditorGUI.DisabledScope(_script.shapeDetection == PrimitiveDetection.Auto))
            {
                EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                selectedIndex = EditorGUILayout.Popup("Type", Mathf.Max(0, currentIndex), names);
                changed = EditorGUI.EndChangeCheck();
                EditorGUI.showMixedValue = false;
            }

            if (!changed) return;

            property.intValue = (int)availableTypes[selectedIndex];
        }

        private void DrawMaterialDropdown()
        {
            var property = serializedObject.FindProperty("material");
            if (property == null) return;

            var defaults = Enum.GetValues(typeof(MaterialType)).Cast<MaterialType>().ToArray();
            var overrides = Resources.FindObjectsOfTypeAll<VADefaultMaterial>().GroupBy(x => x.materialType)
                .ToDictionary(group => group.Key, group => group.First());
            var customs = Resources.LoadAll<VACustomMaterial>(string.Empty).OrderBy(x => x.materialName).ToArray();

            var selected = MaterialLabel(property.intValue, overrides, customs);
            var row = EditorGUILayout.GetControlRect();
            var valueRect = EditorGUI.PrefixLabel(row, new GUIContent("Material"));
            var mixed = targets.Cast<VAPrimitive>().Select(x => x.material).Distinct().Skip(1).Any();
            EditorGUI.showMixedValue = mixed;
            var clicked = EditorGUI.DropdownButton(valueRect,
                new GUIContent(mixed ? "—" : selected), FocusType.Keyboard);
            EditorGUI.showMixedValue = false;
            if (!clicked) return;

            var menu = new GenericMenu();
            foreach (var type in defaults)
            {
                var id = (int)type;
                var label = overrides.ContainsKey(type) ? $"{type}*" : type.ToString();
                menu.AddItem(new GUIContent(label), !mixed && property.intValue == id, () => SetMaterial(id));
            }

            if (customs.Length > 0) menu.AddSeparator(string.Empty);
            foreach (var custom in customs)
            {
                var id = custom.Id;
                var label = string.IsNullOrWhiteSpace(custom.materialName) ? custom.name : custom.materialName;
                menu.AddItem(new GUIContent(label), !mixed && property.intValue == id, () => SetMaterial(id));
            }

            menu.DropDown(valueRect);
        }

        private void SetMaterial(int id)
        {
            Undo.RecordObjects(targets, "Change VAudio Material");
            serializedObject.Update();
            serializedObject.FindProperty("material").intValue = id;
            serializedObject.ApplyModifiedProperties();
        }

        private static string MaterialLabel(int id, Dictionary<MaterialType, VADefaultMaterial> overrides,
            VACustomMaterial[] customs)
        {
            if (Enum.IsDefined(typeof(MaterialType), id))
            {
                var type = (MaterialType)id;
                return type + (overrides.ContainsKey(type) ? "*" : string.Empty);
            }

            var custom = customs.FirstOrDefault(x => x.Id == id);
            return custom
                ? string.IsNullOrWhiteSpace(custom.materialName) ? custom.name : custom.materialName
                : $"Missing material ({id})";
        }

        private int DrawSizeField(SizeField field, int offset)
        {
            switch (field.Kind)
            {
                case SizeFieldKind.Float:
                    EditorGUI.BeginChangeCheck();
                    var val = EditorGUILayout.FloatField(field.Label, _script.primitiveData[offset]);
                    if (!EditorGUI.EndChangeCheck()) return offset + 1;

                    Undo.RecordObject(_script, $"Change {field.Label}");
                    _script.primitiveData[offset] = val;
                    return offset + 1;

                case SizeFieldKind.Vector2:
                    var v = new Vector2(_script.primitiveData[offset], _script.primitiveData[offset + 1]);
                    EditorGUI.BeginChangeCheck();
                    v = EditorGUILayout.Vector2Field(field.Label, v);
                    if (!EditorGUI.EndChangeCheck()) return offset + 2;

                    Undo.RecordObject(_script, $"Change {field.Label}");
                    _script.primitiveData[offset] = v.x;
                    _script.primitiveData[offset + 1] = v.y;
                    return offset + 2;

                case SizeFieldKind.Voxel:
                    var w = Mathf.Max(1, Mathf.RoundToInt(_script.primitiveData[offset]));
                    var h = Mathf.Max(1, Mathf.RoundToInt(_script.primitiveData[offset + 1]));
                    var d = Mathf.Max(1, Mathf.RoundToInt(_script.primitiveData[offset + 2]));

                    EditorGUI.BeginChangeCheck();
                    var newDims = EditorGUILayout.Vector3IntField(field.Label + " Size", new Vector3Int(w, h, d));
                    if (EditorGUI.EndChangeCheck())
                    {
                        newDims.x = Mathf.Max(1, newDims.x);
                        newDims.y = Mathf.Max(1, newDims.y);
                        newDims.z = Mathf.Max(1, newDims.z);

                        Undo.RecordObject(_script, $"Resize {field.Label}");
                        ResizeVoxelGrid(offset, w, h, d, newDims.x, newDims.y, newDims.z);
                        w = newDims.x;
                        h = newDims.y;
                        d = newDims.z;
                    }

                    var voxelStart = offset + 3;
                    _voxelFoldout = EditorGUILayout.Foldout(_voxelFoldout, $"{field.Label} ({w}×{h}×{d})");
                    if (!_voxelFoldout) return voxelStart + w * h * d;

                    EditorGUI.indentLevel++;
                    for (var z = 0; z < d; z++)
                    {
                        EditorGUILayout.LabelField($"Layer {z}");
                        for (var y = 0; y < h; y++)
                        {
                            EditorGUILayout.BeginHorizontal();
                            for (var x = 0; x < w; x++)
                            {
                                var idx = voxelStart + z * h * w + y * w + x;
                                var mat = (MaterialType)Mathf.RoundToInt(_script.primitiveData[idx]);

                                EditorGUI.BeginChangeCheck();
                                mat = (MaterialType)EditorGUILayout.EnumPopup(mat, GUILayout.Width(60));
                                if (!EditorGUI.EndChangeCheck()) continue;

                                Undo.RecordObject(_script, "Edit Voxel");
                                _script.primitiveData[idx] = (float)mat;
                            }

                            EditorGUILayout.EndHorizontal();
                        }
                    }

                    EditorGUI.indentLevel--;
                    return voxelStart + w * h * d;

                default: return offset;
            }
        }

        private void ResizeVoxelGrid(int offset, int oldW, int oldH, int oldD, int newW, int newH, int newD)
        {
            var data = _script.primitiveData;
            var oldStart = offset + 3;

            var oldVoxels = new float[oldW * oldH * oldD];
            for (var i = 0; i < oldVoxels.Length && oldStart + i < data.Count; i++)
                oldVoxels[i] = data[oldStart + i];

            var newVoxels = new float[newW * newH * newD];
            for (var z = 0; z < Mathf.Min(oldD, newD); z++)
            for (var y = 0; y < Mathf.Min(oldH, newH); y++)
            for (var x = 0; x < Mathf.Min(oldW, newW); x++)
                newVoxels[z * newH * newW + y * newW + x] = oldVoxels[z * oldH * oldW + y * oldW + x];

            data[offset] = newW;
            data[offset + 1] = newH;
            data[offset + 2] = newD;
            data.RemoveRange(oldStart, data.Count - oldStart);
            data.AddRange(newVoxels);
        }
    }
}