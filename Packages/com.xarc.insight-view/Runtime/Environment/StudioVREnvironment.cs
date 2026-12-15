using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Procedural, zero-asset VR studio backdrop (matte floor disc, pedestal pad, radial grid rings,
    /// inverted horizon dome, and soft fill light) with zero colliders so XR rays/grabs are never blocked.
    /// Automatically toggled by <see cref="XRModeController"/> when switching between MR and VR.
    /// </summary>
    [ExecuteAlways]
    public class StudioVREnvironment : MonoBehaviour
    {
        [Header("Layout")]
        [SerializeField] private Vector3 focusCenter = new(0f, 0f, 0.75f);
        [SerializeField] private float floorRadius = 6f;
        [SerializeField] private float domeRadius = 24f;

        [Header("Palette")]
        [SerializeField] private Color floorColor = new(0.075f, 0.095f, 0.13f, 1f);
        [SerializeField] private Color pedestalColor = new(0.11f, 0.145f, 0.2f, 1f);
        [SerializeField] private Color gridLineColor = new(0.26f, 0.48f, 0.72f, 0.5f);
        [SerializeField] private Color domeColor = new(0.055f, 0.072f, 0.105f, 1f);

        private bool isBuilt;

        private void OnEnable()
        {
            EnsureBuilt();
        }

        public void EnsureBuilt()
        {
            if (isBuilt && transform.Find("FloorDisc") != null)
                return;

            ClearChildren();

            var unlitShader = FindFirstValidShader(
                "Universal Render Pipeline/Unlit",
                "Unlit/Color",
                "Sprites/Default");

            var litShader = FindFirstValidShader(
                "Universal Render Pipeline/Lit",
                "Standard",
                "Unlit/Color");

            // Matte floor disc (replace Cylinder's CapsuleCollider with a flat walkable BoxCollider flush at y = 0)
            var floor = CreatePrimitiveNoCollider("FloorDisc", PrimitiveType.Cylinder, transform);
            floor.transform.localPosition = new Vector3(focusCenter.x, -0.005f, focusCenter.z);
            floor.transform.localScale = new Vector3(floorRadius * 2f, 0.005f, floorRadius * 2f);
            var floorCollider = floor.AddComponent<BoxCollider>();
            floorCollider.center = new Vector3(0f, -9f, 0f);
            floorCollider.size = new Vector3(1f, 20f, 1f);
            ApplyColorMaterial(floor, litShader, floorColor);

            // Subtle pedestal pad beneath the assembly
            var pad = CreatePrimitiveNoCollider("CenterPad", PrimitiveType.Cylinder, transform);
            pad.transform.localPosition = new Vector3(focusCenter.x, 0.002f, focusCenter.z);
            pad.transform.localScale = new Vector3(1.5f, 0.004f, 1.5f);
            ApplyColorMaterial(pad, litShader, pedestalColor);

            // Concentric radial reference rings
            var ringRadii = new[] { 0.85f, 1.8f, 3.3f, 5.2f };
            var lineShader = FindFirstValidShader("Sprites/Default", "Universal Render Pipeline/Unlit", "Unlit/Color");
            for (var i = 0; i < ringRadii.Length; i++)
                CreateGridRing($"GridRing_{i}", ringRadii[i], lineShader);

            // Inverted studio horizon dome (no collider so XR rays and grabs are never obstructed)
            var dome = CreatePrimitiveNoCollider("StudioDome", PrimitiveType.Sphere, transform);
            dome.transform.localPosition = focusCenter;
            dome.transform.localScale = new Vector3(-domeRadius * 2f, domeRadius * 2f, domeRadius * 2f);
            ApplyColorMaterial(dome, unlitShader, domeColor);

            // Soft studio rim/fill light active only in VR mode
            var fillGo = new GameObject("StudioFillLight");
            fillGo.hideFlags = HideFlags.DontSave;
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.localPosition = new Vector3(focusCenter.x - 1.5f, 2.8f, focusCenter.z - 1.5f);
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.range = 12f;
            fillLight.intensity = 1.4f;
            fillLight.color = new Color(0.76f, 0.86f, 1f, 1f);

            isBuilt = true;
        }

        private void CreateGridRing(string ringName, float radius, Shader lineShader)
        {
            const int segments = 64;
            var ringGo = new GameObject(ringName);
            ringGo.hideFlags = HideFlags.DontSave;
            ringGo.transform.SetParent(transform, false);

            var lr = ringGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            lr.startWidth = 0.012f;
            lr.endWidth = 0.012f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = gridLineColor;
            lr.endColor = gridLineColor;

            if (lineShader != null)
            {
                var mat = new Material(lineShader) { hideFlags = HideFlags.DontSave };
                lr.sharedMaterial = mat;
            }

            var step = Mathf.PI * 2f / segments;
            for (var i = 0; i < segments; i++)
            {
                var angle = i * step;
                lr.SetPosition(i, new Vector3(
                    focusCenter.x + Mathf.Cos(angle) * radius,
                    0.01f,
                    focusCenter.z + Mathf.Sin(angle) * radius));
            }
        }

        private static GameObject CreatePrimitiveNoCollider(string goName, PrimitiveType type, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = goName;
            go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);

            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying)
                    Destroy(col);
                else
                    DestroyImmediate(col);
            }

            return go;
        }

        private static void ApplyColorMaterial(GameObject target, Shader shader, Color color)
        {
            var renderer = target.GetComponent<Renderer>();
            if (renderer == null || shader == null) return;

            var mat = new Material(shader) { hideFlags = HideFlags.DontSave };
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", color);

            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.sharedMaterial = mat;
        }

        private static Shader FindFirstValidShader(params string[] candidates)
        {
            for (var i = 0; i < candidates.Length; i++)
            {
                var shader = Shader.Find(candidates[i]);
                if (shader != null)
                    return shader;
            }

            return null;
        }

        private void ClearChildren()
        {
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying)
                    Destroy(child);
                else
                    DestroyImmediate(child);
            }
        }
    }
}
