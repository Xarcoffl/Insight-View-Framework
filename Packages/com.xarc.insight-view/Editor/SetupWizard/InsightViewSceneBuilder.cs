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

                var isDirectChild = partTransform.parent == modelInstance.transform;
                var isConfiguredPart = isDirectChild
                    || entry.hasRenderer
                    || entry.direction != PartExplosionDirection.Stay
                    || Mathf.Max(1, entry.stage) > 1
                    || !string.IsNullOrWhiteSpace(entry.displayName);

                if (!isConfiguredPart)
                    continue;

                partConfigs.Add(new ExplodedPartConfig
                {
                    partTransform = partTransform,
                    displayName = entry.displayName?.Trim() ?? string.Empty,
                    direction = entry.direction,
                    stage = Mathf.Max(1, entry.stage)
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
                AttachPerPartScripts(controller, modelInstance, rootDisplayName, partConfigs);

            var labelManager = managerGo.AddComponent<PartLabelManager>();
            labelManager.Configure(controller, data.showLabelsAtStart);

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

            BuildFloatingMenu(backend, controller, modeController, labelManager, menuAnchor);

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
            List<ExplodedPartConfig> partConfigs)
        {
            var rootPart = modelInstance.GetComponent<InsightViewPart>() ?? modelInstance.AddComponent<InsightViewPart>();
            rootPart.Configure(controller, rootFlag: true, rootDisplayName, PartExplosionDirection.Stay, 1);

            for (var i = 0; i < partConfigs.Count; i++)
            {
                var cfg = partConfigs[i];
                if (cfg == null || cfg.partTransform == null) continue;

                var partGo = cfg.partTransform.gameObject;
                var partComponent = partGo.GetComponent<InsightViewPart>() ?? partGo.AddComponent<InsightViewPart>();
                partComponent.Configure(controller, rootFlag: false, cfg.displayName, cfg.direction, Mathf.Max(1, cfg.stage));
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

        private static void BuildFloatingMenu(
            IXREditorSceneBackend backend,
            ExplodedObjectController explodedController,
            XRModeController modeController,
            PartLabelManager labelManager,
            Transform wristAnchor)
        {
            var menuGo = new GameObject("InsightView_FloatingMenu");
            if (wristAnchor == null)
                menuGo.transform.position = new Vector3(-0.35f, 1.15f, 0.55f);

            var canvas = menuGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            menuGo.AddComponent<GraphicRaycaster>();

            var rect = canvas.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(280f, 240f);
            rect.localScale = Vector3.one * 0.0008f;

            var panelBg = menuGo.AddComponent<Image>();
            panelBg.color = new Color(0.08f, 0.1f, 0.14f, 0.92f);

            var layout = menuGo.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.spacing = 8f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var topRow = CreateHorizontalRow(menuGo.transform, "TopButtonsRow", 38f, 8f);
            var (modeBtn, modeTxt) = CreateMenuButton(topRow.transform, "ModeButton", "Mode: MR", new Color(0.16f, 0.42f, 0.72f, 1f), 18f);
            var (labelsBtn, labelsTxt) = CreateMenuButton(topRow.transform, "LabelsButton", "Labels: ON", new Color(0.2f, 0.52f, 0.44f, 1f), 18f);

            var percentTxt = CreateMenuLabel(menuGo.transform, "ExplodePercentLabel", "Explode: 0%", 18f, 24f);
            var explodeSlider = CreateMenuSlider(menuGo.transform, "ExplodeSlider", 32f);

            var stepperRow = CreateHorizontalRow(menuGo.transform, "StageStepperRow", 38f, 6f);
            var (prevBtn, _) = CreateMenuButton(stepperRow.transform, "PrevStageButton", "< Prev", new Color(0.24f, 0.28f, 0.36f, 1f), 17f);
            var stageTxt = CreateMenuLabel(stepperRow.transform, "StageLabel", "Stage 0/1", 17f, 38f);
            var (nextBtn, _) = CreateMenuButton(stepperRow.transform, "NextStageButton", "Next >", new Color(0.24f, 0.28f, 0.36f, 1f), 17f);

            var (resetBtn, _) = CreateMenuButton(menuGo.transform, "ResetButton", "Reset Baseline", new Color(0.45f, 0.26f, 0.24f, 1f), 18f, 36f);

            var menu = menuGo.AddComponent<InsightViewFloatingMenu>();
            menu.Configure(
                modeController,
                labelManager,
                wristAnchor,
                modeBtn,
                modeTxt,
                labelsBtn,
                labelsTxt,
                explodedController,
                explodeSlider,
                percentTxt,
                stepperRow,
                prevBtn,
                nextBtn,
                stageTxt,
                resetBtn);

            backend.MakeCanvasInteractable(menuGo);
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
