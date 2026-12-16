using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Applies subtle hover/grab highlight feedback and snap confirmation pulses via <see cref="MaterialPropertyBlock"/>,
    /// without cloning materials or modifying URP renderer assets.
    /// </summary>
    public class PartHighlightHandler : MonoBehaviour
    {
        [Header("Behavior")]
        [SerializeField] private bool highlightEnabled = true;
        [SerializeField] private MonoBehaviour interactionEventsBehaviour;

        [Header("Highlight Colors")]
        [SerializeField] private Color hoverTintColor = new(0.35f, 0.82f, 1f, 1f);
        [SerializeField] private Color grabTintColor = new(0.25f, 0.92f, 0.95f, 1f);
        [SerializeField] private Color snapPulseColor = new(0.2f, 0.95f, 0.45f, 1f);
        [SerializeField, Range(0f, 1f)] private float hoverBlend = 0.3f;
        [SerializeField, Range(0f, 1f)] private float grabBlend = 0.42f;
        [SerializeField] private float emissionIntensity = 0.35f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private readonly HashSet<GameObject> hoveredObjects = new();
        private readonly HashSet<GameObject> grabbedObjects = new();
        private readonly Dictionary<GameObject, Tween> activePulseTweens = new();
        private MaterialPropertyBlock propertyBlock;

        private IPartInteractionEvents interactionEvents;

        public bool HighlightEnabled
        {
            get => highlightEnabled;
            set
            {
                highlightEnabled = value;
                if (!highlightEnabled)
                    ClearAllHighlights();
            }
        }

        public void Configure(bool enabledFlag, MonoBehaviour eventsBehaviour = null)
        {
            highlightEnabled = enabledFlag;
            interactionEventsBehaviour = eventsBehaviour;
        }

        private void Awake()
        {
            propertyBlock ??= new MaterialPropertyBlock();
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
            ClearAllHighlights();
        }

        public void HandlePartInteraction(GameObject target, PartInteractionEventType eventType)
        {
            if (target == null) return;

            switch (eventType)
            {
                case PartInteractionEventType.HoverEnter:
                    hoveredObjects.Add(target);
                    break;
                case PartInteractionEventType.HoverExit:
                    hoveredObjects.Remove(target);
                    break;
                case PartInteractionEventType.GrabStart:
                    grabbedObjects.Add(target);
                    break;
                case PartInteractionEventType.GrabEnd:
                    grabbedObjects.Remove(target);
                    break;
            }

            if (!highlightEnabled)
                return;

            if (activePulseTweens.ContainsKey(target))
                return;

            RefreshObjectHighlight(target);
        }

        /// <summary>
        /// Triggers a brief green confirmation pulse on a part that snapped back into place.
        /// </summary>
        public void TriggerSnapPulse(Transform partTransform, float duration = 0.5f)
        {
            if (!highlightEnabled || partTransform == null) return;

            var target = partTransform.gameObject;
            if (activePulseTweens.TryGetValue(target, out var existing))
                existing?.Kill();

            float strength = 1f;
            var tween = DOTween.To(() => strength, s =>
            {
                strength = s;
                ApplyTint(target, snapPulseColor, 0.55f * s, emissionIntensity * 1.8f * s);
            }, 0f, duration)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                activePulseTweens.Remove(target);
                RefreshObjectHighlight(target);
            });

            activePulseTweens[target] = tween;
        }

        /// <summary>
        /// Triggers a highlight ping on a part selected from the interactive BOM drawer.
        /// </summary>
        public void PulsePart(Transform partTransform, float duration = 0.7f)
        {
            if (!highlightEnabled || partTransform == null) return;

            var target = partTransform.gameObject;
            if (activePulseTweens.TryGetValue(target, out var existing))
                existing?.Kill();

            float strength = 1f;
            var tween = DOTween.To(() => strength, s =>
            {
                strength = s;
                ApplyTint(target, hoverTintColor, 0.72f * s, emissionIntensity * 2.2f * s);
            }, 0f, duration)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                activePulseTweens.Remove(target);
                RefreshObjectHighlight(target);
            });

            activePulseTweens[target] = tween;
        }

        private void RefreshObjectHighlight(GameObject target)
        {
            if (target == null) return;

            if (grabbedObjects.Contains(target))
            {
                ApplyTint(target, grabTintColor, grabBlend, emissionIntensity * 1.2f);
            }
            else if (hoveredObjects.Contains(target))
            {
                ApplyTint(target, hoverTintColor, hoverBlend, emissionIntensity);
            }
            else
            {
                ClearObjectHighlight(target);
            }
        }

        private void ApplyTint(GameObject target, Color tintColor, float blend, float emissionStrength)
        {
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is LineRenderer) continue;

                var mat = r.sharedMaterial;
                var baseCol = Color.white;
                if (mat != null)
                {
                    if (mat.HasProperty(BaseColorId)) baseCol = mat.GetColor(BaseColorId);
                    else if (mat.HasProperty(ColorId)) baseCol = mat.GetColor(ColorId);
                }

                var blended = Color.Lerp(baseCol, tintColor, blend);
                propertyBlock ??= new MaterialPropertyBlock();
                propertyBlock.Clear();
                propertyBlock.SetColor(BaseColorId, blended);
                propertyBlock.SetColor(ColorId, blended);
                propertyBlock.SetColor(EmissionColorId, tintColor * emissionStrength);
                r.SetPropertyBlock(propertyBlock);
            }
        }

        private static void ClearObjectHighlight(GameObject target)
        {
            if (target == null) return;
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null && !(renderers[i] is LineRenderer))
                    renderers[i].SetPropertyBlock(null);
            }
        }

        private void ClearAllHighlights()
        {
            foreach (var kvp in activePulseTweens)
                kvp.Value?.Kill();
            activePulseTweens.Clear();

            foreach (var go in hoveredObjects)
                ClearObjectHighlight(go);
            foreach (var go in grabbedObjects)
                ClearObjectHighlight(go);

            hoveredObjects.Clear();
            grabbedObjects.Clear();
        }
    }
}
