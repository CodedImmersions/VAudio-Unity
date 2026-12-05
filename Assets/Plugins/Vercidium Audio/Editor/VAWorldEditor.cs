using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor
{
    [CustomEditor(typeof(VAWorld))]
    public class VAWorldEditor : UnityEditor.Editor
    {
        private Texture2D _logo;

        private void OnEnable()
        {
            _logo = Resources.Load<Texture2D>("VA_Logo_Horizontal");
        }

        private void OnDisable()
        {
            _logo = null;
            Resources.UnloadUnusedAssets();
        }

        public override void OnInspectorGUI()
        {
            GUILayout.Space(5);

            if (_logo)
            {
                var imgWidth = _logo.width * 0.75f;
                var imgHeight = _logo.height * 0.75f;
                var boxWidth = imgWidth + 16f;
                var boxHeight = imgHeight + 16f;

                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();

                var bg = GUILayoutUtility.GetRect(boxWidth, boxHeight, GUILayout.Width(boxWidth),
                    GUILayout.Height(boxHeight));
                GUI.Box(bg, GUIContent.none);

                var img = new Rect(bg.x + 8f, bg.y + 8f, imgWidth, imgHeight);
                GUI.DrawTexture(img, _logo, ScaleMode.ScaleToFit);

                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();

                GUILayout.Space(25);
            }

            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();
        }
    }
}