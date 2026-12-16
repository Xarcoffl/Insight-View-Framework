using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Generates a fully configured VR/MR Exploded View scene from <see cref="InsightViewWizardData"/>.
    /// </summary>
    public static class InsightViewSceneBuilder
    {
        public static string CreateScene(InsightViewWizardData data)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));
            if (data.modelAsset == null)
                throw new InvalidOperationException("A 3D model asset must be assigned before creating a scene.");

            var backend = InsightViewEditorBackends.Get(data.vrFrameworkId);
            if (backend == null)
                throw new InvalidOperationException("No XR SDK backend is installed. Install Meta XR All-in-One SDK (com.meta.xr.sdk.all) and try again.");

            var sanitizedName = string.IsNullOrWhiteSpace(data.sceneName)
                ? "Insight View Scene"
                : data.sceneName.Trim();

            EnsureScenesFolder();
            var scenePath = $"Assets/Scenes/{sanitizedName}.unity";

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateDirectionalLight();
            CreateWalkableFloorCollider();

            GameObject vrEnvironmentRoot = null;
            if (data.experienceMode != ExperienceMode.MR && data.includeStudioVREnvironment)
            {
                vrEnvironmentRoot = new GameObject("InsightView_VRStudio");
                var studio = vrEnvironmentRoot.AddComponent<StudioVREnvironment>();
                studio.EnsureBuilt();
            }

            var modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(data.modelAsset);
            if (modelInstance == null)
                modelInstance = UnityEngine.Object.Instantiate(data.modelAsset);

            if (PrefabUtility.IsPartOfAnyPrefab(modelInstance))
                PrefabUtility.UnpackPrefabInstance(modelInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            modelInstance.transform.position = new Vector3(0f, 1.1f, 0.75f);
            modelInstance.transform.rotation = Quaternion.identity;

            // Resolve transforms BEFORE renaming so relative paths stay accurate.
            var resolvedEntries = new List<(ScannedPartEntry entry, Transform transform)>(data.scannedParts.Count);
            for (var i = 0; i < data.scannedParts.Count; i++)
            {
                var entry = data.scannedParts[i];
                var partTransform = InsightViewModelScanner.FindPartByRelativePath(modelInstance, entry.relativePath);
                if (partTransform != null)
                    resolvedEntries.Add((entry, partTransform));
            }

            var rootDisplayName = string.Empty;
            var partConfigs = new List<ExplodedPartConfig>();
            var groupedEntries = new List<(Transform transform, ScannedPartEntry entry)>();
            var grabbableParts = new List<GameObject>();
            var grabbableSet = new HashSet<GameObject>();

            for (var i = 0; i < resolvedEntries.Count; i++)
            {
                var (entry, partTransform) = resolvedEntries[i];
                if (!string.IsNullOrWhiteSpace(entry.editedName))
                    partTransform.gameObject.name = entry.editedName.Trim();

                if (entry.isRoot)
                {
                    rootDisplayName = entry.displayName?.Trim() ?? string.Empty;
                    continue;
                }

                if (entry.isGroupedDetail)
                {
                    groupedEntries.Add((partTransform, entry));
                    continue;
                }

                var isDirectChild = partTransform.parent == modelInstance.transform;
                var isConfiguredPart = isDirectChild
                    || entry.hasRenderer
                    || entry.direction != PartExplosionDirection.Stay
                    || Mathf.Max(1, entry.stage) > 1
                    || !string.IsNullOrWhiteSpace(entry.displayName)
                    || !string.IsNullOrWhiteSpace(entry.description)
                    || entry.cautionLevel != PartCautionLevel.None
                    || !string.IsNullOrWhiteSpace(entry.cautionText);

                if (!isConfiguredPart)
                    continue;

                partConfigs.Add(new ExplodedPartConfig
                {
                    partTransform = partTransform,
                    displayName = entry.displayName?.Trim() ?? string.Empty,
                    direction = entry.direction,
                    stage = Mathf.Max(1, entry.stage),
                    description = entry.description?.Trim() ?? string.Empty,
                    cautionLevel = entry.cautionLevel,
                    cautionText = entry.cautionText?.Trim() ?? string.Empty,
                    audioClip = entry.audioClip,
                    useTtsFallback = entry.useTtsFallback
                });

                // Make direct children and any nested part with a configured direction or renderer grabbable.
                if ((isDirectChild || entry.direction != PartExplosionDirection.Stay || entry.hasRenderer)
                    && grabbableSet.Add(partTransform.gameObject))
                {
                    grabbableParts.Add(partTransform.gameObject);
                }
            }

            var managerGo = new GameObject("InsightView_Manager");
            var controller = managerGo.AddComponent<ExplodedObjectController>();
            controller.RootObject = modelInstance;
            controller.rootDisplayName = rootDisplayName;
            controller.partConfigs = partConfigs;
            controller.spacingMultiplier = data.spacingMultiplier;
            controller.animationDuration = data.animationDuration;
            controller.explodeEase = data.easeType;

            if (data.attachPerPartScripts)
                AttachPerPartScripts(controller, modelInstance, rootDisplayName, partConfigs, groupedEntries);

            var labelManager = managerGo.AddComponent<PartLabelManager>();
            labelManager.Configure(
                controller,
                data.showLabelsAtStart,
                data.useOutwardLabels,
                data.enableDistanceAdaptiveLabels);

            var modeController = managerGo.AddComponent<XRModeController>();

            var menuAnchor = backend.BuildRigAndWire(
                data,
                managerGo,
                controller,
                modeController,
                modelInstance,
                grabbableParts,
                vrEnvironmentRoot);

            var interactionEventsBehaviour = managerGo.GetComponent<IPartInteractionEvents>() as MonoBehaviour;
            var manipulationAdapterBehaviour = managerGo.GetComponent<IAssemblyManipulationAdapter>() as MonoBehaviour;

            var highlightHandler = managerGo.AddComponent<PartHighlightHandler>();
            highlightHandler.Configure(data.enablePartHighlighting, interactionEventsBehaviour);

            var ghostController = managerGo.AddComponent<GhostAssemblyController>();
            ghostController.Configure(
                controller,
                highlightHandler,
                interactionEventsBehaviour,
                data.enableGhostSlots,
                data.enableSnapBack,
                data.snapDistanceThreshold);

            var audioController = managerGo.AddComponent<SOPAudioFeedbackController>();
            audioController.Configure(
                controller,
                interactionEventsBehaviour,
                data.enableAudioFeedback,
                data.enableTtsFallback);

            AssemblyManipulationController manipulationController = null;
            if (data.enableTurntableByDefault || data.enableTwoHandPinchZoom)
            {
                var turntableHandleGo = CreateTurntableHandle(backend, modelInstance);
                controller.TurntableHandle = turntableHandleGo;
                manipulationController = managerGo.AddComponent<AssemblyManipulationController>();
                manipulationController.Configure(
                    modelInstance,
                    controller,
                    turntableHandleGo.transform,
                    manipulationAdapterBehaviour,
                    data.enableTurntableByDefault,
                    data.enableTwoHandPinchZoom,
                    data.minZoomScale,
                    data.maxZoomScale);
            }

            SectionCutController sectionCutController = null;
            if (data.enableSectionCutTool)
            {
                var planeGo = CreateSectionCutPlane(backend, modelInstance);
                sectionCutController = managerGo.AddComponent<SectionCutController>();
                sectionCutController.Configure(
                    modelInstance,
                    controller,
                    planeGo.transform,
                    manipulationAdapterBehaviour,
                    activeAtStart: false);
            }

            BuildFloatingMenu(
                backend,
                data,
                controller,
                modeController,
                labelManager,
                manipulationController,
                sectionCutController,
                highlightHandler,
                audioController,
                manipulationAdapterBehaviour,
                interactionEventsBehaviour,
                menuAnchor);

            EditorSceneManager.SaveScene(scene, scenePath);

            if (data.addToBuildSettings)
                AddSceneToBuildSettings(scenePath);

            AssetDatabase.Refresh();
            return scenePath;
        }

        private static void AttachPerPartScripts(
            ExplodedObjectController controller,
            GameObject modelInstance,
            string rootDisplayName,
            List<ExplodedPartConfig> partConfigs,
            List<(Transform transform, ScannedPartEntry entry)> groupedEntries)
        {
            var rootPart = modelInstance.GetComponent<InsightViewPart>() ?? modelInstance.AddComponent<InsightViewPart>();
            rootPart.Configure(controller, rootFlag: true, rootDisplayName, PartExplosionDirection.Stay, 1);

            for (var i = 0; i < partConfigs.Count; i++)
            {
                var cfg = partConfigs[i];
                if (cfg == null || cfg.partTransform == null) continue;

                var partGo = cfg.partTransform.gameObject;
                var partComponent = partGo.GetComponent<InsightViewPart>() ?? partGo.AddComponent<InsightViewPart>();
                partComponent.Configure(
                    controller,
                    rootFlag: false,
                    cfg.displayName,
                    cfg.direction,
                    Mathf.Max(1, cfg.stage),
                    cfg.description,
                    cfg.cautionLevel,
                    cfg.cautionText,
                    cfg.audioClip,
                    cfg.useTtsFallback,
                    groupedDetail: false);
            }

            for (var i = 0; i < groupedEntries.Count; i++)
            {
                var (tf, entry) = groupedEntries[i];
                if (tf == null) continue;
                var partComponent = tf.gameObject.GetComponent<InsightViewPart>() ?? tf.gameObject.AddComponent<InsightViewPart>();
                partComponent.Configure(
                    controller,
                    rootFlag: false,
                    entry.displayName,
                    PartExplosionDirection.Stay,
                    Mathf.Max(1, entry.stage),
                    entry.description,
                    entry.cautionLevel,
                    entry.cautionText,
                    entry.audioClip,
                    entry.useTtsFallback,
                    groupedDetail: true);
            }
        }

        private static void CreateDirectionalLight()
        {
            var lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
        }

        /// <summary>
        /// Ensures the player locomotion rig has a flat walkable floor collider at y = 0 in both MR and VR modes.
        /// </summary>
        private static void CreateWalkableFloorCollider()
        {
            var floorGo = new GameObject("InsightView_WalkableFloor");
            floorGo.transform.position = new Vector3(0f, -0.05f, 0.75f);
            var box = floorGo.AddComponent<BoxCollider>();
            box.size = new Vector3(24f, 0.1f, 24f);
        }

        private static GameObject CreateTurntableHandle(IXREditorSceneBackend backend, GameObject modelInstance)
        {
            var handleGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handleGo.name = "InsightView_TurntableHandle";

            var bounds = CalculateWorldBounds(modelInstance);
            handleGo.transform.position = new Vector3(bounds.center.x, bounds.min.y - 0.04f, bounds.center.z);
            handleGo.transform.rotation = Quaternion.identity;
            var diameter = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 0.85f, 0.22f, 0.65f);
            handleGo.transform.localScale = new Vector3(diameter, 0.01f, diameter);

            var renderer = handleGo.GetComponent<Renderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = new Color(0.18f, 0.56f, 0.88f, 0.35f);
                    ConfigureTransparentMaterial(mat);
                    renderer.sharedMaterial = mat;
                }
            }

            backend.MakeGrabbableObject(handleGo);
            return handleGo;
        }

        private static GameObject CreateSectionCutPlane(IXREditorSceneBackend backend, GameObject modelInstance)
        {
            var planeGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            planeGo.name = "InsightView_SectionPlane";

            var bounds = CalculateWorldBounds(modelInstance);
            var sideOffset = Mathf.Max(0.28f, bounds.extents.x + 0.14f);
            planeGo.transform.position = bounds.center + Vector3.right * sideOffset;
            planeGo.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            var span = Mathf.Clamp(bounds.size.magnitude * 0.9f, 0.35f, 1.2f);
            planeGo.transform.localScale = new Vector3(span, span, 1f);

            var renderer = planeGo.GetComponent<Renderer>();
            if (renderer != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = new Color(0.96f, 0.52f, 0.16f, 0.24f);
                    ConfigureTransparentMaterial(mat);
                    renderer.sharedMaterial = mat;
                }
            }

            var existingCollider = planeGo.GetComponent<Collider>();
            if (existingCollider != null)
                UnityEngine.Object.DestroyImmediate(existingCollider);
            var box = planeGo.AddComponent<BoxCollider>();
            box.size = new Vector3(1f, 1f, 0.03f);

            backend.MakeGrabbableObject(planeGo);
            planeGo.SetActive(false);
            return planeGo;
        }

        private static void ConfigureTransparentMaterial(Material mat)
        {
            if (mat == null) return;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
        }

        private static Bounds CalculateWorldBounds(GameObject target)
        {
            if (target == null) return new Bounds(Vector3.zero, Vector3.one * 0.4f);
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
                return new Bounds(target.transform.position, Vector3.one * 0.4f);

            var b = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static void BuildFloatingMenu(
            IXREditorSceneBackend backend,
            InsightViewWizardData data,
            ExplodedObjectController explodedController,
            XRModeController modeController,
            PartLabelManager labelManager,
            AssemblyManipulationController manipulationController,
            SectionCutController sectionCutController,
            PartHighlightHandler highlightHandler,
            SOPAudioFeedbackController audioController,
            MonoBehaviour manipulationAdapterBehaviour,
            MonoBehaviour interactionEventsBehaviour,
            Transform wristAnchor)
        {
            var menuGo = new GameObject("InsightView_FloatingMenu");
            if (wristAnchor == null)
                menuGo.transform.position = new Vector3(-0.35f, 1.15f, 0.55f);

            var canvas = menuGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            menuGo.AddComponent<GraphicRaycaster>();

            var rect = canvas.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(310f, 250f);
            rect.localScale = Vector3.one * 0.0008f;

            // Dedicated top grab handle bar so dragging panel never fights Slider or BOM ScrollRect
            var dragBarGo = new GameObject("MenuDragBar");
            dragBarGo.transform.SetParent(menuGo.transform, false);
            var dragRect = dragBarGo.AddComponent<RectTransform>();
            dragRect.anchorMin = new Vector2(0.5f, 1f);
            dragRect.anchorMax = new Vector2(0.5f, 1f);
            dragRect.pivot = new Vector2(0.5f, 0f);
            dragRect.anchoredPosition = new Vector2(0f, 8f);
            dragRect.sizeDelta = new Vector2(180f, 24f);
            var dragImg = dragBarGo.AddComponent<Image>();
            dragImg.color = new Color(0.24f, 0.52f, 0.9f, 0.92f);
            var dragCollider = dragBarGo.AddComponent<BoxCollider>();
            dragCollider.size = new Vector3(180f, 24f, 18f);
            backend.MakeGrabbableObject(dragBarGo);

            var bodyGo = new GameObject("MenuBodyRoot");
            bodyGo.transform.SetParent(menuGo.transform, false);
            var bodyRect = bodyGo.AddComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.anchoredPosition = Vector2.zero;
            bodyRect.sizeDelta = Vector2.zero;

            var panelBg = bodyGo.AddComponent<Image>();
            panelBg.color = new Color(0.08f, 0.1f, 0.14f, 0.94f);

            var layout = bodyGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 10, 10);
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var bodyFitter = bodyGo.AddComponent<ContentSizeFitter>();
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var headerRow = CreateHorizontalRow(bodyGo.transform, "HeaderButtonsRow", 34f, 6f);
            var (pinBtn, pinTxt) = CreateMenuButton(headerRow.transform, "PinButton", "Pin: Wrist", new Color(0.26f, 0.34f, 0.46f, 1f), 15f);
            var (modeBtn, modeTxt) = CreateMenuButton(headerRow.transform, "ModeButton", "Mode: MR", new Color(0.16f, 0.42f, 0.72f, 1f), 15f);
            var (labelsBtn, labelsTxt) = CreateMenuButton(headerRow.transform, "LabelsButton", "Labels: ON", new Color(0.2f, 0.52f, 0.44f, 1f), 15f);

            var actionsRow = CreateHorizontalRow(bodyGo.transform, "ActionsRow", 34f, 6f);
            var (explodeBtn, _) = CreateMenuButton(actionsRow.transform, "ExplodeButton", "Explode", new Color(0.18f, 0.46f, 0.76f, 1f), 16f);
            var (implodeBtn, _) = CreateMenuButton(actionsRow.transform, "ImplodeButton", "Implode", new Color(0.24f, 0.36f, 0.52f, 1f), 16f);
            var (resetBtn, _) = CreateMenuButton(actionsRow.transform, "ResetButton", "Reset", new Color(0.45f, 0.26f, 0.24f, 1f), 16f);

            var percentTxt = CreateMenuLabel(bodyGo.transform, "ExplodePercentLabel", "Explode: 0%", 16f, 22f);
            var explodeSlider = CreateMenuSlider(bodyGo.transform, "ExplodeSlider", 30f);

            var stepperRow = CreateHorizontalRow(bodyGo.transform, "StageStepperRow", 34f, 6f);
            var (prevBtn, _) = CreateMenuButton(stepperRow.transform, "PrevStageButton", "< Prev", new Color(0.24f, 0.28f, 0.36f, 1f), 15f);
            var stageTxt = CreateMenuLabel(stepperRow.transform, "StageLabel", "Stage 0/1", 15f, 34f);
            var (nextBtn, _) = CreateMenuButton(stepperRow.transform, "NextStageButton", "Next >", new Color(0.24f, 0.28f, 0.36f, 1f), 15f);

            var toolsRow = CreateHorizontalRow(bodyGo.transform, "ToolsRow", 34f, 6f);
            var (turntableBtn, turntableTxt) = CreateMenuButton(toolsRow.transform, "TurntableButton", "Turntable: ON", new Color(0.24f, 0.38f, 0.46f, 1f), 14f);
            var (sectionBtn, sectionTxt) = CreateMenuButton(toolsRow.transform, "SectionCutButton", "Section: OFF", new Color(0.46f, 0.34f, 0.2f, 1f), 14f);
            var (bomBtn, bomTxt) = CreateMenuButton(toolsRow.transform, "BomToggleButton", "Parts", new Color(0.28f, 0.32f, 0.44f, 1f), 14f);

            GameObject bomDrawerRoot = null;
            Transform bomListContainer = null;
            TextMeshProUGUI sopTitleTxt = null;
            TextMeshProUGUI sopBodyTxt = null;
            if (data.enableBomDrawer)
                (bomDrawerRoot, bomListContainer, sopTitleTxt, sopBodyTxt) = CreateBomDrawer(bodyGo.transform);

            var menu = menuGo.AddComponent<InsightViewFloatingMenu>();
            menu.ConfigureExtended(new InsightViewFloatingMenu.FloatingMenuBindings
            {
                modeController = modeController,
                labelManager = labelManager,
                explodedController = explodedController,
                manipulationController = manipulationController,
                sectionCutController = sectionCutController,
                highlightHandler = highlightHandler,
                audioController = audioController,
                manipulationAdapterBehaviour = manipulationAdapterBehaviour,
                interactionEventsBehaviour = interactionEventsBehaviour,
                followAnchor = wristAnchor,
                menuBodyRoot = bodyGo,
                menuDragBar = dragBarGo,
                startPinned = wristAnchor == null,
                enablePalmUpAutoShow = data.enablePalmUpMenuAutoHide,
                pinToggleButton = pinBtn,
                pinButtonText = pinTxt,
                modeToggleButton = modeBtn,
                modeButtonText = modeTxt,
                labelsToggleButton = labelsBtn,
                labelsButtonText = labelsTxt,
                explodeButton = explodeBtn,
                implodeButton = implodeBtn,
                resetButton = resetBtn,
                explodeSlider = explodeSlider,
                explodePercentText = percentTxt,
                stageStepperRow = stepperRow,
                prevStageButton = prevBtn,
                nextStageButton = nextBtn,
                stageLabelText = stageTxt,
                turntableToggleButton = turntableBtn,
                turntableButtonText = turntableTxt,
                sectionCutToggleButton = sectionBtn,
                sectionCutButtonText = sectionTxt,
                bomToggleButton = bomBtn,
                bomButtonText = bomTxt,
                bomDrawerRoot = bomDrawerRoot,
                bomListContainer = bomListContainer,
                sopFooterTitleText = sopTitleTxt,
                sopFooterBodyText = sopBodyTxt
            });

            backend.MakeCanvasInteractable(menuGo);
        }

        private static (GameObject drawerRoot, Transform listContainer, TextMeshProUGUI footerTitle, TextMeshProUGUI footerBody) CreateBomDrawer(Transform parent)
        {
            var drawerGo = new GameObject("BomDrawerRoot");
            drawerGo.transform.SetParent(parent, false);
            var drawerLayout = drawerGo.AddComponent<VerticalLayoutGroup>();
            drawerLayout.spacing = 4f;
            drawerLayout.childControlWidth = true;
            drawerLayout.childControlHeight = true;
            drawerLayout.childForceExpandWidth = true;
            drawerLayout.childForceExpandHeight = false;

            var scrollGo = new GameObject("BomScrollView");
            scrollGo.transform.SetParent(drawerGo.transform, false);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.preferredHeight = 135f;
            var scrollBg = scrollGo.AddComponent<Image>();
            scrollBg.color = new Color(0.05f, 0.07f, 0.1f, 0.9f);
            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;

            var viewportGo = new GameObject("Viewport");
            viewportGo.transform.SetParent(scrollGo.transform, false);
            viewportGo.AddComponent<RectMask2D>();
            var vpRect = viewportGo.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(4f, 4f);
            vpRect.offsetMax = new Vector2(-4f, -4f);

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(viewportGo.transform, false);
            var contentRect = contentGo.AddComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.sizeDelta = Vector2.zero;

            var contentLayout = contentGo.AddComponent<VerticalLayoutGroup>();
            contentLayout.spacing = 3f;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            var fitter = contentGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = vpRect;
            scrollRect.content = contentRect;

            var footerGo = new GameObject("SopFooterCard");
            footerGo.transform.SetParent(drawerGo.transform, false);
            var footerBg = footerGo.AddComponent<Image>();
            footerBg.color = new Color(0.11f, 0.14f, 0.2f, 0.96f);
            var footerLayout = footerGo.AddComponent<VerticalLayoutGroup>();
            footerLayout.padding = new RectOffset(8, 8, 6, 6);
            footerLayout.spacing = 2f;
            footerLayout.childControlWidth = true;
            footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = true;

            var titleTxt = CreateMenuLabel(footerGo.transform, "SopFooterTitle", "Select a part to inspect SOP notes", 14f, 18f);
            titleTxt.fontStyle = FontStyles.Bold;
            titleTxt.alignment = TextAlignmentOptions.MidlineLeft;
            titleTxt.color = new Color(0.5f, 0.88f, 1f, 1f);

            var bodyTxt = CreateMenuLabel(footerGo.transform, "SopFooterBody", string.Empty, 12f, 28f);
            bodyTxt.alignment = TextAlignmentOptions.TopLeft;
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;
            bodyTxt.color = new Color(0.84f, 0.88f, 0.94f, 1f);

            return (drawerGo, contentGo.transform, titleTxt, bodyTxt);
        }

        private static GameObject CreateHorizontalRow(Transform parent, string name, float preferredHeight, float spacing)
        {
            var rowGo = new GameObject(name);
            rowGo.transform.SetParent(parent, false);

            var rowLayout = rowGo.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = spacing;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = true;
            rowLayout.childForceExpandHeight = true;

            var le = rowGo.AddComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            return rowGo;
        }

        private static TextMeshProUGUI CreateMenuLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            float preferredHeight)
        {
            var labelGo = new GameObject(name);
            labelGo.transform.SetParent(parent, false);

            var tmp = labelGo.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;

            var le = labelGo.AddComponent<LayoutElement>();
            le.preferredHeight = preferredHeight;
            return tmp;
        }

        private static Slider CreateMenuSlider(Transform parent, string name, float preferredHeight)
        {
            var sliderGo = new GameObject(name);
            sliderGo.transform.SetParent(parent, false);

            var sliderLe = sliderGo.AddComponent<LayoutElement>();
            sliderLe.preferredHeight = preferredHeight;

            var slider = sliderGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0f;

            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.2f, 0.24f, 0.3f, 1f);
            var bgRect = bgImg.rectTransform;
            bgRect.anchorMin = new Vector2(0f, 0.32f);
            bgRect.anchorMax = new Vector2(1f, 0.68f);
            bgRect.offsetMin = new Vector2(14f, 0f);
            bgRect.offsetMax = new Vector2(-14f, 0f);

            var fillAreaGo = new GameObject("Fill Area");
            fillAreaGo.transform.SetParent(sliderGo.transform, false);
            var fillAreaRect = fillAreaGo.AddComponent<RectTransform>();
            fillAreaRect.anchorMin = new Vector2(0f, 0.32f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.68f);
            fillAreaRect.offsetMin = new Vector2(14f, 0f);
            fillAreaRect.offsetMax = new Vector2(-14f, 0f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = new Color(0.2f, 0.58f, 0.95f, 1f);
            var fillRect = fillImg.rectTransform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            var handleAreaGo = new GameObject("Handle Slide Area");
            handleAreaGo.transform.SetParent(sliderGo.transform, false);
            var handleAreaRect = handleAreaGo.AddComponent<RectTransform>();
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(14f, 0f);
            handleAreaRect.offsetMax = new Vector2(-14f, 0f);

            var handleGo = new GameObject("Handle");
            handleGo.transform.SetParent(handleAreaGo.transform, false);
            var handleImg = handleGo.AddComponent<Image>();
            handleImg.color = Color.white;
            var handleRect = handleImg.rectTransform;
            handleRect.sizeDelta = new Vector2(28f, 28f);

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;

            return slider;
        }

        private static (Button button, TextMeshProUGUI label) CreateMenuButton(
            Transform parent,
            string name,
            string text,
            Color backgroundColor,
            float fontSize = 22f,
            float preferredHeight = 0f)
        {
            var btnGo = new GameObject(name);
            btnGo.transform.SetParent(parent, false);

            var img = btnGo.AddComponent<Image>();
            img.color = backgroundColor;

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;

            if (preferredHeight > 0f)
            {
                var le = btnGo.AddComponent<LayoutElement>();
                le.preferredHeight = preferredHeight;
            }

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(btnGo.transform, false);

            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;

            var textRect = tmp.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            return (btn, tmp);
        }

        private static void EnsureScenesFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var existing = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (var i = 0; i < existing.Count; i++)
            {
                if (string.Equals(existing[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing.ToArray();
                    return;
                }
            }

            existing.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = existing.ToArray();
        }
    }
}
