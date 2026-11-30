using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Dialogue
{
    [AddComponentMenu("OpenGameCore/Dialogue/Dialogue Runner")]
    public sealed class DialogueRunner : MonoBehaviour
    {
        [SerializeField] private DialogueAsset dialogue;
        [SerializeField] private GameContext context;
        [SerializeField, Tooltip("Target passed to choice rules. Defaults to this GameObject.")] private GameObject signalTarget;

        private RuleRegistry session;
        private Dictionary<string, DialogueNode> nodes;
        private DialogueNode currentNode;
        private bool choosing;

        public DialogueNode CurrentNode
        {
            get
            {
                EnsureSession();
                return currentNode;
            }
        }

        public event Action Changed;

        public bool TryBegin()
        {
            EnsureSession();
            if (!isActiveAndEnabled || choosing || dialogue == null)
                return false;

            if (!dialogue.TryIndex(out Dictionary<string, DialogueNode> index, out string error))
            {
                Debug.LogWarning($"Cannot start dialogue '{dialogue.name}': {error}", this);
                return false;
            }

            nodes = index;
            currentNode = nodes[dialogue.StartNodeId];
            Changed?.Invoke();
            return true;
        }

        public void End()
        {
            if (choosing || CurrentNode == null)
                return;

            nodes = null;
            currentNode = null;
            Changed?.Invoke();
        }

        public bool IsAvailable(DialogueChoice choice)
        {
            if (choice == null || (!string.IsNullOrWhiteSpace(choice.RequiredActionId)
                && !RuleRegistry.Runtime.TryGet(choice.RequiredActionId, RuleBlockKind.Action, out _)))
                return false;

            return choice.Conditions.Count == 0 || (context != null
                && RuleEngine.EvaluateConditions(choice.Conditions, context.CreateRuleContext(SignalTarget),
                    RuleRegistry.Runtime, choice.SkipUnavailableConditions) == RuleResult.Succeeded);
        }

        private GameObject SignalTarget => signalTarget != null ? signalTarget : gameObject;

        public bool TryChoose(string choiceId)
        {
            if (!isActiveAndEnabled || choosing || CurrentNode == null || string.IsNullOrWhiteSpace(choiceId))
                return false;

            foreach (DialogueChoice choice in CurrentNode.Choices)
            {
                if (string.Equals(choice.Id, choiceId, StringComparison.Ordinal) && IsAvailable(choice))
                {
                    Select(choice);
                    return true;
                }
            }

            return false;
        }

        private void Select(DialogueChoice choice)
        {
            choosing = true;
            try
            {
                if (string.IsNullOrEmpty(choice.NextNodeId))
                {
                    currentNode = null;
                    nodes = null;
                }
                else
                {
                    currentNode = nodes[choice.NextNodeId];
                }

                if (context != null)
                    context.RaiseSignal(choice.Signal, SignalTarget);
            }
            finally
            {
                choosing = false;
                Changed?.Invoke();
            }
        }

        private void EnsureSession()
        {
            if (session == RuleRegistry.Runtime)
                return;

            session = RuleRegistry.Runtime;
            currentNode = null;
            nodes = null;
        }
    }
}
