using System;
using System.Collections.Generic;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Abstracts XR-SDK-specific Editor scene generation (camera rig, grab interactables, input, passthrough, canvas interaction).
    /// </summary>
    public interface IXREditorSceneBackend
    {
        string Id { get; }
        string DisplayName { get; }
        IReadOnlyList<string> GetGestureOptions();
        string DefaultExplodeGesture { get; }
        string DefaultImplodeGesture { get; }
        string DefaultRestoreGesture { get; }

        /// <summary>
        /// Builds the XR rig, wires runtime adapters/input onto <paramref name="managerGo"/>,
        /// configures grab components on <paramref name="modelInstance"/> and <paramref name="grabbableParts"/>,
        /// and returns an optional wrist/hand anchor Transform for the floating menu.
        /// </summary>
        Transform BuildRigAndWire(
            InsightViewWizardData data,
            GameObject managerGo,
            ExplodedObjectController controller,
            XRModeController modeController,
            GameObject modelInstance,
            IEnumerable<GameObject> grabbableParts);

        void MakeCanvasInteractable(GameObject canvasGo);
    }

    /// <summary>
    /// Registry for Editor XR scene backends discovered via [InitializeOnLoad].
    /// </summary>
    public static class InsightViewEditorBackends
    {
        private static readonly Dictionary<string, IXREditorSceneBackend> Backends = new(StringComparer.OrdinalIgnoreCase);

        public static void Register(IXREditorSceneBackend backend)
        {
            if (backend == null || string.IsNullOrEmpty(backend.Id)) return;
            Backends[backend.Id] = backend;
        }

        public static IReadOnlyList<IXREditorSceneBackend> GetAll()
        {
            return new List<IXREditorSceneBackend>(Backends.Values);
        }

        public static IXREditorSceneBackend Get(string id)
        {
            if (!string.IsNullOrEmpty(id) && Backends.TryGetValue(id, out var backend))
                return backend;

            foreach (var entry in Backends.Values)
                return entry;

            return null;
        }
    }
}
