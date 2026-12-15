using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Manages 3D assembly explosion, implosion, baseline restoration, and interaction toggling.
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

        private readonly Dictionary<Transform, TransformState> originalStates = new();
        private readonly Dictionary<Transform, TransformState> baselineStates = new();
        private readonly List<GameObject> childObjects = new();

        private TransformState baselineRootState;
        private IPartInteractableAdapter interactableAdapter;
        private bool isExploded;

        private readonly Color gizmoColor = Color.yellow;
        private readonly float boxSize = 0.05f;

        public bool IsExploded => isExploded;
        public IReadOnlyList<ExplodedPartConfig> PartConfigs => partConfigs;

        /// <summary>
        /// Raised whenever the assembly transitions between grouped (false) and exploded (true).
        /// </summary>
        public event Action<bool> OnExplodedStateChanged;

        private void Awake()
        {
            ResolveInteractableAdapter();
            SyncFromPartComponents();
            CacheBaselineStates();
            CacheOriginalStates();

            CacheInteractableObjects();
            ChildObjInteractableManipulator(false);
            RootObjInteractableManipulator(true);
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

                if (!seen.Add(part.transform))
                    continue;

                updatedConfigs.Add(new ExplodedPartConfig
                {
                    partTransform = part.transform,
                    displayName = part.displayName?.Trim() ?? string.Empty,
                    direction = part.direction
                });
            }

            // Preserve any manual partConfigs entries that have no InsightViewPart attached.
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
        }

        private void ResolveInteractableAdapter()
        {
            if (interactableAdapterBehaviour is IPartInteractableAdapter explicitAdapter)
            {
                interactableAdapter = explicitAdapter;
                return;
            }

            interactableAdapter = GetComponent<IPartInteractableAdapter>();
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
                if (go != null && seen.Add(go))
                    childObjects.Add(go);
            }

            // Include any configured nested descendants so depth >= 2 parts also toggle grabbing cleanly.
            foreach (var partTransform in GetAllConfiguredParts())
            {
                if (partTransform == null || partTransform.gameObject == RootObject)
                    continue;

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
            if (isExploded) return;

            if (RootObject != null)
                baselineRootState.ApplyTo(RootObject.transform, animationDuration, explodeEase);

            ChildObjInteractableManipulator(true);
            RootObjInteractableManipulator(false);

            // Keep stationary ("Stay") parts anchored cleanly at their baseline transforms.
            var stayParts = GetPartsForDirection(PartExplosionDirection.Stay);
            for (var i = 0; i < stayParts.Count; i++)
            {
                var part = stayParts[i];
                if (baselineStates.TryGetValue(part, out var baseline))
                    baseline.ApplyTo(part, animationDuration, explodeEase);
            }

            foreach (var (direction, _) in GetLegacyDirectionMap())
                ExplodeGroup(GetPartsForDirection(direction), direction.ToVector());

            isExploded = true;
            OnExplodedStateChanged?.Invoke(true);
        }

        public void Implode()
        {
            if (!isExploded) return;

            foreach (var kvp in originalStates)
                kvp.Value.ApplyTo(kvp.Key, animationDuration, explodeEase);

            isExploded = false;
            ChildObjInteractableManipulator(false);
            RootObjInteractableManipulator(true);
            OnExplodedStateChanged?.Invoke(false);
        }

        private void ExplodeGroup(List<Transform> group, Vector3 direction)
        {
            if (group == null || group.Count == 0 || direction == Vector3.zero) return;

            var dir = direction.normalized;
            var orderedParts = group
                .Where(t => t != null)
                .OrderBy(t =>
                {
                    var pos = baselineStates.TryGetValue(t, out var state) ? state.position : t.position;
                    return Vector3.Dot(pos, dir);
                })
                .ToList();

            var currentOffset = 0.5f;

            foreach (var part in orderedParts)
            {
                var baseline = baselineStates.TryGetValue(part, out var cached)
                    ? cached
                    : new TransformState(part);

                var bounds = GetWorldBounds(part);
                var size = Mathf.Abs(Vector3.Dot(bounds.size, dir));
                var targetPos = baseline.position + dir * currentOffset;

                part.DOKill();
                part.DOMove(targetPos, animationDuration).SetEase(explodeEase);
                part.DORotateQuaternion(baseline.rotation, animationDuration).SetEase(explodeEase);
                part.DOScale(baseline.scale, animationDuration).SetEase(explodeEase);

                currentOffset += size * spacingMultiplier;
            }
        }

        public void CacheOriginalStates()
        {
            originalStates.Clear();
            foreach (var part in GetAllConfiguredParts())
                originalStates[part] = new TransformState(part);
        }

        private void CacheBaselineStates()
        {
            baselineStates.Clear();
            foreach (var part in GetAllConfiguredParts())
                baselineStates[part] = new TransformState(part);

            if (RootObject != null)
                baselineRootState = new TransformState(RootObject.transform);
        }

        public void RestoreBaselineTransforms()
        {
            if (RootObject != null)
                baselineRootState.ApplyTo(RootObject.transform, animationDuration, explodeEase);

            foreach (var kvp in baselineStates)
            {
                if (kvp.Key != null)
                    kvp.Value.ApplyTo(kvp.Key, animationDuration, explodeEase);
            }

            isExploded = false;
            ChildObjInteractableManipulator(false);
            RootObjInteractableManipulator(true);
            OnExplodedStateChanged?.Invoke(false);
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
    }
}
