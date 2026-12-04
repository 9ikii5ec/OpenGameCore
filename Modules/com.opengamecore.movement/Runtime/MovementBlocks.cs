using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.Movement
{
    public sealed class MovementBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            registry.RegisterAction("movement.set-input-2d", "Movement / Set 2D input", SetInput,
                new RuleParameter("Horizontal", VariableValue.From(0f)),
                new RuleParameter("Vertical", VariableValue.From(0f)));
        }

        private static bool SetInput(RuleContext context, RuleBlock block)
        {
            float horizontal = block.GetArgument(0).Float;
            float vertical = block.GetArgument(1).Float;
            if (context.Target == null || !context.Target.TryGetComponent(out TopDownMotor2D motor)
                || !motor.isActiveAndEnabled || !float.IsFinite(horizontal) || !float.IsFinite(vertical))
                return false;

            motor.SetMoveInput(new Vector2(horizontal, vertical));
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new MovementBlocks().Register(RuleRegistry.Runtime);
    }
}
