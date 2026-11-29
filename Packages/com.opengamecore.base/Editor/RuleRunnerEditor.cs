using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OpenGameCore.Editor
{
    [CustomEditor(typeof(RuleRunner))]
    internal sealed class RuleRunnerEditor : UnityEditor.Editor
    {
        private static readonly Lazy<RuleRegistry> EditorRegistry = new(CreateRegistry);
        private RuleBlockDefinition[] conditions;
        private RuleBlockDefinition[] actions;

        private void OnEnable()
        {
            conditions = GetDefinitions(RuleBlockKind.Condition);
            actions = GetDefinitions(RuleBlockKind.Action);
        }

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
                    int command = DrawListHeader(string.IsNullOrWhiteSpace(trigger.stringValue)
                        ? $"Rule {index + 1}" : trigger.stringValue, rule, index, rules.arraySize);
                    if (command != 0)
                    {
                        UpdateList(rules, index, command);
                        break;
                    }

                    if (!rule.isExpanded)
                        continue;

                    EditorGUILayout.PropertyField(trigger, new GUIContent("Trigger signal"));
                    DrawBlocks(rule.FindPropertyRelative("conditions"), conditions, "Condition");
                    DrawBlocks(rule.FindPropertyRelative("actions"), actions, "Action");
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

        private static void DrawBlocks(SerializedProperty blocks, RuleBlockDefinition[] definitions, string title)
        {
            for (int index = 0; index < blocks.arraySize; index++)
            {
                SerializedProperty block = blocks.GetArrayElementAtIndex(index);
                SerializedProperty id = block.FindPropertyRelative("typeId");
                SerializedProperty arguments = block.FindPropertyRelative("arguments");
                int current = Array.FindIndex(definitions, definition => definition.Id == id.stringValue);
                string heading = current >= 0 ? definitions[current].Label
                    : string.IsNullOrEmpty(id.stringValue) ? $"Select {title.ToLowerInvariant()}" : $"Missing: {id.stringValue}";

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    int command = DrawListHeader(heading, block, index, blocks.arraySize);
                    if (command != 0)
                    {
                        UpdateList(blocks, index, command);
                        break;
                    }

                    if (!block.isExpanded)
                        continue;

                    string[] choices = new[] { "Select a block" }.Concat(definitions.Select(definition => definition.Label)).ToArray();
                    int selected = EditorGUILayout.Popup(title, current + 1, choices) - 1;
                    if (selected >= 0 && selected != current)
                    {
                        RuleBlockDefinition definition = definitions[selected];
                        id.stringValue = definition.Id;
                        ResetArguments(arguments, definition);
                        current = selected;
                    }

                    if (current >= 0)
                        DrawArguments(arguments, definitions[current]);
                    else if (!string.IsNullOrEmpty(id.stringValue))
                        EditorGUILayout.HelpBox("Install the module to use this block again. Its settings are retained.",
                            MessageType.Warning);
                }
            }

            if (GUILayout.Button($"Add {title}"))
            {
                int index = blocks.arraySize++;
                SerializedProperty block = blocks.GetArrayElementAtIndex(index);
                block.isExpanded = true;
                block.FindPropertyRelative("typeId").stringValue = string.Empty;
                block.FindPropertyRelative("arguments").ClearArray();
            }
        }

        private static int DrawListHeader(string label, SerializedProperty element, int index, int count)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, label, true);
                using (new EditorGUI.DisabledScope(index == 0))
                {
                    if (GUILayout.Button(new GUIContent("↑", "Move up"), GUILayout.Width(26)))
                        return -1;
                }

                using (new EditorGUI.DisabledScope(index == count - 1))
                {
                    if (GUILayout.Button(new GUIContent("↓", "Move down"), GUILayout.Width(26)))
                        return 1;
                }

                return GUILayout.Button(new GUIContent("×", "Remove"), GUILayout.Width(26)) ? 2 : 0;
            }
        }

        private static void UpdateList(SerializedProperty list, int index, int command)
        {
            if (command == 2)
                list.DeleteArrayElementAtIndex(index);
            else
                list.MoveArrayElement(index, index + command);
        }

        private static void DrawArguments(SerializedProperty arguments, RuleBlockDefinition definition)
        {
            if (arguments.arraySize != definition.Parameters.Count)
            {
                EditorGUILayout.HelpBox("The saved settings do not match this version of the block.", MessageType.Warning);
                if (GUILayout.Button("Reset Block Settings"))
                    ResetArguments(arguments, definition);

                return;
            }

            for (int index = 0; index < definition.Parameters.Count; index++)
            {
                RuleParameter parameter = definition.Parameters[index];
                SerializedProperty value = arguments.GetArrayElementAtIndex(index);
                if (parameter.Kind is VariableKind kind)
                {
                    if (value.FindPropertyRelative("kind").intValue != (int)kind)
                    {
                        EditorGUILayout.HelpBox($"The saved type of '{parameter.Label}' has changed.", MessageType.Warning);
                        if (GUILayout.Button("Reset Block Settings"))
                            ResetArguments(arguments, definition);
                        return;
                    }

                    value = VariableValueDrawer.FindValue(value, kind);
                }

                EditorGUILayout.PropertyField(value, new GUIContent(parameter.Label));
            }
        }

        private static void ResetArguments(SerializedProperty arguments, RuleBlockDefinition definition)
        {
            arguments.arraySize = definition.Parameters.Count;
            for (int index = 0; index < definition.Parameters.Count; index++)
                VariableValueDrawer.SetValue(arguments.GetArrayElementAtIndex(index), definition.Parameters[index].DefaultValue);
        }

        private static RuleBlockDefinition[] GetDefinitions(RuleBlockKind kind) => EditorRegistry.Value.Blocks
            .Where(definition => definition.Kind == kind)
            .OrderBy(definition => definition.Label, StringComparer.Ordinal)
            .ToArray();

        private static RuleRegistry CreateRegistry()
        {
            var registry = new RuleRegistry();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IRuleBlockProvider>())
            {
                if (type.IsAbstract || type.ContainsGenericParameters || type.GetConstructor(Type.EmptyTypes) == null)
                    continue;

                var provider = (IRuleBlockProvider)Activator.CreateInstance(type);
                provider.Register(registry);
            }

            return registry;
        }
    }
}
