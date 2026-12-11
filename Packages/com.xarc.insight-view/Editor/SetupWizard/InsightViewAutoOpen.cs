using UnityEditor;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Automatically opens the Insight View Setup Wizard once when imported into a project,
    /// and registers the XARC menu entry to reopen it at any time.
    /// </summary>
    [InitializeOnLoad]
    public static class InsightViewAutoOpen
    {
        private static string PrefKey => $"Xarc.InsightView.SetupShown.{Application.dataPath.GetHashCode()}";

        static InsightViewAutoOpen()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += TryOpenOnFirstImport;
        }

        private static void TryOpenOnFirstImport()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (EditorPrefs.GetBool(PrefKey, false))
                return;

            EditorPrefs.SetBool(PrefKey, true);
            InsightViewSetupWindow.ShowWindow();
        }

        [MenuItem("XARC/Insight View/Setup Wizard", false, 100)]
        public static void OpenSetupWizard()
        {
            InsightViewSetupWindow.ShowWindow();
        }

        [MenuItem("XARC/Insight View/Reset First-Import Auto-Open", false, 200)]
        public static void ResetAutoOpenFlag()
        {
            EditorPrefs.DeleteKey(PrefKey);
        }
    }
}
