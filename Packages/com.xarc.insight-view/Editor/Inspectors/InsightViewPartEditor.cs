using UnityEditor;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    [CustomEditor(typeof(InsightViewPart))]
    public class InsightViewPartEditor : UnityEditor.Editor
    {
        private SerializedProperty controllerProp;
        private SerializedProperty isRootProp;
        private SerializedProperty displayNameProp;
        private SerializedProperty directionProp;
        private SerializedProperty stageProp;
        private SerializedProperty descriptionProp;
        private SerializedProperty cautionLevelProp;
        private SerializedProperty cautionTextProp;
        private SerializedProperty audioClipProp;
        private SerializedProperty useTtsProp;
        private SerializedProperty groupedDetailProp;

        private void OnEnable()
        {
            controllerProp = serializedObject.FindProperty("controller");
            isRootProp = serializedObject.FindProperty("isRoot");
            displayNameProp = serializedObject.FindProperty("displayName");
            directionProp = serializedObject.FindProperty("direction");
            stageProp = serializedObject.FindProperty("stage");
            descriptionProp = serializedObject.FindProperty("description");
            cautionLevelProp = serializedObject.FindProperty("cautionLevel");
            cautionTextProp = serializedObject.FindProperty("cautionText");
            audioClipProp = serializedObject.FindProperty("audioClip");
            useTtsProp = serializedObject.FindProperty("useTtsFallback");
            groupedDetailProp = serializedObject.FindProperty("isGroupedDetail");
        }

        public override void OnInspectorGUI()
        {
            var part = (InsightViewPart)target;
            serializedObject.Update();

            EditorGUILayout.LabelField(
                part.isRoot ? "Insight View Assembly Root" : "Insight View Part Settings",
                EditorStyles.boldLabel);

            EditorGUI.BeginChangeCheck();
            var newObjectName = EditorGUILayout.DelayedTextField("Object Name", part.gameObject.name);
            if (EditorGUI.EndChangeCheck() && !string.IsNullOrWhiteSpace(newObjectName) && newObjectName != part.gameObject.name)
            {
                Undo.RecordObject(part.gameObject, "Rename Insight View Part");
                part.gameObject.name = newObjectName.Trim();
            }

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(displayNameProp, new GUIContent("Display Name", "World-space callout text. Leave blank to hide."));
            if (!isRootProp.boolValue)
            {
                EditorGUILayout.PropertyField(directionProp, new GUIContent("Explosion Direction"));
                EditorGUILayout.PropertyField(stageProp, new GUIContent("Explosion Stage", "Sequential explosion order (1 peels first, then 2, 3...)."));
                EditorGUILayout.PropertyField(groupedDetailProp, new GUIContent("Grouped Detail / Fastener", "When enabled, rides with its parent without standalone grabbing or exploding."));
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("SOP Metadata & Audio", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(descriptionProp, new GUIContent("Description / Spec"));
                EditorGUILayout.PropertyField(cautionLevelProp, new GUIContent("Caution Level"));
                EditorGUILayout.PropertyField(cautionTextProp, new GUIContent("Caution Badge Text"));
                EditorGUILayout.PropertyField(audioClipProp, new GUIContent("Audio Clip"));
                EditorGUILayout.PropertyField(useTtsProp, new GUIContent("Use TTS Fallback"));
            }
            EditorGUILayout.PropertyField(controllerProp, new GUIContent("Controller"));

            var changed = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            if (changed)
                SyncToController(part);

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Sync to Controller"))
                    SyncToController(part);

                using (new EditorGUI.DisabledScope(part.controller == null))
                {
                    if (GUILayout.Button("Select Manager"))
                    {
                        Selection.activeObject = part.controller.gameObject;
                        EditorGUIUtility.PingObject(part.controller.gameObject);
                    }
                }
            }
        }

        private static void SyncToController(InsightViewPart part)
        {
            if (part == null || part.controller == null) return;

            Undo.RecordObject(part.controller, "Sync Insight View Part");
            part.controller.SyncFromPartComponents();
            EditorUtility.SetDirty(part.controller);
        }
    }
}
