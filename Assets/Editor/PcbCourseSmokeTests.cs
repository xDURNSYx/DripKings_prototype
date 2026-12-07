#if UNITY_EDITOR
using System;
using DripKings.MVP;
using DripKings.MVP.PanamaCity;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Deterministic Edit Mode checks for the Panama City Beach coast run: the route
    /// maths, the landmark gates, the generated city meshes and the race wiring.
    /// Callable from the menu or with Unity -executeMethod.
    /// </summary>
    public static class PcbCourseSmokeTests
    {
        [MenuItem("Drip Kings/World/Run Panama City Beach Smoke Tests")]
        public static void Run()
        {
            var root = new GameObject("PCB Smoke Root");
            PcbPalette palette = null;
            try
            {
                var route = new PcbRoute();
                Check(route.Length > PcbRoute.FinishStation + 100f, "route reaches past the finish gate");
                Check(route.Length > 6000f, "route is a full-length coast run");

                // Sampling stays continuous and finite.
                Vector3 previous = route.SampleAt(0f).Position;
                for (float s = 2f; s < route.Length; s += 50f)
                {
                    Vector3 point = route.SampleAt(s).Position;
                    Check(!float.IsNaN(point.x) && !float.IsNaN(point.y) && !float.IsNaN(point.z),
                        "sample " + s + " is finite");
                    Check(Vector3.Distance(point, previous) < 60f, "sample " + s + " is continuous");
                    previous = point;
                }

                Check(route.SampleAt(0f).Position.y < 0.15f, "west end starts at sea level");
                Check(route.SampleAt(PcbRoute.FinishStation).Position.y > 12f,
                    "finish is on the raised bridge span");
                Check(route.SampleAt(4000f).Forward.z < 0.5f, "the coast still runs east before the turn");
                Check(route.SampleAt(4200f).Forward.z < 0.65f, "the route begins turning north at the east end");
                Check(route.SampleAt(5200f).Forward.z > 0.8f, "the bay crossing runs northeast across the water");

                // Lateral placement follows the route's inland normal.
                PcbRouteSample mid = route.SampleAt(2000f);
                Vector3 offset = mid.Offset(10f, 0f) - mid.Position;
                Check(Mathf.Abs(Vector3.Dot(offset, mid.Inland) - 10f) < 0.01f, "lateral offset is exact");
                Check(Mathf.Abs(offset.y) < 0.01f, "lateral offset stays level");

                foreach (float station in new[] { 0f, 500f, 2000f, 4200f, 6000f })
                {
                    float found = route.ClosestStation(route.SampleAt(station).Position);
                    Check(Mathf.Abs(found - station) <= 4f, "closest station round-trips at " + station);
                }

                // Landmarks: strictly increasing, west end first, bridge finish last.
                Check(PcbRoute.Landmarks.Length == 13, "start banner plus twelve gates");
                Check(PcbRoute.GateCount == 12, "twelve checkpoint gates");
                Check(PcbRoute.Landmarks[0].Name.Contains("WEST END"), "first landmark is the west end");
                Check(PcbRoute.Landmarks[PcbRoute.Landmarks.Length - 1].Name.Contains("BRIDGE"),
                    "last landmark is the east end bridge");
                for (int i = 1; i < PcbRoute.Landmarks.Length; i++)
                {
                    float gap = PcbRoute.Landmarks[i].Distance - PcbRoute.Landmarks[i - 1].Distance;
                    Check(gap >= 300f, "gate " + i + " is at least 300 m from the previous gate");
                }
                Check(PcbRoute.Gate(PcbRoute.GateCount - 1).Distance == PcbRoute.FinishStation,
                    "final gate sits at the finish station");

                // Palette textures and materials exist for every role.
                palette = new PcbPalette();
                foreach (PcbRole role in Enum.GetValues(typeof(PcbRole)))
                {
                    Material material = palette.Get(role);
                    Check(material != null, "material exists for " + role);
                    Check(material.shader != null, "shader resolves for " + role);
                }

                // Build the real city into the temporary root.
                var city = PcbCityBuilder.Build(route, palette, root.transform, 20240607);
                Check(city.Renderers >= 40, "city is split into cullable spatial batches");
                Check(city.Vertices > 120000, "city has substantial geometry");
                Check(root.transform.childCount > 10, "city emits child objects");

                // Gates and their checkpoint triggers.
                var raceObject = new GameObject("PCB Smoke Race");
                var race = raceObject.AddComponent<CheckpointRace>();
                race.SetCheckpointCount(PcbRoute.GateCount);
                race.SetHudVisible(false);
                PcbRaceCourse.Gate[] gates = PcbRaceCourse.Build(route, palette, root.transform, race);
                Check(gates.Length == PcbRoute.GateCount, "a gate is built per landmark");
                Check(gates[0].Station == PcbRoute.Landmarks[1].Distance, "first gate matches landmark one");
                Check(gates[gates.Length - 1].IsFinish, "final gate is the finish");
                int triggers = 0;
                foreach (RaceCheckpoint checkpoint in root.GetComponentsInChildren<RaceCheckpoint>(true))
                    if (checkpoint != null) triggers++;
                Check(triggers == PcbRoute.GateCount, "one checkpoint trigger per gate");

                // Race wiring: twelve gates complete the run exactly once.
                race.ResetRace();
                for (int i = 0; i < PcbRoute.GateCount; i++) race.ReachCheckpoint(i);
                Check(race.Finished && race.CompletedLaps == 1, "twelve gates finish the coast run");
                race.ResetRace();
                for (int i = 0; i < PcbRoute.GateCount - 1; i++) race.ReachCheckpoint(i);
                Check(!race.Finished, "the run is unfinished before the bridge gate");
                race.ReachCheckpoint(PcbRoute.GateCount - 1);
                Check(race.Finished, "the bridge gate ends the run");

                race.ResetRace();
                Check(!race.Finished && race.NextCheckpoint == 0, "restart clears coast-run progress");

                UnityEngine.Object.DestroyImmediate(raceObject);
                Debug.Log("DRIP_KINGS_PCB_SMOKE_PASS: coast run route, city, gates and race wiring verified."
                    + " route=" + Mathf.RoundToInt(route.Length) + "m"
                    + " batches=" + city.Renderers
                    + " vertices=" + city.Vertices
                    + " triangles=" + city.Triangles
                    + " gates=" + gates.Length);
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_PCB_SMOKE_FAIL: " + exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                CleanUp(root, palette);
            }
        }

        private static void CleanUp(GameObject root, PcbPalette palette)
        {
            if (root != null)
            {
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                    if (filter != null && filter.sharedMesh != null)
                        UnityEngine.Object.DestroyImmediate(filter.sharedMesh);
                // Collider meshes are separate instances that no MeshFilter owns.
                foreach (MeshCollider collider in root.GetComponentsInChildren<MeshCollider>(true))
                    if (collider != null && collider.sharedMesh != null)
                        UnityEngine.Object.DestroyImmediate(collider.sharedMesh);
                UnityEngine.Object.DestroyImmediate(root);
            }
            palette?.Dispose();
        }

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("DRIP_KINGS_PCB_SMOKE_FAIL: " + label);
        }
    }
}
#endif
