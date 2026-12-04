using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace OpenGameCore.Editor
{
    public readonly struct RuleArgumentOption
    {
        public string Id { get; }
        public string Label { get; }

        public RuleArgumentOption(string id, string label)
        {
            Id = id;
            Label = label;
        }
    }

    public interface IRuleBlockAuthoring
    {
        bool Supports(string blockId);
        IReadOnlyList<RuleArgumentOption> GetOptions(SerializedProperty block, int index);
        string Validate(SerializedProperty block);
    }

    public static class RuleBlockInspector
    {
        private static readonly Lazy<RuleRegistry> Registry = new(CreateRegistry);
        private static readonly Lazy<IRuleBlockAuthoring[]> Extensions = new(() =>
            TypeCache.GetTypesDerivedFrom<IRuleBlockAuthoring>().Where(CanCreate)
                .Select(type => (IRuleBlockAuthoring)Activator.CreateInstance(type)).ToArray());

        public static string ReadStringArgument(SerializedProperty block, int index) =>
            StringArgument(block, index)?.stringValue;

        public static bool SelectArgumentOption(SerializedProperty block, int index, string id)
        {
            SerializedProperty value = StringArgument(block, index);
            var options = ExtensionFor(BlockId(block))?.GetOptions(block, index);
            if (value == null || options == null || !options.Any(option => option.Id == id))
                return false;

            value.stringValue = id;
            return true;
        }

        public static string FirstIssue(SerializedProperty blocks, RuleBlockKind kind)
        {
            for (int index = 0; index < blocks.arraySize; index++)
            {
                string issue = GetIssue(blocks.GetArrayElementAtIndex(index), kind);
                if (issue != null)
                    return $"{kind} {index + 1} — {issue}";
            }

            return null;
        }

        public static string GetIssue(SerializedProperty block, RuleBlockKind kind)
        {
            string id = BlockId(block);
            if (string.IsNullOrEmpty(id))
                return "Select a rule block.";
            if (!Registry.Value.TryGet(id, kind, out RuleBlockDefinition definition))
                return UnavailableBlockIssue(id, kind);

            SerializedProperty arguments = block.FindPropertyRelative("arguments");
            if (arguments.arraySize != definition.Parameters.Count)
                return $"'{id}' has an incorrect number of arguments.";

            for (int index = 0; index < definition.Parameters.Count; index++)
            {
                if (definition.Parameters[index].Kind is VariableKind expected
                    && arguments.GetArrayElementAtIndex(index).FindPropertyRelative("kind").intValue != (int)expected)
                    return $"'{id}' expects a {expected} for '{definition.Parameters[index].Label}'.";
            }

            return ExtensionFor(id)?.Validate(block);
        }

        private static string UnavailableBlockIssue(string id, RuleBlockKind kind)
        {
            string message = $"Block '{id}' is unavailable. Its settings are retained.";
            RuleBlockKind otherKind = kind == RuleBlockKind.Action ? RuleBlockKind.Condition : RuleBlockKind.Action;
            if (Registry.Value.TryGet(id, otherKind, out _))
                return message + (otherKind == RuleBlockKind.Action
                    ? " It is registered as an action."
                    : " It is registered as a condition.");

            GameCoreModule module = ModuleCatalog.FindBlockModule(id);
            if (module == null)
                return message;

            return PackageInfo.GetAllRegisteredPackages().Any(package => package.name == module.PackageName)
                ? $"{message} Check the block ID in OpenGameCore {module.Name} ({module.PackageName})."
                : $"{message} Install OpenGameCore {module.Name} ({module.PackageName}) in Tools → Game Core → Setup.";
        }

        public static void DrawList(SerializedProperty blocks, RuleBlockKind kind)
        {
            RuleBlockDefinition[] definitions = Registry.Value.Blocks.Where(definition => definition.Kind == kind)
                .OrderBy(definition => definition.Label, StringComparer.Ordinal).ToArray();
            string[] choices = new[] { "Select a block" }.Concat(definitions.Select(definition => definition.Label)).ToArray();

            for (int index = 0; index < blocks.arraySize; index++)
            {
                SerializedProperty block = blocks.GetArrayElementAtIndex(index);
                SerializedProperty id = block.FindPropertyRelative("typeId");
                SerializedProperty arguments = block.FindPropertyRelative("arguments");
                int selected = Array.FindIndex(definitions, definition => definition.Id == id.stringValue);
                string heading = selected >= 0 ? definitions[selected].Label
                    : string.IsNullOrEmpty(id.stringValue) ? $"Select {kind.ToString().ToLowerInvariant()}" : $"Missing: {id.stringValue}";

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    int command = DrawListHeader(heading, block, index, blocks.arraySize);
                    if (command != 0)
                    {
                        UpdateList(blocks, index, command);
                        break;
                    }

                    if (block.isExpanded)
                    {
                        int next = EditorGUILayout.Popup(kind.ToString(), selected + 1, choices) - 1;
                        if (next >= 0 && next != selected)
                        {
                            id.stringValue = definitions[next].Id;
                            ResetArguments(arguments, definitions[next]);
                            selected = next;
                        }

                        if (selected >= 0)
                            DrawArguments(block, arguments, definitions[selected]);
                    }

                    string issue = GetIssue(block, kind);
                    if (issue != null)
                        EditorGUILayout.HelpBox(issue, MessageType.Warning);
                }
            }

            if (GUILayout.Button($"Add {kind}"))
            {
                int index = blocks.arraySize++;
                SerializedProperty block = blocks.GetArrayElementAtIndex(index);
                block.isExpanded = true;
                block.FindPropertyRelative("typeId").stringValue = string.Empty;
                block.FindPropertyRelative("arguments").ClearArray();
            }
        }

        internal static int DrawListHeader(string label, SerializedProperty element, int index, int count)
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

        internal static void UpdateList(SerializedProperty list, int index, int command)
        {
            if (command == 2)
                list.DeleteArrayElementAtIndex(index);
            else
                list.MoveArrayElement(index, index + command);
        }

        private static void DrawArguments(SerializedProperty block, SerializedProperty arguments, RuleBlockDefinition definition)
        {
            bool match = arguments.arraySize == definition.Parameters.Count;
            for (int index = 0; match && index < definition.Parameters.Count; index++)
            {
                if (definition.Parameters[index].Kind is VariableKind kind
                    && arguments.GetArrayElementAtIndex(index).FindPropertyRelative("kind").intValue != (int)kind)
                    match = false;
            }

            if (!match)
            {
                if (GUILayout.Button("Reset Block Settings"))
                    ResetArguments(arguments, definition);
                return;
            }

            var extension = ExtensionFor(definition.Id);
            for (int index = 0; index < definition.Parameters.Count; index++)
            {
                RuleParameter parameter = definition.Parameters[index];
                var label = new GUIContent(parameter.Label);
                SerializedProperty value = arguments.GetArrayElementAtIndex(index);
                var options = extension?.GetOptions(block, index);
                if (options != null && options.Count > 0 && parameter.Kind == VariableKind.String)
                {
                    DrawOption(block, index, label, options);
                    continue;
                }

                if (parameter.Kind is VariableKind valueKind)
                    value = VariableValueDrawer.FindValue(value, valueKind);
                EditorGUILayout.PropertyField(value, label);
            }
        }

        private static void DrawOption(SerializedProperty block, int index, GUIContent label, IReadOnlyList<RuleArgumentOption> options)
        {
            string current = ReadStringArgument(block, index);
            int selection = -1;
            var names = new string[options.Count + 1];
            for (int option = 0; option < options.Count; option++)
            {
                names[option + 1] = options[option].Label;
                if (options[option].Id == current)
                    selection = option;
            }

            names[0] = selection >= 0 || string.IsNullOrEmpty(current) ? "Select an ID" : $"Unknown ID ({current})";
            int chosen = EditorGUILayout.Popup(label, selection + 1, names.Select(name => new GUIContent(name)).ToArray()) - 1;
            if (chosen >= 0 && chosen != selection)
                SelectArgumentOption(block, index, options[chosen].Id);
        }

        private static void ResetArguments(SerializedProperty arguments, RuleBlockDefinition definition)
        {
            arguments.arraySize = definition.Parameters.Count;
            for (int index = 0; index < definition.Parameters.Count; index++)
                VariableValueDrawer.SetValue(arguments.GetArrayElementAtIndex(index), definition.Parameters[index].DefaultValue);
        }

        private static string BlockId(SerializedProperty block) => block.FindPropertyRelative("typeId").stringValue;
        private static IRuleBlockAuthoring ExtensionFor(string id) => Extensions.Value.FirstOrDefault(extension => extension.Supports(id));

        private static SerializedProperty StringArgument(SerializedProperty block, int index)
        {
            var arguments = block.FindPropertyRelative("arguments");
            if (index < 0 || index >= arguments.arraySize)
                return null;

            SerializedProperty value = arguments.GetArrayElementAtIndex(index);
            return value.FindPropertyRelative("kind").intValue == (int)VariableKind.String
                ? value.FindPropertyRelative("stringValue") : null;
        }

        private static bool CanCreate(Type type) =>
            !type.IsAbstract && !type.ContainsGenericParameters && type.GetConstructor(Type.EmptyTypes) != null;

        private static RuleRegistry CreateRegistry()
        {
            var registry = new RuleRegistry();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IRuleBlockProvider>().Where(CanCreate))
                ((IRuleBlockProvider)Activator.CreateInstance(type)).Register(registry);
            return registry;
        }
    }
}
