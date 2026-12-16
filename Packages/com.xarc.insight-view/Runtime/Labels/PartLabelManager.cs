using System;
using System.Collections.Generic;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Manages world-space display name callouts:
    /// - Grouped: shows only the root component's display name (if non-empty).
    /// - Exploded: shows each part's display name (only for parts with a non-empty name).
    /// Supports toggling all labels on or off at runtime.
    /// </summary>
    public class PartLabelManager : MonoBehaviour
    {
        [SerializeField] private ExplodedObjectController controller;
        [SerializeField] private bool labelsVisible = true;
        [SerializeField] private float rootLabelOffset = 0.22f;
        [SerializeField] private float partLabelOffset = 0.12f;

        private readonly List<(Transform partTransform, PartLabelView view)> partLabels = new();
        private PartLabelView rootLabel;
        private Transform labelsContainer;

        public bool LabelsVisible => labelsVisible;
        public event Action<bool> OnLabelsVisibilityChanged;

        public void Configure(ExplodedObjectController targetController, bool startVisible = true)
        {
            controller = targetController;
            labelsVisible = startVisible;
        }

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<ExplodedObjectController>();
        }

        private void Start()
        {
            BuildLabels();
            RefreshLabels();
        }

        private void OnEnable()
        {
            if (controller == null) return;
            controller.OnExplodedStateChanged += HandleExplodedStateChanged;
            controller.OnExplodeProgressChanged += HandleExplodeProgressChanged;
            controller.OnPartSnapped += HandlePartSnapped;
        }

        private void OnDisable()
        {
            if (controller == null) return;
            controller.OnExplodedStateChanged -= HandleExplodedStateChanged;
            controller.OnExplodeProgressChanged -= HandleExplodeProgressChanged;
            controller.OnPartSnapped -= HandlePartSnapped;
        }

        private void BuildLabels()
        {
            if (controller == null) return;

            if (labelsContainer == null)
            {
                var containerGo = new GameObject("InsightView_Labels");
                containerGo.transform.SetParent(transform, false);
                labelsContainer = containerGo.transform;
            }

            if (controller.RootObject != null && !string.IsNullOrWhiteSpace(controller.rootDisplayName))
            {
                rootLabel = PartLabelView.Create(
                    labelsContainer,
                    controller.RootObject.transform,
                    controller.rootDisplayName.Trim(),
                    rootLabelOffset);
            }

            partLabels.Clear();
            var configs = controller.PartConfigs;
            if (configs == null) return;

            for (var i = 0; i < configs.Count; i++)
            {
                var cfg = configs[i];
                if (cfg == null || cfg.partTransform == null || string.IsNullOrWhiteSpace(cfg.displayName))
                    continue;

                var view = PartLabelView.Create(
                    labelsContainer,
                    cfg.partTransform,
                    cfg.displayName.Trim(),
                    partLabelOffset);
                partLabels.Add((cfg.partTransform, view));
            }
        }

        public void SetLabelsVisible(bool visible)
        {
            if (labelsVisible == visible) return;
            labelsVisible = visible;
            RefreshLabels();
            OnLabelsVisibilityChanged?.Invoke(labelsVisible);
        }

        public void ToggleLabels()
        {
            SetLabelsVisible(!labelsVisible);
        }

        private void HandleExplodedStateChanged(bool exploded)
        {
            RefreshLabels();
        }

        private void HandleExplodeProgressChanged(float progress, int stageIndex, int stageCount)
        {
            RefreshLabels();
        }

        private void HandlePartSnapped(Transform part)
        {
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            var isExploded = controller != null && controller.IsExploded;

            if (rootLabel != null)
                rootLabel.SetVisible(labelsVisible && !isExploded);

            for (var i = 0; i < partLabels.Count; i++)
            {
                var entry = partLabels[i];
                var partVisible = labelsVisible && controller != null && controller.IsPartCurrentlyExploded(entry.partTransform);
                entry.view.SetVisible(partVisible);
            }
        }
    }
}
