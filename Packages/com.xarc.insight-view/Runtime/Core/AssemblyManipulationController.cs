using System;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Coordinates upright turntable rotation locking, two-hand pinch-to-scale limits,
    /// and an optional base Turntable Handle ring so the assembly can be spun or zoomed even while exploded.
    /// </summary>
    public class AssemblyManipulationController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameObject rootObject;
        [SerializeField] private ExplodedObjectController explodedController;
        [SerializeField] private Transform turntableHandle;
        [SerializeField] private MonoBehaviour manipulationAdapterBehaviour;

        [Header("Behavior")]
        [SerializeField] private bool turntableLocked = true;
        [SerializeField] private bool allowPinchZoom = true;
        [SerializeField] private float minScaleMultiplier = 0.25f;
        [SerializeField] private float maxScaleMultiplier = 4.0f;

        private IAssemblyManipulationAdapter manipulationAdapter;
        private Vector3 initialRootScale = Vector3.one;
        private Vector3 handleLocalOffsetBelowRoot;
        private Vector3 lastRootPos;
        private Quaternion lastRootRot = Quaternion.identity;
        private Vector3 lastRootScale = Vector3.one;
        private Vector3 lastHandlePos;
        private Quaternion lastHandleRot = Quaternion.identity;
        private Vector3 lastHandleScale = Vector3.one;
        private bool trackingInitialized;

        public bool TurntableLocked => turntableLocked;
        public bool AllowPinchZoom => allowPinchZoom;
        public Transform TurntableHandle => turntableHandle;

        public event Action<bool> OnTurntableLockChanged;

        public void Configure(
            GameObject targetRoot,
            ExplodedObjectController targetController,
            Transform handle,
            MonoBehaviour adapterBehaviour,
            bool lockTurntable,
            bool pinchZoom,
            float minScale,
            float maxScale)
        {
            rootObject = targetRoot;
            explodedController = targetController;
            turntableHandle = handle;
            manipulationAdapterBehaviour = adapterBehaviour;
            turntableLocked = lockTurntable;
            allowPinchZoom = pinchZoom;
            minScaleMultiplier = Mathf.Clamp(minScale, 0.1f, 1f);
            maxScaleMultiplier = Mathf.Max(minScaleMultiplier, maxScale);
        }

        private void Awake()
        {
            if (explodedController == null)
                explodedController = GetComponent<ExplodedObjectController>();

            if (rootObject == null && explodedController != null)
                rootObject = explodedController.RootObject;

            manipulationAdapter = (manipulationAdapterBehaviour as IAssemblyManipulationAdapter)
                                  ?? GetComponent<IAssemblyManipulationAdapter>();

            if (rootObject != null)
                initialRootScale = rootObject.transform.localScale;
        }

        private void Start()
        {
            ApplyConstraintsToTargets();
            CacheSyncBaseline();
        }

        private void LateUpdate()
        {
            if (rootObject == null || turntableHandle == null) return;
            if (!trackingInitialized)
            {
                CacheSyncBaseline();
                return;
            }

            var rootTf = rootObject.transform;
            var handleChanged =
                (turntableHandle.position - lastHandlePos).sqrMagnitude > 0.0000001f ||
                Quaternion.Angle(turntableHandle.rotation, lastHandleRot) > 0.01f ||
                (turntableHandle.localScale - lastHandleScale).sqrMagnitude > 0.0000001f;

            var rootChanged =
                (rootTf.position - lastRootPos).sqrMagnitude > 0.0000001f ||
                Quaternion.Angle(rootTf.rotation, lastRootRot) > 0.01f ||
                (rootTf.localScale - lastRootScale).sqrMagnitude > 0.0000001f;

            if (handleChanged)
            {
                // Apply handle motion/scale directly onto RootObject (around handle pivot)
                var scaleFactor = lastHandleScale.x > 0.0001f ? turntableHandle.localScale.x / lastHandleScale.x : 1f;
                var rotDelta = turntableHandle.rotation * Quaternion.Inverse(lastHandleRot);
                var posDelta = turntableHandle.position - lastHandlePos;

                var pivotToRoot = rootTf.position - lastHandlePos;
                rootTf.position = lastHandlePos + posDelta + (rotDelta * (pivotToRoot * scaleFactor));
                rootTf.rotation = rotDelta * rootTf.rotation;

                if (allowPinchZoom)
                {
                    var minAbs = initialRootScale.x * minScaleMultiplier;
                    var maxAbs = initialRootScale.x * maxScaleMultiplier;
                    var clampedScale = Mathf.Clamp(rootTf.localScale.x * scaleFactor, minAbs, maxAbs);
                    rootTf.localScale = Vector3.one * clampedScale;
                }
            }
            else if (rootChanged)
            {
                // RootObject moved directly (e.g., assembled grab or Reset Baseline): keep handle aligned beneath it.
                var ratio = initialRootScale.x > 0.0001f ? rootTf.localScale.x / initialRootScale.x : 1f;
                turntableHandle.position = rootTf.position + rootTf.rotation * (handleLocalOffsetBelowRoot * ratio);
                turntableHandle.rotation = rootTf.rotation;
                turntableHandle.localScale = Vector3.one * ratio;
            }

            UpdateLastSnapshots();
        }

        public void ToggleTurntableLock()
        {
            SetTurntableLock(!turntableLocked);
        }

        public void SetTurntableLock(bool locked)
        {
            if (turntableLocked == locked) return;
            turntableLocked = locked;

            if (turntableLocked && rootObject != null)
            {
                var yaw = rootObject.transform.eulerAngles.y;
                rootObject.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                if (turntableHandle != null)
                    turntableHandle.rotation = rootObject.transform.rotation;
            }

            ApplyConstraintsToTargets();
            UpdateLastSnapshots();
            OnTurntableLockChanged?.Invoke(turntableLocked);
        }

        private void ApplyConstraintsToTargets()
        {
            if (manipulationAdapter == null) return;

            if (rootObject != null)
            {
                manipulationAdapter.SetTurntableLock(rootObject, turntableLocked);
                var minAbs = initialRootScale.x * minScaleMultiplier;
                var maxAbs = initialRootScale.x * maxScaleMultiplier;
                manipulationAdapter.SetPinchScaleLimits(rootObject, allowPinchZoom, minAbs, maxAbs);
            }

            if (turntableHandle != null)
            {
                manipulationAdapter.SetTurntableLock(turntableHandle.gameObject, turntableLocked);
                manipulationAdapter.SetPinchScaleLimits(turntableHandle.gameObject, allowPinchZoom, minScaleMultiplier, maxScaleMultiplier);
            }
        }

        private void CacheSyncBaseline()
        {
            if (rootObject == null || turntableHandle == null)
            {
                trackingInitialized = false;
                return;
            }

            handleLocalOffsetBelowRoot = Quaternion.Inverse(rootObject.transform.rotation) *
                                         (turntableHandle.position - rootObject.transform.position);
            UpdateLastSnapshots();
            trackingInitialized = true;
        }

        private void UpdateLastSnapshots()
        {
            if (rootObject != null)
            {
                lastRootPos = rootObject.transform.position;
                lastRootRot = rootObject.transform.rotation;
                lastRootScale = rootObject.transform.localScale;
            }

            if (turntableHandle != null)
            {
                lastHandlePos = turntableHandle.position;
                lastHandleRot = turntableHandle.rotation;
                lastHandleScale = turntableHandle.localScale;
            }
        }
    }
}
