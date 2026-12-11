using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Xarc.InsightView
{
    /// <summary>
    /// World-space billboard callout with a pointer line anchored to a target Transform.
    /// </summary>
    public class PartLabelView : MonoBehaviour
    {
        private Transform target;
        private TextMeshProUGUI labelText;
        private LineRenderer pointerLine;
        private RectTransform canvasRect;
        private float verticalOffset;
        private bool isVisible;

        private const float CanvasWorldScale = 0.001f;
        private const float LineWidth = 0.003f;

        /// <summary>
        /// Creates a self-contained world-space label and pointer line for the specified target.
        /// </summary>
        public static PartLabelView Create(Transform parent, Transform target, string displayName, float verticalOffset = 0.14f)
        {
            var root = new GameObject($"Label_{displayName}");
            root.transform.SetParent(parent, false);

            var view = root.AddComponent<PartLabelView>();
            view.Initialize(target, displayName, verticalOffset);
            return view;
        }

        private void Initialize(Transform targetTransform, string displayName, float offset)
        {
            target = targetTransform;
            verticalOffset = offset;

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;

            canvasRect = canvas.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(280f, 56f);
            canvasRect.localScale = Vector3.one * CanvasWorldScale;

            var bg = canvasGo.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.09f, 0.13f, 0.88f);
            bg.raycastTarget = false;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(canvasGo.transform, false);

            labelText = textGo.AddComponent<TextMeshProUGUI>();
            labelText.text = displayName;
            labelText.fontSize = 26f;
            labelText.color = Color.white;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.textWrappingMode = TextWrappingModes.NoWrap;
            labelText.raycastTarget = false;

            var textRect = labelText.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 6f);
            textRect.offsetMax = new Vector2(-14f, -6f);

            var width = Mathf.Clamp(labelText.preferredWidth + 32f, 120f, 480f);
            canvasRect.sizeDelta = new Vector2(width, 52f);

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

        public void SetVisible(bool visible)
        {
            isVisible = visible;
            gameObject.SetActive(visible);
        }

        private void LateUpdate()
        {
            if (!isVisible || target == null) return;

            var anchor = GetTargetAnchor(target);
            var labelPos = anchor + Vector3.up * verticalOffset;

            canvasRect.position = labelPos;

            var cam = Camera.main;
            if (cam != null)
            {
                var toCam = canvasRect.position - cam.transform.position;
                if (toCam.sqrMagnitude > 0.0001f)
                    canvasRect.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
            }

            if (pointerLine != null)
            {
                var labelBottom = labelPos - Vector3.up * (canvasRect.sizeDelta.y * CanvasWorldScale * 0.5f);
                pointerLine.SetPosition(0, anchor);
                pointerLine.SetPosition(1, labelBottom);
            }
        }

        private static Vector3 GetTargetAnchor(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0)
                return t.position;

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }
    }
}
