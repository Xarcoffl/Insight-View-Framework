using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Xarc.InsightView
{
    /// <summary>
    /// World-space billboard callout with outward explosion placement, nearest-bounds pointer line,
    /// distance-adaptive scaling, optional caution badge pill, and SOP specification subtitle.
    /// </summary>
    public class PartLabelView : MonoBehaviour
    {
        private Transform target;
        private Transform orientationReference;
        private Vector3 localOutwardDirection;
        private TextMeshProUGUI labelText;
        private TextMeshProUGUI descriptionText;
        private GameObject cautionPill;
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
        public Vector3 CurrentLabelWorldPosition => canvasRect != null ? canvasRect.position : transform.position;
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
            string description = null,
            PartCautionLevel cautionLevel = PartCautionLevel.None,
            string cautionText = null,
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
                description,
                cautionLevel,
                cautionText,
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
            string description,
            PartCautionLevel cautionLevel,
            string cautionText,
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

            var hasCaution = cautionLevel != PartCautionLevel.None || !string.IsNullOrWhiteSpace(cautionText);
            var hasDescription = !string.IsNullOrWhiteSpace(description);

            var titleGo = new GameObject("Text");
            titleGo.transform.SetParent(canvasGo.transform, false);
            labelText = titleGo.AddComponent<TextMeshProUGUI>();
            labelText.text = displayName;
            labelText.fontSize = 24f;
            labelText.fontStyle = FontStyles.Bold;
            labelText.color = Color.white;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            labelText.raycastTarget = false;

            float maxTextWidth = labelText.preferredWidth;
            float totalHeight = 46f;
            float topCursor = -8f;

            if (hasCaution)
            {
                cautionPill = CreateCautionPill(canvasGo.transform, cautionLevel, cautionText, out var badgeWidth);
                var pillRect = cautionPill.GetComponent<RectTransform>();
                pillRect.anchorMin = new Vector2(0.5f, 1f);
                pillRect.anchorMax = new Vector2(0.5f, 1f);
                pillRect.pivot = new Vector2(0.5f, 1f);
                pillRect.sizeDelta = new Vector2(badgeWidth, 22f);
                pillRect.anchoredPosition = new Vector2(0f, topCursor);
                topCursor -= 26f;
                totalHeight += 26f;
                maxTextWidth = Mathf.Max(maxTextWidth, badgeWidth);
            }

            var titleRect = labelText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.sizeDelta = new Vector2(-24f, 30f);
            titleRect.anchoredPosition = new Vector2(0f, topCursor);
            topCursor -= 30f;

            if (hasDescription)
            {
                var descGo = new GameObject("Description");
                descGo.transform.SetParent(canvasGo.transform, false);
                descriptionText = descGo.AddComponent<TextMeshProUGUI>();
                descriptionText.text = description.Trim();
                descriptionText.fontSize = 15f;
                descriptionText.color = new Color(0.75f, 0.82f, 0.9f, 1f);
                descriptionText.alignment = TextAlignmentOptions.Center;
                descriptionText.textWrappingMode = TextWrappingModes.NoWrap;
                descriptionText.raycastTarget = false;

                var descRect = descriptionText.rectTransform;
                descRect.anchorMin = new Vector2(0f, 1f);
                descRect.anchorMax = new Vector2(1f, 1f);
                descRect.pivot = new Vector2(0.5f, 1f);
                descRect.sizeDelta = new Vector2(-24f, 22f);
                descRect.anchoredPosition = new Vector2(0f, topCursor);

                maxTextWidth = Mathf.Max(maxTextWidth, descriptionText.preferredWidth);
                totalHeight += 24f;
            }

            var width = Mathf.Clamp(maxTextWidth + 36f, 130f, 520f);
            canvasRect.sizeDelta = new Vector2(width, totalHeight);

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
            var lineColor = GetCautionAccentColor(cautionLevel);
            pointerLine.startColor = new Color(lineColor.r, lineColor.g, lineColor.b, 0.92f);
            pointerLine.endColor = new Color(lineColor.r, lineColor.g, lineColor.b, 0.45f);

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

        /// <summary>
        /// Updates base outward callout position before de-overlapping separation is applied.
        /// </summary>
        public Vector3 ComputeBaseLabelPosition()
        {
            if (target == null) return transform.position;

            var bounds = GetWorldBounds(target);
            var dir = Vector3.up;

            if (useOutwardPlacement)
            {
                var worldOutward = orientationReference != null
                    ? orientationReference.TransformDirection(localOutwardDirection)
                    : localOutwardDirection;

                dir = (worldOutward.normalized + Vector3.up * 0.45f).normalized;
            }

            var anchor = GetNearestBoundsSurfacePoint(bounds, bounds.center + dir * 2f);
            return anchor + dir * calloutOffset;
        }

        private void LateUpdate()
        {
            if (!isVisible || target == null) return;

            var bounds = GetWorldBounds(target);
            var dir = Vector3.up;
            if (useOutwardPlacement)
            {
                var worldOutward = orientationReference != null
                    ? orientationReference.TransformDirection(localOutwardDirection)
                    : localOutwardDirection;
                dir = (worldOutward.normalized + Vector3.up * 0.45f).normalized;
            }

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

                if (distanceAdaptiveScale)
                {
                    var dist = toCam.magnitude;
                    currentWorldScale = Mathf.Clamp(dist * 0.00072f, 0.00075f, 0.0022f);
                }
                else
                {
                    currentWorldScale = BaseCanvasWorldScale;
                }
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

        private static GameObject CreateCautionPill(Transform parent, PartCautionLevel level, string cautionText, out float pillWidth)
        {
            var pillGo = new GameObject("CautionPill");
            pillGo.transform.SetParent(parent, false);

            var bg = pillGo.AddComponent<Image>();
            bg.color = GetCautionPillColor(level);
            bg.raycastTarget = false;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(pillGo.transform, false);
            var txt = textGo.AddComponent<TextMeshProUGUI>();
            var fallbackLabel = level == PartCautionLevel.None ? "NOTE" : level.ToString().ToUpperInvariant();
            txt.text = string.IsNullOrWhiteSpace(cautionText) ? fallbackLabel : $"! {cautionText.Trim()}";
            txt.fontSize = 13f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.Center;
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.raycastTarget = false;

            var rect = txt.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(8f, 1f);
            rect.offsetMax = new Vector2(-8f, -1f);

            pillWidth = Mathf.Clamp(txt.preferredWidth + 20f, 64f, 340f);
            return pillGo;
        }

        private static Color GetCautionAccentColor(PartCautionLevel level)
        {
            return level switch
            {
                PartCautionLevel.Danger => new Color(0.95f, 0.28f, 0.25f, 1f),
                PartCautionLevel.Warning => new Color(0.96f, 0.7f, 0.16f, 1f),
                PartCautionLevel.Info => new Color(0.28f, 0.78f, 0.98f, 1f),
                _ => new Color(0.35f, 0.82f, 1f, 1f)
            };
        }

        private static Color GetCautionPillColor(PartCautionLevel level)
        {
            return level switch
            {
                PartCautionLevel.Danger => new Color(0.75f, 0.16f, 0.16f, 0.96f),
                PartCautionLevel.Warning => new Color(0.76f, 0.46f, 0.08f, 0.96f),
                _ => new Color(0.14f, 0.44f, 0.72f, 0.96f)
            };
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
