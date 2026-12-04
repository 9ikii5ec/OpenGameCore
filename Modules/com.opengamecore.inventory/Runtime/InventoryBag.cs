using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Inventory
{
    public readonly struct ItemStack
    {
        public string ItemId { get; }
        public int Count { get; }
        public int StackLimit { get; }

        internal ItemStack(string itemId, int count, int stackLimit)
        {
            ItemId = itemId;
            Count = count;
            StackLimit = stackLimit;
        }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(GameContext))]
    [AddComponentMenu("OpenGameCore/Inventory/Inventory Bag")]
    public sealed class InventoryBag : MonoBehaviour, ISaveParticipant
    {
        [Serializable]
        private sealed class Entry
        {
            public string itemId;
            public int count;
            public int stackLimit;
        }

        [Serializable]
        private sealed class Snapshot
        {
            public List<Entry> items;
        }

        [SerializeField] private ItemCatalog catalog;

        private Dictionary<string, Entry> items = new(StringComparer.Ordinal);
        private RuleRegistry session;

        public string SaveKey => "opengamecore.inventory";
        public ItemCatalog Catalog => catalog;

        public bool TryGetDefinition(string itemId, out ItemDefinition definition)
        {
            definition = null;
            return catalog != null && catalog.TryGetDefinition(itemId, out definition);
        }

        public int GetCount(string itemId) => FindItem(itemId)?.count ?? 0;

        public bool Has(string itemId, int count) => count > 0 && GetCount(itemId) >= count;

        public IEnumerable<ItemStack> GetStacks(string itemId)
        {
            Entry item = FindItem(itemId);
            return item == null ? Array.Empty<ItemStack>() : SplitIntoStacks(item);
        }

        public IEnumerable<ItemStack> GetStacks()
        {
            EnsureSession();
            foreach (Entry item in items.Values)
            {
                foreach (ItemStack stack in SplitIntoStacks(item))
                    yield return stack;
            }
        }

        public bool TryGive(string itemId, int count, int stackLimit)
        {
            if (string.IsNullOrWhiteSpace(itemId) || count < 1 || stackLimit < 1)
                return false;

            Entry existing = FindItem(itemId);
            if (existing == null)
            {
                items.Add(itemId, new Entry { itemId = itemId, count = count, stackLimit = stackLimit });
                return true;
            }

            if (existing.stackLimit != stackLimit || count > int.MaxValue - existing.count)
                return false;

            existing.count += count;
            return true;
        }

        public bool TryTake(string itemId, int count)
        {
            Entry item = FindItem(itemId);
            if (item == null || count < 1 || count > item.count)
                return false;

            item.count -= count;
            if (item.count == 0)
                items.Remove(itemId);

            return true;
        }

        public bool TryGiveCatalogItem(string itemId, int count) =>
            TryGetDefinition(itemId, out ItemDefinition definition) && GiveCatalogItem(definition, count);

        internal bool TryGiveCatalogItem(ItemDefinition item, int count) =>
            item != null && TryGetDefinition(item.Id, out ItemDefinition definition) && definition == item
                && GiveCatalogItem(definition, count);

        private bool GiveCatalogItem(ItemDefinition definition, int count)
        {
            // Existing entries retain the stack limit stored in the save or chosen by a legacy rule.
            int stackLimit = FindItem(definition.Id)?.stackLimit ?? definition.StackLimit;
            return TryGive(definition.Id, count, stackLimit);
        }

        public bool TryTakeCatalogItem(string itemId, int count) =>
            TryGetDefinition(itemId, out _) && TryTake(itemId, count);

        public string CaptureState()
        {
            EnsureSession();
            var entries = new List<Entry>(items.Values);
            entries.Sort((left, right) => StringComparer.Ordinal.Compare(left.itemId, right.itemId));
            return JsonUtility.ToJson(new Snapshot { items = entries });
        }

        public bool TryRestoreState(string state)
        {
            if (string.IsNullOrWhiteSpace(state))
                return false;

            Snapshot snapshot;
            try
            {
                snapshot = JsonUtility.FromJson<Snapshot>(state);
            }
            catch (ArgumentException)
            {
                return false;
            }

            if (snapshot?.items == null)
                return false;

            var restored = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (Entry item in snapshot.items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.itemId) || item.count < 1 || item.stackLimit < 1
                    || !restored.TryAdd(item.itemId, item))
                    return false;
            }

            EnsureSession();
            items = restored;
            return true;
        }

        private Entry FindItem(string itemId)
        {
            EnsureSession();
            return !string.IsNullOrWhiteSpace(itemId) && items.TryGetValue(itemId, out Entry item) ? item : null;
        }

        private static IEnumerable<ItemStack> SplitIntoStacks(Entry item)
        {
            int limit = item.stackLimit;
            for (int remaining = item.count; remaining > 0; remaining -= Math.Min(remaining, limit))
                yield return new ItemStack(item.itemId, Math.Min(remaining, limit), limit);
        }

        private void EnsureSession()
        {
            if (session == RuleRegistry.Runtime)
                return;

            session = RuleRegistry.Runtime;
            items.Clear();
        }
    }
}
