using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// 4-step UI Toolkit Setup Wizard that configures and builds a complete Insight View VR/MR scene.
    /// </summary>
    public class InsightViewSetupWindow : EditorWindow
    {
        private const string UxmlPath = "Packages/com.xarc.insight-view/Editor/SetupWizard/InsightViewSetupWindow.uxml";
        private const string UssPath = "Packages/com.xarc.insight-view/Editor/SetupWizard/InsightViewSetupWindow.uss";

        [SerializeField] private InsightViewWizardData data = new();
        [SerializeField] private int currentPage;

        private VisualElement[] pages;
        private VisualElement[] stepPills;
        private VisualElement partsTableBody;
        private VisualElement scanSummaryBox;
        private VisualElement backendWarningBox;
        private VisualElement tmpWarningBox;
        private VisualElement readinessCard;
        private VisualElement readinessList;
        private VisualElement explodeGestureSlot;
        private VisualElement implodeGestureSlot;
        private VisualElement restoreGestureSlot;
        private VisualElement gestureConflictBox;
        private VisualElement gestureAdvisoryBox;
        private VisualElement presetNoticeBox;
        private VisualElement easeSlot;
        private TextField sceneNameField;
        private EnumField experienceModeField;
        private Toggle studioVrToggle;
        private FloatField spacingField;
        private FloatField durationField;
        private Toggle showLabelsToggle;
        private Toggle attachPartScriptsToggle;
        private Toggle highlightToggle;
        private Toggle ghostSlotsToggle;
        private Toggle snapBackToggle;
        private FloatField snapDistanceField;
        private Toggle outwardLabelsToggle;
        private Toggle adaptiveLabelsToggle;
        private Toggle audioFeedbackToggle;
        private Toggle ttsFallbackToggle;
        private Toggle palmUpMenuToggle;
        private Toggle bomDrawerToggle;
        private Toggle turntableDefaultToggle;
        private Toggle pinchZoomToggle;
        private FloatField minZoomField;
        private FloatField maxZoomField;
        private Toggle sectionCutToggle;

        // Page 3 tools & preview
        private InsightViewModelPreview modelPreview;
        private string partSearchQuery = string.Empty;
        private PartFilterMode partFilterMode = PartFilterMode.All;
        private ScannedPartEntry focusedPartEntry;
        private Label selectionCountLabel;
        private Label selectedPartSopTitle;
        private TextField sopDescField;
        private EnumField sopCautionLevelField;
        private TextField sopCautionTextField;
        private ObjectField sopAudioField;
        private Toggle sopTtsToggle;
        private Toggle sopGroupedToggle;
        private FloatField smallPartThresholdField;

        private enum PartFilterMode
        {
            All,
            MeshesOnly,
            FastenersSmall,
            MovingOnly
        }
        private Label scanSummaryLabel;
        private Label modeHintLabel;
        private Label statusLabel;
        private Label gestureConflictLabel;
        private Label gestureAdvisoryLabel;
        private Label presetNoticeLabel;
        private Button backButton;
        private Button nextButton;
        private Button createSceneButton;
        private Button initializeEngineButton;
        private PopupField<Ease> easePopup;

        public static void ShowWindow()
        {
            var window = GetWindow<InsightViewSetupWindow>();
            window.titleContent = new GUIContent("Insight View Setup");
            window.minSize = new Vector2(860f, 620f);
            window.Show();
        }

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();

            var visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            if (visualTree == null)
            {
                root.Add(new Label($"Missing UXML asset at {UxmlPath}"));
                return;
            }

            visualTree.CloneTree(root);

            var stylesheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(UssPath);
            if (stylesheet != null)
                root.styleSheets.Add(stylesheet);

            BindElements(root);
            SetupPage1(root);
            SetupPage2(root);
            SetupPage3(root);
            SetupPage4(root);
            SetupFooter(root);

            if (data.scannedParts != null && data.scannedParts.Count > 0)
                RebuildPartsTable();

            RefreshStepUI();
        }

        private void OnDisable()
        {
            modelPreview?.Dispose();
            modelPreview = null;
        }

        private void OnDestroy()
        {
            modelPreview?.Dispose();
            modelPreview = null;
        }

        private void BindElements(VisualElement root)
        {
            pages = new[]
            {
                root.Q<VisualElement>("page-0"),
                root.Q<VisualElement>("page-1"),
                root.Q<VisualElement>("page-2"),
                root.Q<VisualElement>("page-3")
            };

            stepPills = new[]
            {
                root.Q<VisualElement>("step-pill-0"),
                root.Q<VisualElement>("step-pill-1"),
                root.Q<VisualElement>("step-pill-2"),
                root.Q<VisualElement>("step-pill-3")
            };

            partsTableBody = root.Q<VisualElement>("parts-table-body");
            scanSummaryBox = root.Q<VisualElement>("scan-summary-box");
            backendWarningBox = root.Q<VisualElement>("backend-warning-box");
            tmpWarningBox = root.Q<VisualElement>("tmp-warning-box");
            readinessCard = root.Q<VisualElement>("readiness-card");
            readinessList = root.Q<VisualElement>("readiness-list");
            explodeGestureSlot = root.Q<VisualElement>("explode-gesture-slot");
            implodeGestureSlot = root.Q<VisualElement>("implode-gesture-slot");
            restoreGestureSlot = root.Q<VisualElement>("restore-gesture-slot");
            gestureConflictBox = root.Q<VisualElement>("gesture-conflict-box");
            gestureAdvisoryBox = root.Q<VisualElement>("gesture-advisory-box");
            presetNoticeBox = root.Q<VisualElement>("preset-notice-box");
            easeSlot = root.Q<VisualElement>("ease-dropdown-slot");

            scanSummaryLabel = root.Q<Label>("scan-summary-label");
            modeHintLabel = root.Q<Label>("mode-hint-label");
            statusLabel = root.Q<Label>("status-label");
            gestureConflictLabel = root.Q<Label>("gesture-conflict-label");
            gestureAdvisoryLabel = root.Q<Label>("gesture-advisory-label");
            presetNoticeLabel = root.Q<Label>("preset-notice-label");

            backButton = root.Q<Button>("back-btn");
            nextButton = root.Q<Button>("next-btn");
            createSceneButton = root.Q<Button>("create-scene-btn");
            initializeEngineButton = root.Q<Button>("initialize-engine-btn");
        }

        private void SetupPage1(VisualElement root)
        {
            sceneNameField = root.Q<TextField>("scene-name-field");
            sceneNameField.value = data.sceneName;
            sceneNameField.RegisterValueChangedCallback(evt =>
            {
                data.sceneName = evt.newValue;
                RefreshNavigationState();
            });

            experienceModeField = root.Q<EnumField>("experience-mode-field");
            experienceModeField.Init(data.experienceMode);
            experienceModeField.RegisterValueChangedCallback(evt =>
            {
                data.experienceMode = (ExperienceMode)evt.newValue;
                UpdateModeHintAndStudioVisibility();
                RefreshReadinessChecklist();
            });

            studioVrToggle = root.Q<Toggle>("studio-vr-toggle");
            studioVrToggle.value = data.includeStudioVREnvironment;
            studioVrToggle.RegisterValueChangedCallback(evt => data.includeStudioVREnvironment = evt.newValue);
            UpdateModeHintAndStudioVisibility();

            var frameworkSlot = root.Q<VisualElement>("vr-framework-slot");
            var backends = InsightViewEditorBackends.GetAll();
            if (backends.Count > 0)
            {
                var ids = backends.Select(b => b.Id).ToList();
                var labelsById = backends.ToDictionary(b => b.Id, b => b.DisplayName);
                var initialId = ids.Contains(data.vrFrameworkId) ? data.vrFrameworkId : ids[0];
                data.vrFrameworkId = initialId;

                var frameworkPopup = new PopupField<string>(
                    "VR Framework",
                    ids,
                    initialId,
                    id => labelsById.TryGetValue(id, out var display) ? display : id,
                    id => labelsById.TryGetValue(id, out var display) ? display : id);
                frameworkPopup.RegisterValueChangedCallback(evt =>
                {
                    data.vrFrameworkId = evt.newValue;
                    RebuildGestureDropdowns();
                    RefreshReadinessChecklist();
                });
                frameworkSlot.Add(frameworkPopup);
                backendWarningBox.AddToClassList("hidden");
            }
            else
            {
                var noneLabel = new Label("VR Framework: None installed");
                noneLabel.style.marginBottom = 8f;
                frameworkSlot.Add(noneLabel);
                backendWarningBox.RemoveFromClassList("hidden");
            }

            var buildToggle = root.Q<Toggle>("add-build-settings-toggle");
            buildToggle.value = data.addToBuildSettings;
            buildToggle.RegisterValueChangedCallback(evt => data.addToBuildSettings = evt.newValue);

            root.Q<Button>("import-tmp-btn").clicked += () =>
            {
                TMP_PackageUtilities.ImportProjectResourcesMenu();
                RefreshPrerequisiteWarnings();
            };

            root.Q<Button>("recheck-readiness-btn").clicked += RefreshReadinessChecklist;

            RefreshPrerequisiteWarnings();
            RefreshReadinessChecklist();
        }

        private void SetupPage2(VisualElement root)
        {
            var modelField = root.Q<ObjectField>("model-asset-field");
            modelField.objectType = typeof(GameObject);
            modelField.allowSceneObjects = false;
            modelField.value = data.modelAsset;
            modelField.RegisterValueChangedCallback(evt =>
            {
                data.modelAsset = evt.newValue as GameObject;
                data.isEngineInitialized = false;
                data.scannedParts.Clear();
                UpdateScanSummary();
                RefreshNavigationState();
            });

            initializeEngineButton.clicked += HandleInitializeEngine;
            UpdateScanSummary();
        }

        private void SetupPage3(VisualElement root)
        {
            modelPreview ??= new InsightViewModelPreview();
            if (data.modelAsset != null)
                modelPreview.SetModel(data.modelAsset);

            var previewBox = root.Q<VisualElement>("model-preview-container");
            previewBox.Clear();
            var imguiPreview = new IMGUIContainer(() =>
            {
                var r = previewBox.contentRect;
                if (r.width > 8f && r.height > 8f)
                    modelPreview.DrawPreview(new Rect(0f, 0f, r.width, r.height));
            });
            imguiPreview.style.flexGrow = 1;
            previewBox.Add(imguiPreview);

            selectionCountLabel = root.Q<Label>("selection-count-label");
            selectedPartSopTitle = root.Q<Label>("selected-part-sop-title");
            sopDescField = root.Q<TextField>("sop-desc-field");
            sopCautionLevelField = root.Q<EnumField>("sop-caution-level-field");
            sopCautionTextField = root.Q<TextField>("sop-caution-text-field");
            sopAudioField = root.Q<ObjectField>("sop-audio-field");
            sopTtsToggle = root.Q<Toggle>("sop-tts-toggle");
            sopGroupedToggle = root.Q<Toggle>("sop-grouped-toggle");

            sopCautionLevelField.Init(PartCautionLevel.None);
            sopAudioField.objectType = typeof(AudioClip);
            sopAudioField.allowSceneObjects = false;

            sopDescField.RegisterValueChangedCallback(evt =>
            {
                if (focusedPartEntry != null) focusedPartEntry.description = evt.newValue;
            });
            sopCautionLevelField.RegisterValueChangedCallback(evt =>
            {
                if (focusedPartEntry != null) focusedPartEntry.cautionLevel = (PartCautionLevel)evt.newValue;
            });
            sopCautionTextField.RegisterValueChangedCallback(evt =>
            {
                if (focusedPartEntry != null) focusedPartEntry.cautionText = evt.newValue;
            });
            sopAudioField.RegisterValueChangedCallback(evt =>
            {
                if (focusedPartEntry != null) focusedPartEntry.audioClip = evt.newValue as AudioClip;
            });
            sopTtsToggle.RegisterValueChangedCallback(evt =>
            {
                if (focusedPartEntry != null) focusedPartEntry.useTtsFallback = evt.newValue;
            });
            sopGroupedToggle.RegisterValueChangedCallback(evt =>
            {
                if (focusedPartEntry != null && !focusedPartEntry.isRoot)
                {
                    focusedPartEntry.isGroupedDetail = evt.newValue;
                    if (focusedPartEntry.isGroupedDetail)
                        focusedPartEntry.direction = PartExplosionDirection.Stay;
                    RebuildPartsTable();
                }
            });

            var searchField = root.Q<TextField>("part-search-field");
            searchField.value = partSearchQuery;
            searchField.RegisterValueChangedCallback(evt =>
            {
                partSearchQuery = evt.newValue ?? string.Empty;
                RebuildPartsTable();
            });

            var filterSlot = root.Q<VisualElement>("part-filter-mode-slot");
            filterSlot.Clear();
            var filterPopup = new EnumField(partFilterMode);
            filterPopup.RegisterValueChangedCallback(evt =>
            {
                partFilterMode = (PartFilterMode)evt.newValue;
                RebuildPartsTable();
            });
            filterSlot.Add(filterPopup);

            smallPartThresholdField = root.Q<FloatField>("small-part-threshold-field");
            smallPartThresholdField.value = data.smallPartThresholdRatio;
            smallPartThresholdField.RegisterValueChangedCallback(evt =>
            {
                var clamped = Mathf.Clamp(evt.newValue, 0.005f, 0.45f);
                data.smallPartThresholdRatio = clamped;
                if (!Mathf.Approximately(clamped, evt.newValue))
                    smallPartThresholdField.SetValueWithoutNotify(clamped);
            });

            var bulkDirSlot = root.Q<VisualElement>("bulk-dir-slot");
            bulkDirSlot.Clear();
            var bulkDirField = new EnumField(PartExplosionDirection.Up);
            bulkDirSlot.Add(bulkDirField);

            var bulkStageField = root.Q<IntegerField>("bulk-stage-field");
            bulkStageField.value = 1;

            root.Q<Button>("auto-assign-dir-btn").clicked += () =>
            {
                var assigned = InsightViewAutoClassifier.AutoAssignDirections(data.modelAsset, data.scannedParts);
                RebuildPartsTable();
                RefreshPreviewSelection();
                statusLabel.text = $"Auto-assigned explosion directions for {assigned} part(s).";
            };

            root.Q<Button>("auto-group-small-btn").clicked += () =>
            {
                var grouped = InsightViewAutoClassifier.AutoGroupSmallParts(data.scannedParts, data.smallPartThresholdRatio);
                RebuildPartsTable();
                RefreshPreviewSelection();
                statusLabel.text = $"Auto-grouped {grouped} small/fastener part(s).";
            };

            root.Q<Button>("fill-display-names-btn").clicked += () =>
            {
                for (var i = 0; i < data.scannedParts.Count; i++)
                {
                    var entry = data.scannedParts[i];
                    if (!entry.isGroupedDetail && string.IsNullOrWhiteSpace(entry.displayName))
                        entry.displayName = entry.editedName;
                }
                RebuildPartsTable();
            };

            root.Q<Button>("clear-display-names-btn").clicked += () =>
            {
                for (var i = 0; i < data.scannedParts.Count; i++)
                {
                    if (!data.scannedParts[i].isRoot)
                        data.scannedParts[i].displayName = string.Empty;
                }
                RebuildPartsTable();
            };

            root.Q<Button>("select-all-visible-btn").clicked += () =>
            {
                foreach (var entry in GetFilteredScannedParts())
                {
                    if (!entry.isRoot)
                        entry.isSelected = true;
                }
                RebuildPartsTable();
            };

            root.Q<Button>("clear-selection-btn").clicked += () =>
            {
                for (var i = 0; i < data.scannedParts.Count; i++)
                    data.scannedParts[i].isSelected = false;
                RebuildPartsTable();
            };

            root.Q<Button>("bulk-apply-dir-btn").clicked += () =>
            {
                var targetDir = (PartExplosionDirection)bulkDirField.value;
                for (var i = 0; i < data.scannedParts.Count; i++)
                {
                    var e = data.scannedParts[i];
                    if (e.isSelected && !e.isRoot && !e.isGroupedDetail)
                        e.direction = targetDir;
                }
                RebuildPartsTable();
                RefreshPreviewSelection();
            };

            root.Q<Button>("bulk-apply-stage-btn").clicked += () =>
            {
                var targetStage = Mathf.Max(1, bulkStageField.value);
                for (var i = 0; i < data.scannedParts.Count; i++)
                {
                    var e = data.scannedParts[i];
                    if (e.isSelected && !e.isRoot)
                        e.stage = targetStage;
                }
                RebuildPartsTable();
            };

            root.Q<Button>("bulk-toggle-grouped-btn").clicked += () =>
            {
                for (var i = 0; i < data.scannedParts.Count; i++)
                {
                    var e = data.scannedParts[i];
                    if (e.isSelected && !e.isRoot)
                    {
                        e.isGroupedDetail = !e.isGroupedDetail;
                        if (e.isGroupedDetail) e.direction = PartExplosionDirection.Stay;
                    }
                }
                RebuildPartsTable();
            };

            SyncSopDetailInspector();
        }

        private void SetupPage4(VisualElement root)
        {
            spacingField = root.Q<FloatField>("spacing-field");
            spacingField.value = data.spacingMultiplier;
            spacingField.RegisterValueChangedCallback(evt => data.spacingMultiplier = Mathf.Max(0f, evt.newValue));

            var allEases = Enum.GetValues(typeof(Ease))
                .Cast<Ease>()
                .Where(e => e != Ease.INTERNAL_Zero && e != Ease.INTERNAL_Custom)
                .ToList();

            easePopup = new PopupField<Ease>("Animation Type (DOTween)", allEases, data.easeType);
            easePopup.RegisterValueChangedCallback(evt => data.easeType = evt.newValue);
            easeSlot.Add(easePopup);

            durationField = root.Q<FloatField>("duration-field");
            durationField.value = data.animationDuration;
            durationField.RegisterValueChangedCallback(evt => data.animationDuration = Mathf.Max(0.05f, evt.newValue));

            showLabelsToggle = root.Q<Toggle>("show-labels-toggle");
            showLabelsToggle.value = data.showLabelsAtStart;
            showLabelsToggle.RegisterValueChangedCallback(evt => data.showLabelsAtStart = evt.newValue);

            outwardLabelsToggle = root.Q<Toggle>("outward-labels-toggle");
            outwardLabelsToggle.value = data.useOutwardLabels;
            outwardLabelsToggle.RegisterValueChangedCallback(evt => data.useOutwardLabels = evt.newValue);

            adaptiveLabelsToggle = root.Q<Toggle>("adaptive-labels-toggle");
            adaptiveLabelsToggle.value = data.enableDistanceAdaptiveLabels;
            adaptiveLabelsToggle.RegisterValueChangedCallback(evt => data.enableDistanceAdaptiveLabels = evt.newValue);

            attachPartScriptsToggle = root.Q<Toggle>("attach-part-scripts-toggle");
            attachPartScriptsToggle.value = data.attachPerPartScripts;
            attachPartScriptsToggle.RegisterValueChangedCallback(evt => data.attachPerPartScripts = evt.newValue);

            highlightToggle = root.Q<Toggle>("highlight-toggle");
            highlightToggle.value = data.enablePartHighlighting;
            highlightToggle.RegisterValueChangedCallback(evt => data.enablePartHighlighting = evt.newValue);

            ghostSlotsToggle = root.Q<Toggle>("ghost-slots-toggle");
            ghostSlotsToggle.value = data.enableGhostSlots;
            ghostSlotsToggle.RegisterValueChangedCallback(evt => data.enableGhostSlots = evt.newValue);

            snapBackToggle = root.Q<Toggle>("snap-back-toggle");
            snapBackToggle.value = data.enableSnapBack;

            snapDistanceField = root.Q<FloatField>("snap-distance-field");
            snapDistanceField.value = data.snapDistanceThreshold;
            snapDistanceField.SetEnabled(data.enableSnapBack);
            snapDistanceField.RegisterValueChangedCallback(evt =>
            {
                var clamped = Mathf.Max(0.02f, evt.newValue);
                data.snapDistanceThreshold = clamped;
                if (!Mathf.Approximately(clamped, evt.newValue))
                    snapDistanceField.SetValueWithoutNotify(clamped);
            });

            snapBackToggle.RegisterValueChangedCallback(evt =>
            {
                data.enableSnapBack = evt.newValue;
                snapDistanceField.SetEnabled(evt.newValue);
            });

            audioFeedbackToggle = root.Q<Toggle>("audio-feedback-toggle");
            audioFeedbackToggle.value = data.enableAudioFeedback;
            audioFeedbackToggle.RegisterValueChangedCallback(evt => data.enableAudioFeedback = evt.newValue);

            ttsFallbackToggle = root.Q<Toggle>("tts-fallback-toggle");
            ttsFallbackToggle.value = data.enableTtsFallback;
            ttsFallbackToggle.RegisterValueChangedCallback(evt => data.enableTtsFallback = evt.newValue);

            palmUpMenuToggle = root.Q<Toggle>("palm-up-menu-toggle");
            palmUpMenuToggle.value = data.enablePalmUpMenuAutoHide;
            palmUpMenuToggle.RegisterValueChangedCallback(evt => data.enablePalmUpMenuAutoHide = evt.newValue);

            bomDrawerToggle = root.Q<Toggle>("bom-drawer-toggle");
            bomDrawerToggle.value = data.enableBomDrawer;
            bomDrawerToggle.RegisterValueChangedCallback(evt => data.enableBomDrawer = evt.newValue);

            turntableDefaultToggle = root.Q<Toggle>("turntable-default-toggle");
            turntableDefaultToggle.value = data.enableTurntableByDefault;
            turntableDefaultToggle.RegisterValueChangedCallback(evt => data.enableTurntableByDefault = evt.newValue);

            pinchZoomToggle = root.Q<Toggle>("pinch-zoom-toggle");
            pinchZoomToggle.value = data.enableTwoHandPinchZoom;

            minZoomField = root.Q<FloatField>("min-zoom-field");
            minZoomField.value = data.minZoomScale;
            minZoomField.SetEnabled(data.enableTwoHandPinchZoom);
            minZoomField.RegisterValueChangedCallback(evt =>
            {
                var clamped = Mathf.Clamp(evt.newValue, 0.1f, 1f);
                data.minZoomScale = clamped;
                if (!Mathf.Approximately(clamped, evt.newValue))
                    minZoomField.SetValueWithoutNotify(clamped);
            });

            maxZoomField = root.Q<FloatField>("max-zoom-field");
            maxZoomField.value = data.maxZoomScale;
            maxZoomField.SetEnabled(data.enableTwoHandPinchZoom);
            maxZoomField.RegisterValueChangedCallback(evt =>
            {
                var clamped = Mathf.Clamp(evt.newValue, 1f, 8f);
                data.maxZoomScale = clamped;
                if (!Mathf.Approximately(clamped, evt.newValue))
                    maxZoomField.SetValueWithoutNotify(clamped);
            });

            pinchZoomToggle.RegisterValueChangedCallback(evt =>
            {
                data.enableTwoHandPinchZoom = evt.newValue;
                minZoomField.SetEnabled(evt.newValue);
                maxZoomField.SetEnabled(evt.newValue);
            });

            sectionCutToggle = root.Q<Toggle>("section-cut-toggle");
            sectionCutToggle.value = data.enableSectionCutTool;
            sectionCutToggle.RegisterValueChangedCallback(evt => data.enableSectionCutTool = evt.newValue);

            root.Q<Button>("load-preset-btn").clicked += HandleLoadPreset;
            root.Q<Button>("save-preset-btn").clicked += HandleSavePreset;
            root.Q<Button>("reset-gestures-btn").clicked += HandleResetDefaultGestures;

            RebuildGestureDropdowns();
        }

        private void RebuildGestureDropdowns()
        {
            explodeGestureSlot.Clear();
            implodeGestureSlot.Clear();
            restoreGestureSlot.Clear();

            var backend = InsightViewEditorBackends.Get(data.vrFrameworkId);
            if (backend == null)
            {
                explodeGestureSlot.Add(new Label("Install an XR framework backend to configure gesture bindings."));
                RefreshGestureValidation();
                return;
            }

            var options = backend.GetGestureOptions().ToList();
            if (options.Count == 0)
            {
                RefreshGestureValidation();
                return;
            }

            if (!options.Contains(data.explodeGesture)) data.explodeGesture = backend.DefaultExplodeGesture;
            if (!options.Contains(data.implodeGesture)) data.implodeGesture = backend.DefaultImplodeGesture;
            if (!options.Contains(data.restoreBaselineGesture)) data.restoreBaselineGesture = backend.DefaultRestoreGesture;

            var explodePopup = new PopupField<string>("Explode Gesture", options, data.explodeGesture);
            explodePopup.RegisterValueChangedCallback(evt =>
            {
                data.explodeGesture = evt.newValue;
                RefreshGestureValidation();
                RefreshNavigationState();
            });
            explodeGestureSlot.Add(explodePopup);

            var implodePopup = new PopupField<string>("Implode Gesture", options, data.implodeGesture);
            implodePopup.RegisterValueChangedCallback(evt =>
            {
                data.implodeGesture = evt.newValue;
                RefreshGestureValidation();
                RefreshNavigationState();
            });
            implodeGestureSlot.Add(implodePopup);

            var restorePopup = new PopupField<string>("Restore Baseline Gesture", options, data.restoreBaselineGesture);
            restorePopup.RegisterValueChangedCallback(evt =>
            {
                data.restoreBaselineGesture = evt.newValue;
                RefreshGestureValidation();
                RefreshNavigationState();
            });
            restoreGestureSlot.Add(restorePopup);

            RefreshGestureValidation();
        }

        private void RefreshReadinessChecklist()
        {
            if (readinessList == null || readinessCard == null) return;
            readinessList.Clear();

            var backend = InsightViewEditorBackends.Get(data.vrFrameworkId);
            if (backend == null)
            {
                readinessCard.AddToClassList("hidden");
                return;
            }

            readinessCard.RemoveFromClassList("hidden");
            var checks = backend.GetReadinessChecks(data.experienceMode);
            if (checks == null) return;

            for (var i = 0; i < checks.Count; i++)
            {
                var item = checks[i];
                var row = new VisualElement();
                row.AddToClassList("readiness-row");

                var left = new VisualElement();
                left.AddToClassList("readiness-left");

                var badgeText = item.Status switch
                {
                    ReadinessStatus.Pass => "PASS",
                    ReadinessStatus.Fail => "FAIL",
                    _ => "CHECK"
                };
                var badgeClass = item.Status switch
                {
                    ReadinessStatus.Pass => "readiness-badge--pass",
                    ReadinessStatus.Fail => "readiness-badge--fail",
                    _ => "readiness-badge--warn"
                };

                var badge = new Label(badgeText);
                badge.AddToClassList("readiness-badge");
                badge.AddToClassList(badgeClass);

                var textCol = new VisualElement();
                textCol.AddToClassList("readiness-text-col");
                var titleLabel = new Label(item.Label);
                titleLabel.AddToClassList("readiness-title");
                var detailLabel = new Label(item.Detail);
                detailLabel.AddToClassList("readiness-detail");

                textCol.Add(titleLabel);
                textCol.Add(detailLabel);
                left.Add(badge);
                left.Add(textCol);
                row.Add(left);

                if (item.FixAction != null && !string.IsNullOrEmpty(item.FixLabel))
                {
                    var action = item.FixAction;
                    var fixBtn = new Button(() =>
                    {
                        action();
                        RefreshReadinessChecklist();
                    })
                    {
                        text = item.FixLabel
                    };
                    fixBtn.AddToClassList("compact-btn");
                    row.Add(fixBtn);
                }

                readinessList.Add(row);
            }
        }

        private void HandleLoadPreset()
        {
            var absPath = EditorUtility.OpenFilePanelWithFilters(
                "Load Insight View Preset",
                "Assets",
                new[] { "Insight View Preset", "asset" });
            if (string.IsNullOrEmpty(absPath))
                return;

            var normalizedDataPath = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            var normalizedSelected = Path.GetFullPath(absPath).Replace('\\', '/');
            if (!normalizedSelected.StartsWith(normalizedDataPath, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Insight View", "Please select a preset inside this project's Assets folder.", "OK");
                return;
            }

            var relativeAssetPath = "Assets" + normalizedSelected.Substring(normalizedDataPath.Length);
            var preset = AssetDatabase.LoadAssetAtPath<InsightViewPreset>(relativeAssetPath);
            if (preset == null)
            {
                EditorUtility.DisplayDialog("Insight View", "Selected asset is not a valid InsightViewPreset.", "OK");
                return;
            }

            ApplyPreset(preset, relativeAssetPath);
        }

        public void ApplyPreset(InsightViewPreset preset, string sourceLabel = null)
        {
            if (preset == null) return;

            preset.ApplyTo(data);

            var backend = InsightViewEditorBackends.Get(data.vrFrameworkId);
            var remapped = new List<string>();
            if (backend != null)
            {
                var options = backend.GetGestureOptions();
                if (!options.Contains(data.explodeGesture))
                {
                    data.explodeGesture = backend.DefaultExplodeGesture;
                    remapped.Add("Explode");
                }
                if (!options.Contains(data.implodeGesture))
                {
                    data.implodeGesture = backend.DefaultImplodeGesture;
                    remapped.Add("Implode");
                }
                if (!options.Contains(data.restoreBaselineGesture))
                {
                    data.restoreBaselineGesture = backend.DefaultRestoreGesture;
                    remapped.Add("Restore Baseline");
                }
            }

            SyncFieldsFromData();

            var labelText = string.IsNullOrEmpty(sourceLabel)
                ? $"Loaded preset \"{preset.name}\"."
                : $"Loaded preset \"{sourceLabel}\".";
            if (remapped.Count > 0)
                labelText += $" Remapped unsupported gesture(s) ({string.Join(", ", remapped)}) to backend defaults.";

            presetNoticeLabel.text = labelText;
            presetNoticeBox.RemoveFromClassList("hidden");
        }

        private void HandleSavePreset()
        {
            var savePath = EditorUtility.SaveFilePanelInProject(
                "Save Insight View Preset",
                "InsightViewPreset",
                "asset",
                "Choose where to save the Insight View configuration preset.");
            if (string.IsNullOrEmpty(savePath))
                return;

            var preset = CreateInstance<InsightViewPreset>();
            preset.CopyFrom(data);
            AssetDatabase.CreateAsset(preset, savePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            presetNoticeLabel.text = $"Saved preset to \"{savePath}\".";
            presetNoticeBox.RemoveFromClassList("hidden");
        }

        private void HandleResetDefaultGestures()
        {
            var backend = InsightViewEditorBackends.Get(data.vrFrameworkId);
            if (backend == null) return;

            data.explodeGesture = backend.DefaultExplodeGesture;
            data.implodeGesture = backend.DefaultImplodeGesture;
            data.restoreBaselineGesture = backend.DefaultRestoreGesture;
            RebuildGestureDropdowns();
            RefreshNavigationState();
        }

        private void SyncFieldsFromData()
        {
            if (experienceModeField != null) experienceModeField.SetValueWithoutNotify(data.experienceMode);
            if (studioVrToggle != null) studioVrToggle.SetValueWithoutNotify(data.includeStudioVREnvironment);
            if (spacingField != null) spacingField.SetValueWithoutNotify(data.spacingMultiplier);
            if (easePopup != null) easePopup.SetValueWithoutNotify(data.easeType);
            if (durationField != null) durationField.SetValueWithoutNotify(data.animationDuration);
            if (showLabelsToggle != null) showLabelsToggle.SetValueWithoutNotify(data.showLabelsAtStart);
            if (outwardLabelsToggle != null) outwardLabelsToggle.SetValueWithoutNotify(data.useOutwardLabels);
            if (adaptiveLabelsToggle != null) adaptiveLabelsToggle.SetValueWithoutNotify(data.enableDistanceAdaptiveLabels);
            if (attachPartScriptsToggle != null) attachPartScriptsToggle.SetValueWithoutNotify(data.attachPerPartScripts);
            if (highlightToggle != null) highlightToggle.SetValueWithoutNotify(data.enablePartHighlighting);
            if (ghostSlotsToggle != null) ghostSlotsToggle.SetValueWithoutNotify(data.enableGhostSlots);
            if (snapBackToggle != null) snapBackToggle.SetValueWithoutNotify(data.enableSnapBack);
            if (snapDistanceField != null)
            {
                snapDistanceField.SetValueWithoutNotify(data.snapDistanceThreshold);
                snapDistanceField.SetEnabled(data.enableSnapBack);
            }
            if (audioFeedbackToggle != null) audioFeedbackToggle.SetValueWithoutNotify(data.enableAudioFeedback);
            if (ttsFallbackToggle != null) ttsFallbackToggle.SetValueWithoutNotify(data.enableTtsFallback);
            if (palmUpMenuToggle != null) palmUpMenuToggle.SetValueWithoutNotify(data.enablePalmUpMenuAutoHide);
            if (bomDrawerToggle != null) bomDrawerToggle.SetValueWithoutNotify(data.enableBomDrawer);
            if (turntableDefaultToggle != null) turntableDefaultToggle.SetValueWithoutNotify(data.enableTurntableByDefault);
            if (pinchZoomToggle != null) pinchZoomToggle.SetValueWithoutNotify(data.enableTwoHandPinchZoom);
            if (minZoomField != null)
            {
                minZoomField.SetValueWithoutNotify(data.minZoomScale);
                minZoomField.SetEnabled(data.enableTwoHandPinchZoom);
            }
            if (maxZoomField != null)
            {
                maxZoomField.SetValueWithoutNotify(data.maxZoomScale);
                maxZoomField.SetEnabled(data.enableTwoHandPinchZoom);
            }
            if (sectionCutToggle != null) sectionCutToggle.SetValueWithoutNotify(data.enableSectionCutTool);
            if (smallPartThresholdField != null) smallPartThresholdField.SetValueWithoutNotify(data.smallPartThresholdRatio);

            UpdateModeHintAndStudioVisibility();
            RefreshReadinessChecklist();
            RebuildGestureDropdowns();
            RefreshNavigationState();
        }

        private static bool IsUnboundGesture(string gesture)
        {
            return string.IsNullOrWhiteSpace(gesture)
                   || string.Equals(gesture, "NoGesture", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(gesture, "None", StringComparison.OrdinalIgnoreCase);
        }

        public bool HasGestureConflict(out string conflictMessage)
        {
            var bindings = new (string action, string gesture)[]
            {
                ("Explode", data.explodeGesture),
                ("Implode", data.implodeGesture),
                ("Restore Baseline", data.restoreBaselineGesture)
            };

            var byGesture = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < bindings.Length; i++)
            {
                var (action, gesture) = bindings[i];
                if (IsUnboundGesture(gesture)) continue;

                if (!byGesture.TryGetValue(gesture, out var actions))
                {
                    actions = new List<string>();
                    byGesture[gesture] = actions;
                }
                actions.Add(action);
            }

            var conflicts = new List<string>();
            foreach (var kvp in byGesture)
            {
                if (kvp.Value.Count > 1)
                    conflicts.Add($"{string.Join(" & ", kvp.Value)} both use \"{kvp.Key}\"");
            }

            if (conflicts.Count > 0)
            {
                conflictMessage = $"Gesture conflict: {string.Join("; ", conflicts)}. Assign distinct gestures before creating the scene.";
                return true;
            }

            conflictMessage = string.Empty;
            return false;
        }

        private void RefreshGestureValidation()
        {
            if (gestureConflictBox == null || gestureAdvisoryBox == null) return;

            var hasConflict = HasGestureConflict(out var conflictMessage);
            gestureConflictBox.EnableInClassList("hidden", !hasConflict);
            if (hasConflict)
                gestureConflictLabel.text = conflictMessage;

            var unbound = new List<string>();
            if (IsUnboundGesture(data.explodeGesture)) unbound.Add("Explode");
            if (IsUnboundGesture(data.implodeGesture)) unbound.Add("Implode");

            var showAdvisory = unbound.Count > 0;
            gestureAdvisoryBox.EnableInClassList("hidden", !showAdvisory);
            if (showAdvisory)
                gestureAdvisoryLabel.text = $"Advisory: {string.Join(" and ", unbound)} set to NoGesture (can still be triggered via Editor shortcuts or script).";
        }

        private void SetupFooter(VisualElement root)
        {
            backButton.clicked += () => GoToPage(currentPage - 1);
            nextButton.clicked += () => GoToPage(currentPage + 1);
            createSceneButton.clicked += HandleCreateScene;
        }

        private void HandleInitializeEngine()
        {
            if (data.modelAsset == null)
            {
                EditorUtility.DisplayDialog("Insight View", "Please assign a 3D Model (Prefab or FBX) first.", "OK");
                return;
            }

            data.scannedParts = InsightViewModelScanner.ScanModel(data.modelAsset);
            data.isEngineInitialized = data.scannedParts.Count > 0;
            focusedPartEntry = data.scannedParts.Count > 0 ? data.scannedParts[0] : null;
            modelPreview?.SetModel(data.modelAsset);
            RebuildPartsTable();
            RefreshPreviewSelection();
            UpdateScanSummary();
            RefreshNavigationState();
        }

        private List<ScannedPartEntry> GetFilteredScannedParts()
        {
            var filtered = new List<ScannedPartEntry>();
            if (data.scannedParts == null) return filtered;

            var query = partSearchQuery?.Trim() ?? string.Empty;
            for (var i = 0; i < data.scannedParts.Count; i++)
            {
                var entry = data.scannedParts[i];
                if (entry == null) continue;

                var matchesFilter = partFilterMode switch
                {
                    PartFilterMode.MeshesOnly => entry.isRoot || entry.hasRenderer,
                    PartFilterMode.FastenersSmall => entry.isGroupedDetail || (entry.hasRenderer && entry.boundsDiagonalRatio > 0f && entry.boundsDiagonalRatio <= data.smallPartThresholdRatio),
                    PartFilterMode.MovingOnly => !entry.isRoot && !entry.isGroupedDetail && entry.direction != PartExplosionDirection.Stay,
                    _ => true
                };

                if (!matchesFilter) continue;

                if (!string.IsNullOrEmpty(query))
                {
                    var matchOrig = !string.IsNullOrEmpty(entry.originalName) && entry.originalName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    var matchEdit = !string.IsNullOrEmpty(entry.editedName) && entry.editedName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    var matchDisp = !string.IsNullOrEmpty(entry.displayName) && entry.displayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                    var matchStage = entry.stage.ToString() == query;
                    if (!matchOrig && !matchEdit && !matchDisp && !matchStage)
                        continue;
                }

                filtered.Add(entry);
            }

            return filtered;
        }

        private void FocusPartEntry(ScannedPartEntry entry)
        {
            focusedPartEntry = entry;
            SyncSopDetailInspector();
            RefreshPreviewSelection();

            for (var i = 0; i < partsTableBody.childCount; i++)
            {
                var row = partsTableBody[i];
                row.EnableInClassList("table-row--selected", ReferenceEquals(row.userData, entry));
            }
        }

        private void RefreshPreviewSelection()
        {
            if (modelPreview == null) return;
            if (data.modelAsset != null)
                modelPreview.SetModel(data.modelAsset);

            if (focusedPartEntry != null)
                modelPreview.SetSelection(focusedPartEntry.relativePath, focusedPartEntry.direction);
            else
                modelPreview.SetSelection(string.Empty, PartExplosionDirection.Stay);
        }

        private void SyncSopDetailInspector()
        {
            if (selectedPartSopTitle == null || sopDescField == null) return;

            var hasTarget = focusedPartEntry != null && !focusedPartEntry.isRoot;
            selectedPartSopTitle.text = focusedPartEntry == null
                ? "Click a part row to inspect & edit SOP notes"
                : (focusedPartEntry.isRoot ? $"[Root] {focusedPartEntry.editedName} (no per-part SOP)" : $"SOP Notes: {focusedPartEntry.editedName}");

            sopDescField.SetEnabled(hasTarget);
            sopCautionLevelField.SetEnabled(hasTarget);
            sopCautionTextField.SetEnabled(hasTarget);
            sopAudioField.SetEnabled(hasTarget);
            sopTtsToggle.SetEnabled(hasTarget);
            sopGroupedToggle.SetEnabled(hasTarget);

            if (focusedPartEntry == null) return;

            sopDescField.SetValueWithoutNotify(focusedPartEntry.description ?? string.Empty);
            sopCautionLevelField.SetValueWithoutNotify(focusedPartEntry.cautionLevel);
            sopCautionTextField.SetValueWithoutNotify(focusedPartEntry.cautionText ?? string.Empty);
            sopAudioField.SetValueWithoutNotify(focusedPartEntry.audioClip);
            sopTtsToggle.SetValueWithoutNotify(focusedPartEntry.useTtsFallback);
            sopGroupedToggle.SetValueWithoutNotify(focusedPartEntry.isGroupedDetail);
        }

        private void RebuildPartsTable()
        {
            partsTableBody.Clear();

            var selectedCount = 0;
            for (var i = 0; i < data.scannedParts.Count; i++)
            {
                if (data.scannedParts[i].isSelected)
                    selectedCount++;
            }
            if (selectionCountLabel != null)
                selectionCountLabel.text = $"{selectedCount} selected";

            var visibleEntries = GetFilteredScannedParts();
            for (var i = 0; i < visibleEntries.Count; i++)
            {
                var entry = visibleEntries[i];
                var row = new VisualElement();
                row.userData = entry;
                row.AddToClassList("table-row");
                if (entry.isRoot)
                    row.AddToClassList("table-row--root");
                if (entry.isGroupedDetail)
                    row.AddToClassList("table-row--grouped");
                if (ReferenceEquals(entry, focusedPartEntry))
                    row.AddToClassList("table-row--selected");

                row.RegisterCallback<MouseDownEvent>(_ => FocusPartEntry(entry));

                var selToggle = new Toggle { value = entry.isSelected };
                selToggle.AddToClassList("col-sel");
                selToggle.SetEnabled(!entry.isRoot);
                selToggle.RegisterValueChangedCallback(evt =>
                {
                    entry.isSelected = evt.newValue;
                    var cnt = 0;
                    for (var k = 0; k < data.scannedParts.Count; k++)
                    {
                        if (data.scannedParts[k].isSelected) cnt++;
                    }
                    if (selectionCountLabel != null) selectionCountLabel.text = $"{cnt} selected";
                });

                var indent = new string(' ', entry.depth * 2);
                var badge = entry.isRoot ? "[Root] " : (entry.isGroupedDetail ? $"{indent}[Grp] " : $"{indent}↳ ");
                var origLabel = new Label($"{badge}{entry.originalName}");
                origLabel.AddToClassList("col-orig");
                origLabel.tooltip = string.IsNullOrEmpty(entry.relativePath) ? entry.originalName : entry.relativePath;

                var editField = new TextField { value = entry.editedName };
                editField.AddToClassList("col-edit");
                editField.RegisterValueChangedCallback(evt =>
                {
                    entry.editedName = evt.newValue;
                    if (ReferenceEquals(entry, focusedPartEntry))
                        SyncSopDetailInspector();
                });

                var displayField = new TextField { value = entry.displayName };
                displayField.AddToClassList("col-display");
                displayField.SetEnabled(!entry.isGroupedDetail);
                displayField.RegisterValueChangedCallback(evt => entry.displayName = evt.newValue);

                var dirField = new EnumField(entry.direction);
                dirField.AddToClassList("col-dir");
                dirField.SetEnabled(!entry.isRoot && !entry.isGroupedDetail);
                dirField.RegisterValueChangedCallback(evt =>
                {
                    entry.direction = (PartExplosionDirection)evt.newValue;
                    FocusPartEntry(entry);
                });

                var stageField = new IntegerField { value = Mathf.Max(1, entry.stage) };
                stageField.AddToClassList("col-stage");
                stageField.SetEnabled(!entry.isRoot && !entry.isGroupedDetail);
                stageField.RegisterValueChangedCallback(evt =>
                {
                    var clamped = Mathf.Max(1, evt.newValue);
                    entry.stage = clamped;
                    if (evt.newValue != clamped)
                        stageField.SetValueWithoutNotify(clamped);
                });

                row.Add(selToggle);
                row.Add(origLabel);
                row.Add(editField);
                row.Add(displayField);
                row.Add(dirField);
                row.Add(stageField);
                partsTableBody.Add(row);
            }
        }

        private void HandleCreateScene()
        {
            if (HasGestureConflict(out var conflictMessage))
            {
                EditorUtility.DisplayDialog("Insight View", conflictMessage, "OK");
                return;
            }

            try
            {
                var scenePath = InsightViewSceneBuilder.CreateScene(data);
                statusLabel.text = $"Created scene: {scenePath}";
                EditorUtility.DisplayDialog(
                    "Insight View",
                    $"Scene successfully created at:\n{scenePath}",
                    "OK");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Insight View Error", ex.Message, "OK");
            }
        }

        private void GoToPage(int targetPage)
        {
            currentPage = Mathf.Clamp(targetPage, 0, pages.Length - 1);
            if (currentPage == 2)
            {
                if (data.modelAsset != null)
                    modelPreview?.SetModel(data.modelAsset);
                if (partsTableBody.childCount == 0 && data.scannedParts.Count > 0)
                    RebuildPartsTable();
                RefreshPreviewSelection();
            }

            RefreshPrerequisiteWarnings();
            RefreshReadinessChecklist();
            RefreshGestureValidation();
            RefreshStepUI();
        }

        private void RefreshStepUI()
        {
            for (var i = 0; i < pages.Length; i++)
            {
                pages[i].EnableInClassList("hidden", i != currentPage);
                stepPills[i].EnableInClassList("step-pill--active", i == currentPage);
                stepPills[i].EnableInClassList("step-pill--done", i < currentPage);
            }

            RefreshNavigationState();
        }

        private void RefreshNavigationState()
        {
            statusLabel.text = $"Step {currentPage + 1} of {pages.Length}";
            backButton.SetEnabled(currentPage > 0);

            var hasBackend = InsightViewEditorBackends.Get(data.vrFrameworkId) != null;
            var hasConflict = HasGestureConflict(out _);
            var canAdvance = currentPage switch
            {
                0 => !string.IsNullOrWhiteSpace(data.sceneName),
                1 => data.modelAsset != null && data.isEngineInitialized,
                _ => true
            };

            initializeEngineButton?.SetEnabled(data.modelAsset != null);

            var isLastPage = currentPage == pages.Length - 1;
            nextButton.EnableInClassList("hidden", isLastPage);
            nextButton.SetEnabled(canAdvance);

            createSceneButton.EnableInClassList("hidden", !isLastPage);
            createSceneButton.SetEnabled(
                hasBackend
                && !hasConflict
                && data.modelAsset != null
                && data.isEngineInitialized
                && !string.IsNullOrWhiteSpace(data.sceneName));
        }

        private void RefreshPrerequisiteWarnings()
        {
            if (tmpWarningBox == null) return;
            var missingTmp = TMP_Settings.GetSettings() == null || TMP_Settings.defaultFontAsset == null;
            tmpWarningBox.EnableInClassList("hidden", !missingTmp);
        }

        private void UpdateScanSummary()
        {
            if (data.isEngineInitialized && data.scannedParts.Count > 0)
            {
                var childCount = data.scannedParts.Count - 1;
                scanSummaryLabel.text = $"Engine initialized: Root \"{data.modelAsset.name}\" + {childCount} child part(s) detected.";
                scanSummaryBox.RemoveFromClassList("hidden");
            }
            else
            {
                scanSummaryBox.AddToClassList("hidden");
            }
        }

        private void UpdateModeHintAndStudioVisibility()
        {
            if (studioVrToggle != null)
                studioVrToggle.EnableInClassList("hidden", data.experienceMode == ExperienceMode.MR);

            if (modeHintLabel == null) return;
            modeHintLabel.text = data.experienceMode switch
            {
                ExperienceMode.VR => "VR Mode: Passthrough is disabled and the Studio VR Environment is active.",
                ExperienceMode.MR => "MR Mode: Meta Passthrough Underlay is active with transparent camera background.",
                _ => "Both Mode: Starts in MR and adds a floating/wrist UI button to toggle VR ↔ MR during gameplay."
            };
        }
    }
}
