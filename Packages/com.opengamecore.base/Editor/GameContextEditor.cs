using UnityEditor;
using UnityEngine;

namespace OpenGameCore.Editor
{
    [CustomEditor(typeof(GameContext))]
    internal sealed class GameContextEditor : UnityEditor.Editor
    {
        private string signalName = string.Empty;

        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                DrawDefaultInspector();

            if (!Application.isPlaying)
                return;

            var context = (GameContext)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Runtime variables", EditorStyles.boldLabel);
            foreach (var entry in context.Variables.GetEntries())
            {
                VariableValue value = entry.Value;
                string text = value.Kind switch
                {
                    VariableKind.Boolean => value.Boolean.ToString(),
                    VariableKind.Integer => value.Integer.ToString(),
                    VariableKind.Float => value.Float.ToString(),
                    _ => value.Text
                };
                EditorGUILayout.LabelField(entry.Key, text);
            }

            signalName = EditorGUILayout.TextField("Signal", signalName);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(signalName)))
            {
                if (GUILayout.Button("Raise Signal"))
                    context.RaiseSignal(signalName);
            }
        }

        public override bool RequiresConstantRepaint() => Application.isPlaying;
    }
}
