using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.Saves
{
    public sealed class SaveBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            var slot = new RuleParameter("Slot", VariableValue.From("1"));
            registry.RegisterAction("saves.save-slot", "Saves / Save slot",
                (context, block) => CreateStore().TrySave(block.GetArgument(0).Text, context.Variables, context.Game), slot);
            registry.RegisterAction("saves.load-slot", "Saves / Load slot",
                (context, block) => CreateStore().TryLoad(block.GetArgument(0).Text, context.Variables, context.Game), slot);
        }

        private static SlotStore CreateStore() =>
            new SlotStore(Path.Combine(Application.persistentDataPath, "OpenGameCore", "Saves"));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new SaveBlocks().Register(RuleRegistry.Runtime);
    }
}
