using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Quests.Editor
{
    [Serializable]
    public sealed class QuestIdLabel
    {
        [SerializeField] private string id;
        [SerializeField] private string label;

        public string Id => id;
        public string Label => string.IsNullOrWhiteSpace(label) ? id : label;
    }

    [CreateAssetMenu(menuName = "OpenGameCore/Quest Definition", fileName = "Quest Definition")]
    public sealed class QuestDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Stable ID used by rule blocks and saved progress.")] private string questId;
        [SerializeField] private string title;
        [SerializeField] private QuestIdLabel[] stages = Array.Empty<QuestIdLabel>();
        [SerializeField] private QuestIdLabel[] outcomes = Array.Empty<QuestIdLabel>();

        public string Id => questId;
        public string Title => string.IsNullOrWhiteSpace(title) ? questId : title;
        public IReadOnlyList<QuestIdLabel> Stages => stages;
        public IReadOnlyList<QuestIdLabel> Outcomes => outcomes;

        internal string GetIssue()
        {
            if (string.IsNullOrWhiteSpace(Id))
                return "Enter a stable quest ID.";

            return CheckIds(Stages, "stage") ?? CheckIds(Outcomes, "outcome");
        }

        private static string CheckIds(IReadOnlyList<QuestIdLabel> entries, string kind)
        {
            if (entries == null || entries.Count == 0)
                return $"Add at least one {kind}.";

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (QuestIdLabel entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id))
                    return $"Each {kind} needs an ID.";
                if (!seen.Add(entry.Id))
                    return $"Duplicate {kind} ID '{entry.Id}'.";
            }

            return null;
        }
    }
}
