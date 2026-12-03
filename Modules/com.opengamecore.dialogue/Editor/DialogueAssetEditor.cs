using System.Collections.Generic;
using OpenGameCore.Editor;
using UnityEditor;

namespace OpenGameCore.Dialogue.Editor
{
    [CustomEditor(typeof(DialogueAsset))]
    internal sealed class DialogueAssetEditor : UnityEditor.Editor
    {
        private int selectedChoice;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!((DialogueAsset)target).TryValidate(out string error))
                EditorGUILayout.HelpBox(error, MessageType.Warning);

            serializedObject.Update();
            var labels = new List<string>();
            var conditions = new List<SerializedProperty>();
            SerializedProperty nodes = serializedObject.FindProperty("nodes");
            for (int nodeIndex = 0; nodeIndex < nodes.arraySize; nodeIndex++)
            {
                var node = nodes.GetArrayElementAtIndex(nodeIndex);
                var choices = node.FindPropertyRelative("choices");
                for (int index = 0; index < choices.arraySize; index++)
                {
                    var choice = choices.GetArrayElementAtIndex(index);
                    string name = $"{node.FindPropertyRelative("id").stringValue} / {choice.FindPropertyRelative("id").stringValue}";
                    labels.Add(name);
                    conditions.Add(choice.FindPropertyRelative("conditions"));
                }
            }

            if (labels.Count == 0)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Choice conditions", EditorStyles.boldLabel);
            selectedChoice = UnityEngine.Mathf.Clamp(selectedChoice, 0, labels.Count - 1);
            selectedChoice = EditorGUILayout.Popup("Choice", selectedChoice, labels.ToArray());
            for (int index = 0; index < labels.Count; index++)
            {
                if (index == selectedChoice)
                    continue;

                string issue = RuleBlockInspector.FirstIssue(conditions[index], RuleBlockKind.Condition);
                if (issue != null)
                    EditorGUILayout.HelpBox($"{labels[index]} — {issue}", MessageType.Warning);
            }
            RuleBlockInspector.DrawList(conditions[selectedChoice], RuleBlockKind.Condition);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
