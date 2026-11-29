using UnityEditor;
using UnityEngine;

namespace OpenGameCore.Editor
{
    [CustomPropertyDrawer(typeof(VariableValue))]
    internal sealed class VariableValueDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            Rect content = EditorGUI.PrefixLabel(position, label);
            var kind = property.FindPropertyRelative("kind");
            var kindRect = new Rect(content.x, content.y, content.width * 0.4f, content.height);
            var valueRect = new Rect(kindRect.xMax + 4, content.y, content.width - kindRect.width - 4, content.height);
            int previousIndent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            EditorGUI.PropertyField(kindRect, kind, GUIContent.none);
            var value = FindValue(property, (VariableKind)kind.intValue);
            if (value != null)
                EditorGUI.PropertyField(valueRect, value, GUIContent.none);

            EditorGUI.indentLevel = previousIndent;
            EditorGUI.EndProperty();
        }

        internal static SerializedProperty FindValue(SerializedProperty property, VariableKind kind)
        {
            return kind switch
            {
                VariableKind.Boolean => property.FindPropertyRelative("booleanValue"),
                VariableKind.Integer => property.FindPropertyRelative("integerValue"),
                VariableKind.Float => property.FindPropertyRelative("floatValue"),
                VariableKind.String => property.FindPropertyRelative("stringValue"),
                _ => null
            };
        }

        internal static void SetValue(SerializedProperty property, VariableValue value)
        {
            property.FindPropertyRelative("kind").intValue = (int)value.Kind;
            property.FindPropertyRelative("booleanValue").boolValue = value.Boolean;
            property.FindPropertyRelative("integerValue").intValue = value.Integer;
            property.FindPropertyRelative("floatValue").floatValue = value.Float;
            property.FindPropertyRelative("stringValue").stringValue = value.Text;
        }
    }
}
