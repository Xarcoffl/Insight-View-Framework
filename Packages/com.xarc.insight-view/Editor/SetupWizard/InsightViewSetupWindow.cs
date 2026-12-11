using System;
using System.Collections.Generic;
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

        private InsightViewWizardData data = new();
        private int currentPage;

        private VisualElement[] pages;
        private VisualElement[] stepPills;
        private VisualElement partsTableBody;
        private VisualElement scanSummaryBox;
        private VisualElement backendWarningBox;
        private VisualElement tmpWarningBox;
        private VisualElement explodeGestureSlot;
        private VisualElement implodeGestureSlot;
        private VisualElement restoreGestureSlot;
        private Label scanSummaryLabel;
        private Label modeHintLabel;
        private Label statusLabel;
        private Button backButton;
        private Button nextButton;
        private Button createSceneButton;
        private Button initializeEngineButton;

        public static void ShowWindow()
        {
            var window = GetWindow<InsightViewSetupWindow>();
            window.titleContent = new GUIContent("Insight View Setup");
            window.minSize = new Vector2(820f, 560f);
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

            RefreshStepUI();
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
            explodeGestureSlot = root.Q<VisualElement>("explode-gesture-slot");
            implodeGestureSlot = root.Q<VisualElement>("implode-gesture-slot");
            restoreGestureSlot = root.Q<VisualElement>("restore-gesture-slot");
            scanSummaryLabel = root.Q<Label>("scan-summary-label");
            modeHintLabel = root.Q<Label>("mode-hint-label");
            statusLabel = root.Q<Label>("status-label");
            backButton = root.Q<Button>("back-btn");
            nextButton = root.Q<Button>("next-btn");
            createSceneButton = root.Q<Button>("create-scene-btn");
            initializeEngineButton = root.Q<Button>("initialize-engine-btn");
        }

        private void SetupPage1(VisualElement root)
        {
            var sceneNameField = root.Q<TextField>("scene-name-field");
            sceneNameField.value = data.sceneName;
            sceneNameField.RegisterValueChangedCallback(evt =>
            {
                data.sceneName = evt.newValue;
                RefreshNavigationState();
            });

            var modeField = root.Q<EnumField>("experience-mode-field");
            modeField.Init(data.experienceMode);
            modeField.RegisterValueChangedCallback(evt =>
            {
                data.experienceMode = (ExperienceMode)evt.newValue;
                UpdateModeHint();
            });
            UpdateModeHint();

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
            RefreshPrerequisiteWarnings();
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
            root.Q<Button>("fill-display-names-btn").clicked += () =>
            {
                for (var i = 0; i < data.scannedParts.Count; i++)
                {
                    var entry = data.scannedParts[i];
                    if (string.IsNullOrWhiteSpace(entry.displayName))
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
        }

        private void SetupPage4(VisualElement root)
        {
            var spacingField = root.Q<FloatField>("spacing-field");
            spacingField.value = data.spacingMultiplier;
            spacingField.RegisterValueChangedCallback(evt => data.spacingMultiplier = Mathf.Max(0f, evt.newValue));

            var easeSlot = root.Q<VisualElement>("ease-dropdown-slot");
            var allEases = Enum.GetValues(typeof(Ease))
                .Cast<Ease>()
                .Where(e => e != Ease.INTERNAL_Zero && e != Ease.INTERNAL_Custom)
                .ToList();

            var easePopup = new PopupField<Ease>("Animation Type (DOTween)", allEases, data.easeType);
            easePopup.RegisterValueChangedCallback(evt => data.easeType = evt.newValue);
            easeSlot.Add(easePopup);

            var durationField = root.Q<FloatField>("duration-field");
            durationField.value = data.animationDuration;
            durationField.RegisterValueChangedCallback(evt => data.animationDuration = Mathf.Max(0.05f, evt.newValue));

            var labelsToggle = root.Q<Toggle>("show-labels-toggle");
            labelsToggle.value = data.showLabelsAtStart;
            labelsToggle.RegisterValueChangedCallback(evt => data.showLabelsAtStart = evt.newValue);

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
                return;
            }

            var options = backend.GetGestureOptions().ToList();
            if (options.Count == 0) return;

            if (!options.Contains(data.explodeGesture)) data.explodeGesture = backend.DefaultExplodeGesture;
            if (!options.Contains(data.implodeGesture)) data.implodeGesture = backend.DefaultImplodeGesture;
            if (!options.Contains(data.restoreBaselineGesture)) data.restoreBaselineGesture = backend.DefaultRestoreGesture;

            var explodePopup = new PopupField<string>("Explode Gesture", options, data.explodeGesture);
            explodePopup.RegisterValueChangedCallback(evt => data.explodeGesture = evt.newValue);
            explodeGestureSlot.Add(explodePopup);

            var implodePopup = new PopupField<string>("Implode Gesture", options, data.implodeGesture);
            implodePopup.RegisterValueChangedCallback(evt => data.implodeGesture = evt.newValue);
            implodeGestureSlot.Add(implodePopup);

            var restorePopup = new PopupField<string>("Restore Baseline Gesture", options, data.restoreBaselineGesture);
            restorePopup.RegisterValueChangedCallback(evt => data.restoreBaselineGesture = evt.newValue);
            restoreGestureSlot.Add(restorePopup);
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
            RebuildPartsTable();
            UpdateScanSummary();
            RefreshNavigationState();
        }

        private void RebuildPartsTable()
        {
            partsTableBody.Clear();

            for (var i = 0; i < data.scannedParts.Count; i++)
            {
                var entry = data.scannedParts[i];
                var row = new VisualElement();
                row.AddToClassList("table-row");
                if (entry.isRoot)
                    row.AddToClassList("table-row--root");

                var indent = new string(' ', entry.depth * 3);
                var prefix = entry.isRoot ? "[Root] " : $"{indent}↳ ";
                var origLabel = new Label($"{prefix}{entry.originalName}");
                origLabel.AddToClassList("col-orig");
                origLabel.tooltip = string.IsNullOrEmpty(entry.relativePath) ? entry.originalName : entry.relativePath;

                var editField = new TextField { value = entry.editedName };
                editField.AddToClassList("col-edit");
                editField.RegisterValueChangedCallback(evt => entry.editedName = evt.newValue);

                var displayField = new TextField { value = entry.displayName };
                displayField.AddToClassList("col-display");
                displayField.RegisterValueChangedCallback(evt => entry.displayName = evt.newValue);

                var dirField = new EnumField(entry.direction);
                dirField.AddToClassList("col-dir");
                dirField.SetEnabled(!entry.isRoot);
                dirField.RegisterValueChangedCallback(evt => entry.direction = (PartExplosionDirection)evt.newValue);

                row.Add(origLabel);
                row.Add(editField);
                row.Add(displayField);
                row.Add(dirField);
                partsTableBody.Add(row);
            }
        }

        private void HandleCreateScene()
        {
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
            if (currentPage == 2 && partsTableBody.childCount == 0 && data.scannedParts.Count > 0)
                RebuildPartsTable();

            RefreshPrerequisiteWarnings();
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
            createSceneButton.SetEnabled(hasBackend && data.modelAsset != null && data.isEngineInitialized && !string.IsNullOrWhiteSpace(data.sceneName));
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

        private void UpdateModeHint()
        {
            if (modeHintLabel == null) return;
            modeHintLabel.text = data.experienceMode switch
            {
                ExperienceMode.VR => "VR Mode: Passthrough is disabled and standard Skybox/VR environment rendering is active.",
                ExperienceMode.MR => "MR Mode: Meta Passthrough Underlay is active with transparent camera background.",
                _ => "Both Mode: Starts in MR and adds a floating/wrist UI button to toggle VR ↔ MR during gameplay."
            };
        }
    }
}
