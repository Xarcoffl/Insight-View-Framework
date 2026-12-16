using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Xarc.InsightView.Editor
{
    [Serializable]
    public class ScannedPartEntry
    {
        public string relativePath;
        public int depth;
        public string originalName;
        public string editedName;
        public string displayName;
        public PartExplosionDirection direction = PartExplosionDirection.Stay;
        public int stage = 1;
        public bool isRoot;
        public bool hasRenderer;
        public float boundsDiagonalRatio;
        public string description;
        public PartCautionLevel cautionLevel = PartCautionLevel.None;
        public string cautionText;
        public AudioClip audioClip;
        public bool useTtsFallback = true;
        public bool isGroupedDetail;
        [NonSerialized] public bool isSelected;
    }

    [Serializable]
    public class InsightViewWizardData
    {
        // Step 1: Basic Settings
        public string sceneName = "Insight View Scene";
        public ExperienceMode experienceMode = ExperienceMode.Both;
        public bool includeStudioVREnvironment = true;
        public string vrFrameworkId = "meta-xr";
        public bool addToBuildSettings = true;

        // Step 2: Model Manager
        public GameObject modelAsset;
        public bool isEngineInitialized;
        public List<ScannedPartEntry> scannedParts = new();

        // Step 4: Experience & Gestures
        public float spacingMultiplier = 1.2f;
        public Ease easeType = Ease.OutQuad;
        public float animationDuration = 1.0f;
        public bool showLabelsAtStart = true;
        public bool attachPerPartScripts = true;
        public bool enablePartHighlighting = true;
        public bool enableGhostSlots = true;
        public bool enableSnapBack = true;
        public float snapDistanceThreshold = 0.12f;

        // Labels, Menu Ergonomics & Inspection Tools
        public bool useOutwardLabels = true;
        public bool enableDistanceAdaptiveLabels = true;
        public bool enablePinchMenuGrab = true;
        public bool enablePalmUpMenuAutoHide;
        public bool enableBomDrawer = true;
        public bool enableAudioFeedback = true;
        public bool enableTtsFallback = true;
        public bool enableTurntableByDefault = true;
        public bool enableTwoHandPinchZoom = true;
        public float minZoomScale = 0.25f;
        public float maxZoomScale = 4.0f;
        public bool enableSectionCutTool = true;
        public float smallPartThresholdRatio = 0.08f;

        public string explodeGesture = "SwipeLeft";
        public string implodeGesture = "SwipeRight";
        public string restoreBaselineGesture = "ThumbTap";
    }
}
