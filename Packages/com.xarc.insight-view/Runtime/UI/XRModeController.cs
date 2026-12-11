using System;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Controls runtime VR / MR experience mode and delegates rendering changes to an <see cref="IXRModeAdapter"/>.
    /// </summary>
    public class XRModeController : MonoBehaviour
    {
        [SerializeField] private ExperienceMode configuredMode = ExperienceMode.MR;
        [SerializeField] private ActiveXRMode initialMode = ActiveXRMode.MR;
        [SerializeField] private MonoBehaviour xrModeAdapterBehaviour;

        private IXRModeAdapter adapter;
        private ActiveXRMode currentMode;

        public ExperienceMode ConfiguredMode => configuredMode;
        public ActiveXRMode CurrentMode => currentMode;
        public bool CanToggleMode => configuredMode == ExperienceMode.Both;

        public event Action<ActiveXRMode> OnModeChanged;

        public void Configure(ExperienceMode mode, ActiveXRMode startMode, MonoBehaviour adapterBehaviour)
        {
            configuredMode = mode;
            initialMode = startMode;
            xrModeAdapterBehaviour = adapterBehaviour;
        }

        private void Awake()
        {
            adapter = xrModeAdapterBehaviour as IXRModeAdapter ?? GetComponent<IXRModeAdapter>();
        }

        private void Start()
        {
            var resolvedStart = configuredMode switch
            {
                ExperienceMode.VR => ActiveXRMode.VR,
                ExperienceMode.MR => ActiveXRMode.MR,
                _ => initialMode
            };

            ApplyModeInternal(resolvedStart);
        }

        public void SetMode(ActiveXRMode mode)
        {
            if (configuredMode != ExperienceMode.Both)
                return;

            if (currentMode == mode)
                return;

            ApplyModeInternal(mode);
        }

        public void ToggleMode()
        {
            if (!CanToggleMode)
                return;

            SetMode(currentMode == ActiveXRMode.MR ? ActiveXRMode.VR : ActiveXRMode.MR);
        }

        private void ApplyModeInternal(ActiveXRMode mode)
        {
            currentMode = mode;
            adapter?.ApplyMode(mode);
            OnModeChanged?.Invoke(currentMode);
        }
    }
}
