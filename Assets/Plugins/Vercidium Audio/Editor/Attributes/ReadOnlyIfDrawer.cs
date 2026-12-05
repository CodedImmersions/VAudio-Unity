using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor.Attributes
{
    [CustomPropertyDrawer(typeof(ReadOnlyIfAttribute))]
    public class ReadOnlyIfDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var attr = (ReadOnlyIfAttribute)attribute;
            var guiEnabled = GUI.enabled;

            if (DrawerUtility.ConditionMet(property, attr.FieldName, attr.MustEqual, attr.IsInverse))
                GUI.enabled = false;

            EditorGUI.PropertyField(position, property, label, true);
            GUI.enabled = guiEnabled;
        }
    }
}