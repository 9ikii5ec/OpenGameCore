using System;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.Combat
{
    public sealed class CombatBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            registry.RegisterCondition("combat.target-tag", "Combat / Target tag equals",
                (context, block) => context.Target != null
                    && string.Equals(context.Target.tag, block.GetArgument(0).Text, StringComparison.Ordinal),
                new RuleParameter("Tag", VariableValue.From("Player")));

            registry.RegisterAction("combat.initialize-health", "Combat / Initialize health",
                (context, block) => InitializeHealth(context.Target, block.GetArgument(0).Integer),
                new RuleParameter("Starting health", VariableValue.From(100)));

            registry.RegisterAction("combat.apply-damage", "Combat / Apply damage",
                (context, block) => context.Target != null
                    && context.Target.TryGetComponent(out Health health)
                    && health.ApplyDamage(block.GetArgument(0).Integer),
                new RuleParameter("Damage", VariableValue.From(10)));
        }

        private static bool InitializeHealth(GameObject target, int maximum)
        {
            if (target == null || maximum < 1)
                return false;

            if (!target.TryGetComponent(out Health health))
                health = target.AddComponent<Health>();

            health.SetStartingHealth(maximum);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new CombatBlocks().Register(RuleRegistry.Runtime);
    }
}
