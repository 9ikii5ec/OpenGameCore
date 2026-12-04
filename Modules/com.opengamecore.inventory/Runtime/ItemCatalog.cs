using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Inventory
{
    [CreateAssetMenu(menuName = "OpenGameCore/Inventory/Item Catalog", fileName = "Item Catalog")]
    public sealed class ItemCatalog : ScriptableObject
    {
        [SerializeField] private ItemDefinition[] definitions = Array.Empty<ItemDefinition>();

        public IReadOnlyList<ItemDefinition> Definitions => definitions;

        public bool TryGetDefinition(string itemId, out ItemDefinition definition)
        {
            definition = null;
            if (string.IsNullOrWhiteSpace(itemId))
                return false;

            ItemDefinition match = null;
            foreach (ItemDefinition item in definitions)
            {
                if (item == null || !string.Equals(item.Id, itemId, StringComparison.Ordinal))
                    continue;
                if (match != null || item.StackLimit < 1)
                    return false;

                match = item;
            }

            definition = match;
            return definition != null;
        }
    }
}
