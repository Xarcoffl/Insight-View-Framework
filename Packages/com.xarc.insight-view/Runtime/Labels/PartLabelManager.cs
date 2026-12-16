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
        [SerializeField] private float partLabelOffset = 0.14f;
        [SerializeField] private bool useOutwardPlacement = true;
        [SerializeField] private bool distanceAdaptiveScale = true;
        [SerializeField] private float minLabelSeparation = 0.15f;

        private readonly List<(Transform partTransform, PartLabelView view)> partLabels = new();
        private readonly List<PartLabelView> activeViews = new();
        private readonly List<Vector3> basePositions = new();
        private readonly List<Vector3> separationOffsets = new();
        private PartLabelView rootLabel;
        private Transform labelsContainer;

        public bool LabelsVisible => labelsVisible;
        public event Action<bool> OnLabelsVisibilityChanged;

        public void Configure(
            ExplodedObjectController targetController,
            bool startVisible = true,
            bool outwardPlacement = true,
            bool adaptiveScale = true)
        {
            controller = targetController;
            labelsVisible = startVisible;
            useOutwardPlacement = outwardPlacement;
            distanceAdaptiveScale = adaptiveScale;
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
                    rootLabelOffset,
                    Vector3.up,
                    null,
                    PartCautionLevel.None,
                    null,
                    outwardPlacement: false,
                    adaptiveScale: distanceAdaptiveScale,
                    orientationRef: null);
            }

            partLabels.Clear();
            var configs = controller.PartConfigs;
            if (configs == null) return;

            var rootTransform = controller.RootObject != null ? controller.RootObject.transform : null;
            var rootBoundsCenter = GetHierarchyBoundsCenter(controller.RootObject);

            for (var i = 0; i < configs.Count; i++)
            {
                var cfg = configs[i];
                if (cfg == null || cfg.partTransform == null)
                    continue;

                var hasTitle = !string.IsNullOrWhiteSpace(cfg.displayName);
                var hasCaution = cfg.cautionLevel != PartCautionLevel.None || !string.IsNullOrWhiteSpace(cfg.cautionText);
                if (!hasTitle && !hasCaution)
                    continue;

                var title = hasTitle ? cfg.displayName.Trim() : cfg.partTransform.name;
                var localDir = cfg.direction != PartExplosionDirection.Stay
                    ? cfg.direction.ToVector().normalized
                    : ComputeOutwardFallbackDirection(cfg.partTransform, rootTransform, rootBoundsCenter);

                var view = PartLabelView.Create(
                    labelsContainer,
                    cfg.partTransform,
                    title,
                    partLabelOffset,
                    localDir,
                    cfg.description,
                    cfg.cautionLevel,
                    cfg.cautionText,
                    useOutwardPlacement,
                    distanceAdaptiveScale,
                    rootTransform);
                partLabels.Add((cfg.partTransform, view));
            }
        }

        private void LateUpdate()
        {
            if (!useOutwardPlacement || !labelsVisible) return;

            activeViews.Clear();
            basePositions.Clear();
            separationOffsets.Clear();

            for (var i = 0; i < partLabels.Count; i++)
            {
                var view = partLabels[i].view;
                if (view != null && view.IsVisible)
                {
                    activeViews.Add(view);
                    basePositions.Add(view.ComputeBaseLabelPosition());
                    separationOffsets.Add(Vector3.zero);
                }
            }

            var count = activeViews.Count;
            if (count <= 1) return;

            var minSq = minLabelSeparation * minLabelSeparation;
            for (var i = 0; i < count; i++)
            {
                for (var j = i + 1; j < count; j++)
                {
                    var diff = (basePositions[j] + separationOffsets[j]) - (basePositions[i] + separationOffsets[i]);
                    var sq = diff.sqrMagnitude;
                    if (sq >= minSq) continue;

                    var dist = Mathf.Sqrt(Mathf.Max(0.00001f, sq));
                    var pushDir = sq > 0.00001f ? (diff / dist) : new Vector3(0.4f, 0.9f, 0f).normalized;
                    var push = (minLabelSeparation - dist) * 0.5f;
                    separationOffsets[i] -= pushDir * push * 0.5f;
                    separationOffsets[j] += pushDir * push + Vector3.up * (push * 0.35f);
                }
            }

            for (var i = 0; i < count; i++)
                activeViews[i].SetSeparationOffset(separationOffsets[i]);
        }

        private static Vector3 ComputeOutwardFallbackDirection(Transform part, Transform rootTransform, Vector3 rootBoundsCenter)
        {
            var partCenter = GetHierarchyBoundsCenter(part.gameObject);
            var delta = partCenter - rootBoundsCenter;
            if (delta.sqrMagnitude < 0.0004f)
                return Vector3.up;

            var worldDir = delta.normalized;
            return rootTransform != null ? rootTransform.InverseTransformDirection(worldDir).normalized : worldDir;
        }

        private static Vector3 GetHierarchyBoundsCenter(GameObject target)
        {
            if (target == null) return Vector3.zero;
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
                return target.transform.position;

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null && !(renderers[i] is LineRenderer))
                    bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds.center;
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
