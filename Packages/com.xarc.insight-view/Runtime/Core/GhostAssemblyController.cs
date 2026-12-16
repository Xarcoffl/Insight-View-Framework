using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace Xarc.InsightView
{
    /// <summary>
    /// Displays a translucent ghost silhouette at an exploded part's assembled baseline position while grabbed,
    /// turning green when aligned for optional interactive snap-back assembly training.
    /// </summary>
    public class GhostAssemblyController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ExplodedObjectController controller;
        [SerializeField] private PartHighlightHandler highlightHandler;
        [SerializeField] private MonoBehaviour interactionEventsBehaviour;

        [Header("Settings")]
        [SerializeField] private bool enableGhostSlots = true;
        [SerializeField] private bool enableSnapBack = true;
        [SerializeField] private float snapDistanceThreshold = 0.12f;
        [SerializeField] private float snapAngleThreshold = 35f;
        [SerializeField] private float snapTweenDuration = 0.22f;

        [Header("Ghost Appearance")]
        [SerializeField] private Color ghostIdleColor = new(0.22f, 0.76f, 1f, 0.28f);
        [SerializeField] private Color ghostReadyColor = new(0.2f, 0.95f, 0.45f, 0.48f);

        private readonly Dictionary<Transform, GameObject> ghostCache = new();
        private IPartInteractionEvents interactionEvents;
        private Material sharedGhostMaterial;

        private Transform activePart;
        private GameObject activeGhost;

        public bool EnableGhostSlots => enableGhostSlots;
        public bool EnableSnapBack => enableSnapBack;
        public float SnapDistanceThreshold => snapDistanceThreshold;
        public GameObject ActiveGhost => activeGhost;

        public void Configure(
            ExplodedObjectController targetController,
            PartHighlightHandler highlighter,
            MonoBehaviour eventsBehaviour,
            bool ghostSlots,
            bool snapBack,
            float snapDistance)
        {
            controller = targetController;
            highlightHandler = highlighter;
            interactionEventsBehaviour = eventsBehaviour;
            enableGhostSlots = ghostSlots;
            enableSnapBack = snapBack;
            snapDistanceThreshold = Mathf.Max(0.02f, snapDistance);
        }

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<ExplodedObjectController>();
            if (highlightHandler == null)
                highlightHandler = GetComponent<PartHighlightHandler>();

            interactionEvents = (interactionEventsBehaviour as IPartInteractionEvents)
                                ?? GetComponent<IPartInteractionEvents>();
        }

        private void OnEnable()
        {
            if (interactionEvents != null)
                interactionEvents.OnPartInteraction += HandlePartInteraction;
        }

        private void OnDisable()
        {
            if (interactionEvents != null)
                interactionEvents.OnPartInteraction -= HandlePartInteraction;

            HideActiveGhost();
        }

        private void OnDestroy()
        {
            if (sharedGhostMaterial != null)
                Destroy(sharedGhostMaterial);
        }

        private void Update()
        {
            if (activePart == null || activeGhost == null || controller == null) return;

            if (controller.TryGetBaselineWorldPose(activePart, out var worldPos, out var worldRot, out var worldScale))
            {
                activeGhost.transform.position = worldPos;
                activeGhost.transform.rotation = worldRot;
                activeGhost.transform.localScale = worldScale;
            }

            var ready = enableSnapBack && IsWithinSnapThreshold(activePart, worldPos, worldRot);
            SetGhostColor(ready ? ghostReadyColor : ghostIdleColor);
        }

        public void HandlePartInteraction(GameObject target, PartInteractionEventType eventType)
        {
            if (target == null || controller == null) return;

            if (eventType == PartInteractionEventType.GrabStart)
            {
                if (!enableGhostSlots) return;
                if (controller.RootObject != null && target == controller.RootObject) return;
                if (!controller.IsPartCurrentlyExploded(target.transform)) return;
                if (!controller.TryGetBaselineWorldPose(target.transform, out var worldPos, out var worldRot, out var worldScale))
                    return;

                ShowGhostForPart(target.transform, worldPos, worldRot, worldScale);
            }
            else if (eventType == PartInteractionEventType.GrabEnd)
            {
                if (activePart == null || target.transform != activePart) return;

                var part = activePart;
                controller.TryGetBaselineWorldPose(part, out var worldPos, out var worldRot, out _);
                var shouldSnap = enableSnapBack && IsWithinSnapThreshold(part, worldPos, worldRot);

                HideActiveGhost();

                if (shouldSnap)
                    SnapPartToBaseline(part);
            }
        }

        private bool IsWithinSnapThreshold(Transform part, Vector3 baselineWorldPos, Quaternion baselineWorldRot)
        {
            if (part == null) return false;
            var scaleRatio = controller != null ? Mathf.Clamp(controller.CurrentRootScaleRatio, 0.5f, 2f) : 1f;
            var effectiveThreshold = snapDistanceThreshold * scaleRatio;

            var dist = Vector3.Distance(part.position, baselineWorldPos);
            if (dist > effectiveThreshold) return false;

            var angle = Quaternion.Angle(part.rotation, baselineWorldRot);
            return angle <= snapAngleThreshold;
        }

        private void ShowGhostForPart(Transform part, Vector3 worldPos, Quaternion worldRot, Vector3 worldScale)
        {
            HideActiveGhost();

            var ghost = GetOrCreateGhost(part);
            if (ghost == null) return;

            ghost.transform.position = worldPos;
            ghost.transform.rotation = worldRot;
            ghost.transform.localScale = worldScale;
            ghost.SetActive(true);

            activePart = part;
            activeGhost = ghost;

            SetGhostColor(enableSnapBack && IsWithinSnapThreshold(part, worldPos, worldRot) ? ghostReadyColor : ghostIdleColor);
        }

        private void HideActiveGhost()
        {
            if (activeGhost != null)
                activeGhost.SetActive(false);

            activePart = null;
            activeGhost = null;
        }

        private void SnapPartToBaseline(Transform part)
        {
            if (part == null || controller == null) return;

            controller.TryGetBaselineWorldPose(part, out var worldPos, out var worldRot, out _);
            var parent = part.parent;
            var localPos = parent != null ? parent.InverseTransformPoint(worldPos) : worldPos;
            var localRot = parent != null ? Quaternion.Inverse(parent.rotation) * worldRot : worldRot;

            part.DOKill();
            part.DOLocalMove(localPos, snapTweenDuration).SetEase(Ease.OutBack);
            part.DOLocalRotateQuaternion(localRot, snapTweenDuration).SetEase(Ease.OutQuad);

            if (controller.TryGetBaselineState(part, out var baselineState))
                part.DOScale(baselineState.scale, snapTweenDuration).SetEase(Ease.OutQuad);

            highlightHandler?.TriggerSnapPulse(part);
            controller.NotifyPartSnappedBack(part);
        }

        private GameObject GetOrCreateGhost(Transform part)
        {
            if (ghostCache.TryGetValue(part, out var cached) && cached != null)
                return cached;

            var meshFilters = part.GetComponentsInChildren<MeshFilter>(true);
            if (meshFilters == null || meshFilters.Length == 0)
                return null;

            var mat = GetSharedGhostMaterial();
            var ghostRoot = new GameObject($"Ghost_{part.name}");
            ghostRoot.transform.SetParent(transform, false);

            for (var i = 0; i < meshFilters.Length; i++)
            {
                var sourceFilter = meshFilters[i];
                if (sourceFilter == null || sourceFilter.sharedMesh == null) continue;

                var childGo = new GameObject(sourceFilter.name);
                childGo.transform.SetParent(ghostRoot.transform, false);

                // Preserve relative offset within the part hierarchy
                var relMatrix = part.worldToLocalMatrix * sourceFilter.transform.localToWorldMatrix;
                childGo.transform.localPosition = relMatrix.GetColumn(3);
                childGo.transform.localRotation = relMatrix.rotation;
                childGo.transform.localScale = relMatrix.lossyScale;

                var mf = childGo.AddComponent<MeshFilter>();
                mf.sharedMesh = sourceFilter.sharedMesh;

                var mr = childGo.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                if (mat != null)
                    mr.sharedMaterial = mat;
            }

            ghostRoot.SetActive(false);
            ghostCache[part] = ghostRoot;
            return ghostRoot;
        }

        private Material GetSharedGhostMaterial()
        {
            if (sharedGhostMaterial != null) return sharedGhostMaterial;

            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default")
                         ?? Shader.Find("Unlit/Color");
            if (shader == null) return null;

            sharedGhostMaterial = new Material(shader);
            if (shader.name.Contains("Universal Render Pipeline"))
            {
                sharedGhostMaterial.SetFloat("_Surface", 1f); // Transparent
                sharedGhostMaterial.SetFloat("_Blend", 0f);   // Alpha
                sharedGhostMaterial.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                sharedGhostMaterial.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                sharedGhostMaterial.SetInt("_ZWrite", 0);
                sharedGhostMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                sharedGhostMaterial.renderQueue = (int)RenderQueue.Transparent;
            }

            SetGhostColor(ghostIdleColor);
            return sharedGhostMaterial;
        }

        private void SetGhostColor(Color color)
        {
            if (sharedGhostMaterial == null) return;
            if (sharedGhostMaterial.HasProperty("_BaseColor"))
                sharedGhostMaterial.SetColor("_BaseColor", color);
            if (sharedGhostMaterial.HasProperty("_Color"))
                sharedGhostMaterial.SetColor("_Color", color);
        }
    }
}
