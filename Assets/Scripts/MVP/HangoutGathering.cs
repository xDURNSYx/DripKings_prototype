using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The yard itself, built into the test district at runtime: the tarmac, the lights, the
    /// sign, and tonight's cars parked along the warehouse face.
    ///
    /// <para>Deliberately thin. Every decision about <i>where</i> a car stands and <i>who</i>
    /// is out there belongs to <see cref="StreetHangout"/>, which is pure arithmetic a batch
    /// gate can walk; this component only turns those answers into boxes. That is the same
    /// split the build prune made between choosing which folders to keep and deleting them,
    /// and it is why the yard's geometry is covered by a suite at all - nothing in batch mode
    /// can look at a scene, but it can check every space is distinct, roomy and inside the
    /// yard before a single cube exists.</para>
    ///
    /// <para>Built from primitives in the style of <see cref="RaceDistrictStreets"/>, which
    /// builds the district this sits in, rather than from <see cref="CarBodyMesh"/>: a parked
    /// car here is scenery, and the procedural body belongs to the car the player drives.
    /// There is no third-party art in the project, which is an owner decision further down the
    /// queue.</para>
    ///
    /// <para>Redrawn rather than ticked. <see cref="SimulationClock"/> has no real-time tick on
    /// purpose, so polling the date every frame would mean a save read every frame; the hub
    /// calls <see cref="Refresh"/> when it moves the clock, and the yard redraws only when the
    /// night or the hour it was drawn for has actually changed.</para>
    /// </summary>
    public sealed class HangoutGathering : MonoBehaviour
    {
        private static readonly Color Tarmac = new Color32(28, 30, 38, 255);
        private static readonly Color Paint = new Color32(235, 193, 77, 255);
        private static readonly Color Pole = new Color32(87, 92, 106, 255);
        private static readonly Color Glass = new Color32(40, 52, 68, 255);

        // One tint per space rather than per racer, so a cast reordered tomorrow does not
        // repaint somebody's car. Picked to read apart at night under one lamp.
        private static readonly Color[] Bodies =
        {
            new Color32(142, 142, 148, 255),
            new Color32(26, 26, 30, 255),
            new Color32(120, 72, 44, 255),
            new Color32(66, 104, 132, 255),
            new Color32(188, 188, 196, 255),
            new Color32(96, 54, 108, 255)
        };

        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private Transform cars;
        private int drawnNight = int.MinValue;
        private bool drawnOpen;

        /// <summary>Redraws any yard in the live scene. Called by the hub when it moves the clock.</summary>
        public static void RefreshLive()
        {
            HangoutGathering yard = FindFirstObjectByType<HangoutGathering>();
            if (yard != null) yard.Refresh();
        }

        private void Awake()
        {
            BuildLot();
            Redraw();
        }

        /// <summary>
        /// Redraws tonight's cars if the night or the hour has moved on since they were parked.
        /// Cheap to call: it reads the clock once and returns when nothing has changed.
        /// </summary>
        public void Refresh()
        {
            if (drawnNight == SimulationClock.Day && drawnOpen == StreetHangout.OpenNow) return;
            Redraw();
        }

        private void Redraw()
        {
            drawnNight = SimulationClock.Day;
            drawnOpen = StreetHangout.OpenNow;

            if (cars != null)
            {
                for (int i = cars.childCount - 1; i >= 0; i--)
                {
                    GameObject child = cars.GetChild(i).gameObject;
                    child.SetActive(false);
                    Destroy(child);
                }
            }

            // An empty yard in daylight is the yard working, not the yard broken: the cars come
            // out after dark and nothing is faked in between.
            if (!drawnOpen) return;

            int[] here = StreetHangout.PresentOn(drawnNight);
            int parked = 0;
            for (int i = 0; i < here.Length && i < StreetHangout.SlotCount; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(here[i]);
                if (racer == null) continue;
                ParkCar(racer.Name, i);
                parked++;
            }

            Debug.Log("DRIP_KINGS_HANGOUT: night " + drawnNight + ", " + parked +
                " cars parked at " + StreetHangout.VenueName + ".");
        }

        private void BuildLot()
        {
            Vector3 center = StreetHangout.LotCenter;
            Vector2 size = StreetHangout.LotSize;

            AddBlock("Hangout tarmac", center + Vector3.up * 0.03f,
                new Vector3(size.x, 0.06f, size.y), Tarmac, false);

            // A painted line per space, so the yard reads as a lot even with nobody in it.
            for (int i = 0; i < StreetHangout.SlotCount; i++)
            {
                Vector3 slot = StreetHangout.SlotPosition(i);
                AddBlock("Hangout bay line", new Vector3(slot.x - StreetHangout.SlotSpacing * 0.5f,
                        0.07f, slot.z), new Vector3(0.12f, 0.02f, 4.6f), Paint, false);
            }
            Vector3 last = StreetHangout.SlotPosition(StreetHangout.SlotCount - 1);
            AddBlock("Hangout bay line", new Vector3(last.x + StreetHangout.SlotSpacing * 0.5f,
                    0.07f, last.z), new Vector3(0.12f, 0.02f, 4.6f), Paint, false);

            Lamp(new Vector3(center.x - size.x * 0.5f + 1.2f, 0f, center.z + size.y * 0.5f - 1f));
            Lamp(new Vector3(center.x + size.x * 0.5f - 1.2f, 0f, center.z + size.y * 0.5f - 1f));

            Sign(StreetHangout.VenueName, new Vector3(center.x, 5.6f,
                StreetHangout.WarehouseFaceZ + 0.3f), 0.5f);

            cars = new GameObject("Hangout cars").transform;
            cars.SetParent(transform, false);
        }

        private void ParkCar(string name, int slot)
        {
            Vector3 stand = StreetHangout.SlotPosition(slot);
            Color body = Bodies[slot % Bodies.Length];

            AddBlock(name + " body", stand + new Vector3(0f, 0.62f, 0f),
                new Vector3(1.86f, 0.74f, 4.2f), body, false, cars);
            AddBlock(name + " cabin", stand + new Vector3(0f, 1.26f, -0.18f),
                new Vector3(1.6f, 0.58f, 2.1f), Glass, false, cars);
            AddBlock(name + " tail", stand + new Vector3(0f, 0.78f, 2.12f),
                new Vector3(1.5f, 0.14f, 0.1f), Paint, false, cars);

            Sign(name, stand + new Vector3(0f, 2.3f, 0f), 0.3f, cars);
        }

        private void Lamp(Vector3 ground)
        {
            AddBlock("Hangout lamp pole", ground + Vector3.up * 3.4f,
                new Vector3(0.14f, 6.8f, 0.14f), Pole, false);
            AddBlock("Hangout lamp head", ground + Vector3.up * 6.7f,
                new Vector3(1.1f, 0.22f, 1.1f), Paint, false);
        }

        private void Sign(string text, Vector3 position, float size, Transform parent = null)
        {
            var board = new GameObject("Hangout sign " + text);
            board.transform.SetParent(parent != null ? parent : transform, false);
            board.transform.position = position;
            // Facing the road, which is the way a car arrives: the warehouse is behind.
            board.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var lettering = board.AddComponent<TextMesh>();
            lettering.text = text;
            lettering.anchor = TextAnchor.MiddleCenter;
            lettering.alignment = TextAlignment.Center;
            lettering.characterSize = size;
            lettering.fontSize = 48;
            lettering.color = Paint;
        }

        private GameObject AddBlock(string name, Vector3 position, Vector3 scale, Color color,
            bool collision, Transform parent = null)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent != null ? parent : transform, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = MaterialFor(color);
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
            var material = new Material(shader);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            materials.Add(key, material);
            return material;
        }

        private void OnDestroy()
        {
            foreach (Material material in materials.Values)
                if (material != null) Destroy(material);
        }
    }
}
