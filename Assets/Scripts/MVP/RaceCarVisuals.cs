using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The starter coupe: a lofted shell (<see cref="CarBodyMesh"/>) with wheels that spin
    /// and steer, glazing, and emissive lights, dressed over the original tested cube
    /// Rigidbody/collider. Handling and paint saves are untouched; the cube keeps being
    /// the physics body, its renderer is just switched off.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RaceCarVisuals : MonoBehaviour
    {
        private const float WheelRadius = 0.30f;
        private const float WheelBase = 1.22f;
        private const float TrackHalf = 0.86f;
        private const float WheelHeight = -0.20f;

        private readonly List<Material> ownedMaterials = new List<Material>();
        private readonly List<Transform> wheelPivots = new List<Transform>(4);
        private readonly List<Transform> steeredPivots = new List<Transform>(2);

        private Material carPaint;
        private Material brakeLightMaterial;
        private Mesh shellMesh;
        private Renderer legacyBox;
        private Rigidbody body;
        private ArcadeCarController controller;
        private int appliedColorIndex = -1;
        private float wheelAngle;

        private void Awake()
        {
            legacyBox = GetComponent<Renderer>();
            if (legacyBox != null) legacyBox.enabled = false;
            body = GetComponent<Rigidbody>();
            controller = GetComponent<ArcadeCarController>();

            // Counteract the original cube's nonuniform scale so the body and the wheel
            // circles keep their real proportions.
            Vector3 oldScale = transform.lossyScale;
            var visualRoot = new GameObject("DRIP KINGS Starter Coupe Visual");
            visualRoot.transform.SetParent(transform, false);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;
            visualRoot.transform.localScale = new Vector3(
                oldScale.x != 0 ? 1f / oldScale.x : 1f,
                oldScale.y != 0 ? 1f / oldScale.y : 1f,
                oldScale.z != 0 ? 1f / oldScale.z : 1f);

            carPaint = NewMaterial(LocalGarage.SavedPaintColor);
            ConfigurePaint(carPaint);
            Material glass = NewMaterial(new Color32(24, 34, 48, 255));
            SetFloat(glass, "_Smoothness", 0.94f);
            SetFloat(glass, "_Metallic", 0.35f);
            Material rubber = NewMaterial(new Color32(16, 18, 24, 255));
            SetFloat(rubber, "_Smoothness", 0.12f);
            Material chrome = NewMaterial(new Color32(176, 182, 198, 255));
            SetFloat(chrome, "_Smoothness", 0.9f);
            SetFloat(chrome, "_Metallic", 1f);
            Material headlight = NewEmissive(new Color32(255, 240, 208, 255), 2.4f);
            brakeLightMaterial = NewEmissive(new Color32(236, 42, 58, 255), 1.6f);
            Material trim = NewMaterial(new Color32(28, 30, 36, 255));
            SetFloat(trim, "_Smoothness", 0.3f);

            BuildShell(visualRoot.transform, carPaint, glass);
            BuildDetails(visualRoot.transform, rubber, chrome, trim, headlight, brakeLightMaterial);
            BuildWheels(visualRoot.transform, rubber, chrome);

            ApplyPaint();
            Debug.Log("DRIP_KINGS_CAR_VISUAL: Lofted coupe shell, steering wheels and lit lamps fitted over the original physics body.");
        }

        private void BuildShell(Transform parent, Material paint, Material glass)
        {
            shellMesh = CarBodyMesh.Build();
            var shell = new GameObject("Lofted Coupe Shell");
            shell.transform.SetParent(parent, false);
            shell.AddComponent<MeshFilter>().sharedMesh = shellMesh;
            var renderer = shell.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { paint, glass };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        private void BuildDetails(Transform parent, Material rubber, Material chrome, Material trim,
            Material headlight, Material brakeLight)
        {
            Part(parent, "Front Splitter", new Vector3(0f, -0.24f, 1.99f),
                new Vector3(1.60f, 0.05f, 0.14f), trim);
            Part(parent, "Rear Diffuser", new Vector3(0f, -0.24f, -1.99f),
                new Vector3(1.56f, 0.06f, 0.14f), trim);
            Part(parent, "Rear Wing", new Vector3(0f, 0.34f, -1.90f),
                new Vector3(1.70f, 0.06f, 0.32f), trim);
            foreach (int side in new[] { -1, 1 })
            {
                Part(parent, "Wing Upright", new Vector3(side * 0.62f, 0.20f, -1.88f),
                    new Vector3(0.07f, 0.28f, 0.16f), chrome);
                Part(parent, "Mirror Arm", new Vector3(side * 0.94f, 0.34f, 0.56f),
                    new Vector3(0.18f, 0.04f, 0.07f), trim);
                Part(parent, "Mirror", new Vector3(side * 1.02f, 0.37f, 0.54f),
                    new Vector3(0.14f, 0.09f, 0.06f), carPaint);
                // Lamps sit just proud of the body so they read as inset glass, not blocks.
                Part(parent, "Headlight", new Vector3(side * 0.50f, 0.02f, 2.055f),
                    new Vector3(0.32f, 0.09f, 0.03f), headlight);
                Part(parent, "Tail Light", new Vector3(side * 0.52f, 0.05f, -2.055f),
                    new Vector3(0.34f, 0.09f, 0.03f), brakeLight);
                Part(parent, "Exhaust", new Vector3(side * 0.40f, -0.24f, -2.05f),
                    new Vector3(0.10f, 0.10f, 0.10f), chrome, PrimitiveType.Cylinder,
                    Quaternion.Euler(90f, 0f, 0f));
                Part(parent, "Side Skirt", new Vector3(side * 0.89f, -0.28f, 0f),
                    new Vector3(0.06f, 0.10f, 1.90f), rubber);
            }
        }

        private void BuildWheels(Transform parent, Material rubber, Material chrome)
        {
            foreach (int axle in new[] { -1, 1 })
            {
                foreach (int side in new[] { -1, 1 })
                {
                    var pivot = new GameObject(axle > 0 ? "Front Wheel" : "Rear Wheel");
                    pivot.transform.SetParent(parent, false);
                    pivot.transform.localPosition = new Vector3(side * TrackHalf, WheelHeight, axle * WheelBase);
                    wheelPivots.Add(pivot.transform);
                    if (axle > 0) steeredPivots.Add(pivot.transform);

                    Part(pivot.transform, "Tyre", Vector3.zero,
                        new Vector3(WheelRadius * 2f, 0.12f, WheelRadius * 2f), rubber,
                        PrimitiveType.Cylinder, Quaternion.Euler(0f, 0f, 90f));
                    Part(pivot.transform, "Rim", new Vector3(side * 0.055f, 0f, 0f),
                        new Vector3(WheelRadius * 1.22f, 0.125f, WheelRadius * 1.22f), chrome,
                        PrimitiveType.Cylinder, Quaternion.Euler(0f, 0f, 90f));
                }
            }
        }

        private void Update()
        {
            if (appliedColorIndex != LocalGarage.SavedPaintIndex) ApplyPaint();
            SpinWheels();
        }

        private void SpinWheels()
        {
            if (body == null) return;
            float speed = Vector3.Dot(Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up), transform.forward);
            // Rolling without slipping: the contact patch sets the angular rate.
            wheelAngle = Mathf.Repeat(wheelAngle + speed / WheelRadius * Time.deltaTime * Mathf.Rad2Deg, 360f);
            float steer = controller != null ? controller.Steering * 26f : 0f;

            for (int i = 0; i < wheelPivots.Count; i++)
            {
                bool steered = steeredPivots.Contains(wheelPivots[i]);
                wheelPivots[i].localRotation = Quaternion.Euler(0f, steered ? steer : 0f, 0f)
                    * Quaternion.Euler(wheelAngle, 0f, 0f);
            }
        }

        private GameObject Part(Transform parent, string name, Vector3 localPosition, Vector3 scale,
            Material material, PrimitiveType type = PrimitiveType.Cube, Quaternion? rotation = null)
        {
            GameObject result = GameObject.CreatePrimitive(type);
            result.name = name;
            result.transform.SetParent(parent, false);
            result.transform.localPosition = localPosition;
            result.transform.localScale = scale;
            // Cylinder primitives stand on their Y axis; callers lay them onto their side.
            result.transform.localRotation = rotation ?? Quaternion.identity;
            result.GetComponent<Renderer>().sharedMaterial = material;
            Collider collision = result.GetComponent<Collider>();
            if (collision != null) Destroy(collision);
            return result;
        }

        private Material NewMaterial(Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            ownedMaterials.Add(material);
            return material;
        }

        private Material NewEmissive(Color tint, float strength)
        {
            Material material = NewMaterial(tint);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(tint.r, tint.g, tint.b) * strength);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return material;
        }

        private static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static void ConfigurePaint(Material paint)
        {
            SetFloat(paint, "_Smoothness", 0.86f);
            SetFloat(paint, "_Metallic", 0.42f);
        }

        private void ApplyPaint()
        {
            if (carPaint == null) return;
            appliedColorIndex = LocalGarage.SavedPaintIndex;
            Color color = LocalGarage.SavedPaintColor;
            if (carPaint.HasProperty("_BaseColor")) carPaint.SetColor("_BaseColor", color);
            if (carPaint.HasProperty("_Color")) carPaint.SetColor("_Color", color);
        }

        private void OnDestroy()
        {
            if (legacyBox != null) legacyBox.enabled = true;
            if (shellMesh != null) Destroy(shellMesh);
            foreach (Material material in ownedMaterials)
                if (material != null) Destroy(material);
        }
    }
}
