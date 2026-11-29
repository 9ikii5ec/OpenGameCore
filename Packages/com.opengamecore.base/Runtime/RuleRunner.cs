using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore
{
    [Serializable]
    public sealed class RuleBlock
    {
        [SerializeField] private string typeId;
        [SerializeField] private List<VariableValue> arguments = new();

        public string TypeId => typeId;
        public int ArgumentCount => arguments.Count;

        public RuleBlock(string typeId, params VariableValue[] arguments)
        {
            this.typeId = typeId;
            this.arguments.AddRange(arguments);
        }

        public VariableValue GetArgument(int index) => arguments[index];
    }

    [Serializable]
    public sealed class GameRule
    {
        [SerializeField] private string trigger;
        [SerializeField] private List<RuleBlock> conditions = new();
        [SerializeField] private List<RuleBlock> actions = new();

        public string Trigger => trigger;
        public IReadOnlyList<RuleBlock> Conditions => conditions;
        public IReadOnlyList<RuleBlock> Actions => actions;

        public GameRule(string trigger, IEnumerable<RuleBlock> conditions, IEnumerable<RuleBlock> actions)
        {
            this.trigger = trigger;
            this.conditions.AddRange(conditions);
            this.actions.AddRange(actions);
        }
    }

    public readonly struct RuleContext
    {
        public GlobalVariables Variables { get; }
        public GameObject Target { get; }

        public RuleContext(GlobalVariables variables, GameObject target)
        {
            Variables = variables;
            Target = target;
        }
    }

    public enum RuleResult
    {
        Succeeded,
        InvalidBlock,
        ConditionFalse,
        ActionFailed
    }

    public static class RuleEngine
    {
        public static RuleResult Execute(GameRule rule, RuleContext context, RuleRegistry registry)
        {
            // Resolve all blocks before executing a rule so an uninstalled module cannot leave partial effects.
            if (!CanExecute(rule.Conditions, RuleBlockKind.Condition, registry)
                || !CanExecute(rule.Actions, RuleBlockKind.Action, registry))
                return RuleResult.InvalidBlock;

            foreach (RuleBlock block in rule.Conditions)
            {
                registry.TryGet(block.TypeId, RuleBlockKind.Condition, out RuleBlockDefinition definition);
                if (!definition.Invoke(context, block))
                    return RuleResult.ConditionFalse;
            }

            foreach (RuleBlock block in rule.Actions)
            {
                registry.TryGet(block.TypeId, RuleBlockKind.Action, out RuleBlockDefinition definition);
                if (!definition.Invoke(context, block))
                    return RuleResult.ActionFailed;
            }

            return RuleResult.Succeeded;
        }

        private static bool CanExecute(IReadOnlyList<RuleBlock> blocks, RuleBlockKind kind, RuleRegistry registry)
        {
            foreach (RuleBlock block in blocks)
            {
                if (block == null || !registry.TryGet(block.TypeId, kind, out RuleBlockDefinition definition)
                    || !definition.Matches(block))
                    return false;
            }

            return true;
        }
    }

    [AddComponentMenu("OpenGameCore/Rule Runner")]
    public sealed class RuleRunner : MonoBehaviour
    {
        [SerializeField] private GameContext context;
        [SerializeField] private List<GameRule> rules = new();

        private SignalBus subscription;

        private void OnEnable()
        {
            if (context == null)
                return;

            subscription = context.Signals;
            subscription.Raised += OnSignal;
        }

        private void OnDisable()
        {
            if (subscription != null)
                subscription.Raised -= OnSignal;

            subscription = null;
        }

        private void OnSignal(GameSignal signal)
        {
            if (context == null)
                return;

            var ruleContext = new RuleContext(context.Variables, signal.Target != null ? signal.Target : gameObject);
            foreach (GameRule rule in rules)
            {
                if (rule != null && string.Equals(rule.Trigger, signal.Name, StringComparison.Ordinal))
                {
                    RuleResult result = RuleEngine.Execute(rule, ruleContext, RuleRegistry.Runtime);
                    if (result == RuleResult.ActionFailed)
                        Debug.LogWarning($"An action failed in the OpenGameCore rule for '{signal.Name}'.", this);
                }
            }
        }
    }
}
