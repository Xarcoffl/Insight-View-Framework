using DG.Tweening;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    /// <summary>
    /// Reusable team preset for standardizing Insight View mode, explosion parameters, and gesture bindings.
    /// </summary>
    [CreateAssetMenu(menuName = "XARC/Insight View/Experience Preset", fileName = "InsightViewPreset")]
    public class InsightViewPreset : ScriptableObject
    {
        [Header("Mode & Environment")]
        public ExperienceMode experienceMode = ExperienceMode.Both;
        public bool includeStudioVREnvironment = true;

        [Header("Animation & Labels")]
        public float spacingMultiplier = 1.2f;
        public Ease easeType = Ease.OutQuad;
        public float animationDuration = 1.0f;
        public bool showLabelsAtStart = true;
        public bool attachPerPartScripts = true;

        [Header("Interaction & SOP Training")]
        public bool enablePartHighlighting = true;
        public bool enableGhostSlots = true;
        public bool enableSnapBack = true;
        public float snapDistanceThreshold = 0.12f;

        [Header("Gesture Bindings")]
        public string explodeGesture = "SwipeLeft";
        public string implodeGesture = "SwipeRight";
        public string restoreBaselineGesture = "ThumbTap";

        public void CopyFrom(InsightViewWizardData data)
        {
            if (data == null) return;
            experienceMode = data.experienceMode;
            includeStudioVREnvironment = data.includeStudioVREnvironment;
            spacingMultiplier = data.spacingMultiplier;
            easeType = data.easeType;
            animationDuration = data.animationDuration;
            showLabelsAtStart = data.showLabelsAtStart;
            attachPerPartScripts = data.attachPerPartScripts;
            enablePartHighlighting = data.enablePartHighlighting;
            enableGhostSlots = data.enableGhostSlots;
            enableSnapBack = data.enableSnapBack;
            snapDistanceThreshold = data.snapDistanceThreshold;
            explodeGesture = data.explodeGesture;
            implodeGesture = data.implodeGesture;
            restoreBaselineGesture = data.restoreBaselineGesture;
        }

        public void ApplyTo(InsightViewWizardData data)
        {
            if (data == null) return;
            data.experienceMode = experienceMode;
            data.includeStudioVREnvironment = includeStudioVREnvironment;
            data.spacingMultiplier = spacingMultiplier;
            data.easeType = easeType;
            data.animationDuration = animationDuration;
            data.showLabelsAtStart = showLabelsAtStart;
            data.attachPerPartScripts = attachPerPartScripts;
            data.enablePartHighlighting = enablePartHighlighting;
            data.enableGhostSlots = enableGhostSlots;
            data.enableSnapBack = enableSnapBack;
            data.snapDistanceThreshold = snapDistanceThreshold;
            data.explodeGesture = explodeGesture;
            data.implodeGesture = implodeGesture;
            data.restoreBaselineGesture = restoreBaselineGesture;
        }
    }
}
