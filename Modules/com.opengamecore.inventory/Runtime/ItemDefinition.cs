using UnityEngine;

namespace OpenGameCore.Inventory
{
    [CreateAssetMenu(menuName = "OpenGameCore/Inventory/Item Definition", fileName = "Item Definition")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Case-sensitive ID used by rules and saved slots. Keep it stable after release.")]
        private string itemId;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite icon;
        [SerializeField, Min(1)] private int stackLimit = 1;

        public string Id => itemId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? itemId : displayName;
        public Sprite Icon => icon;
        public int StackLimit => stackLimit;
    }
}
