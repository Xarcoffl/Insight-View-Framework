using System;
using UnityEngine;

namespace Xarc.InsightView.MetaXR
{
    /// <summary>
    /// Polls a Meta <see cref="OVRHand"/> for configured microgestures and emits <see cref="ExplodeCommandAction"/> events.
    /// </summary>
    public class MetaMicrogestureInputProvider : MonoBehaviour, IExplodeInputProvider
    {
        [Header("Hand Reference")]
        public OVRHand gestureHand;

        [Header("Gesture Mapping")]
        public OVRHand.MicrogestureType explodeGesture = OVRHand.MicrogestureType.SwipeLeft;
        public OVRHand.MicrogestureType implodeGesture = OVRHand.MicrogestureType.SwipeRight;
        public OVRHand.MicrogestureType restoreBaselineGesture = OVRHand.MicrogestureType.ThumbTap;

        private OVRHand.MicrogestureType lastGesture = OVRHand.MicrogestureType.NoGesture;

        public event Action<ExplodeCommandAction> OnCommandTriggered;

        public void Configure(
            OVRHand hand,
            OVRHand.MicrogestureType explode,
            OVRHand.MicrogestureType implode,
            OVRHand.MicrogestureType restoreBaseline)
        {
            gestureHand = hand;
            explodeGesture = explode;
            implodeGesture = implode;
            restoreBaselineGesture = restoreBaseline;
        }

        private void Update()
        {
            if (gestureHand == null) return;

            var currentGesture = gestureHand.GetMicrogestureType();
            if (currentGesture == lastGesture) return;

            lastGesture = currentGesture;
            if (currentGesture == OVRHand.MicrogestureType.NoGesture) return;

            if (currentGesture == explodeGesture)
                OnCommandTriggered?.Invoke(ExplodeCommandAction.Explode);
            else if (currentGesture == implodeGesture)
                OnCommandTriggered?.Invoke(ExplodeCommandAction.Implode);
            else if (currentGesture == restoreBaselineGesture)
                OnCommandTriggered?.Invoke(ExplodeCommandAction.RestoreBaseline);
        }
    }
}
