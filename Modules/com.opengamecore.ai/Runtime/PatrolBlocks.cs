using System;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.AI
{
    public sealed class PatrolBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            registry.RegisterCondition("ai.state-equals", "AI / Patrol state equals",
                (context, block) => context.Target != null
                    && context.Target.TryGetComponent(out PatrolAgent agent)
                    && Enum.TryParse(block.GetArgument(0).Text, ignoreCase: true, out PatrolState expected)
                    && agent.State == expected,
                new RuleParameter("State", VariableValue.From(nameof(PatrolState.Patrolling))));
            RuleParameter[] patrolParameters =
            {
                new RuleParameter("Distance", VariableValue.From(4f)),
                new RuleParameter("Speed", VariableValue.From(2f)),
                new RuleParameter("Detection range", VariableValue.From(1.5f)),
                new RuleParameter("Alert delay", VariableValue.From(1f))
            };
            registry.RegisterAction("ai.start-patrol", "AI / Start patrol",
                (context, block) => StartPatrol(context, block, PatrolPlane.World), patrolParameters);
            registry.RegisterAction("ai.start-patrol-2d", "AI / Start patrol 2D",
                (context, block) => StartPatrol(context, block, PatrolPlane.XY), patrolParameters);
        }

        private static bool StartPatrol(RuleContext context, RuleBlock block, PatrolPlane plane)
        {
            if (context.Game == null || context.Target == null)
                return false;

            float distance = block.GetArgument(0).Float;
            float speed = block.GetArgument(1).Float;
            float range = block.GetArgument(2).Float;
            float delay = block.GetArgument(3).Float;
            if (!IsPositive(distance) || !IsPositive(speed) || !IsPositive(range) || delay < 0f || !float.IsFinite(delay))
                return false;

            GameObject player = GameObject.FindWithTag("Player");
            if (player == null || player == context.Target)
                return false;

            if (!context.Target.TryGetComponent(out PatrolAgent agent))
                agent = context.Target.AddComponent<PatrolAgent>();
            agent.ConfigureLine(context.Game, player.transform, distance, speed, range, delay, plane);
            agent.enabled = true;
            return true;
        }

        private static bool IsPositive(float value) => float.IsFinite(value) && value > 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new PatrolBlocks().Register(RuleRegistry.Runtime);
    }
}
