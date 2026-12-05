using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor.Attributes
{
    [CustomPropertyDrawer(typeof(HideIfAttribute))]
    public class HideIfDrawer : PropertyDrawer
    {
        private bool IsHidden(SerializedProperty property)
        {
            var attr = (HideIfAttribute)attribute;
            return DrawerUtility.ConditionMet(property, attr.FieldName, attr.MustEqual, attr.IsInverse);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (IsHidden(property)) return;
            EditorGUI.PropertyField(position, property, label, true);
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (IsHidden(property)) return -EditorGUIUtility.standardVerticalSpacing;
            return EditorGUI.GetPropertyHeight(property, label, true);
        }
    }
}