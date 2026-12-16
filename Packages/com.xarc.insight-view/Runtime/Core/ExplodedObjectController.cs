using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Manages 3D assembly explosion, staged SOP stepping, continuous 0-100% scrubbing,
    /// baseline restoration, and interaction toggling.
    /// SDK-agnostic: delegates grab/collider toggling to an optional <see cref="IPartInteractableAdapter"/>.
    /// </summary>
    public class ExplodedObjectController : MonoBehaviour
    {
        [Header("Animation")]
        public float spacingMultiplier = 1.2f;
        public float animationDuration = 1f;
        public Ease explodeEase = Ease.OutQuad;

        [Header("Assembly Root")]
        public GameObject RootObject;
        [Tooltip("World-space label shown when the assembly is grouped. Leave empty to hide.")]
        public string rootDisplayName;

        [Header("Configured Parts")]
        public List<ExplodedPartConfig> partConfigs = new();

        [Header("Legacy Direction Lists (Optional)")]
        public List<Transform> explodeLeft = new();
        public List<Transform> explodeRight = new();
        public List<Transform> explodeUp = new();
        public List<Transform> explodeDown = new();
        public List<Transform> explodeForward = new();
        public List<Transform> explodeBackward = new();

        [Header("Adapter (Optional)")]
        [SerializeField] private MonoBehaviour interactableAdapterBehaviour;

        [Header("Debug")]
        public bool drawGizmos = true;
        [Range(0.5f, 1f)] public float arrowLength = 0.5f;

        private readonly Dictionary<Transform, LocalTransformState> originalLocalStates = new();
        private readonly Dictionary<Transform, LocalTransformState> baselineLocalStates = new();
        private readonly Dictionary<Transform, Vector3> explodedLocalTargets = new();
        private readonly Dictionary<Transform, ExplodedPartConfig> partConfigLookup = new();
        private readonly Dictionary<Transform, int> partStages = new();
        private readonly Dictionary<Transform, PartExplosionDirection> partDirections = new();
        private readonly List<int> sortedStages = new();
        private readonly List<GameObject> childObjects = new();
        private readonly HashSet<Transform> activeGrabbedParts = new();
        private readonly HashSet<Transform> manuallySnappedParts = new();

        private TransformState baselineRootState;
        private GameObject turntableHandle;
        private IPartInteractableAdapter interactableAdapter;
        private IPartInteractionEvents interactionEvents;
        private Tween progressTween;
        private float explodeProgress;
        private bool isExploded;

        private readonly Color gizmoColor = Color.yellow;
        private readonly float boxSize = 0.05f;

        public bool IsExploded => isExploded;
        public float ExplodeProgress => explodeProgress;
        public int StageCount => sortedStages.Count;
        public int CurrentStageIndex => GetCurrentStageIndex();
        public IReadOnlyList<ExplodedPartConfig> PartConfigs => partConfigs;
        public GameObject TurntableHandle { get => turntableHandle; set => turntableHandle = value; }
        public float CurrentRootScaleRatio =>
            RootObject != null && baselineRootState.scale.x > 0.0001f
                ? RootObject.transform.localScale.x / baselineRootState.scale.x
                : 1f;

        /// <summary>
        /// Raised whenever the assembly transitions between grouped (false) and exploded (true).
        /// </summary>
        public event Action<bool> OnExplodedStateChanged;

        /// <summary>
        /// Raised whenever normalized progress (0..1), current stage step (0..StageCount), or total stages change.
        /// </summary>
        public event Action<float, int, int> OnExplodeProgressChanged;

        /// <summary>
        /// Raised when a part is manually snapped back to its assembled baseline slot.
        /// </summary>
        public event Action<Transform> OnPartSnapped;

        private void Awake()
        {
            ResolveInteractableAdapter();
            SyncFromPartComponents();
            CacheBaselineStates();
            CacheOriginalStates();
            CacheExplodedLayout();

            CacheInteractableObjects();
            ChildObjInteractableManipulator(false);
            RootObjInteractableManipulator(true);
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
            progressTween?.Kill();
        }

        /// <summary>
        /// Reads <see cref="InsightViewPart"/> components under <see cref="RootObject"/> (if present)
        /// and syncs <see cref="rootDisplayName"/> and <see cref="partConfigs"/> cleanly.
        /// </summary>
        public void SyncFromPartComponents()
        {
            if (RootObject == null) return;

            var parts = RootObject.GetComponentsInChildren<InsightViewPart>(true);
            var matching = new List<InsightViewPart>();
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part != null && (part.controller == null || part.controller == this))
                    matching.Add(part);
            }

            if (matching.Count == 0)
                return;

            var updatedConfigs = new List<ExplodedPartConfig>();
            var seen = new HashSet<Transform>();

            for (var i = 0; i < matching.Count; i++)
            {
                var part = matching[i];
                if (part.isRoot || part.gameObject == RootObject)
                {
                    rootDisplayName = part.displayName?.Trim() ?? string.Empty;
                    continue;
                }

                if (part.isGroupedDetail)
                    continue;

                if (!seen.Add(part.transform))
                    continue;

                updatedConfigs.Add(new ExplodedPartConfig
                {
                    partTransform = part.transform,
                    displayName = part.displayName?.Trim() ?? string.Empty,
                    direction = part.direction,
                    stage = Mathf.Max(1, part.stage),
                    description = part.description?.Trim() ?? string.Empty,
                    cautionLevel = part.cautionLevel,
                    cautionText = part.cautionText?.Trim() ?? string.Empty,
                    audioClip = part.audioClip,
                    useTtsFallback = part.useTtsFallback
                });
            }

            if (partConfigs != null)
            {
                for (var i = 0; i < partConfigs.Count; i++)
                {
                    var existing = partConfigs[i];
                    if (existing != null && existing.partTransform != null && seen.Add(existing.partTransform))
                        updatedConfigs.Add(existing);
                }
            }

            partConfigs = updatedConfigs;
            RebuildConfigLookup();
        }

        private void RebuildConfigLookup()
        {
            partConfigLookup.Clear();
            if (partConfigs == null) return;

            for (var i = 0; i < partConfigs.Count; i++)
            {
                var cfg = partConfigs[i];
                if (cfg != null && cfg.partTransform != null && !partConfigLookup.ContainsKey(cfg.partTransform))
                    partConfigLookup[cfg.partTransform] = cfg;
            }
        }

        private void ResolveInteractableAdapter()
        {
            if (interactableAdapterBehaviour is IPartInteractableAdapter explicitAdapter)
                interactableAdapter = explicitAdapter;
            else
                interactableAdapter = GetComponent<IPartInteractableAdapter>();

            interactionEvents = (interactableAdapter as IPartInteractionEvents)
                                ?? (interactableAdapterBehaviour as IPartInteractionEvents)
                                ?? GetComponent<IPartInteractionEvents>();
        }

        private void HandlePartInteraction(GameObject target, PartInteractionEventType eventType)
        {
            if (target == null) return;
            if (eventType == PartInteractionEventType.GrabStart)
            {
                target.transform.DOKill();
                activeGrabbedParts.Add(target.transform);
            }
            else if (eventType == PartInteractionEventType.GrabEnd)
            {
                activeGrabbedParts.Remove(target.transform);
            }
        }

        private (PartExplosionDirection direction, List<Transform> legacyList)[] GetLegacyDirectionMap()
        {
            return new[]
            {
                (PartExplosionDirection.Left, explodeLeft),
                (PartExplosionDirection.Right, explodeRight),
                (PartExplosionDirection.Up, explodeUp),
                (PartExplosionDirection.Down, explodeDown),
                (PartExplosionDirection.Forward, explodeForward),
                (PartExplosionDirection.Backward, explodeBackward),
            };
        }

        private List<Transform> GetPartsForDirection(PartExplosionDirection direction)
        {
            var result = new List<Transform>();
            var seen = new HashSet<Transform>();

            if (partConfigs != null)
            {
                for (var i = 0; i < partConfigs.Count; i++)
                {
                    var cfg = partConfigs[i];
                    if (cfg != null && cfg.partTransform != null && cfg.direction == direction && seen.Add(cfg.partTransform))
                        result.Add(cfg.partTransform);
                }
            }

            foreach (var (dir, list) in GetLegacyDirectionMap())
            {
                if (dir != direction || list == null) continue;
                for (var i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    if (t != null && seen.Add(t))
                        result.Add(t);
                }
            }

            return result;
        }

        private IEnumerable<Transform> GetAllConfiguredParts()
        {
            var seen = new HashSet<Transform>();

            if (partConfigs != null)
            {
                for (var i = 0; i < partConfigs.Count; i++)
                {
                    var t = partConfigs[i]?.partTransform;
                    if (t != null && seen.Add(t))
                        yield return t;
                }
            }

            foreach (var (_, list) in GetLegacyDirectionMap())
            {
                if (list == null) continue;
                for (var i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    if (t != null && seen.Add(t))
                        yield return t;
                }
            }
        }

        private void CacheExplodedLayout()
        {
            explodedLocalTargets.Clear();
            partStages.Clear();
            partDirections.Clear();
            sortedStages.Clear();
            RebuildConfigLookup();

            var stageSet = new HashSet<int>();

            if (partConfigs != null)
            {
                for (var i = 0; i < partConfigs.Count; i++)
                {
                    var cfg = partConfigs[i];
                    if (cfg == null || cfg.partTransform == null) continue;
                    var stage = Mathf.Max(1, cfg.stage);
                    partStages[cfg.partTransform] = stage;
                    partDirections[cfg.partTransform] = cfg.direction;
                    stageSet.Add(stage);
                }
            }

            foreach (var (dir, list) in GetLegacyDirectionMap())
            {
                if (list == null) continue;
                for (var i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    if (t == null) continue;
                    if (!partStages.ContainsKey(t))
                    {
                        partStages[t] = 1;
                        partDirections[t] = dir;
                        stageSet.Add(1);
                    }
                }
            }

            sortedStages.AddRange(stageSet.OrderBy(s => s));
            if (sortedStages.Count == 0)
                sortedStages.Add(1);

            // Compute stay part targets (parent-local baseline position)
            var stayParts = GetPartsForDirection(PartExplosionDirection.Stay);
            for (var i = 0; i < stayParts.Count; i++)
            {
                var part = stayParts[i];
                if (part != null && baselineLocalStates.TryGetValue(part, out var baseline))
                    explodedLocalTargets[part] = baseline.localPosition;
            }

            // Compute directional targets in parent-local space so RootObject can rotate/scale without drift
            foreach (var (direction, _) in GetLegacyDirectionMap())
            {
                var group = GetPartsForDirection(direction);
                if (group.Count == 0) continue;

                var rawDir = direction.ToVector().normalized;
                var worldDir = RootObject != null
                    ? RootObject.transform.TransformDirection(rawDir).normalized
                    : rawDir;

                var orderedParts = group
                    .Where(t => t != null)
                    .OrderBy(t =>
                    {
                        TryGetBaselineWorldPose(t, out var pos, out _, out _);
                        return Vector3.Dot(pos, worldDir);
                    })
                    .ToList();

                var currentOffset = 0.5f;
                for (var i = 0; i < orderedParts.Count; i++)
                {
                    var part = orderedParts[i];
                    TryGetBaselineWorldPose(part, out var baselineWorldPos, out _, out _);

                    var bounds = GetWorldBounds(part);
                    var size = Mathf.Abs(Vector3.Dot(bounds.size, worldDir));
                    var worldTarget = baselineWorldPos + worldDir * currentOffset;
                    explodedLocalTargets[part] = part.parent != null
                        ? part.parent.InverseTransformPoint(worldTarget)
                        : worldTarget;
                    currentOffset += size * spacingMultiplier;
                }
            }
        }

        private void CacheInteractableObjects()
        {
            childObjects.Clear();
            if (RootObject == null)
            {
                Debug.LogWarning($"{nameof(ExplodedObjectController)} on {name}: {nameof(RootObject)} is not assigned.", this);
                return;
            }

            var directChildren = new List<GameObject>();
            RootObject.GetChildGameObjects(directChildren);

            var seen = new HashSet<GameObject>();
            for (var i = 0; i < directChildren.Count; i++)
            {
                var go = directChildren[i];
                if (go == null || go == turntableHandle) continue;
                var partComp = go.GetComponent<InsightViewPart>();
                if (partComp != null && partComp.isGroupedDetail) continue;

                if (seen.Add(go))
                    childObjects.Add(go);
            }

            foreach (var partTransform in GetAllConfiguredParts())
            {
                if (partTransform == null || partTransform.gameObject == RootObject || partTransform.gameObject == turntableHandle)
                    continue;

                var partComp = partTransform.GetComponent<InsightViewPart>();
                if (partComp != null && partComp.isGroupedDetail) continue;

                if (seen.Add(partTransform.gameObject))
                    childObjects.Add(partTransform.gameObject);
            }
        }

        private void SetInteractableState(GameObject target, bool enable)
        {
            if (target == null) return;

            if (interactableAdapter != null)
            {
                interactableAdapter.SetInteractable(target, enable);
                return;
            }

            var colliders = target.GetComponents<Collider>();
            for (var i = 0; i < colliders.Length; i++)
                colliders[i].enabled = enable;
        }

        private void RootObjInteractableManipulator(bool enable)
        {
            SetInteractableState(RootObject, enable);
        }

        private void ChildObjInteractableManipulator(bool enable)
        {
            for (var i = 0; i < childObjects.Count; i++)
                SetInteractableState(childObjects[i], enable);
        }

#if UNITY_EDITOR
        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.tabKey.wasPressedThisFrame) Explode();
                if (keyboard.spaceKey.wasPressedThisFrame) Implode();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Tab)) Explode();
            if (Input.GetKeyDown(KeyCode.Space)) Implode();
#endif
        }
#endif

        public void Explode()
        {
            if (explodeProgress >= 0.999f) return;
            AnimateToProgress(1f);
        }

        public void Implode()
        {
            if (explodeProgress <= 0.001f && !isExploded) return;
            AnimateBackToAssembled(restoreRootToBaseline: false);
        }

        public void StepForward()
        {
            var total = Mathf.Max(1, sortedStages.Count);
            var nextStep = Mathf.Min(total, GetCurrentStageIndex() + 1);
            var targetProgress = nextStep / (float)total;
            if (Mathf.Approximately(targetProgress, explodeProgress)) return;
            AnimateToProgress(targetProgress);
        }

        public void StepBack()
        {
            var total = Mathf.Max(1, sortedStages.Count);
            var currentStep = GetCurrentStageIndex();
            var prevStep = Mathf.Max(0, currentStep - 1);
            if (prevStep == 0)
            {
                AnimateBackToAssembled(restoreRootToBaseline: false);
                return;
            }

            var targetProgress = prevStep / (float)total;
            AnimateToProgress(targetProgress);
        }

        /// <summary>
        /// Immediately sets normalized explosion progress (0..1), preserving the RootObject's current pose and scale.
        /// </summary>
        public void SetExplodeProgress(float normalizedProgress)
        {
            progressTween?.Kill();
            progressTween = null;

            var clamped = Mathf.Clamp01(normalizedProgress);
            if (explodeProgress <= 0.01f && clamped > 0.01f)
                manuallySnappedParts.Clear();

            ApplyProgressImmediate(clamped);
        }

        public bool TryGetBaselineWorldPose(Transform part, out Vector3 worldPos, out Quaternion worldRot, out Vector3 lossyScale)
        {
            if (part != null && baselineLocalStates.TryGetValue(part, out var local))
            {
                var parent = part.parent;
                worldPos = parent != null ? parent.TransformPoint(local.localPosition) : local.localPosition;
                worldRot = parent != null ? parent.rotation * local.localRotation : local.localRotation;
                var parentLossy = parent != null ? parent.lossyScale : Vector3.one;
                lossyScale = Vector3.Scale(parentLossy, local.localScale);
                return true;
            }

            worldPos = part != null ? part.position : Vector3.zero;
            worldRot = part != null ? part.rotation : Quaternion.identity;
            lossyScale = part != null ? part.lossyScale : Vector3.one;
            return false;
        }

        public bool TryGetBaselineState(Transform part, out TransformState state)
        {
            if (TryGetBaselineWorldPose(part, out var worldPos, out var worldRot, out _) && part != null)
            {
                var scale = baselineLocalStates.TryGetValue(part, out var local) ? local.localScale : part.localScale;
                state = new TransformState
                {
                    position = worldPos,
                    rotation = worldRot,
                    scale = scale
                };
                return true;
            }

            state = default;
            return false;
        }

        public bool TryGetPartConfig(Transform part, out ExplodedPartConfig config)
        {
            if (part != null && partConfigLookup.TryGetValue(part, out config))
                return true;

            config = null;
            return false;
        }

        /// <summary>
        /// Returns true when the given part's stage is currently exploded and has not been manually snapped back.
        /// </summary>
        public bool IsPartCurrentlyExploded(Transform part)
        {
            if (part == null || explodeProgress <= 0.01f) return false;
            if (manuallySnappedParts.Contains(part)) return false;

            var stage = partStages.TryGetValue(part, out var s) ? s : 1;
            return GetStageLocalProgress(stage, explodeProgress) > 0.05f;
        }

        /// <summary>
        /// Marks a part as manually snapped back to its assembled baseline slot.
        /// Transitions the whole assembly back to grouped state if all moving parts are snapped.
        /// </summary>
        public void NotifyPartSnappedBack(Transform part)
        {
            if (part == null) return;

            manuallySnappedParts.Add(part);
            SetInteractableState(part.gameObject, false);
            OnPartSnapped?.Invoke(part);

            if (AreAllMovingPartsSnapped())
            {
                progressTween?.Kill();
                progressTween = null;
                manuallySnappedParts.Clear();
                explodeProgress = 0f;
                isExploded = false;
                ChildObjInteractableManipulator(false);
                RootObjInteractableManipulator(true);
                OnExplodedStateChanged?.Invoke(false);
                OnExplodeProgressChanged?.Invoke(0f, 0, StageCount);
            }
            else
            {
                OnExplodeProgressChanged?.Invoke(explodeProgress, GetCurrentStageIndex(), StageCount);
            }
        }

        private bool AreAllMovingPartsSnapped()
        {
            var hasAnyMoving = false;
            foreach (var kvp in partDirections)
            {
                if (kvp.Key == null || kvp.Value == PartExplosionDirection.Stay)
                    continue;

                hasAnyMoving = true;
                if (!manuallySnappedParts.Contains(kvp.Key))
                    return false;
            }

            return hasAnyMoving;
        }

        private void AnimateToProgress(float targetProgress)
        {
            progressTween?.Kill();
            targetProgress = Mathf.Clamp01(targetProgress);

            if (explodeProgress <= 0.01f && targetProgress > 0.01f)
                manuallySnappedParts.Clear();

            var delta = Mathf.Abs(targetProgress - explodeProgress);
            var duration = Mathf.Max(0.12f, animationDuration * Mathf.Max(0.35f, delta * sortedStages.Count > 1f ? delta * 1.4f : 1f));
            if (Mathf.Approximately(targetProgress, 1f) && sortedStages.Count > 1 && explodeProgress <= 0.01f)
                duration = animationDuration * Mathf.Max(1f, sortedStages.Count * 0.65f);

            progressTween = DOTween
                .To(() => explodeProgress, ApplyProgressImmediate, targetProgress, duration)
                .SetEase(explodeEase);
        }

        private void AnimateBackToAssembled(bool restoreRootToBaseline)
        {
            progressTween?.Kill();
            progressTween = null;
            manuallySnappedParts.Clear();

            if (restoreRootToBaseline && RootObject != null)
                baselineRootState.ApplyTo(RootObject.transform, animationDuration, explodeEase);

            foreach (var kvp in originalLocalStates)
            {
                if (kvp.Key == null || activeGrabbedParts.Contains(kvp.Key))
                    continue;
                if (partDirections.TryGetValue(kvp.Key, out var dir) && dir == PartExplosionDirection.Stay)
                    continue;

                kvp.Value.ApplyTo(kvp.Key, animationDuration, explodeEase);
            }

            var startProgress = explodeProgress;
            if (startProgress <= 0.001f)
            {
                FinalizeGroupedState();
                return;
            }

            progressTween = DOTween
                .To(() => explodeProgress, p =>
                {
                    explodeProgress = p;
                    OnExplodeProgressChanged?.Invoke(explodeProgress, GetCurrentStageIndex(), StageCount);
                }, 0f, animationDuration)
                .SetEase(explodeEase)
                .OnComplete(FinalizeGroupedState);
        }

        private void FinalizeGroupedState()
        {
            explodeProgress = 0f;
            var wasExploded = isExploded;
            isExploded = false;
            ChildObjInteractableManipulator(false);
            RootObjInteractableManipulator(true);

            if (wasExploded)
                OnExplodedStateChanged?.Invoke(false);

            OnExplodeProgressChanged?.Invoke(0f, 0, StageCount);
        }

        private void ApplyProgressImmediate(float progress)
        {
            explodeProgress = Mathf.Clamp01(progress);
            var prevExploded = isExploded;
            var nowExploded = explodeProgress > 0.01f;
            isExploded = nowExploded;

            if (!nowExploded)
            {
                manuallySnappedParts.Clear();
                RootObjInteractableManipulator(true);
                ChildObjInteractableManipulator(false);
            }
            else
            {
                RootObjInteractableManipulator(false);
            }

            foreach (var kvp in baselineLocalStates)
            {
                var part = kvp.Key;
                if (part == null) continue;

                var isStay = partDirections.TryGetValue(part, out var dir) && dir == PartExplosionDirection.Stay;
                if (isStay)
                    continue;

                var stage = partStages.TryGetValue(part, out var s) ? s : 1;
                var localT = GetStageLocalProgress(stage, explodeProgress);

                if (nowExploded)
                {
                    var canInteract = localT > 0.05f && !manuallySnappedParts.Contains(part);
                    SetInteractableState(part.gameObject, canInteract);
                }

                if (activeGrabbedParts.Contains(part) || manuallySnappedParts.Contains(part))
                    continue;

                var baseline = kvp.Value;
                var localTarget = explodedLocalTargets.TryGetValue(part, out var target) ? target : baseline.localPosition;

                part.DOKill();
                part.localPosition = Vector3.Lerp(baseline.localPosition, localTarget, localT);
                part.localRotation = baseline.localRotation;
                part.localScale = baseline.localScale;
            }

            if (prevExploded != nowExploded)
                OnExplodedStateChanged?.Invoke(nowExploded);

            OnExplodeProgressChanged?.Invoke(explodeProgress, GetCurrentStageIndex(), StageCount);
        }

        private float GetStageLocalProgress(int stage, float globalProgress)
        {
            var total = Mathf.Max(1, sortedStages.Count);
            var index = sortedStages.IndexOf(Mathf.Max(1, stage));
            if (index < 0) index = 0;

            var bandSize = 1f / total;
            var bandStart = index * bandSize;
            return Mathf.Clamp01((globalProgress - bandStart) / bandSize);
        }

        private int GetCurrentStageIndex()
        {
            if (explodeProgress <= 0.01f) return 0;
            var total = Mathf.Max(1, sortedStages.Count);
            return Mathf.Clamp(Mathf.CeilToInt(explodeProgress * total - 0.001f), 1, total);
        }

        public void CacheOriginalStates()
        {
            originalLocalStates.Clear();
            foreach (var part in GetAllConfiguredParts())
                originalLocalStates[part] = new LocalTransformState(part);
        }

        private void CacheBaselineStates()
        {
            baselineLocalStates.Clear();
            foreach (var part in GetAllConfiguredParts())
                baselineLocalStates[part] = new LocalTransformState(part);

            if (RootObject != null)
                baselineRootState = new TransformState(RootObject.transform);
        }

        public void RestoreBaselineTransforms()
        {
            AnimateBackToAssembled(restoreRootToBaseline: true);
        }

        private Bounds GetWorldBounds(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0)
                return new Bounds(t.position, Vector3.one * 0.1f);

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            return bounds;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;

            foreach (var (direction, _) in GetLegacyDirectionMap())
                DrawGizmoGroup(GetPartsForDirection(direction), direction.ToVector());
        }

        private void DrawGizmoGroup(List<Transform> group, Vector3 dir)
        {
            if (group == null || group.Count == 0) return;

            Gizmos.color = gizmoColor;

            foreach (var t in group)
            {
                if (t == null) continue;

                Gizmos.DrawWireCube(t.position, Vector3.one * boxSize);
                Gizmos.DrawRay(t.position, dir.normalized * arrowLength);
            }
        }
#endif

        public struct TransformState
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;

            public TransformState(Transform t)
            {
                position = t.position;
                rotation = t.rotation;
                scale = t.localScale;
            }

            public void ApplyTo(Transform t, float duration = 1f, Ease ease = Ease.OutQuad)
            {
                if (t == null) return;
                t.DOKill();
                t.DOMove(position, duration).SetEase(ease);
                t.DORotateQuaternion(rotation, duration).SetEase(ease);
                t.DOScale(scale, duration).SetEase(ease);
            }

            public void ApplyToInstant(Transform t)
            {
                if (t == null) return;
                t.DOKill();
                t.position = position;
                t.rotation = rotation;
                t.localScale = scale;
            }
        }

        public struct LocalTransformState
        {
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Vector3 localScale;

            public LocalTransformState(Transform t)
            {
                localPosition = t.localPosition;
                localRotation = t.localRotation;
                localScale = t.localScale;
            }

            public void ApplyTo(Transform t, float duration = 1f, Ease ease = Ease.OutQuad)
            {
                if (t == null) return;
                t.DOKill();
                t.DOLocalMove(localPosition, duration).SetEase(ease);
                t.DOLocalRotateQuaternion(localRotation, duration).SetEase(ease);
                t.DOScale(localScale, duration).SetEase(ease);
            }
        }
    }
}
