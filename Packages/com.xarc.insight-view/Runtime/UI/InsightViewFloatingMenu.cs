using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Xarc.InsightView
{
    /// <summary>
    /// Ergonomic dual-mode floating/wrist menu with full controller/hand UI action parity
    /// (VR/MR, Labels, Explode, Implode, Progress Slider, Stage Stepper, Turntable, Section Cut,
    /// Reset, Pin/Wrist toggle, and expandable interactive BOM Parts Drawer).
    /// </summary>
    public class InsightViewFloatingMenu : MonoBehaviour
    {
        [Serializable]
        public struct FloatingMenuBindings
        {
            public XRModeController modeController;
            public PartLabelManager labelManager;
            public ExplodedObjectController explodedController;
            public AssemblyManipulationController manipulationController;
            public SectionCutController sectionCutController;
            public PartHighlightHandler highlightHandler;
            public SOPAudioFeedbackController audioController;
            public MonoBehaviour manipulationAdapterBehaviour;
            public MonoBehaviour interactionEventsBehaviour;

            public Transform followAnchor;
            public GameObject menuBodyRoot;
            public GameObject menuDragBar;
            public bool startPinned;
            public bool enablePalmUpAutoShow;

            public Button pinToggleButton;
            public TextMeshProUGUI pinButtonText;
            public Button modeToggleButton;
            public TextMeshProUGUI modeButtonText;
            public Button labelsToggleButton;
            public TextMeshProUGUI labelsButtonText;
            public Button explodeButton;
            public Button implodeButton;
            public Button resetButton;

            public Slider explodeSlider;
            public TextMeshProUGUI explodePercentText;
            public GameObject stageStepperRow;
            public Button prevStageButton;
            public Button nextStageButton;
            public TextMeshProUGUI stageLabelText;

            public Button turntableToggleButton;
            public TextMeshProUGUI turntableButtonText;
            public Button sectionCutToggleButton;
            public TextMeshProUGUI sectionCutButtonText;
            public Button bomToggleButton;
            public TextMeshProUGUI bomButtonText;

            public GameObject bomDrawerRoot;
            public Transform bomListContainer;
            public TextMeshProUGUI sopFooterTitleText;
            public TextMeshProUGUI sopFooterBodyText;
        }

        private class BomRowEntry
        {
            public Transform Part;
            public ExplodedPartConfig Config;
            public Image Background;
            public TextMeshProUGUI Label;
            public Button Button;
        }

        [Header("References")]
        [SerializeField] private XRModeController modeController;
        [SerializeField] private PartLabelManager labelManager;
        [SerializeField] private ExplodedObjectController explodedController;
        [SerializeField] private AssemblyManipulationController manipulationController;
        [SerializeField] private SectionCutController sectionCutController;
        [SerializeField] private PartHighlightHandler highlightHandler;
        [SerializeField] private SOPAudioFeedbackController audioController;
        [SerializeField] private MonoBehaviour manipulationAdapterBehaviour;
        [SerializeField] private MonoBehaviour interactionEventsBehaviour;

        [Header("Placement & Pinning")]
        [SerializeField] private Transform followAnchor;
        [SerializeField] private GameObject menuBodyRoot;
        [SerializeField] private GameObject menuDragBar;
        [SerializeField] private Vector3 anchorLocalOffset = new(0.06f, 0.08f, 0.02f);
        [SerializeField] private bool billboardToCamera = true;
        [SerializeField] private bool isPinned;
        [SerializeField] private bool enablePalmUpAutoShow;

        [Header("Core UI Controls")]
        [SerializeField] private Button pinToggleButton;
        [SerializeField] private TextMeshProUGUI pinButtonText;
        [SerializeField] private Button modeToggleButton;
        [SerializeField] private TextMeshProUGUI modeButtonText;
        [SerializeField] private Button labelsToggleButton;
        [SerializeField] private TextMeshProUGUI labelsButtonText;
        [SerializeField] private Button explodeButton;
        [SerializeField] private Button implodeButton;
        [SerializeField] private Button resetButton;

        [Header("Explode & SOP Controls")]
        [SerializeField] private Slider explodeSlider;
        [SerializeField] private TextMeshProUGUI explodePercentText;
        [SerializeField] private GameObject stageStepperRow;
        [SerializeField] private Button prevStageButton;
        [SerializeField] private Button nextStageButton;
        [SerializeField] private TextMeshProUGUI stageLabelText;

        [Header("Inspection Tools & BOM Drawer")]
        [SerializeField] private Button turntableToggleButton;
        [SerializeField] private TextMeshProUGUI turntableButtonText;
        [SerializeField] private Button sectionCutToggleButton;
        [SerializeField] private TextMeshProUGUI sectionCutButtonText;
        [SerializeField] private Button bomToggleButton;
        [SerializeField] private TextMeshProUGUI bomButtonText;
        [SerializeField] private GameObject bomDrawerRoot;
        [SerializeField] private Transform bomListContainer;
        [SerializeField] private TextMeshProUGUI sopFooterTitleText;
        [SerializeField] private TextMeshProUGUI sopFooterBodyText;

        private readonly List<BomRowEntry> bomRows = new();
        private IAssemblyManipulationAdapter manipulationAdapter;
        private IPartInteractionEvents interactionEvents;
        private Transform selectedBomPart;
        private bool isBomOpen;

        private static readonly Color BomRowIdleColor = new(0.16f, 0.2f, 0.27f, 1f);
        private static readonly Color BomRowSelectedColor = new(0.16f, 0.44f, 0.78f, 1f);

        public bool IsPinned => isPinned;
        public bool IsBomOpen => isBomOpen;
        public Transform SelectedBomPart => selectedBomPart;
        public GameObject MenuDragBar => menuDragBar;

        public event Action<bool> OnPinnedChanged;

        public void Configure(
            XRModeController xrModeController,
            PartLabelManager partLabelManager,
            Transform anchor,
            Button modeButton,
            TextMeshProUGUI modeLabel,
            Button labelsButton,
            TextMeshProUGUI labelsLabel,
            ExplodedObjectController targetController = null,
            Slider progressSlider = null,
            TextMeshProUGUI progressPercentLabel = null,
            GameObject stepperRow = null,
            Button prevButton = null,
            Button nextButton = null,
            TextMeshProUGUI stageLabel = null,
            Button resetActionButton = null)
        {
            modeController = xrModeController;
            labelManager = partLabelManager;
            explodedController = targetController;
            followAnchor = anchor;
            modeToggleButton = modeButton;
            modeButtonText = modeLabel;
            labelsToggleButton = labelsButton;
            labelsButtonText = labelsLabel;
            explodeSlider = progressSlider;
            explodePercentText = progressPercentLabel;
            stageStepperRow = stepperRow;
            prevStageButton = prevButton;
            nextStageButton = nextButton;
            stageLabelText = stageLabel;
            resetButton = resetActionButton;
        }

        public void ConfigureExtended(FloatingMenuBindings b)
        {
            modeController = b.modeController;
            labelManager = b.labelManager;
            explodedController = b.explodedController;
            manipulationController = b.manipulationController;
            sectionCutController = b.sectionCutController;
            highlightHandler = b.highlightHandler;
            audioController = b.audioController;
            manipulationAdapterBehaviour = b.manipulationAdapterBehaviour;
            interactionEventsBehaviour = b.interactionEventsBehaviour;

            followAnchor = b.followAnchor;
            menuBodyRoot = b.menuBodyRoot;
            menuDragBar = b.menuDragBar;
            isPinned = b.startPinned || b.followAnchor == null;
            enablePalmUpAutoShow = b.enablePalmUpAutoShow;

            pinToggleButton = b.pinToggleButton;
            pinButtonText = b.pinButtonText;
            modeToggleButton = b.modeToggleButton;
            modeButtonText = b.modeButtonText;
            labelsToggleButton = b.labelsToggleButton;
            labelsButtonText = b.labelsButtonText;
            explodeButton = b.explodeButton;
            implodeButton = b.implodeButton;
            resetButton = b.resetButton;

            explodeSlider = b.explodeSlider;
            explodePercentText = b.explodePercentText;
            stageStepperRow = b.stageStepperRow;
            prevStageButton = b.prevStageButton;
            nextStageButton = b.nextStageButton;
            stageLabelText = b.stageLabelText;

            turntableToggleButton = b.turntableToggleButton;
            turntableButtonText = b.turntableButtonText;
            sectionCutToggleButton = b.sectionCutToggleButton;
            sectionCutButtonText = b.sectionCutButtonText;
            bomToggleButton = b.bomToggleButton;
            bomButtonText = b.bomButtonText;

            bomDrawerRoot = b.bomDrawerRoot;
            bomListContainer = b.bomListContainer;
            sopFooterTitleText = b.sopFooterTitleText;
            sopFooterBodyText = b.sopFooterBodyText;
        }

        private void Awake()
        {
            ResolveAdapters();
        }

        private void ResolveAdapters()
        {
            manipulationAdapter = (manipulationAdapterBehaviour as IAssemblyManipulationAdapter)
                                  ?? (explodedController != null ? explodedController.GetComponent<IAssemblyManipulationAdapter>() : null);
            interactionEvents = (interactionEventsBehaviour as IPartInteractionEvents)
                                ?? (explodedController != null ? explodedController.GetComponent<IPartInteractionEvents>() : null);
        }

        private void OnEnable()
        {
            ResolveAdapters();

            if (pinToggleButton != null) pinToggleButton.onClick.AddListener(HandlePinToggleClicked);
            if (modeToggleButton != null) modeToggleButton.onClick.AddListener(HandleModeToggleClicked);
            if (labelsToggleButton != null) labelsToggleButton.onClick.AddListener(HandleLabelsToggleClicked);
            if (explodeButton != null) explodeButton.onClick.AddListener(HandleExplodeClicked);
            if (implodeButton != null) implodeButton.onClick.AddListener(HandleImplodeClicked);
            if (explodeSlider != null) explodeSlider.onValueChanged.AddListener(HandleSliderValueChanged);
            if (prevStageButton != null) prevStageButton.onClick.AddListener(HandlePrevStageClicked);
            if (nextStageButton != null) nextStageButton.onClick.AddListener(HandleNextStageClicked);
            if (resetButton != null) resetButton.onClick.AddListener(HandleResetClicked);
            if (turntableToggleButton != null) turntableToggleButton.onClick.AddListener(HandleTurntableToggleClicked);
            if (sectionCutToggleButton != null) sectionCutToggleButton.onClick.AddListener(HandleSectionCutToggleClicked);
            if (bomToggleButton != null) bomToggleButton.onClick.AddListener(HandleBomToggleClicked);

            if (modeController != null) modeController.OnModeChanged += HandleModeChanged;
            if (labelManager != null) labelManager.OnLabelsVisibilityChanged += HandleLabelsVisibilityChanged;
            if (manipulationController != null) manipulationController.OnTurntableLockChanged += HandleTurntableLockChanged;
            if (sectionCutController != null) sectionCutController.OnSectionCutChanged += HandleSectionCutChanged;
            if (interactionEvents != null) interactionEvents.OnPartInteraction += HandlePartInteraction;

            if (explodedController != null)
            {
                explodedController.OnExplodeProgressChanged += HandleExplodeProgressChanged;
                explodedController.OnExplodedStateChanged += HandleExplodedStateChanged;
                explodedController.OnPartSnapped += HandlePartSnapped;
            }
        }

        private void Start()
        {
            if (followAnchor == null)
                isPinned = true;

            BuildBomRows();
            ApplyPinState(placeInFrontIfDetached: false);
            if (bomDrawerRoot != null)
                bomDrawerRoot.SetActive(isBomOpen);

            RefreshUI();
        }

        private void OnDisable()
        {
            if (pinToggleButton != null) pinToggleButton.onClick.RemoveListener(HandlePinToggleClicked);
            if (modeToggleButton != null) modeToggleButton.onClick.RemoveListener(HandleModeToggleClicked);
            if (labelsToggleButton != null) labelsToggleButton.onClick.RemoveListener(HandleLabelsToggleClicked);
            if (explodeButton != null) explodeButton.onClick.RemoveListener(HandleExplodeClicked);
            if (implodeButton != null) implodeButton.onClick.RemoveListener(HandleImplodeClicked);
            if (explodeSlider != null) explodeSlider.onValueChanged.RemoveListener(HandleSliderValueChanged);
            if (prevStageButton != null) prevStageButton.onClick.RemoveListener(HandlePrevStageClicked);
            if (nextStageButton != null) nextStageButton.onClick.RemoveListener(HandleNextStageClicked);
            if (resetButton != null) resetButton.onClick.RemoveListener(HandleResetClicked);
            if (turntableToggleButton != null) turntableToggleButton.onClick.RemoveListener(HandleTurntableToggleClicked);
            if (sectionCutToggleButton != null) sectionCutToggleButton.onClick.RemoveListener(HandleSectionCutToggleClicked);
            if (bomToggleButton != null) bomToggleButton.onClick.RemoveListener(HandleBomToggleClicked);

            if (modeController != null) modeController.OnModeChanged -= HandleModeChanged;
            if (labelManager != null) labelManager.OnLabelsVisibilityChanged -= HandleLabelsVisibilityChanged;
            if (manipulationController != null) manipulationController.OnTurntableLockChanged -= HandleTurntableLockChanged;
            if (sectionCutController != null) sectionCutController.OnSectionCutChanged -= HandleSectionCutChanged;
            if (interactionEvents != null) interactionEvents.OnPartInteraction -= HandlePartInteraction;

            if (explodedController != null)
            {
                explodedController.OnExplodeProgressChanged -= HandleExplodeProgressChanged;
                explodedController.OnExplodedStateChanged -= HandleExplodedStateChanged;
                explodedController.OnPartSnapped -= HandlePartSnapped;
            }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;

            if (!isPinned && followAnchor != null)
            {
                transform.position = followAnchor.TransformPoint(anchorLocalOffset);

                if (billboardToCamera && cam != null)
                {
                    var toCam = transform.position - cam.transform.position;
                    if (toCam.sqrMagnitude > 0.0001f)
                        transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }

                if (enablePalmUpAutoShow && menuBodyRoot != null)
                {
                    var show = cam == null || Vector3.Dot(followAnchor.up, (cam.transform.position - followAnchor.position).normalized) > 0.15f;
                    if (menuBodyRoot.activeSelf != show)
                        menuBodyRoot.SetActive(show);
                }
            }
            else if (menuBodyRoot != null && !menuBodyRoot.activeSelf)
            {
                // Pinned menus never auto-hide on wrist orientation.
                menuBodyRoot.SetActive(true);
            }
        }

        public void SetPinned(bool pinned)
        {
            var targetPin = followAnchor == null || pinned;
            if (isPinned == targetPin) return;
            isPinned = targetPin;
            ApplyPinState(placeInFrontIfDetached: isPinned);
            RefreshUI();
            OnPinnedChanged?.Invoke(isPinned);
        }

        public void TogglePin() => SetPinned(!isPinned);

        public void SetBomOpen(bool open)
        {
            isBomOpen = open;
            if (bomDrawerRoot != null)
                bomDrawerRoot.SetActive(isBomOpen);
            RefreshUI();
        }

        public void ToggleBomDrawer() => SetBomOpen(!isBomOpen);

        public void SelectBomPart(Transform part, bool triggerAudio)
        {
            selectedBomPart = part;
            RefreshBomRowVisuals();
            UpdateSopFooter(part);

            if (triggerAudio && part != null)
            {
                highlightHandler?.PulsePart(part);
                audioController?.PlayPartFeedback(part);
            }
        }

        private void ApplyPinState(bool placeInFrontIfDetached)
        {
            if (placeInFrontIfDetached && isPinned)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    var flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                    if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
                    transform.position = cam.transform.position + flatForward * 0.55f + Vector3.down * 0.08f;
                    transform.rotation = Quaternion.LookRotation((transform.position - cam.transform.position).normalized, Vector3.up);
                }
            }

            if (menuDragBar != null)
            {
                menuDragBar.SetActive(isPinned);
                manipulationAdapter?.SetGrabbableEnabled(menuDragBar, isPinned);
            }

            if (isPinned && menuBodyRoot != null && !menuBodyRoot.activeSelf)
                menuBodyRoot.SetActive(true);
        }

        private void BuildBomRows()
        {
            bomRows.Clear();
            if (bomListContainer == null || explodedController == null) return;

            for (var i = bomListContainer.childCount - 1; i >= 0; i--)
                Destroy(bomListContainer.GetChild(i).gameObject);

            var configs = explodedController.PartConfigs;
            if (configs == null) return;

            for (var i = 0; i < configs.Count; i++)
            {
                var cfg = configs[i];
                if (cfg == null || cfg.partTransform == null) continue;

                var rowGo = new GameObject($"BomRow_{cfg.partTransform.name}");
                rowGo.transform.SetParent(bomListContainer, false);

                var bg = rowGo.AddComponent<Image>();
                bg.color = BomRowIdleColor;

                var le = rowGo.AddComponent<LayoutElement>();
                le.preferredHeight = 28f;
                le.minHeight = 28f;

                var btn = rowGo.AddComponent<Button>();
                btn.targetGraphic = bg;

                var textGo = new GameObject("Text");
                textGo.transform.SetParent(rowGo.transform, false);
                var label = textGo.AddComponent<TextMeshProUGUI>();
                label.fontSize = 14f;
                label.color = Color.white;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                var rect = label.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(8f, 2f);
                rect.offsetMax = new Vector2(-8f, -2f);

                var capturedPart = cfg.partTransform;
                btn.onClick.AddListener(() => SelectBomPart(capturedPart, triggerAudio: true));

                bomRows.Add(new BomRowEntry
                {
                    Part = capturedPart,
                    Config = cfg,
                    Background = bg,
                    Label = label,
                    Button = btn
                });
            }

            RefreshBomRowVisuals();
            UpdateSopFooter(selectedBomPart);
        }

        private void RefreshBomRowVisuals()
        {
            for (var i = 0; i < bomRows.Count; i++)
            {
                var row = bomRows[i];
                if (row.Background == null || row.Label == null || row.Config == null || row.Part == null)
                    continue;

                var title = string.IsNullOrWhiteSpace(row.Config.displayName) ? row.Part.name : row.Config.displayName.Trim();
                var stagePrefix = $"[S{Mathf.Max(1, row.Config.stage)}] ";
                var cautionTag = row.Config.cautionLevel != PartCautionLevel.None || !string.IsNullOrWhiteSpace(row.Config.cautionText)
                    ? " [!]"
                    : string.Empty;
                var snappedTag = explodedController != null && explodedController.IsExploded && !explodedController.IsPartCurrentlyExploded(row.Part) && row.Config.direction != PartExplosionDirection.Stay
                    ? " [OK]"
                    : string.Empty;

                row.Label.text = $"{stagePrefix}{title}{cautionTag}{snappedTag}";
                row.Background.color = row.Part == selectedBomPart ? BomRowSelectedColor : BomRowIdleColor;
            }
        }

        private void UpdateSopFooter(Transform part)
        {
            if (sopFooterTitleText == null && sopFooterBodyText == null) return;

            if (part == null || explodedController == null || !explodedController.TryGetPartConfig(part, out var cfg) || cfg == null)
            {
                if (sopFooterTitleText != null) sopFooterTitleText.text = "Select a part to inspect SOP notes";
                if (sopFooterBodyText != null) sopFooterBodyText.text = string.Empty;
                return;
            }

            var title = string.IsNullOrWhiteSpace(cfg.displayName) ? part.name : cfg.displayName.Trim();
            if (sopFooterTitleText != null)
            {
                sopFooterTitleText.text = string.IsNullOrWhiteSpace(cfg.cautionText)
                    ? title
                    : $"{title}  [{cfg.cautionText.Trim()}]";
            }

            if (sopFooterBodyText != null)
            {
                sopFooterBodyText.text = string.IsNullOrWhiteSpace(cfg.description)
                    ? $"Stage {Mathf.Max(1, cfg.stage)} • Direction: {cfg.direction}"
                    : cfg.description.Trim();
            }
        }

        private void HandlePinToggleClicked() => TogglePin();
        private void HandleModeToggleClicked() => modeController?.ToggleMode();
        private void HandleLabelsToggleClicked() => labelManager?.ToggleLabels();
        private void HandleExplodeClicked() => explodedController?.Explode();
        private void HandleImplodeClicked() => explodedController?.Implode();
        private void HandleSliderValueChanged(float value) => explodedController?.SetExplodeProgress(value);
        private void HandlePrevStageClicked() => explodedController?.StepBack();
        private void HandleNextStageClicked() => explodedController?.StepForward();
        private void HandleTurntableToggleClicked() => manipulationController?.ToggleTurntableLock();
        private void HandleSectionCutToggleClicked() => sectionCutController?.ToggleSectionCut();
        private void HandleBomToggleClicked() => ToggleBomDrawer();

        private void HandleResetClicked()
        {
            explodedController?.RestoreBaselineTransforms();
            sectionCutController?.ResetPlanePose();
        }

        private void HandlePartInteraction(GameObject target, PartInteractionEventType eventType)
        {
            if (target == null) return;
            if (eventType == PartInteractionEventType.HoverEnter || eventType == PartInteractionEventType.GrabStart)
            {
                if (explodedController != null && explodedController.TryGetPartConfig(target.transform, out _))
                    SelectBomPart(target.transform, triggerAudio: false);
            }
        }

        private void HandleModeChanged(ActiveXRMode _) => RefreshUI();
        private void HandleLabelsVisibilityChanged(bool _) => RefreshUI();
        private void HandleTurntableLockChanged(bool _) => RefreshUI();
        private void HandleSectionCutChanged(bool _) => RefreshUI();
        private void HandlePartSnapped(Transform _) => RefreshBomRowVisuals();

        private void HandleExplodeProgressChanged(float _progress, int _stageIndex, int _stageCount)
        {
            RefreshUI();
            RefreshBomRowVisuals();
        }

        private void HandleExplodedStateChanged(bool _)
        {
            RefreshUI();
            RefreshBomRowVisuals();
        }

        public void RefreshUI()
        {
            if (pinToggleButton != null)
            {
                var canUnpin = followAnchor != null;
                pinToggleButton.gameObject.SetActive(canUnpin);
                if (canUnpin && pinButtonText != null)
                    pinButtonText.text = isPinned ? "Pin: World" : "Pin: Wrist";
            }

            if (modeToggleButton != null)
            {
                var showModeButton = modeController != null && modeController.CanToggleMode;
                modeToggleButton.gameObject.SetActive(showModeButton);

                if (showModeButton && modeButtonText != null)
                    modeButtonText.text = modeController.CurrentMode == ActiveXRMode.MR ? "Mode: MR" : "Mode: VR";
            }

            if (labelsToggleButton != null && labelsButtonText != null)
            {
                var visible = labelManager == null || labelManager.LabelsVisible;
                labelsButtonText.text = visible ? "Labels: ON" : "Labels: OFF";
            }

            if (turntableToggleButton != null)
            {
                turntableToggleButton.gameObject.SetActive(manipulationController != null);
                if (manipulationController != null && turntableButtonText != null)
                    turntableButtonText.text = manipulationController.TurntableLocked ? "Turntable: ON" : "Turntable: Free";
            }

            if (sectionCutToggleButton != null)
            {
                sectionCutToggleButton.gameObject.SetActive(sectionCutController != null);
                if (sectionCutController != null && sectionCutButtonText != null)
                    sectionCutButtonText.text = sectionCutController.IsSectionActive ? "Section: ON" : "Section: OFF";
            }

            if (bomToggleButton != null)
            {
                var hasBom = bomDrawerRoot != null && bomRows.Count > 0;
                bomToggleButton.gameObject.SetActive(hasBom);
                if (hasBom && bomButtonText != null)
                    bomButtonText.text = isBomOpen ? "Hide Parts" : $"Parts ({bomRows.Count})";
            }

            var progress = explodedController != null ? explodedController.ExplodeProgress : 0f;
            if (explodeSlider != null)
            {
                explodeSlider.minValue = 0f;
                explodeSlider.maxValue = 1f;
                explodeSlider.SetValueWithoutNotify(progress);
            }

            if (explodePercentText != null)
                explodePercentText.text = $"Explode: {Mathf.RoundToInt(progress * 100f)}%";

            var stageCount = explodedController != null ? explodedController.StageCount : 0;
            var currentStage = explodedController != null ? explodedController.CurrentStageIndex : 0;
            var showStages = explodedController != null && stageCount > 1;

            if (stageStepperRow != null)
                stageStepperRow.SetActive(showStages);
            else
            {
                if (prevStageButton != null) prevStageButton.gameObject.SetActive(showStages);
                if (nextStageButton != null) nextStageButton.gameObject.SetActive(showStages);
                if (stageLabelText != null) stageLabelText.gameObject.SetActive(showStages);
            }

            if (showStages)
            {
                if (stageLabelText != null)
                    stageLabelText.text = $"Stage {currentStage}/{stageCount}";

                if (prevStageButton != null)
                    prevStageButton.interactable = progress > 0.001f;

                if (nextStageButton != null)
                    nextStageButton.interactable = progress < 0.999f;
            }
        }
    }
}
