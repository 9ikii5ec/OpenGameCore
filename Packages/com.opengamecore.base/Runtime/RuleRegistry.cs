using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore
{
    public enum RuleBlockKind
    {
        Condition = 0,
        Action = 1
    }

    public readonly struct RuleParameter
    {
        public string Label { get; }
        public VariableValue DefaultValue { get; }
        public VariableKind? Kind { get; }

        public RuleParameter(string label, VariableValue defaultValue, bool allowAnyKind = false)
        {
            Label = label;
            DefaultValue = defaultValue;
            Kind = allowAnyKind ? null : defaultValue.Kind;
        }
    }

    public interface IRuleBlockProvider
    {
        void Register(RuleRegistry registry);
    }

    public sealed class RuleBlockDefinition
    {
        public string Id { get; }
        public string Label { get; }
        public RuleBlockKind Kind { get; }
        public IReadOnlyList<RuleParameter> Parameters { get; }

        internal Func<RuleContext, RuleBlock, bool> Invoke { get; }

        internal RuleBlockDefinition(string id, string label, RuleBlockKind kind,
            Func<RuleContext, RuleBlock, bool> invoke, RuleParameter[] parameters)
        {
            Id = id;
            Label = label;
            Kind = kind;
            Invoke = invoke;
            if (parameters == null)
                throw new ArgumentNullException(nameof(parameters));
            Parameters = Array.AsReadOnly((RuleParameter[])parameters.Clone());
        }

        public bool Matches(RuleBlock block)
        {
            if (block.ArgumentCount != Parameters.Count)
                return false;

            for (int index = 0; index < Parameters.Count; index++)
            {
                VariableKind? kind = Parameters[index].Kind;
                if (kind.HasValue && block.GetArgument(index).Kind != kind.Value)
                    return false;
            }

            return true;
        }
    }

    public sealed class RuleRegistry
    {
        private readonly Dictionary<string, RuleBlockDefinition> blocks = new(StringComparer.Ordinal);

        public static RuleRegistry Runtime { get; private set; } = new();
        public IEnumerable<RuleBlockDefinition> Blocks => blocks.Values;

        public RuleRegistry()
        {
            RegisterCondition("base.variable-equals", "Base / Variable equals",
                (context, block) => context.Variables.TryGet(block.GetArgument(0).Text, out VariableValue value)
                    && value.Equals(block.GetArgument(1)),
                new RuleParameter("Key", VariableValue.From(string.Empty)),
                new RuleParameter("Expected", VariableValue.From(true), allowAnyKind: true));

            RegisterAction("base.set-variable", "Base / Set variable",
                (context, block) => context.Variables.TrySet(block.GetArgument(0).Text, block.GetArgument(1)),
                new RuleParameter("Key", VariableValue.From(string.Empty)),
                new RuleParameter("Value", VariableValue.From(true), allowAnyKind: true));
        }

        public void RegisterCondition(string id, string label, Func<RuleContext, RuleBlock, bool> condition,
            params RuleParameter[] parameters) =>
            Add(new RuleBlockDefinition(id, label, RuleBlockKind.Condition, condition, parameters));

        public void RegisterAction(string id, string label, Func<RuleContext, RuleBlock, bool> action,
            params RuleParameter[] parameters) =>
            Add(new RuleBlockDefinition(id, label, RuleBlockKind.Action, action, parameters));

        public bool TryGet(string id, RuleBlockKind kind, out RuleBlockDefinition definition)
        {
            definition = null;
            return !string.IsNullOrWhiteSpace(id) && blocks.TryGetValue(id, out definition)
                && definition.Kind == kind;
        }

        private void Add(RuleBlockDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(definition.Id) || definition.Invoke == null)
                throw new ArgumentException("A rule block requires a stable ID and an implementation.");

            if (!blocks.TryAdd(definition.Id, definition))
                throw new InvalidOperationException($"Rule block ID '{definition.Id}' is already registered.");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRuntime() => Runtime = new RuleRegistry();
    }
}
