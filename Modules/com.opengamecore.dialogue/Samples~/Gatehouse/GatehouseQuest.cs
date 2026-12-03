using UnityEngine;

namespace OpenGameCore.Samples
{
    internal static class GatehouseQuest
    {
        private const string Id = "gatehouse.pass-through-gate";
        private static readonly RuleBlock[] Active = { new RuleBlock("quests.is-active", VariableValue.From(Id)) };
        private static readonly RuleBlock[] ShowPermit = { Condition("quests.stage-equals", "present-permit") };
        private static readonly RuleBlock[] Peaceful = { Condition("quests.outcome-equals", "peaceful") };
        private static readonly RuleBlock[] Combat = { Condition("quests.outcome-equals", "combat") };

        internal static bool IsInstalled => RuleRegistry.Runtime.TryGet("quests.start", RuleBlockKind.Action, out _);

        internal static bool CanResolve(GameContext context) => context != null
            && RuleEngine.EvaluateConditions(Active, context.CreateRuleContext(context.gameObject), RuleRegistry.Runtime,
                skipUnavailable: true) == RuleResult.Succeeded;

        internal static string Describe(GameContext context)
        {
            RuleContext rules = context.CreateRuleContext(context.gameObject);
            if (Matches(Peaceful, rules))
                return "Completed: the guard accepted the permit.";
            if (Matches(Combat, rules))
                return "Completed: you defeated the guard.";
            if (Matches(ShowPermit, rules))
                return "Show the travel permit to the guard.";
            return "Find a way past the guard.";
        }

        private static bool Matches(RuleBlock[] condition, RuleContext context) =>
            RuleEngine.EvaluateConditions(condition, context, RuleRegistry.Runtime) == RuleResult.Succeeded;

        private static RuleBlock Condition(string typeId, string value) =>
            new RuleBlock(typeId, VariableValue.From(Id), VariableValue.From(value));
    }
}
