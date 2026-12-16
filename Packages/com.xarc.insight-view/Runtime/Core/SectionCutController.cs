using System;
using System.Collections.Generic;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Manages a live grabbable cross-section clipping plane using the self-contained
    /// <c>Xarc/InsightView/SectionLit</c> URP shader without altering project Renderer assets.
    /// </summary>
    public class SectionCutController : MonoBehaviour
    {
        private static readonly int SectionEnabledId = Shader.PropertyToID("_InsightSectionEnabled");
        private static readonly int SectionPlaneId = Shader.PropertyToID("_InsightSectionPlane");
        private static readonly int SectionColorId = Shader.PropertyToID("_InsightSectionColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("References")]
        [SerializeField] private GameObject rootObject;
        [SerializeField] private ExplodedObjectController explodedController;
        [SerializeField] private Transform sectionPlaneTransform;
        [SerializeField] private MonoBehaviour manipulationAdapterBehaviour;

        [Header("Appearance")]
        [SerializeField] private Color cutFaceColor = new(0.95f, 0.48f, 0.15f, 1f);
        [SerializeField] private bool startActive;

        private readonly Dictionary<Renderer, Material[]> originalMaterials = new();
        private readonly Dictionary<Material, Material> clonedSectionMaterials = new();
        private IAssemblyManipulationAdapter manipulationAdapter;
        private Shader sectionShader;
        private Vector3 initialPlanePosition;
        private Quaternion initialPlaneRotation = Quaternion.identity;
        private bool isSectionActive;
        private bool planePoseCached;

        public bool IsSectionActive => isSectionActive;
        public Transform SectionPlaneTransform => sectionPlaneTransform;

        public event Action<bool> OnSectionCutChanged;

        public void Configure(
            GameObject targetRoot,
            ExplodedObjectController targetController,
            Transform planeTransform,
            MonoBehaviour adapterBehaviour,
            bool activeAtStart = false)
        {
            rootObject = targetRoot;
            explodedController = targetController;
            sectionPlaneTransform = planeTransform;
            manipulationAdapterBehaviour = adapterBehaviour;
            startActive = activeAtStart;
        }

        private void Awake()
        {
            if (explodedController == null)
                explodedController = GetComponent<ExplodedObjectController>();
            if (rootObject == null && explodedController != null)
                rootObject = explodedController.RootObject;

            manipulationAdapter = (manipulationAdapterBehaviour as IAssemblyManipulationAdapter)
                                  ?? GetComponent<IAssemblyManipulationAdapter>();
            sectionShader = Shader.Find("Xarc/InsightView/SectionLit");

            if (sectionPlaneTransform != null)
            {
                initialPlanePosition = sectionPlaneTransform.position;
                initialPlaneRotation = sectionPlaneTransform.rotation;
                planePoseCached = true;
            }
        }

        private void Start()
        {
            SetSectionCutEnabled(startActive);
        }

        private void LateUpdate()
        {
            if (!isSectionActive || sectionPlaneTransform == null)
                return;

            PushGlobalPlaneUniforms();
        }

        private void OnDisable()
        {
            Shader.SetGlobalFloat(SectionEnabledId, 0f);
        }

        private void OnDestroy()
        {
            RestoreOriginalMaterials();
            Shader.SetGlobalFloat(SectionEnabledId, 0f);

            foreach (var kvp in clonedSectionMaterials)
            {
                if (kvp.Value != null)
                    Destroy(kvp.Value);
            }
            clonedSectionMaterials.Clear();
        }

        public void ToggleSectionCut()
        {
            SetSectionCutEnabled(!isSectionActive);
        }

        public void SetSectionCutEnabled(bool enabledFlag)
        {
            isSectionActive = enabledFlag;

            if (sectionPlaneTransform != null)
            {
                sectionPlaneTransform.gameObject.SetActive(isSectionActive);
                manipulationAdapter?.SetGrabbableEnabled(sectionPlaneTransform.gameObject, isSectionActive);
            }

            if (isSectionActive)
            {
                ApplySectionMaterials();
                PushGlobalPlaneUniforms();
                Shader.SetGlobalFloat(SectionEnabledId, 1f);
                Shader.SetGlobalColor(SectionColorId, cutFaceColor);
            }
            else
            {
                Shader.SetGlobalFloat(SectionEnabledId, 0f);
                RestoreOriginalMaterials();
            }

            OnSectionCutChanged?.Invoke(isSectionActive);
        }

        public void ResetPlanePose()
        {
            if (sectionPlaneTransform == null || !planePoseCached) return;
            sectionPlaneTransform.position = initialPlanePosition;
            sectionPlaneTransform.rotation = initialPlaneRotation;
            if (isSectionActive)
                PushGlobalPlaneUniforms();
        }

        private void PushGlobalPlaneUniforms()
        {
            if (sectionPlaneTransform == null) return;
            var normal = sectionPlaneTransform.forward.normalized;
            var point = sectionPlaneTransform.position;
            var dist = -Vector3.Dot(normal, point);
            Shader.SetGlobalVector(SectionPlaneId, new Vector4(normal.x, normal.y, normal.z, dist));
        }

        private void ApplySectionMaterials()
        {
            if (rootObject == null) return;
            if (sectionShader == null)
                sectionShader = Shader.Find("Xarc/InsightView/SectionLit");
            if (sectionShader == null) return;

            var handleGo = explodedController != null ? explodedController.TurntableHandle : null;
            var renderers = rootObject.GetComponentsInChildren<Renderer>(true);

            for (var i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || r is LineRenderer) continue;
                if (r.GetComponent<CanvasRenderer>() != null) continue;
                if (handleGo != null && (r.gameObject == handleGo || r.transform.IsChildOf(handleGo.transform)))
                    continue;

                if (!originalMaterials.ContainsKey(r))
                    originalMaterials[r] = r.sharedMaterials;

                var orig = originalMaterials[r];
                var swapped = new Material[orig.Length];
                for (var m = 0; m < orig.Length; m++)
                    swapped[m] = GetOrCreateSectionMaterial(orig[m]);

                r.sharedMaterials = swapped;
            }
        }

        private void RestoreOriginalMaterials()
        {
            foreach (var kvp in originalMaterials)
            {
                if (kvp.Key != null && kvp.Value != null)
                    kvp.Key.sharedMaterials = kvp.Value;
            }
            originalMaterials.Clear();
        }

        private Material GetOrCreateSectionMaterial(Material source)
        {
            if (source == null)
                return null;

            if (clonedSectionMaterials.TryGetValue(source, out var cached) && cached != null)
                return cached;

            var mat = new Material(sectionShader)
            {
                name = $"{source.name}_SectionCut"
            };

            if (source.HasProperty(BaseMapId))
            {
                mat.SetTexture(BaseMapId, source.GetTexture(BaseMapId));
                mat.SetTextureScale(BaseMapId, source.GetTextureScale(BaseMapId));
                mat.SetTextureOffset(BaseMapId, source.GetTextureOffset(BaseMapId));
            }
            else if (source.HasProperty("_MainTex"))
            {
                mat.SetTexture(BaseMapId, source.GetTexture("_MainTex"));
            }

            if (source.HasProperty(BaseColorId))
                mat.SetColor(BaseColorId, source.GetColor(BaseColorId));
            else if (source.HasProperty(ColorId))
                mat.SetColor(BaseColorId, source.GetColor(ColorId));

            if (source.HasProperty(SmoothnessId))
                mat.SetFloat(SmoothnessId, source.GetFloat(SmoothnessId));

            if (source.HasProperty(EmissionColorId))
                mat.SetColor(EmissionColorId, source.GetColor(EmissionColorId));

            clonedSectionMaterials[source] = mat;
            return mat;
        }
    }
}
