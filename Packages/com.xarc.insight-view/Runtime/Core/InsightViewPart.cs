using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Per-part Inspector component attached to the assembly root or child parts when generating a scene.
    /// Edits made here sync into the owning <see cref="ExplodedObjectController"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class InsightViewPart : MonoBehaviour
    {
        [Tooltip("Controller managing this part's explosion and labels.")]
        public ExplodedObjectController controller;

        [Tooltip("True when attached to the assembly root object.")]
        public bool isRoot;

        [Tooltip("World-space callout label. Leave blank to hide.")]
        public string displayName;

        [Tooltip("Direction this part moves when exploded. Use Stay to keep stationary.")]
        public PartExplosionDirection direction = PartExplosionDirection.Stay;

        [Min(1)]
        [Tooltip("Sequential explosion stage (1 = first to move outward).")]
        public int stage = 1;

        public void Configure(
            ExplodedObjectController targetController,
            bool rootFlag,
            string label,
            PartExplosionDirection explosionDirection,
            int explosionStage = 1)
        {
            controller = targetController;
            isRoot = rootFlag;
            displayName = label;
            direction = rootFlag ? PartExplosionDirection.Stay : explosionDirection;
            stage = Mathf.Max(1, explosionStage);
        }
    }
}
