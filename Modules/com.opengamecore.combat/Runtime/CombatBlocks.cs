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

            registry.RegisterAction("combat.attack-2d", "Combat / Request melee attack 2D", RequestAttack,
                new RuleParameter("Horizontal aim", VariableValue.From(0f)),
                new RuleParameter("Vertical aim", VariableValue.From(0f)));
        }

        private static bool RequestAttack(RuleContext context, RuleBlock block)
        {
            float horizontal = block.GetArgument(0).Float;
            float vertical = block.GetArgument(1).Float;
            if (context.Target == null || !context.Target.TryGetComponent(out MeleeAttack2D attack)
                || !attack.isActiveAndEnabled || !attack.IsConfigured
                || !float.IsFinite(horizontal) || !float.IsFinite(vertical))
                return false;

            attack.TryAttack(new Vector2(horizontal, vertical));
            return true;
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
