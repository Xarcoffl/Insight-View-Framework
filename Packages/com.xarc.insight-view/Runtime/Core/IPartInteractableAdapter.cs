using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Abstracts enabling/disabling grab or pointer interaction on an assembly root or child part.
    /// Implement per XR framework (e.g., Meta XR, XR Interaction Toolkit).
    /// </summary>
    public interface IPartInteractableAdapter
    {
        void SetInteractable(GameObject target, bool enabled);
    }
}
