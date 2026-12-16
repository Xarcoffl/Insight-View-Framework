using System;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Configuration for a single part inside an exploded-view assembly.
    /// </summary>
    [Serializable]
    public class ExplodedPartConfig
    {
        [Tooltip("Transform of the 3D part in the scene.")]
        public Transform partTransform;

        [Tooltip("World-space label shown when exploded. Leave empty to hide the label.")]
        public string displayName;

        [Tooltip("Direction the part moves during Explode. Use Stay to keep the part stationary.")]
        public PartExplosionDirection direction = PartExplosionDirection.Stay;

        [Min(1)]
        [Tooltip("Sequential explosion stage (1 = outermost/first to peel away, higher = inner layers).")]
        public int stage = 1;

        [Header("SOP Metadata & Audio")]
        [Tooltip("Optional short specification or SOP note shown beneath the part name and in the BOM drawer.")]
        public string description;

        [Tooltip("Optional safety/caution severity badge level.")]
        public PartCautionLevel cautionLevel = PartCautionLevel.None;

        [Tooltip("Optional short caution badge text (e.g., 'Torque: 25 Nm', 'Pressurized').")]
        public string cautionText;

        [Tooltip("Optional audio clip played when grabbing or inspecting this part.")]
        public AudioClip audioClip;

        [Tooltip("When true and no AudioClip is assigned, speaks the SOP label/caution via runtime TTS (where supported).")]
        public bool useTtsFallback = true;
    }
}
