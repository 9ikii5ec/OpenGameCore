using System;
using System.Collections.Generic;
using UnityEditor;

namespace OpenGameCore.Inventory.Editor
{
    [CustomEditor(typeof(ItemCatalog))]
    internal sealed class ItemCatalogEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            foreach (string issue in GetIssues((ItemCatalog)target))
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
        }

        internal static IEnumerable<string> GetIssues(ItemCatalog catalog)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < catalog.Definitions.Count; index++)
            {
                var definition = catalog.Definitions[index];
                if (definition == null)
                {
                    yield return $"Entry {index + 1} needs an Item Definition.";
                    continue;
                }

                if (string.IsNullOrWhiteSpace(definition.Id))
                    yield return $"Entry {index + 1} needs a stable item ID.";
                else if (!seen.Add(definition.Id))
                    yield return $"Duplicate item ID '{definition.Id}' in this catalog.";

                if (definition.StackLimit < 1)
                    yield return $"Entry {index + 1} needs a positive stack limit.";
            }
        }
    }
}
