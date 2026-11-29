using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// Reversible prototype car silhouette (wheels, glass, lights and spoiler) on top
    /// of the original tested cube Rigidbody/collider. Keeps handling and paint saves.
    /// Replace primitive mesh with an authorized vehicle model during art production.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RaceCarVisuals : MonoBehaviour
    {
        private readonly List<Material> ownedMaterials = new List<Material>();
        private Material carPaint;
        private Renderer legacyBox;
        private int appliedColorIndex = -1;

        private void Awake()
        {
            legacyBox = GetComponent<Renderer>();
            if (legacyBox != null) legacyBox.enabled = false;

            // Counteract the original cube's nonuniform scale so wheel circles stay round.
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
            Material glass = NewMaterial(new Color32(29, 43, 65, 255));
            Material rubber = NewMaterial(new Color32(14, 17, 24, 255));
            Material chrome = NewMaterial(new Color32(147, 152, 174, 255));
            Material headlight = NewMaterial(new Color32(255, 237, 196, 255));
            Material brakeLight = NewMaterial(new Color32(237, 54, 71, 255));
            Material neon = NewMaterial(new Color32(162, 48, 204, 255));

            Part(visualRoot.transform, "Painted Coupe Body",
                new Vector3(0, -.18f, 0), new Vector3(1.95f, .62f, 3.75f), carPaint);
            Part(visualRoot.transform, "Sloping Coupe Cabin",
                new Vector3(0, .30f, -.22f), new Vector3(1.64f, .68f, 1.96f), carPaint);
            Part(visualRoot.transform, "Front Windshield",
                new Vector3(0, .34f, .76f), new Vector3(1.43f, .43f, .09f), glass);
            Part(visualRoot.transform, "Rear Window",
                new Vector3(0, .34f, -1.16f), new Vector3(1.43f, .43f, .09f), glass);
            Part(visualRoot.transform, "Front Splitter",
                new Vector3(0, -.45f, 1.85f), new Vector3(1.98f, .15f, .25f), rubber);
            Part(visualRoot.transform, "Rear Diffuser",
                new Vector3(0, -.44f, -1.88f), new Vector3(1.91f, .13f, .22f), rubber);
            Part(visualRoot.transform, "Rear Wing",
                new Vector3(0, .32f, -1.7f), new Vector3(2.2f, .12f, .42f), rubber);
            Part(visualRoot.transform, "Rear Wing Supports",
                new Vector3(0, .10f, -1.68f), new Vector3(.23f, .47f, .24f), chrome);
            Part(visualRoot.transform, "Purple Underbody Accent",
                new Vector3(0, -.48f, .1f), new Vector3(1.4f, .08f, 2.8f), neon);

            foreach (int side in new[] { -1, 1 })
            {
                foreach (int axle in new[] { -1, 1 })
                {
                    var wheel = Part(visualRoot.transform, "Tire",
                        new Vector3(side * 1.07f, -.47f, axle * 1.19f),
                        new Vector3(.70f, .23f, .70f), rubber, PrimitiveType.Cylinder);
                    wheel.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                    var hub = Part(visualRoot.transform, "Wheel Hub",
                        new Vector3(side * 1.18f, -.47f, axle * 1.19f),
                        new Vector3(.37f, .24f, .37f), chrome, PrimitiveType.Cylinder);
                    hub.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                }
                Part(visualRoot.transform, "Headlight",
                    new Vector3(side * .72f, -.13f, 1.86f),
                    new Vector3(.38f, .18f, .12f), headlight);
                Part(visualRoot.transform, "Tail Light",
                    new Vector3(side * .73f, -.13f, -1.86f),
                    new Vector3(.38f, .18f, .12f), brakeLight);
            }
            ApplyPaint();
            Debug.Log("DRIP_KINGS_CAR_VISUAL: Basic coupe, wheels, wing and lights fitted over original physics body.");
        }

        private GameObject Part(Transform parent, string name, Vector3 localPosition,
            Vector3 scale, Material material, PrimitiveType type = PrimitiveType.Cube)
        {
            GameObject result = GameObject.CreatePrimitive(type);
            result.name = name;
            result.transform.SetParent(parent, false);
            result.transform.localPosition = localPosition;
            result.transform.localScale = scale;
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

        private void Update()
        {
            if (appliedColorIndex != LocalGarage.SavedPaintIndex)
                ApplyPaint();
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
            foreach (Material material in ownedMaterials)
                if (material != null) Destroy(material);
        }
    }
}
