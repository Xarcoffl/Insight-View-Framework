using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Xarc.InsightView
{
    /// <summary>
    /// Ergonomic dual-mode floating/wrist menu with full controller/hand UI action parity
    /// (Pin/Wrist toggle, VR/MR, Labels, Explode, Implode, Reset, Progress Slider, Stage Stepper, and Turntable).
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
            public MonoBehaviour manipulationAdapterBehaviour;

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
        }

        [Header("References")]
        [SerializeField] private XRModeController modeController;
        [SerializeField] private PartLabelManager labelManager;
        [SerializeField] private ExplodedObjectController explodedController;
        [SerializeField] private AssemblyManipulationController manipulationController;
        [SerializeField] private MonoBehaviour manipulationAdapterBehaviour;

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

        [Header("Explode & Stage Controls")]
        [SerializeField] private Slider explodeSlider;
        [SerializeField] private TextMeshProUGUI explodePercentText;
        [SerializeField] private GameObject stageStepperRow;
        [SerializeField] private Button prevStageButton;
        [SerializeField] private Button nextStageButton;
        [SerializeField] private TextMeshProUGUI stageLabelText;
        [SerializeField] private Button turntableToggleButton;
        [SerializeField] private TextMeshProUGUI turntableButtonText;

        private IAssemblyManipulationAdapter manipulationAdapter;

        public bool IsPinned => isPinned;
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
            manipulationAdapterBehaviour = b.manipulationAdapterBehaviour;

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
        }

        private void Awake()
        {
            ResolveAdapters();
        }

        private void ResolveAdapters()
        {
            manipulationAdapter = (manipulationAdapterBehaviour as IAssemblyManipulationAdapter)
                                  ?? (explodedController != null ? explodedController.GetComponent<IAssemblyManipulationAdapter>() : null);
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

            if (modeController != null) modeController.OnModeChanged += HandleModeChanged;
            if (labelManager != null) labelManager.OnLabelsVisibilityChanged += HandleLabelsVisibilityChanged;
            if (manipulationController != null) manipulationController.OnTurntableLockChanged += HandleTurntableLockChanged;

            if (explodedController != null)
            {
                explodedController.OnExplodeProgressChanged += HandleExplodeProgressChanged;
                explodedController.OnExplodedStateChanged += HandleExplodedStateChanged;
            }
        }

        private void Start()
        {
            if (followAnchor == null)
                isPinned = true;

            ApplyPinState(placeInFrontIfDetached: false);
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

            if (modeController != null) modeController.OnModeChanged -= HandleModeChanged;
            if (labelManager != null) labelManager.OnLabelsVisibilityChanged -= HandleLabelsVisibilityChanged;
            if (manipulationController != null) manipulationController.OnTurntableLockChanged -= HandleTurntableLockChanged;

            if (explodedController != null)
            {
                explodedController.OnExplodeProgressChanged -= HandleExplodeProgressChanged;
                explodedController.OnExplodedStateChanged -= HandleExplodedStateChanged;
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

        private void HandlePinToggleClicked() => TogglePin();
        private void HandleModeToggleClicked() => modeController?.ToggleMode();
        private void HandleLabelsToggleClicked() => labelManager?.ToggleLabels();
        private void HandleExplodeClicked() => explodedController?.Explode();
        private void HandleImplodeClicked() => explodedController?.Implode();
        private void HandleSliderValueChanged(float value) => explodedController?.SetExplodeProgress(value);
        private void HandlePrevStageClicked() => explodedController?.StepBack();
        private void HandleNextStageClicked() => explodedController?.StepForward();
        private void HandleTurntableToggleClicked() => manipulationController?.ToggleTurntableLock();
        private void HandleResetClicked() => explodedController?.RestoreBaselineTransforms();

        private void HandleModeChanged(ActiveXRMode _) => RefreshUI();
        private void HandleLabelsVisibilityChanged(bool _) => RefreshUI();
        private void HandleTurntableLockChanged(bool _) => RefreshUI();
        private void HandleExplodeProgressChanged(float _progress, int _stageIndex, int _stageCount) => RefreshUI();
        private void HandleExplodedStateChanged(bool _) => RefreshUI();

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
