using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// SDK-agnostic interface for configuring runtime assembly rotation constraints,
    /// two-hand pinch scale limits, and dynamic grab availability (handles, menu, section plane).
    /// </summary>
    public interface IAssemblyManipulationAdapter
    {
        void SetTurntableLock(GameObject target, bool locked);
        void SetPinchScaleLimits(GameObject target, bool enabled, float minScale, float maxScale);
        void SetGrabbableEnabled(GameObject target, bool enabled);
    }
}
