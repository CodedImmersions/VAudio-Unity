using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor
{
    [CustomEditor(typeof(VADebugger))]
    public class VADebuggerEditor : UnityEditor.Editor
    {
        private VADebugger _debugger;
        private string _exportFileName = "WorldExport.va";

        private void OnEnable()
        {
            _debugger = (VADebugger)target;
        }

        private void OnDisable()
        {
            _debugger = null;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            GUILayout.Space(20);

            _exportFileName = EditorGUILayout.TextField("Export file name", _exportFileName);
            var canExport = Application.isPlaying && VAWorld.Initialized && VAWorld.Instance &&
                            _debugger.IsDevSdkActive;
            using (new EditorGUI.DisabledScope(!canExport))
            {
                if (GUILayout.Button("Export World")) _debugger.ExportWorld(_exportFileName);
            }

            if (Application.isPlaying && VAWorld.Initialized && !_debugger.IsDevSdkActive)
                EditorGUILayout.HelpBox("Debug window and world export require a dev SDK.", MessageType.Info);
        }
    }
}