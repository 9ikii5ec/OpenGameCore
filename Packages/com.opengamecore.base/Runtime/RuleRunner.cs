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
        public GameContext Game { get; }

        public RuleContext(GlobalVariables variables, GameObject target)
            : this(variables, target, null)
        {
        }

        internal RuleContext(GlobalVariables variables, GameObject target, GameContext game)
        {
            Variables = variables;
            Target = target;
            Game = game;
        }
    }

    public enum RuleResult
    {
        Succeeded = 0,
        InvalidBlock = 1,
        ConditionFalse = 2,
        ActionFailed = 3
    }

    public static class RuleEngine
    {
        public static RuleResult Execute(GameRule rule, RuleContext context, RuleRegistry registry)
        {
            // Resolve all blocks before executing a rule so an uninstalled module cannot leave partial effects.
            if (!CanExecute(rule.Conditions, RuleBlockKind.Condition, registry)
                || !CanExecute(rule.Actions, RuleBlockKind.Action, registry))
                return RuleResult.InvalidBlock;

            RuleResult conditions = EvaluateConditions(rule.Conditions, context, registry);
            if (conditions != RuleResult.Succeeded)
                return conditions;

            foreach (RuleBlock block in rule.Actions)
            {
                registry.TryGet(block.TypeId, RuleBlockKind.Action, out RuleBlockDefinition definition);
                if (!definition.Invoke(context, block))
                    return RuleResult.ActionFailed;
            }

            return RuleResult.Succeeded;
        }

        public static RuleResult EvaluateConditions(IReadOnlyList<RuleBlock> conditions, RuleContext context,
            RuleRegistry registry, bool skipUnavailable = false)
        {
            foreach (RuleBlock block in conditions)
            {
                if (block == null || string.IsNullOrWhiteSpace(block.TypeId))
                    return RuleResult.InvalidBlock;

                if (!registry.TryGet(block.TypeId, RuleBlockKind.Condition, out RuleBlockDefinition definition))
                {
                    if (skipUnavailable && !registry.TryGet(block.TypeId, RuleBlockKind.Action, out _))
                        continue;
                    return RuleResult.InvalidBlock;
                }

                if (!definition.Matches(block))
                    return RuleResult.InvalidBlock;
                if (!definition.Invoke(context, block))
                    return RuleResult.ConditionFalse;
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

            RuleContext ruleContext = context.CreateRuleContext(signal.Target != null ? signal.Target : gameObject);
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
