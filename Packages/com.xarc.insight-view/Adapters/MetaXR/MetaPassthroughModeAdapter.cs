using UnityEngine;

namespace Xarc.InsightView.MetaXR
{
    /// <summary>
    /// Meta XR implementation of <see cref="IXRModeAdapter"/> that switches between MR passthrough
    /// and VR skybox rendering.
    /// </summary>
    public class MetaPassthroughModeAdapter : MonoBehaviour, IXRModeAdapter
    {
        [SerializeField] private OVRPassthroughLayer passthroughLayer;
        [SerializeField] private Camera centerEyeCamera;
        [SerializeField] private GameObject vrEnvironmentRoot;

        public void Configure(OVRPassthroughLayer layer, Camera eyeCamera, GameObject vrEnvRoot = null)
        {
            passthroughLayer = layer;
            centerEyeCamera = eyeCamera;
            vrEnvironmentRoot = vrEnvRoot;
        }

        public void ApplyMode(ActiveXRMode mode)
        {
            var isMr = mode == ActiveXRMode.MR;

            if (passthroughLayer != null)
            {
                passthroughLayer.enabled = isMr;
                passthroughLayer.hidden = !isMr;
            }

            if (centerEyeCamera != null)
            {
                if (isMr)
                {
                    centerEyeCamera.clearFlags = CameraClearFlags.SolidColor;
                    centerEyeCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                }
                else
                {
                    centerEyeCamera.clearFlags = CameraClearFlags.Skybox;
                }
            }

            if (vrEnvironmentRoot != null)
                vrEnvironmentRoot.SetActive(!isMr);
        }
    }
}
