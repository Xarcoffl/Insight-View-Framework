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
        [SerializeField] private Transform followAnchor;
        [SerializeField] private Vector3 anchorLocalOffset = new(0.06f, 0.08f, 0.02f);
        [SerializeField] private bool billboardToCamera = true;

        [Header("UI Controls")]
        [SerializeField] private Button modeToggleButton;
        [SerializeField] private TextMeshProUGUI modeButtonText;
        [SerializeField] private Button labelsToggleButton;
        [SerializeField] private TextMeshProUGUI labelsButtonText;

        public void Configure(
            XRModeController xrModeController,
            PartLabelManager partLabelManager,
            Transform anchor,
            Button modeButton,
            TextMeshProUGUI modeLabel,
            Button labelsButton,
            TextMeshProUGUI labelsLabel)
        {
            modeController = xrModeController;
            labelManager = partLabelManager;
            followAnchor = anchor;
            modeToggleButton = modeButton;
            modeButtonText = modeLabel;
            labelsToggleButton = labelsButton;
            labelsButtonText = labelsLabel;
        }

        private void OnEnable()
        {
            if (modeToggleButton != null)
                modeToggleButton.onClick.AddListener(HandleModeToggleClicked);

            if (labelsToggleButton != null)
                labelsToggleButton.onClick.AddListener(HandleLabelsToggleClicked);

            if (modeController != null)
                modeController.OnModeChanged += HandleModeChanged;

            if (labelManager != null)
                labelManager.OnLabelsVisibilityChanged += HandleLabelsVisibilityChanged;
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

            if (modeController != null)
                modeController.OnModeChanged -= HandleModeChanged;

            if (labelManager != null)
                labelManager.OnLabelsVisibilityChanged -= HandleLabelsVisibilityChanged;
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

        private void HandleModeChanged(ActiveXRMode _)
        {
            RefreshUI();
        }

        private void HandleLabelsVisibilityChanged(bool _)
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
        }
    }
}
