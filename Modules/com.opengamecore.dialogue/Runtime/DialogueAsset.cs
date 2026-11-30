using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Dialogue
{
    [Serializable]
    public sealed class DialogueChoice
    {
        [SerializeField] private string id;
        [SerializeField] private string text;
        [SerializeField, Tooltip("Leave empty to end the conversation.")] private string nextNodeId;
        [SerializeField, Tooltip("Enter a signal name or leave empty for dialogue.choice.<ID>.")] private string signal;
        [SerializeField, Tooltip("Optional stable ID of a rule action required for this choice.")] private string requiredActionId;
        [SerializeField, Tooltip("Rule conditions evaluated before this choice can be selected.")] private List<RuleBlock> conditions = new();
        [SerializeField, Tooltip("Allow this choice to skip conditions from packages that are not installed.")] private bool skipUnavailableConditions;

        public string Id => id;
        public string Text => text;
        public string NextNodeId => nextNodeId;
        public string Signal => string.IsNullOrWhiteSpace(signal) ? $"dialogue.choice.{id}" : signal;
        public string RequiredActionId => requiredActionId;
        public IReadOnlyList<RuleBlock> Conditions => conditions ?? (IReadOnlyList<RuleBlock>)Array.Empty<RuleBlock>();
        public bool SkipUnavailableConditions => skipUnavailableConditions;
    }

    [Serializable]
    public sealed class DialogueNode
    {
        [SerializeField] private string id;
        [SerializeField] private string speaker;
        [SerializeField, TextArea(2, 5)] private string line;
        [SerializeField] private List<DialogueChoice> choices = new();

        public string Id => id;
        public string Speaker => speaker;
        public string Line => line;
        public IReadOnlyList<DialogueChoice> Choices => choices;
    }

    [CreateAssetMenu(menuName = "OpenGameCore/Dialogue", fileName = "Dialogue")]
    public sealed class DialogueAsset : ScriptableObject
    {
        [SerializeField] private string startNodeId;
        [SerializeField] private List<DialogueNode> nodes = new();

        public string StartNodeId => startNodeId;

        public bool TryValidate(out string error) => TryIndex(out _, out error);

        internal bool TryIndex(out Dictionary<string, DialogueNode> index, out string error)
        {
            index = new Dictionary<string, DialogueNode>(StringComparer.Ordinal);
            foreach (DialogueNode node in nodes)
            {
                if (node == null || string.IsNullOrWhiteSpace(node.Id))
                {
                    error = "Each dialogue node needs an ID.";
                    return false;
                }

                if (!index.TryAdd(node.Id, node))
                {
                    error = $"Node ID '{node.Id}' is used more than once.";
                    return false;
                }
            }

            if (string.IsNullOrWhiteSpace(startNodeId) || !index.ContainsKey(startNodeId))
            {
                error = "The start node ID must match a dialogue node.";
                return false;
            }

            var choiceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (DialogueNode node in nodes)
            {
                foreach (DialogueChoice choice in node.Choices)
                {
                    if (choice == null || string.IsNullOrWhiteSpace(choice.Id) || string.IsNullOrWhiteSpace(choice.Text))
                    {
                        error = $"Each choice in '{node.Id}' needs an ID and text.";
                        return false;
                    }

                    if (!choiceIds.Add(choice.Id))
                    {
                        error = $"Choice ID '{choice.Id}' is used more than once.";
                        return false;
                    }

                    if (!string.IsNullOrEmpty(choice.NextNodeId) && !index.ContainsKey(choice.NextNodeId))
                    {
                        error = $"Choice '{choice.Id}' points to unknown node '{choice.NextNodeId}'.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }
    }
}
