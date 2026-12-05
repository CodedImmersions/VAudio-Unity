using System;
using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor.Attributes
{
    internal static class DrawerUtility
    {
        public static bool ConditionMet(SerializedProperty property, string siblingFieldName, object mustEqual,
            bool isInverse)
        {
            var siblingPath = GetSiblingPath(property.propertyPath, siblingFieldName);
            var sibling = property.serializedObject.FindProperty(siblingPath);
            if (sibling == null) return false;

            var matches = ValuesEqual(sibling, mustEqual);
            return isInverse ? !matches : matches;
        }

        private static string GetSiblingPath(string propertyPath, string siblingFieldName)
        {
            var lastDot = propertyPath.LastIndexOf('.');
            return lastDot < 0 ? siblingFieldName : propertyPath[..(lastDot + 1)] + siblingFieldName;
        }

        private static bool ValuesEqual(SerializedProperty prop, object mustEqual)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Enum:
                    return prop.enumValueIndex == Convert.ToInt32(mustEqual);
                case SerializedPropertyType.Boolean:
                    return prop.boolValue.Equals(mustEqual);
                case SerializedPropertyType.Integer:
                    return prop.intValue == Convert.ToInt32(mustEqual);
                case SerializedPropertyType.String:
                    return prop.stringValue.Equals(mustEqual);
                case SerializedPropertyType.ObjectReference:
                    return Equals(prop.objectReferenceValue, mustEqual);
                case SerializedPropertyType.ManagedReference:
                    return prop.managedReferenceValue != null && prop.managedReferenceValue.Equals(mustEqual);
                default:
                    Debug.LogWarning($"Unsupported property type '{prop.propertyType}' for field '{prop.name}'");
                    return false;
            }
        }
    }
}