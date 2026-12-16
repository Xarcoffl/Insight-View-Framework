using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Editor.QuickActions;
using Oculus.Interaction.OVR.Editor.QuickActions;
using UnityEditor;
using UnityEngine;
using Xarc.InsightView.Editor;

namespace Xarc.InsightView.MetaXR.Editor
{
    public struct MetaXRRigContext
    {
        public OVRCameraRig CameraRig;
        public OVRPassthroughLayer PassthroughLayer;
        public OVRHand RightHand;
        public Transform LeftHandAnchor;
    }

    /// <summary>
    /// Meta XR implementation of <see cref="IXREditorSceneBackend"/>.
    /// Compiled only when Meta XR SDK is present (INSIGHT_VIEW_META_XR).
    /// </summary>
    [InitializeOnLoad]
    public class MetaXRSceneRigBuilder : IXREditorSceneBackend
    {
        private const string RightHandPrefabPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCustomHandPrefab_R.prefab";

        static MetaXRSceneRigBuilder()
        {
            InsightViewEditorBackends.Register(new MetaXRSceneRigBuilder());
        }

        public string Id => "meta-xr";
        public string DisplayName => "Meta XR All-in-One SDK";
        public string DefaultExplodeGesture => nameof(OVRHand.MicrogestureType.SwipeLeft);
        public string DefaultImplodeGesture => nameof(OVRHand.MicrogestureType.SwipeRight);
        public string DefaultRestoreGesture => nameof(OVRHand.MicrogestureType.ThumbTap);

        public IReadOnlyList<string> GetGestureOptions()
        {
            return Enum.GetNames(typeof(OVRHand.MicrogestureType));
        }

        public IReadOnlyList<XRReadinessCheckItem> GetReadinessChecks(ExperienceMode mode)
        {
            return MetaXRReadinessChecker.GetChecks(mode);
        }

        public Transform BuildRigAndWire(
            InsightViewWizardData data,
            GameObject managerGo,
            ExplodedObjectController controller,
            XRModeController modeController,
            GameObject modelInstance,
            IEnumerable<GameObject> grabbableParts,
            GameObject vrEnvironmentRoot)
        {
            var rigCtx = BuildRig(data.experienceMode);
            MakeAssemblyGrabbable(modelInstance, grabbableParts);

            var grabAdapter = managerGo.AddComponent<MetaGrabbablePartAdapter>();
            managerGo.AddComponent<MetaAssemblyManipulationAdapter>();
            var inputProvider = managerGo.AddComponent<MetaMicrogestureInputProvider>();
            inputProvider.Configure(
                rigCtx.RightHand,
                ParseGesture(data.explodeGesture, OVRHand.MicrogestureType.SwipeLeft),
                ParseGesture(data.implodeGesture, OVRHand.MicrogestureType.SwipeRight),
                ParseGesture(data.restoreBaselineGesture, OVRHand.MicrogestureType.ThumbTap));

            var router = managerGo.AddComponent<ExplodeCommandRouter>();
            router.Configure(controller, inputProvider);

            var passthroughAdapter = managerGo.AddComponent<MetaPassthroughModeAdapter>();
            var centerEyeCam = rigCtx.CameraRig != null && rigCtx.CameraRig.centerEyeAnchor != null
                ? rigCtx.CameraRig.centerEyeAnchor.GetComponent<Camera>()
                : Camera.main;
            passthroughAdapter.Configure(rigCtx.PassthroughLayer, centerEyeCam, vrEnvironmentRoot);

            var initialActive = data.experienceMode == ExperienceMode.VR ? ActiveXRMode.VR : ActiveXRMode.MR;
            modeController.Configure(data.experienceMode, initialActive, passthroughAdapter);

            var serializedController = new SerializedObject(controller);
            serializedController.FindProperty("interactableAdapterBehaviour").objectReferenceValue = grabAdapter;
            serializedController.ApplyModifiedPropertiesWithoutUndo();

            return rigCtx.LeftHandAnchor;
        }

        public void MakeCanvasInteractable(GameObject canvasGo)
        {
            if (canvasGo == null) return;
            QuickActionsAPI.AddRayCanvasInteraction(canvasGo, fixPointableCanvasModule: true);
            QuickActionsAPI.AddPokeCanvasInteraction(canvasGo, fixPointableCanvasModule: true);
        }

        public void MakeGrabbableObject(GameObject target)
        {
            if (target == null) return;
            if (target.GetComponentInChildren<Collider>(true) == null)
                target.AddComponent<BoxCollider>();
            AddGrabAndTransformer(target);
        }

        public static MetaXRRigContext BuildRig(ExperienceMode experienceMode)
        {
            OVRQuickActionsAPI.AddOVRInteractionRig(generateAsEditableCopy: false);

            var rig = UnityEngine.Object.FindAnyObjectByType<OVRCameraRig>();
            OVRHand rightHand = null;
            OVRPassthroughLayer passthroughLayer = null;

            if (rig != null)
            {
                var manager = rig.GetComponent<OVRManager>();
                if (manager != null)
                    manager.isInsightPassthroughEnabled = experienceMode != ExperienceMode.VR;

                rightHand = EnsureRightHand(rig);

                if (experienceMode != ExperienceMode.VR)
                    passthroughLayer = EnsurePassthroughLayer();
            }

            return new MetaXRRigContext
            {
                CameraRig = rig,
                PassthroughLayer = passthroughLayer,
                RightHand = rightHand,
                LeftHandAnchor = rig != null ? rig.leftHandAnchor : null
            };
        }

        public static void MakeAssemblyGrabbable(GameObject root, IEnumerable<GameObject> parts)
        {
            if (root != null)
                AddGrabAndTransformer(root);

            if (parts == null) return;
            foreach (var part in parts)
            {
                if (part != null)
                    AddGrabAndTransformer(part);
            }
        }

        private static void AddGrabAndTransformer(GameObject target)
        {
            if (target.GetComponent<Grabbable>() == null)
            {
                var grabbable = target.AddComponent<Grabbable>();
                var transformer = target.GetComponent<GrabFreeTransformer>() ?? target.AddComponent<GrabFreeTransformer>();
                grabbable.InjectOptionalOneGrabTransformer(transformer);
                grabbable.InjectOptionalTwoGrabTransformer(transformer);
            }

            QuickActionsAPI.AddGrabInteraction(target);
        }

        private static OVRHand EnsureRightHand(OVRCameraRig rig)
        {
            var existingHands = rig.GetComponentsInChildren<OVRHand>(true);
            for (var i = 0; i < existingHands.Length; i++)
            {
                var hand = existingHands[i];
                var so = new SerializedObject(hand);
                var handTypeProp = so.FindProperty("HandType");
                if (handTypeProp != null && handTypeProp.intValue == (int)OVRHand.Hand.HandRight)
                    return hand;
            }

            var handPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RightHandPrefabPath);
            if (handPrefab != null && rig.rightHandAnchor != null)
            {
                var handGo = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, rig.rightHandAnchor);
                if (handGo == null)
                    handGo = UnityEngine.Object.Instantiate(handPrefab, rig.rightHandAnchor, false);
                handGo.name = "InsightView_RightHand";
                return handGo.GetComponent<OVRHand>();
            }

            return null;
        }

        private static OVRPassthroughLayer EnsurePassthroughLayer()
        {
            var existing = UnityEngine.Object.FindAnyObjectByType<OVRPassthroughLayer>();
            if (existing != null) return existing;

            var ptGo = new GameObject("InsightView_Passthrough");
            return ptGo.AddComponent<OVRPassthroughLayer>();
        }

        private static OVRHand.MicrogestureType ParseGesture(string value, OVRHand.MicrogestureType fallback)
        {
            return Enum.TryParse(value, true, out OVRHand.MicrogestureType parsed) ? parsed : fallback;
        }
    }
}
