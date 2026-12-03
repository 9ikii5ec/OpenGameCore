using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.Interactions
{
    public sealed class InteractionBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            registry.RegisterAction("interactions.configure-target", "Interactions / Configure target", ConfigureTarget,
                new RuleParameter("Signal", VariableValue.From(string.Empty)),
                new RuleParameter("Prompt", VariableValue.From("Interact")),
                new RuleParameter("Radius", VariableValue.From(1.5f)));
            registry.RegisterAction("interactions.read-prompt", "Interactions / Read nearby prompt", ReadPrompt,
                new RuleParameter("Variable", VariableValue.From(string.Empty)));
            registry.RegisterAction("interactions.use-nearby", "Interactions / Use nearby target", UseNearby);
        }

        private static bool ConfigureTarget(RuleContext context, RuleBlock block)
        {
            string signal = block.GetArgument(0).Text;
            string prompt = block.GetArgument(1).Text;
            float radius = block.GetArgument(2).Float;
            if (context.Game == null || context.Target == null || string.IsNullOrWhiteSpace(signal)
                || string.IsNullOrWhiteSpace(prompt) || !float.IsFinite(radius) || radius <= 0f)
                return false;

            if (!context.Target.TryGetComponent(out Interactable target))
                target = context.Target.AddComponent<Interactable>();
            target.Configure(context.Game, signal, prompt, radius);
            return true;
        }

        private static bool ReadPrompt(RuleContext context, RuleBlock block)
        {
            if (context.Game == null || context.Target == null)
                return false;

            var target = Interactable.FindNearest(context.Game, context.Target.transform.position);
            return context.Variables.TrySet(block.GetArgument(0).Text, VariableValue.From(target != null ? target.Prompt : string.Empty));
        }

        private static bool UseNearby(RuleContext context, RuleBlock _)
        {
            if (context.Game == null || context.Target == null)
                return false;

            Transform interactor = context.Target.transform;
            var target = Interactable.FindNearest(context.Game, interactor.position);
            return target == null || target.TryInteract(interactor);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new InteractionBlocks().Register(RuleRegistry.Runtime);
    }
}
