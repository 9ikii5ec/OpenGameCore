using UnityEditor;

namespace OpenGameCore.Inventory.Editor
{
    [CustomEditor(typeof(ItemDefinition))]
    internal sealed class ItemDefinitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            string issue = CatalogItemAuthoring.DefinitionIssue((ItemDefinition)target);
            if (issue != null)
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
        }
    }
}
