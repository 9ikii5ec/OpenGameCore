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

            registry.RegisterAction("combat.apply-damage", "Combat / Apply damage",
                (context, block) => context.Target != null
                    && context.Target.TryGetComponent(out Health health)
                    && health.ApplyDamage(block.GetArgument(0).Integer),
                new RuleParameter("Damage", VariableValue.From(10)));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new CombatBlocks().Register(RuleRegistry.Runtime);
    }
}
