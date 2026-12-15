using UnityEditor;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    [CustomEditor(typeof(ExplodedObjectController))]
    public class ExplodedObjectControllerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var controller = (ExplodedObjectController)target;

            if (controller.RootObject != null)
            {
                var partScripts = controller.RootObject.GetComponentsInChildren<InsightViewPart>(true);
                if (partScripts.Length > 0)
                {
                    EditorGUILayout.HelpBox(
                        $"Part Display Names and Explosion Directions are synced from {partScripts.Length} InsightViewPart component(s) on {controller.RootObject.name}.",
                        MessageType.Info);

                    if (GUILayout.Button("Sync From Part Scripts"))
                    {
                        Undo.RecordObject(controller, "Sync Exploded Object Controller");
                        controller.SyncFromPartComponents();
                        EditorUtility.SetDirty(controller);
                    }

                    EditorGUILayout.Space(6f);
                }
            }

            DrawDefaultInspector();
        }
    }
}
