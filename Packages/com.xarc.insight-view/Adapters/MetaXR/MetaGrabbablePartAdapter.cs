using Oculus.Interaction;
using UnityEngine;

namespace Xarc.InsightView.MetaXR
{
    /// <summary>
    /// Meta Interaction SDK implementation of <see cref="IPartInteractableAdapter"/>.
    /// Toggles <see cref="Grabbable"/> and all <see cref="Collider"/> components on a target GameObject.
    /// </summary>
    public class MetaGrabbablePartAdapter : MonoBehaviour, IPartInteractableAdapter
    {
        public void SetInteractable(GameObject target, bool enabled)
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
