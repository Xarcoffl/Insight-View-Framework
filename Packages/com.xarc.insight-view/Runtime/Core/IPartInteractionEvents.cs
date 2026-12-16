using System;
using UnityEngine;

namespace Xarc.InsightView
{
    public enum PartInteractionEventType
    {
        HoverEnter = 0,
        HoverExit = 1,
        GrabStart = 2,
        GrabEnd = 3
    }

    /// <summary>
    /// SDK-agnostic pointer hover and grab event stream emitted by an XR interactable adapter.
    /// </summary>
    public interface IPartInteractionEvents
    {
        event Action<GameObject, PartInteractionEventType> OnPartInteraction;
    }
}
