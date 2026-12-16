using System;
using UnityEditor;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Isolated interactive 3D viewport rendered inside Setup Wizard Page 3 using <see cref="PreviewRenderUtility"/>,
    /// highlighting the selected row's mesh and drawing its live explosion direction vector.
    /// </summary>
    public sealed class InsightViewModelPreview : IDisposable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private PreviewRenderUtility previewUtility;
        private GameObject loadedAsset;
        private GameObject previewInstance;
        private Transform highlightedPart;
        private PartExplosionDirection highlightedDirection = PartExplosionDirection.Stay;
        private Bounds modelBounds = new(Vector3.zero, Vector3.one);
        private MaterialPropertyBlock mpb;

        private float yaw = 35f;
        private float pitch = 22f;
        private float zoomDistance = 1.6f;

        public void SetModel(GameObject modelAsset)
        {
            if (loadedAsset == modelAsset && previewInstance != null)
                return;

            loadedAsset = modelAsset;
            RebuildPreviewInstance();
        }

        public void SetSelection(string relativePath, PartExplosionDirection direction)
        {
            highlightedDirection = direction;
            highlightedPart = previewInstance != null
                ? InsightViewModelScanner.FindPartByRelativePath(previewInstance, relativePath)
                : null;
            ApplySelectionHighlighting();
        }

        public void DrawPreview(Rect rect)
        {
            if (rect.width < 8f || rect.height < 8f)
                return;

            if (loadedAsset == null || previewInstance == null)
            {
                EditorGUI.DrawRect(rect, new Color(0.11f, 0.13f, 0.17f, 1f));
                GUI.Label(rect, "Assign & Initialize a 3D Model on Page 2\nto preview parts here.", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            EnsurePreviewUtility();
            HandleMouseInput(rect);

            if (Event.current.type != EventType.Repaint)
                return;

            previewUtility.BeginPreview(rect, GUIStyle.none);
            SetupCameraAndLights();
            previewUtility.Render(allowScriptableRenderPipeline: true);
            DrawSelectionDirectionOverlay();

            var tex = previewUtility.EndPreview();
            GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, false);
        }

        public void Dispose()
        {
            DestroyPreviewInstance();
            if (previewUtility != null)
            {
                previewUtility.Cleanup();
                previewUtility = null;
            }
            loadedAsset = null;
        }

        private void EnsurePreviewUtility()
        {
            if (previewUtility != null) return;
            previewUtility = new PreviewRenderUtility();
            previewUtility.cameraFieldOfView = 35f;
        }

        private void RebuildPreviewInstance()
        {
            DestroyPreviewInstance();
            if (loadedAsset == null) return;

            EnsurePreviewUtility();
            previewInstance = previewUtility.InstantiatePrefabInScene(loadedAsset);
            if (previewInstance == null)
            {
                previewInstance = UnityEngine.Object.Instantiate(loadedAsset);
                previewUtility.AddSingleGO(previewInstance);
            }

            previewInstance.transform.position = Vector3.zero;
            previewInstance.transform.rotation = Quaternion.identity;

            if (InsightViewModelScanner.TryComputePartBoundsInRootSpace(previewInstance.transform, previewInstance.transform, out var b))
                modelBounds = b;
            else
                modelBounds = new Bounds(Vector3.zero, Vector3.one * 0.5f);

            var radius = Mathf.Max(0.15f, modelBounds.extents.magnitude);
            zoomDistance = radius * 3.1f;
            highlightedPart = null;
            ApplySelectionHighlighting();
        }

        private void DestroyPreviewInstance()
        {
            if (previewInstance != null)
            {
                UnityEngine.Object.DestroyImmediate(previewInstance);
                previewInstance = null;
            }
            highlightedPart = null;
        }

        private void SetupCameraAndLights()
        {
            var cam = previewUtility.camera;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            var target = modelBounds.center;
            var radius = Mathf.Max(0.1f, modelBounds.extents.magnitude);

            cam.transform.position = target - (rot * Vector3.forward * zoomDistance);
            cam.transform.rotation = rot;
            cam.nearClipPlane = Mathf.Max(0.01f, radius * 0.02f);
            cam.farClipPlane = Mathf.Max(20f, radius * 18f);
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.17f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            previewUtility.lights[0].transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            previewUtility.lights[0].intensity = 1.25f;
            previewUtility.lights[1].transform.rotation = Quaternion.Euler(-30f, 145f, 0f);
            previewUtility.lights[1].intensity = 0.7f;
        }

        private void DrawSelectionDirectionOverlay()
        {
            if (highlightedPart == null || highlightedDirection == PartExplosionDirection.Stay)
                return;

            var dir = highlightedDirection.ToVector().normalized;
            if (dir.sqrMagnitude < 0.01f) return;

            var center = InsightViewModelScanner.TryComputePartBoundsInRootSpace(previewInstance.transform, highlightedPart, out var pBounds)
                ? pBounds.center
                : highlightedPart.position;

            var len = Mathf.Max(0.12f, modelBounds.extents.magnitude * 0.45f);
            Handles.SetCamera(previewUtility.camera);
            Handles.color = new Color(0.25f, 0.92f, 1f, 1f);
            Handles.DrawAAPolyLine(4f, center, center + dir * len);
            Handles.ConeHandleCap(0, center + dir * len, Quaternion.LookRotation(dir), len * 0.18f, EventType.Repaint);
        }

        private void ApplySelectionHighlighting()
        {
            if (previewInstance == null) return;
            mpb ??= new MaterialPropertyBlock();

            var renderers = previewInstance.GetComponentsInChildren<Renderer>(true);
            var hasSelection = highlightedPart != null && highlightedPart != previewInstance.transform;

            for (var i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;

                var isSelected = hasSelection && (r.transform == highlightedPart || r.transform.IsChildOf(highlightedPart));
                if (!hasSelection)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }

                mpb.Clear();
                if (isSelected)
                {
                    var tint = new Color(0.32f, 0.88f, 1f, 1f);
                    mpb.SetColor(BaseColorId, tint);
                    mpb.SetColor(ColorId, tint);
                    mpb.SetColor(EmissionColorId, tint * 0.45f);
                }
                else
                {
                    var dim = new Color(0.45f, 0.48f, 0.54f, 1f);
                    mpb.SetColor(BaseColorId, dim);
                    mpb.SetColor(ColorId, dim);
                }
                r.SetPropertyBlock(mpb);
            }
        }

        private void HandleMouseInput(Rect rect)
        {
            var evt = Event.current;
            if (!rect.Contains(evt.mousePosition))
                return;

            if (evt.type == EventType.MouseDrag && evt.button == 0)
            {
                yaw += evt.delta.x * 0.6f;
                pitch = Mathf.Clamp(pitch + evt.delta.y * 0.6f, -80f, 80f);
                evt.Use();
            }
            else if (evt.type == EventType.ScrollWheel)
            {
                var minZoom = Mathf.Max(0.1f, modelBounds.extents.magnitude * 0.9f);
                var maxZoom = Mathf.Max(2f, modelBounds.extents.magnitude * 9f);
                zoomDistance = Mathf.Clamp(zoomDistance * (1f + evt.delta.y * 0.05f), minZoom, maxZoom);
                evt.Use();
            }
        }
    }
}
