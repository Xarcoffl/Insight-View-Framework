using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Xarc.InsightView
{
    /// <summary>
    /// World-space billboard callout with outward explosion placement, nearest-bounds pointer line,
    /// distance-adaptive scaling, and damped separation support.
    /// </summary>
    public class PartLabelView : MonoBehaviour
    {
        private Transform target;
        private Transform orientationReference;
        private Vector3 localOutwardDirection;
        private TextMeshProUGUI labelText;
        private LineRenderer pointerLine;
        private RectTransform canvasRect;
        private float calloutOffset;
        private bool useOutwardPlacement;
        private bool distanceAdaptiveScale;
        private bool isVisible;
        private float currentWorldScale = BaseCanvasWorldScale;
        private Vector3 smoothedSeparationOffset;
        private Vector3 targetSeparationOffset;

        private const float BaseCanvasWorldScale = 0.001f;
        private const float LineWidth = 0.003f;

        public Transform TargetTransform => target;
        public bool IsVisible => isVisible;

        /// <summary>
        /// Creates a self-contained world-space label and pointer line for the specified target.
        /// </summary>
        public static PartLabelView Create(
            Transform parent,
            Transform target,
            string displayName,
            float verticalOffset = 0.14f,
            Vector3 outwardLocalDirection = default,
            bool outwardPlacement = true,
            bool adaptiveScale = true,
            Transform orientationRef = null)
        {
            var root = new GameObject($"Label_{displayName}");
            root.transform.SetParent(parent, false);

            var view = root.AddComponent<PartLabelView>();
            view.Initialize(
                target,
                displayName,
                verticalOffset,
                outwardLocalDirection,
                outwardPlacement,
                adaptiveScale,
                orientationRef);
            return view;
        }

        private void Initialize(
            Transform targetTransform,
            string displayName,
            float offset,
            Vector3 outwardDir,
            bool outwardPlacement,
            bool adaptiveScale,
            Transform orientationRef)
        {
            target = targetTransform;
            orientationReference = orientationRef;
            localOutwardDirection = outwardDir.sqrMagnitude > 0.0001f ? outwardDir.normalized : Vector3.up;
            calloutOffset = offset;
            useOutwardPlacement = outwardPlacement;
            distanceAdaptiveScale = adaptiveScale;

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            canvasRect = canvas.GetComponent<RectTransform>();
            canvasRect.localScale = Vector3.one * BaseCanvasWorldScale;

            var bg = canvasGo.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.09f, 0.13f, 0.9f);
            bg.raycastTarget = false;

            var titleGo = new GameObject("Text");
            titleGo.transform.SetParent(canvasGo.transform, false);
            labelText = titleGo.AddComponent<TextMeshProUGUI>();
            labelText.text = displayName;
            labelText.fontSize = 25f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.color = Color.white;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            labelText.raycastTarget = false;

            var titleRect = labelText.rectTransform;
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(14f, 6f);
            titleRect.offsetMax = new Vector2(-14f, -6f);

            var width = Mathf.Clamp(labelText.preferredWidth + 34f, 124f, 480f);
            canvasRect.sizeDelta = new Vector2(width, 50f);

            pointerLine = gameObject.AddComponent<LineRenderer>();
            pointerLine.positionCount = 2;
            pointerLine.startWidth = LineWidth;
            pointerLine.endWidth = LineWidth * 0.6f;
            pointerLine.useWorldSpace = true;
            pointerLine.alignment = LineAlignment.View;
            pointerLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pointerLine.receiveShadows = false;
            var lineShader = Shader.Find("Sprites/Default");
            if (lineShader != null)
                pointerLine.material = new Material(lineShader);
            pointerLine.startColor = new Color(0.35f, 0.82f, 1f, 0.9f);
            pointerLine.endColor = new Color(0.35f, 0.82f, 1f, 0.45f);

            SetVisible(false);
        }

        public void SetSeparationOffset(Vector3 worldOffset)
        {
            targetSeparationOffset = worldOffset;
        }

        public void SetVisible(bool visible)
        {
            isVisible = visible;
            if (!visible)
            {
                smoothedSeparationOffset = Vector3.zero;
                targetSeparationOffset = Vector3.zero;
            }
            gameObject.SetActive(visible);
        }

        public Vector3 ComputeBaseLabelPosition()
        {
            if (target == null) return transform.position;

            var bounds = GetWorldBounds(target);
            var dir = ResolveCalloutDirection();
            var anchor = GetNearestBoundsSurfacePoint(bounds, bounds.center + dir * 2f);
            return anchor + dir * calloutOffset;
        }

        private void LateUpdate()
        {
            if (!isVisible || target == null) return;

            var bounds = GetWorldBounds(target);
            var dir = ResolveCalloutDirection();

            smoothedSeparationOffset = Vector3.Lerp(smoothedSeparationOffset, targetSeparationOffset, Time.unscaledDeltaTime * 10f);
            var rawAnchor = GetNearestBoundsSurfacePoint(bounds, bounds.center + dir * 2f);
            var labelPos = rawAnchor + dir * calloutOffset + smoothedSeparationOffset;

            canvasRect.position = labelPos;

            var cam = Camera.main;
            if (cam != null)
            {
                var toCam = canvasRect.position - cam.transform.position;
                if (toCam.sqrMagnitude > 0.0001f)
                    canvasRect.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);

                currentWorldScale = distanceAdaptiveScale
                    ? Mathf.Clamp(toCam.magnitude * 0.00072f, 0.00075f, 0.0022f)
                    : BaseCanvasWorldScale;
            }

            canvasRect.localScale = Vector3.one * currentWorldScale;

            if (pointerLine != null)
            {
                var anchor = GetNearestBoundsSurfacePoint(bounds, labelPos);
                var labelBottom = labelPos - canvasRect.up * (canvasRect.sizeDelta.y * currentWorldScale * 0.5f);
                pointerLine.SetPosition(0, anchor);
                pointerLine.SetPosition(1, labelBottom);
            }
        }

        private Vector3 ResolveCalloutDirection()
        {
            if (!useOutwardPlacement)
                return Vector3.up;

            var worldOutward = orientationReference != null
                ? orientationReference.TransformDirection(localOutwardDirection)
                : localOutwardDirection;

            return (worldOutward.normalized + Vector3.up * 0.45f).normalized;
        }

        private static Bounds GetWorldBounds(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0)
                return new Bounds(t.position, Vector3.one * 0.08f);

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null && !(renderers[i] is LineRenderer))
                    bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        private static Vector3 GetNearestBoundsSurfacePoint(Bounds bounds, Vector3 towardWorldPos)
        {
            return bounds.ClosestPoint(towardWorldPos);
        }
    }
}
