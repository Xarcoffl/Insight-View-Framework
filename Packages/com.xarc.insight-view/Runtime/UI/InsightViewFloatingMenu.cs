using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Xarc.InsightView
{
    /// <summary>
    /// Compact world-space floating/wrist menu providing VR/MR switching (when Both is enabled)
    /// and a Part Labels visibility toggle.
    /// </summary>
    public class InsightViewFloatingMenu : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private XRModeController modeController;
        [SerializeField] private PartLabelManager labelManager;
        [SerializeField] private ExplodedObjectController explodedController;
        [SerializeField] private Transform followAnchor;
        [SerializeField] private Vector3 anchorLocalOffset = new(0.06f, 0.08f, 0.02f);
        [SerializeField] private bool billboardToCamera = true;

        [Header("UI Controls")]
        [SerializeField] private Button modeToggleButton;
        [SerializeField] private TextMeshProUGUI modeButtonText;
        [SerializeField] private Button labelsToggleButton;
        [SerializeField] private TextMeshProUGUI labelsButtonText;

        [Header("Explode & SOP Controls")]
        [SerializeField] private Slider explodeSlider;
        [SerializeField] private TextMeshProUGUI explodePercentText;
        [SerializeField] private GameObject stageStepperRow;
        [SerializeField] private Button prevStageButton;
        [SerializeField] private Button nextStageButton;
        [SerializeField] private TextMeshProUGUI stageLabelText;
        [SerializeField] private Button resetButton;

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

        private void OnEnable()
        {
            if (modeToggleButton != null)
                modeToggleButton.onClick.AddListener(HandleModeToggleClicked);

            if (labelsToggleButton != null)
                labelsToggleButton.onClick.AddListener(HandleLabelsToggleClicked);

            if (explodeSlider != null)
                explodeSlider.onValueChanged.AddListener(HandleSliderValueChanged);

            if (prevStageButton != null)
                prevStageButton.onClick.AddListener(HandlePrevStageClicked);

            if (nextStageButton != null)
                nextStageButton.onClick.AddListener(HandleNextStageClicked);

            if (resetButton != null)
                resetButton.onClick.AddListener(HandleResetClicked);

            if (modeController != null)
                modeController.OnModeChanged += HandleModeChanged;

            if (labelManager != null)
                labelManager.OnLabelsVisibilityChanged += HandleLabelsVisibilityChanged;

            if (explodedController != null)
            {
                explodedController.OnExplodeProgressChanged += HandleExplodeProgressChanged;
                explodedController.OnExplodedStateChanged += HandleExplodedStateChanged;
            }
        }

        private void Start()
        {
            RefreshUI();
        }

        private void OnDisable()
        {
            if (modeToggleButton != null)
                modeToggleButton.onClick.RemoveListener(HandleModeToggleClicked);

            if (labelsToggleButton != null)
                labelsToggleButton.onClick.RemoveListener(HandleLabelsToggleClicked);

            if (explodeSlider != null)
                explodeSlider.onValueChanged.RemoveListener(HandleSliderValueChanged);

            if (prevStageButton != null)
                prevStageButton.onClick.RemoveListener(HandlePrevStageClicked);

            if (nextStageButton != null)
                nextStageButton.onClick.RemoveListener(HandleNextStageClicked);

            if (resetButton != null)
                resetButton.onClick.RemoveListener(HandleResetClicked);

            if (modeController != null)
                modeController.OnModeChanged -= HandleModeChanged;

            if (labelManager != null)
                labelManager.OnLabelsVisibilityChanged -= HandleLabelsVisibilityChanged;

            if (explodedController != null)
            {
                explodedController.OnExplodeProgressChanged -= HandleExplodeProgressChanged;
                explodedController.OnExplodedStateChanged -= HandleExplodedStateChanged;
            }
        }

        private void LateUpdate()
        {
            if (followAnchor != null)
                transform.position = followAnchor.TransformPoint(anchorLocalOffset);

            if (billboardToCamera && Camera.main != null)
            {
                var toCam = transform.position - Camera.main.transform.position;
                if (toCam.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
            }
        }

        private void HandleModeToggleClicked()
        {
            modeController?.ToggleMode();
        }

        private void HandleLabelsToggleClicked()
        {
            labelManager?.ToggleLabels();
        }

        private void HandleSliderValueChanged(float value)
        {
            explodedController?.SetExplodeProgress(value);
        }

        private void HandlePrevStageClicked()
        {
            explodedController?.StepBack();
        }

        private void HandleNextStageClicked()
        {
            explodedController?.StepForward();
        }

        private void HandleResetClicked()
        {
            explodedController?.RestoreBaselineTransforms();
        }

        private void HandleModeChanged(ActiveXRMode _)
        {
            RefreshUI();
        }

        private void HandleLabelsVisibilityChanged(bool _)
        {
            RefreshUI();
        }

        private void HandleExplodeProgressChanged(float _progress, int _stageIndex, int _stageCount)
        {
            RefreshUI();
        }

        private void HandleExplodedStateChanged(bool _)
        {
            RefreshUI();
        }

        public void RefreshUI()
        {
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
