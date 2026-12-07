using UnityEngine;
using UnityEngine.Rendering;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>
    /// Scene entry point for the west-end to east-end-bridge coast run. Builds the
    /// whole city at load time, places the car on the west end, configures the
    /// checkpoint race with every landmark gate, and sets the beach lighting mood.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class PcbCoastRunner : MonoBehaviour
    {
        [SerializeField] private CheckpointRace race;
        [SerializeField] private LocalGarage garage;
        [SerializeField] private Transform car;
        [SerializeField] private int seed = 20240607;
        [SerializeField] private bool placeCarAtStart = true;

        public PcbRoute Route { get; private set; }
        public PcbRaceCourse.Gate[] Gates { get; private set; }
        public PcbCityResult City { get; private set; }
        public bool Built { get; private set; }

        private PcbPalette palette;
        private Material runtimeSkybox;
        private float previousShadowDistance = 40f;

        public void Configure(CheckpointRace targetRace, LocalGarage targetGarage, Transform targetCar)
        {
            race = targetRace;
            garage = targetGarage;
            car = targetCar;
        }

        private void Awake()
        {
            Build();
        }

        private void OnDestroy()
        {
            QualitySettings.shadowDistance = previousShadowDistance;
            if (palette != null) palette.Dispose();
            palette = null;
            if (runtimeSkybox != null)
            {
                Destroy(runtimeSkybox);
                runtimeSkybox = null;
            }
        }

        /// <summary>Builds the world. Also callable from an Edit Mode test.</summary>
        public void Build()
        {
            if (Built) return;
            Built = true;

            // Resolve the race before the gates are built: PcbRaceCourse wires every
            // checkpoint trigger to it, so a late lookup would leave them inert.
            if (race == null) race = FindFirstObjectByType<CheckpointRace>();

            Route = new PcbRoute();
            palette = new PcbPalette();

            var root = new GameObject("Panama City Beach").transform;
            root.SetParent(transform, false);

            City = PcbCityBuilder.Build(Route, palette, root, seed);
            Gates = PcbRaceCourse.Build(Route, palette, root, race);

            ApplyEnvironment();
            PrepareCar();
            PrepareRace();
            AttachHud();

            Debug.Log("DRIP_KINGS_PCB_CITY: " + City.Renderers + " draw batches, " + City.Vertices
                + " vertices, route " + Mathf.RoundToInt(Route.Length) + " m, " + Gates.Length
                + " gates, " + PcbRoute.Landmarks[0].Name + " -> " + PcbRoute.Landmarks[PcbRoute.Landmarks.Length - 1].Name);
        }

        private void PrepareRace()
        {
            if (race == null) return;
            if (garage != null) race.Configure(garage);
            race.SetCheckpointCount(PcbRoute.GateCount);
            // The coast run draws its own landmark HUD; hide the stock lap readout.
            race.SetHudVisible(false);
            race.ResetRace();
        }

        private void PrepareCar()
        {
            if (car == null)
            {
                ArcadeCarController controller = FindFirstObjectByType<ArcadeCarController>();
                if (controller != null) car = controller.transform;
            }
            if (car == null) return;

            if (car.GetComponent<RaceCarVisuals>() == null) car.gameObject.AddComponent<RaceCarVisuals>();
            if (car.GetComponent<RaceHandlingFeedback>() == null) car.gameObject.AddComponent<RaceHandlingFeedback>();
            if (placeCarAtStart) PlaceCarAtStart();
        }

        private void PlaceCarAtStart()
        {
            PcbRouteSample start = Route.SampleAt(PcbRoute.StartStation);
            // Right-hand lane heading east: the Gulf is on the driver's right.
            // Lane centres are at 1.75 m and 5.25 m from the centre line; spawn in the
            // outer lane rather than straddling the dashed divider at 3.5 m.
            Vector3 position = start.Offset(-5.25f, 0.95f);
            Quaternion rotation = start.Rotation;

            var body = car.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.position = position;
                body.rotation = rotation;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            car.SetPositionAndRotation(position, rotation);
            Physics.SyncTransforms();
        }

        private void AttachHud()
        {
            if (race == null || car == null || Gates == null) return;
            var hudObject = new GameObject("PCB Coast Run HUD");
            hudObject.transform.SetParent(transform, false);
            var hud = hudObject.AddComponent<PcbRaceHud>();
            hud.Configure(race, Route, Gates, car);
        }

        private void ApplyEnvironment()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 380f;
            RenderSettings.fogEndDistance = 3200f;
            RenderSettings.fogColor = new Color32(188, 208, 218, 255);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(180, 202, 216, 255);
            RenderSettings.ambientEquatorColor = new Color32(206, 198, 182, 255);
            RenderSettings.ambientGroundColor = new Color32(126, 118, 100, 255);

            Light sun = FindSun();
            if (sun == null)
            {
                var sunObject = new GameObject("PCB Sun");
                sunObject.transform.SetParent(transform, false);
                sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            // Late-afternoon Florida light: low enough for long shadows, high enough to read the road.
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(32f, -54f, 0f);
            sun.color = new Color32(255, 238, 208, 255);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sun;

            EnsureSkybox();

            previousShadowDistance = QualitySettings.shadowDistance;
            QualitySettings.shadowDistance = Mathf.Max(previousShadowDistance, 220f);
            QualitySettings.shadowCascades = Mathf.Max(QualitySettings.shadowCascades, 4);
        }

        private static Light FindSun()
        {
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light light in lights)
                if (light != null && light.type == LightType.Directional) return light;
            return null;
        }

        private void EnsureSkybox()
        {
            if (RenderSettings.skybox != null) return;
            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return;

            var sky = new Material(shader) { name = "PCB Procedural Sky" };
            if (sky.HasProperty("_SunDisk")) sky.SetFloat("_SunDisk", 2f);
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.045f);
            if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 4f);
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.68f);
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.54f, 0.68f, 0.84f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.34f, 0.38f, 0.40f));
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.35f);
            RenderSettings.skybox = sky;
            runtimeSkybox = sky;
        }
    }
}
