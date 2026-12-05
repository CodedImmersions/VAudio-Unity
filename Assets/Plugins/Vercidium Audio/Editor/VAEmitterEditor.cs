using UnityEditor;

namespace VAudioUnity.Editor
{
    public abstract class VAEmitterEditor : UnityEditor.Editor
    {
        protected bool AdvancedExpanded;
        protected bool AmbientExpanded;
        protected bool ClusteringExpanded;
        protected bool OcclusionExpanded = true;
        protected bool ReverbExpanded = true;

        protected void DrawFoldout(string title, ref bool expanded, params string[] propertyNames)
        {
            expanded = EditorGUILayout.BeginFoldoutHeaderGroup(expanded, title);
            if (expanded)
            {
                EditorGUI.indentLevel++;
                foreach (var propertyName in propertyNames)
                {
                    var property = serializedObject.FindProperty(propertyName);
                    if (property != null) EditorGUILayout.PropertyField(property, true);
                }

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }
    }
}