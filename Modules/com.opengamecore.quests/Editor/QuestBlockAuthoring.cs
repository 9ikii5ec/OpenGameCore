using System;
using System.Collections.Generic;
using System.Linq;
using OpenGameCore.Editor;
using UnityEditor;

namespace OpenGameCore.Quests.Editor
{
    public sealed class QuestBlockAuthoring : IRuleBlockAuthoring
    {
        private static QuestDefinition[] definitions;

        static QuestBlockAuthoring()
        {
            EditorApplication.projectChanged += InvalidateDefinitions;
        }

        public bool Supports(string blockId) => blockId is "quests.start" or "quests.advance" or "quests.complete"
            or "quests.is-active" or "quests.stage-equals" or "quests.outcome-equals";

        internal static void InvalidateDefinitions() => definitions = null;

        private static IEnumerable<QuestDefinition> Definitions()
        {
            definitions ??= AssetDatabase.FindAssets("t:QuestDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<QuestDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();
            return definitions.Where(definition => definition != null);
        }

        internal static string GetDefinitionIssue(QuestDefinition definition)
        {
            string issue = definition.GetIssue();
            if (issue != null)
                return issue;

            return Definitions().Any(other => other != definition && other.Id == definition.Id)
                ? $"Duplicate quest ID '{definition.Id}'." : null;
        }

        public IReadOnlyList<RuleArgumentOption> GetOptions(SerializedProperty block, int index)
        {
            if (index == 0)
                return Definitions().Where(definition => !string.IsNullOrWhiteSpace(definition.Id))
                    .GroupBy(definition => definition.Id, StringComparer.Ordinal).Where(group => group.Count() == 1)
                    .Select(group => group.First()).OrderBy(definition => definition.Title, StringComparer.Ordinal)
                    .Select(definition => Option(definition.Id, definition.Title)).ToArray();

            QuestDefinition[] matching = Find(RuleBlockInspector.ReadStringArgument(block, 0));
            if (matching.Length != 1)
                return null;

            var entries = Entries(matching[0], Id(block));
            return entries?.Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.Id))
                .GroupBy(entry => entry.Id, StringComparer.Ordinal).Where(group => group.Count() == 1)
                .Select(group => group.First()).Select(entry => Option(entry.Id, entry.Label)).ToArray();
        }

        public string Validate(SerializedProperty block)
        {
            string questId = RuleBlockInspector.ReadStringArgument(block, 0);
            if (string.IsNullOrWhiteSpace(questId))
                return "Choose a quest ID.";
            QuestDefinition[] matching = Find(questId);
            if (matching.Length == 0)
                return $"Unknown quest ID '{questId}'. Create or select a Quest Definition.";
            if (matching.Length > 1)
                return $"Quest ID '{questId}' matches more than one Quest Definition.";

            var definition = matching[0];
            string issue = definition.GetIssue();
            if (issue != null)
                return $"Quest '{questId}' — {issue}";

            string blockId = Id(block);
            var entries = Entries(definition, blockId);
            if (entries == null)
                return null;

            string kind = UsesOutcomes(blockId) ? "outcome" : "stage";
            int last = blockId == "quests.advance" ? 2 : 1;
            for (int index = 1; index <= last; index++)
            {
                string id = RuleBlockInspector.ReadStringArgument(block, index);
                string parameter = blockId == "quests.advance" ? (index == 1 ? "expected stage" : "next stage") : kind;
                if (string.IsNullOrWhiteSpace(id))
                    return $"Choose a {parameter} ID for quest '{questId}'.";
                if (!entries.Any(entry => entry.Id == id))
                    return $"Unknown {parameter} ID '{id}' for quest '{questId}'.";
            }

            return null;
        }

        private static QuestDefinition[] Find(string id) =>
            Definitions().Where(definition => definition.Id == id).ToArray();

        private static string Id(SerializedProperty block) => block.FindPropertyRelative("typeId").stringValue;
        private static bool UsesOutcomes(string blockId) => blockId is "quests.complete" or "quests.outcome-equals";

        private static IReadOnlyList<QuestIdLabel> Entries(QuestDefinition definition, string blockId)
        {
            if (UsesOutcomes(blockId))
                return definition.Outcomes;

            return blockId is "quests.start" or "quests.advance" or "quests.stage-equals" ? definition.Stages : null;
        }

        private static RuleArgumentOption Option(string id, string label) =>
            new RuleArgumentOption(id, id == label ? id : $"{label} ({id})");
    }
}
