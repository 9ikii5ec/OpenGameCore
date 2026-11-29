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
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new DialogueBlocks().Register(RuleRegistry.Runtime);
    }
}
