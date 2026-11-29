using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// First playable road-and-building district, added at runtime to the existing
    /// checkpoint scene. No scene overwrite or third-party models/assets required.
    /// Positions align with the four current checkpoint gates (0,-10), (0,15),
    /// (25,15), (25,-10) and the existing 0,-30 start.
    /// </summary>
    public sealed class RaceDistrictStreets : MonoBehaviour
    {
        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static readonly Color Asphalt = new Color32(36, 39, 48, 255);
        private static readonly Color Stripes = new Color32(235, 193, 77, 255);
        private static readonly Color Sidewalk = new Color32(87, 92, 106, 255);
        private static readonly Color Window = new Color32(64, 115, 155, 255);
        private static readonly Color Trim = new Color32(178, 48, 204, 255);

        public static Vector3[] CheckpointPositions => new[]
        {
            new Vector3(0f, 2f, -10f),
            new Vector3(0f, 2f, 15f),
            new Vector3(25f, 2f, 15f),
            new Vector3(25f, 2f, -10f)
        };

        private void Awake()
        {
            // Existing ground still handles road collisions; thin asphalt is visible only.
            Road("WEST MAIN", new Vector3(0, 0.035f, -7), new Vector3(12, 0.07f, 54));
            Road("EAST MAIN", new Vector3(25, 0.035f, -7), new Vector3(12, 0.07f, 54));
            Road("NORTH CONNECTOR", new Vector3(12.5f, 0.035f, 15), new Vector3(38, 0.07f, 12));
            Road("SOUTH CONNECTOR", new Vector3(12.5f, 0.035f, -29), new Vector3(38, 0.07f, 12));

            for (int z = -28; z <= 11; z += 6)
            {
                Stripe(new Vector3(0, 0.078f, z), new Vector3(.24f, .016f, 2.35f));
                Stripe(new Vector3(25, 0.078f, z), new Vector3(.24f, .016f, 2.35f));
            }
            for (int x = 6; x < 25; x += 6)
            {
                Stripe(new Vector3(x, 0.078f, 15), new Vector3(2.35f, .016f, .24f));
                Stripe(new Vector3(x, 0.078f, -29), new Vector3(2.35f, .016f, .24f));
            }

            // Sidewalks on outer edges; deliberately no collision so checkpoints
            // remain reachable while handling and placement are under development.
            for (int x = -1; x <= 1; x += 2)
            {
                Strip("West curb", new Vector3(x * 7.2f, .16f, -7),
                    new Vector3(.8f, .32f, 53f), Sidewalk);
                Strip("East curb", new Vector3(25 + x * 7.2f, .16f, -7),
                    new Vector3(.8f, .32f, 53f), Sidewalk);
            }

            // Center block and surrounding skyline give players motion references
            // and identifiable automotive destinations, without blocking the roads.
            Building("MECHANIC SHOP", new Vector3(12.5f, 0, -12), new Vector3(9f, 6.2f, 10f),
                new Color32(58, 61, 78, 255), true);
            Building("PARTS / TIRE SHOP", new Vector3(12.5f, 0, 4), new Vector3(9f, 7.5f, 9f),
                new Color32(65, 62, 79, 255), true);
            Building("GAS STATION", new Vector3(-15f, 0, -14f), new Vector3(12f, 5f, 13f),
                new Color32(63, 70, 90, 255), true);
            Building("SHOWROOM", new Vector3(40f, 0, -8f), new Vector3(12f, 7f, 15f),
                new Color32(48, 63, 83, 255), true);
            Building("OFFICE TOWER", new Vector3(-18f, 0, 15), new Vector3(13f, 18f, 12f),
                new Color32(48, 57, 80, 255), false);
            Building("HOTEL", new Vector3(41f, 0, 17), new Vector3(11f, 22f, 14f),
                new Color32(53, 58, 83, 255), false);
            Building("WAREHOUSE", new Vector3(12.5f, 0, -48), new Vector3(20f, 9f, 11f),
                new Color32(69, 62, 78, 255), false);

            StreetLight(new Vector3(-8f, 0, -23f));
            StreetLight(new Vector3(33f, 0, -23f));
            StreetLight(new Vector3(-8f, 0, 9f));
            StreetLight(new Vector3(33f, 0, 9f));
            Debug.Log("DRIP_KINGS_DISTRICT: Built 4 road sections, 7 structures and 4 streetlights.");
        }

        private void Road(string name, Vector3 position, Vector3 scale)
        {
            AddBlock(name + " asphalt", position, scale, Asphalt, false);
        }

        private void Stripe(Vector3 position, Vector3 scale)
        {
            AddBlock("DASHED LANE MARKING", position, scale, Stripes, false);
        }

        private void Strip(string name, Vector3 position, Vector3 scale, Color tint)
        {
            AddBlock(name, position, scale, tint, false);
        }

        private void Building(string name, Vector3 ground, Vector3 size, Color tint, bool commercial)
        {
            GameObject box = AddBlock(name, ground + Vector3.up * (size.y / 2), size, tint, true);
            // Front windows and bright trim are intentionally visual, not additional colliders.
            float face = ground.z - size.z / 2f - .03f;
            float columns = Mathf.Floor(size.x / 2.6f);
            for (int i = 0; i < columns; i++)
            {
                float x = ground.x - size.x / 2f + 1.4f + i * 2.5f;
                for (float y = 1.9f; y < size.y - 1f; y += 3f)
                    AddBlock(name + " facade window",
                        new Vector3(x, y, face), new Vector3(1.4f, 1.3f, .03f),
                        Window, false);
            }
            AddBlock(name + " purple fascia",
                new Vector3(ground.x, Mathf.Min(size.y - .4f, commercial ? 3.8f : size.y - .4f), face - .05f),
                new Vector3(size.x + .1f, .24f, .12f), Trim, false);
            if (commercial)
            {
                var title = new GameObject(name + " signage");
                title.transform.SetParent(box.transform.parent, true);
                title.transform.position = new Vector3(ground.x, 4.05f, face - .18f);
                title.transform.rotation = Quaternion.Euler(0, 180, 0);
                var lettering = title.AddComponent<TextMesh>();
                lettering.text = name;
                lettering.anchor = TextAnchor.MiddleCenter;
                lettering.alignment = TextAlignment.Center;
                lettering.characterSize = .42f;
                lettering.fontSize = 52;
                lettering.color = new Color32(255, 206, 112, 255);
            }
        }

        private void StreetLight(Vector3 ground)
        {
            AddBlock("Streetlight pole", ground + Vector3.up * 3.8f,
                new Vector3(.15f, 7.6f, .15f), Sidewalk, false);
            AddBlock("Streetlight lamp", ground + Vector3.up * 7.45f,
                new Vector3(1.2f, .25f, 1.2f), Stripes, false);
            // Keep only baked-looking highlight color; dynamic point lights are costly.
        }

        private GameObject AddBlock(string name, Vector3 position, Vector3 scale,
            Color color, bool collision)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(transform, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            var renderer = box.GetComponent<Renderer>();
            renderer.sharedMaterial = MaterialFor(color);
            if (!collision)
            {
                Collider collider = box.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
            }
            return box;
        }

        private Material MaterialFor(Color tint)
        {
            string key = ColorUtility.ToHtmlStringRGBA(tint);
            if (materials.TryGetValue(key, out Material existing)) return existing;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            materials.Add(key, material);
            return material;
        }

        private void OnDestroy()
        {
            foreach (var material in materials.Values)
                if (material != null) Destroy(material);
        }
    }
}
