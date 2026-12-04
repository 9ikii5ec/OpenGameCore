using UnityEngine;

namespace OpenGameCore.Inventory
{
    [DisallowMultipleComponent]
    [AddComponentMenu("OpenGameCore/Inventory/Item Pickup")]
    public sealed class ItemPickup : MonoBehaviour
    {
        [SerializeField] private ItemDefinition item;
        [SerializeField, Min(1)] private int count = 1;

        public ItemDefinition Item => item;
        public int Count => count;

        public bool TryCollect(InventoryBag bag)
        {
            if (!isActiveAndEnabled || bag == null || !bag.TryGiveCatalogItem(item, count))
                return false;

            gameObject.SetActive(false);
            return true;
        }
    }
}
