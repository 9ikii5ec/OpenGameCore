using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.Inventory
{
    public sealed class InventoryBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            var itemId = new RuleParameter("Item ID", VariableValue.From(string.Empty));
            var count = new RuleParameter("Count", VariableValue.From(1));

            registry.RegisterAction("inventory.initialize", "Inventory / Initialize bag",
                (context, _) => GetOrCreateBag(context.Game) != null);
            registry.RegisterCondition("inventory.has-item", "Inventory / Has item",
                (context, block) => GetBag(context.Game)?.Has(block.GetArgument(0).Text, block.GetArgument(1).Integer) == true,
                itemId, count);
            registry.RegisterAction("inventory.give-item", "Inventory / Give item", GiveItem,
                itemId, count, new RuleParameter("Stack limit", VariableValue.From(1)));
            registry.RegisterAction("inventory.take-item", "Inventory / Take item",
                (context, block) => GetBag(context.Game)?.TryTake(block.GetArgument(0).Text, block.GetArgument(1).Integer) == true,
                itemId, count);
            registry.RegisterAction("inventory.give-catalog-item", "Inventory / Give catalog item",
                (context, block) => GetBag(context.Game)?.TryGiveCatalogItem(block.GetArgument(0).Text, block.GetArgument(1).Integer) == true,
                itemId, count);
            registry.RegisterAction("inventory.take-catalog-item", "Inventory / Take catalog item",
                (context, block) => GetBag(context.Game)?.TryTakeCatalogItem(block.GetArgument(0).Text, block.GetArgument(1).Integer) == true,
                itemId, count);
            registry.RegisterAction("inventory.collect-pickup", "Inventory / Collect pickup",
                (context, _) => context.Target != null && context.Target.TryGetComponent(out ItemPickup pickup)
                    && pickup.TryCollect(GetBag(context.Game)));
        }

        private static bool GiveItem(RuleContext context, RuleBlock block)
        {
            string itemId = block.GetArgument(0).Text;
            int count = block.GetArgument(1).Integer;
            int stackLimit = block.GetArgument(2).Integer;
            return !string.IsNullOrWhiteSpace(itemId) && count > 0 && stackLimit > 0
                && GetOrCreateBag(context.Game)?.TryGive(itemId, count, stackLimit) == true;
        }

        private static InventoryBag GetBag(GameContext game) =>
            game != null && game.TryGetComponent(out InventoryBag bag) ? bag : null;

        private static InventoryBag GetOrCreateBag(GameContext game) =>
            game == null ? null : GetBag(game) ?? game.gameObject.AddComponent<InventoryBag>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new InventoryBlocks().Register(RuleRegistry.Runtime);
    }
}
