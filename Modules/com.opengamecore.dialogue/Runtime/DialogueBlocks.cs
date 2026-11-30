using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.Dialogue
{
    public sealed class DialogueBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            registry.RegisterAction("dialogue.start", "Dialogue / Start dialogue",
                (context, _) => context.Target != null
                    && context.Target.TryGetComponent(out DialogueRunner runner)
                    && runner.TryBegin());
            registry.RegisterAction("dialogue.end", "Dialogue / End dialogue", EndDialogue);
        }

        private static bool EndDialogue(RuleContext context, RuleBlock _)
        {
            if (context.Target == null || !context.Target.TryGetComponent(out DialogueRunner runner))
                return false;

            runner.End();
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new DialogueBlocks().Register(RuleRegistry.Runtime);
    }
}
