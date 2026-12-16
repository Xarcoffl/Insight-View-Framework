using System;
using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;

namespace Xarc.InsightView.MetaXR
{
    /// <summary>
    /// Meta Interaction SDK implementation of <see cref="IPartInteractableAdapter"/> and <see cref="IPartInteractionEvents"/>.
    /// Toggles <see cref="Grabbable"/> / <see cref="Collider"/> components and forwards hover/grab pointer events.
    /// </summary>
    public class MetaGrabbablePartAdapter : MonoBehaviour, IPartInteractableAdapter, IPartInteractionEvents
    {
        private class TargetState
        {
            public Grabbable Grabbable;
            public Action<PointerEvent> Handler;
            public int HoverCount;
            public int SelectCount;
        }

        private readonly Dictionary<GameObject, TargetState> trackedTargets = new();

        public event Action<GameObject, PartInteractionEventType> OnPartInteraction;

        public void SetInteractable(GameObject target, bool enabled)
        {
            if (target == null) return;

            var grabbable = target.GetComponent<Grabbable>();
            if (grabbable != null)
            {
                EnsureTracked(target, grabbable);
                grabbable.enabled = enabled;
            }

            var colliders = target.GetComponents<Collider>();
            for (var i = 0; i < colliders.Length; i++)
                colliders[i].enabled = enabled;

            if (!enabled)
                ClearActiveInteractionState(target);
        }

        private void EnsureTracked(GameObject target, Grabbable grabbable)
        {
            if (trackedTargets.ContainsKey(target))
                return;

            var state = new TargetState { Grabbable = grabbable };
            state.Handler = evt => HandlePointerEvent(target, state, evt);
            grabbable.WhenPointerEventRaised += state.Handler;
            trackedTargets[target] = state;
        }

        private void HandlePointerEvent(GameObject target, TargetState state, PointerEvent evt)
        {
            switch (evt.Type)
            {
                case PointerEventType.Hover:
                    state.HoverCount++;
                    if (state.HoverCount == 1)
                        OnPartInteraction?.Invoke(target, PartInteractionEventType.HoverEnter);
                    break;

                case PointerEventType.Unhover:
                    if (state.HoverCount > 0)
                    {
                        state.HoverCount--;
                        if (state.HoverCount == 0)
                            OnPartInteraction?.Invoke(target, PartInteractionEventType.HoverExit);
                    }
                    break;

                case PointerEventType.Select:
                    state.SelectCount++;
                    if (state.SelectCount == 1)
                        OnPartInteraction?.Invoke(target, PartInteractionEventType.GrabStart);
                    break;

                case PointerEventType.Unselect:
                case PointerEventType.Cancel:
                    if (state.SelectCount > 0)
                    {
                        state.SelectCount--;
                        if (state.SelectCount == 0)
                            OnPartInteraction?.Invoke(target, PartInteractionEventType.GrabEnd);
                    }
                    break;
            }
        }

        private void ClearActiveInteractionState(GameObject target)
        {
            if (!trackedTargets.TryGetValue(target, out var state))
                return;

            if (state.SelectCount > 0)
            {
                state.SelectCount = 0;
                OnPartInteraction?.Invoke(target, PartInteractionEventType.GrabEnd);
            }

            if (state.HoverCount > 0)
            {
                state.HoverCount = 0;
                OnPartInteraction?.Invoke(target, PartInteractionEventType.HoverExit);
            }
        }

        private void OnDestroy()
        {
            foreach (var kvp in trackedTargets)
            {
                if (kvp.Value.Grabbable != null && kvp.Value.Handler != null)
                    kvp.Value.Grabbable.WhenPointerEventRaised -= kvp.Value.Handler;
            }
            trackedTargets.Clear();
        }
    }
}
