using UnityEditor;

namespace OpenGameCore.Dialogue.Editor
{
    [CustomEditor(typeof(DialogueAsset))]
    internal sealed class DialogueAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!((DialogueAsset)target).TryValidate(out string error))
                EditorGUILayout.HelpBox(error, MessageType.Warning);
        }
    }
}
