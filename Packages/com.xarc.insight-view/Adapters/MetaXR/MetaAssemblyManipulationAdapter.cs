using Oculus.Interaction;
using UnityEngine;

namespace Xarc.InsightView.MetaXR
{
    /// <summary>
    /// Meta Interaction SDK implementation of <see cref="IAssemblyManipulationAdapter"/>
    /// configuring <see cref="GrabFreeTransformer"/> rotation/scale constraints and dynamic grabbability.
    /// </summary>
    public class MetaAssemblyManipulationAdapter : MonoBehaviour, IAssemblyManipulationAdapter
    {
        public void SetTurntableLock(GameObject target, bool locked)
        {
            if (target == null) return;
            var transformer = target.GetComponent<GrabFreeTransformer>();
            if (transformer == null) return;

            var rotConstraints = new TransformerUtils.RotationConstraints
            {
                XAxis = new TransformerUtils.ConstrainedAxis
                {
                    ConstrainAxis = locked,
                    AxisRange = new TransformerUtils.FloatRange { Min = 0f, Max = 0f }
                },
                YAxis = new TransformerUtils.ConstrainedAxis
                {
                    ConstrainAxis = false,
                    AxisRange = new TransformerUtils.FloatRange { Min = 0f, Max = 0f }
                },
                ZAxis = new TransformerUtils.ConstrainedAxis
                {
                    ConstrainAxis = locked,
                    AxisRange = new TransformerUtils.FloatRange { Min = 0f, Max = 0f }
                }
            };

            transformer.InjectOptionalRotationConstraints(rotConstraints);
        }

        public void SetPinchScaleLimits(GameObject target, bool enabled, float minScale, float maxScale)
        {
            if (target == null) return;
            var transformer = target.GetComponent<GrabFreeTransformer>();
            if (transformer == null) return;

            TransformerUtils.ScaleConstraints scaleConstraints;
            if (enabled)
            {
                var safeMin = Mathf.Max(0.05f, minScale);
                var safeMax = Mathf.Max(safeMin, maxScale);
                var axis = new TransformerUtils.ConstrainedAxis
                {
                    ConstrainAxis = true,
                    AxisRange = new TransformerUtils.FloatRange { Min = safeMin, Max = safeMax }
                };

                scaleConstraints = new TransformerUtils.ScaleConstraints
                {
                    ConstraintsAreRelative = false,
                    XAxis = axis,
                    YAxis = axis,
                    ZAxis = axis
                };
            }
            else
            {
                var lockedAxis = new TransformerUtils.ConstrainedAxis
                {
                    ConstrainAxis = true,
                    AxisRange = new TransformerUtils.FloatRange { Min = 1f, Max = 1f }
                };

                scaleConstraints = new TransformerUtils.ScaleConstraints
                {
                    ConstraintsAreRelative = true,
                    XAxis = lockedAxis,
                    YAxis = lockedAxis,
                    ZAxis = lockedAxis
                };
            }

            transformer.InjectOptionalScaleConstraints(scaleConstraints);
        }

        public void SetGrabbableEnabled(GameObject target, bool enabled)
        {
            if (target == null) return;

            var grabbable = target.GetComponent<Grabbable>();
            if (grabbable != null)
                grabbable.enabled = enabled;

            var colliders = target.GetComponents<Collider>();
            for (var i = 0; i < colliders.Length; i++)
                colliders[i].enabled = enabled;
        }
    }
}
