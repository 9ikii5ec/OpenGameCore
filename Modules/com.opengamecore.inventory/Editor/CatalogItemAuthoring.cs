using System;
using System.Collections.Generic;
using System.Linq;
using OpenGameCore.Editor;
using UnityEditor;

namespace OpenGameCore.Inventory.Editor
{
    public sealed class CatalogItemAuthoring : IRuleBlockAuthoring
    {
        private static ItemDefinition[] projectItems;

        static CatalogItemAuthoring() => EditorApplication.projectChanged += () => projectItems = null;

        public bool Supports(string blockId) => blockId is "inventory.give-catalog-item" or "inventory.take-catalog-item";

        public IReadOnlyList<RuleArgumentOption> GetOptions(SerializedProperty block, int index)
        {
            if (index != 0)
                return null;

            var definitions = AvailableItems(AssignedCatalog(block, out _));
            return definitions.GroupBy(item => item.Id, StringComparer.Ordinal)
                .Where(group => group.Count() == 1)
                .Select(group => group.First())
                .Where(item => item.StackLimit > 0)
                .OrderBy(item => item.DisplayName, StringComparer.Ordinal)
                .ThenBy(item => item.Id, StringComparer.Ordinal)
                .Select(item => new RuleArgumentOption(item.Id, item.DisplayName == item.Id
                    ? item.Id : $"{item.DisplayName} ({item.Id})"))
                .ToArray();
        }

        public string Validate(SerializedProperty block)
        {
            var catalog = AssignedCatalog(block, out bool hasContext);
            if (hasContext && catalog == null)
                return "Assign an Item Catalog to the Inventory Bag on the rule's Game Context.";

            string itemId = RuleBlockInspector.ReadStringArgument(block, 0);
            if (string.IsNullOrWhiteSpace(itemId))
                return "Choose an item ID.";

            var matching = AvailableItems(catalog).Where(item => item.Id == itemId).ToArray();
            if (matching.Length == 0)
                return catalog == null ? $"Unknown item ID '{itemId}'."
                    : $"Item ID '{itemId}' is missing from the assigned Item Catalog.";
            if (matching.Length > 1)
                return $"Duplicate item ID '{itemId}'.";
            if (matching[0].StackLimit < 1)
                return $"Item '{itemId}' needs a positive stack limit.";

            var count = block.FindPropertyRelative("arguments").GetArrayElementAtIndex(1);
            return count.FindPropertyRelative("integerValue").intValue < 1 ? "Count must be positive." : null;
        }

        internal static string DefinitionIssue(ItemDefinition definition)
        {
            if (string.IsNullOrWhiteSpace(definition.Id))
                return "Enter a stable item ID.";
            if (definition.StackLimit < 1)
                return "Stack limit must be positive.";
            return AvailableItems(null).Any(other => other != definition && other.Id == definition.Id)
                ? $"Duplicate item ID '{definition.Id}' in the project." : null;
        }

        private static IEnumerable<ItemDefinition> AvailableItems(ItemCatalog catalog)
        {
            IReadOnlyList<ItemDefinition> items = catalog != null ? catalog.Definitions : ProjectItems();
            return items.Where(item => item != null && !string.IsNullOrWhiteSpace(item.Id));
        }

        private static ItemDefinition[] ProjectItems() => projectItems ??= AssetDatabase.FindAssets("t:ItemDefinition")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Distinct(StringComparer.Ordinal)
            .SelectMany(AssetDatabase.LoadAllAssetsAtPath)
            .OfType<ItemDefinition>()
            .ToArray();

        private static ItemCatalog AssignedCatalog(SerializedProperty block, out bool hasContext)
        {
            var serialized = block.serializedObject;
            var game = serialized.targetObject is RuleRunner
                ? serialized.FindProperty("context")?.objectReferenceValue as GameContext : null;
            hasContext = game != null;
            return hasContext && game.TryGetComponent(out InventoryBag bag) ? bag.Catalog : null;
        }
    }
}
