using UnityEditor;
using UnityEngine;

namespace OpenGameCore.Editor
{
    [CustomEditor(typeof(RuleRunner))]
    internal sealed class RuleRunnerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty context = serializedObject.FindProperty("context");
            EditorGUILayout.PropertyField(context);
            if (context.objectReferenceValue == null)
                EditorGUILayout.HelpBox("Assign a Game Context to receive signals and share variables.", MessageType.Info);

            SerializedProperty rules = serializedObject.FindProperty("rules");
            for (int index = 0; index < rules.arraySize; index++)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                    SerializedProperty trigger = rule.FindPropertyRelative("trigger");
                    string label = string.IsNullOrWhiteSpace(trigger.stringValue) ? $"Rule {index + 1}" : trigger.stringValue;
                    int command = RuleBlockInspector.DrawListHeader(label, rule, index, rules.arraySize);
                    if (command != 0)
                    {
                        RuleBlockInspector.UpdateList(rules, index, command);
                        break;
                    }

                    SerializedProperty conditions = rule.FindPropertyRelative("conditions");
                    SerializedProperty actions = rule.FindPropertyRelative("actions");
                    if (rule.isExpanded)
                    {
                        EditorGUILayout.PropertyField(trigger, new GUIContent("Trigger signal"));
                        RuleBlockInspector.DrawList(conditions, RuleBlockKind.Condition);
                        RuleBlockInspector.DrawList(actions, RuleBlockKind.Action);
                    }
                    else
                    {
                        string issue = RuleBlockInspector.FirstIssue(conditions, RuleBlockKind.Condition)
                            ?? RuleBlockInspector.FirstIssue(actions, RuleBlockKind.Action);
                        if (issue != null)
                            EditorGUILayout.HelpBox($"{label} — {issue}", MessageType.Warning);
                    }
                }
            }

            if (GUILayout.Button("Add Rule"))
            {
                int index = rules.arraySize++;
                SerializedProperty rule = rules.GetArrayElementAtIndex(index);
                rule.isExpanded = true;
                rule.FindPropertyRelative("trigger").stringValue = string.Empty;
                rule.FindPropertyRelative("conditions").ClearArray();
                rule.FindPropertyRelative("actions").ClearArray();
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
