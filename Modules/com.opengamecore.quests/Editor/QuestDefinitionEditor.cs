using UnityEditor;

namespace OpenGameCore.Quests.Editor
{
    [CustomEditor(typeof(QuestDefinition))]
    internal sealed class QuestDefinitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (DrawDefaultInspector())
                QuestBlockAuthoring.InvalidateDefinitions();

            string issue = QuestBlockAuthoring.GetDefinitionIssue((QuestDefinition)target);
            if (issue != null)
                EditorGUILayout.HelpBox(issue, MessageType.Warning);
        }
    }
}
