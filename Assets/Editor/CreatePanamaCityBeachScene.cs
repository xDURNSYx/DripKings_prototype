#if UNITY_EDITOR
using System.IO;
using DripKings.MVP;
using DripKings.MVP.PanamaCity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Generates the Panama City Beach coast-run scene: a small shell scene whose
    /// geometry is built at load time by PcbCoastRunner. Safe to regenerate because
    /// nothing in it is hand-authored.
    /// </summary>
    public static class CreatePanamaCityBeachScene
    {
        private const string ScenePath = "Assets/Scenes/PanamaCityBeach.unity";
        private const string SkyPath = "Assets/Settings/PCB_Sky.mat";
        private const string MenuPath = "Assets/DripKings_StartMenu.unity";
        private const string TestTrackPath = "Assets/DripKings_MVP_Test.unity";

        [MenuItem("Drip Kings/World/Create Panama City Beach Scene")]
        public static void Create()
        {
            if (File.Exists(ScenePath))
            {
                Debug.LogWarning("Panama City Beach scene already exists. Use Drip Kings/World/Rebuild Panama City Beach Scene to regenerate it.");
                return;
            }
            Generate();
        }

        [MenuItem("Drip Kings/World/Rebuild Panama City Beach Scene")]
        public static void Rebuild()
        {
            Generate();
        }

        private static void Generate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var route = new PcbRoute();
            PcbRouteSample start = route.SampleAt(PcbRoute.StartStation);

            // Late-afternoon beach sun.
            var sunObject = new GameObject("Sun");
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color32(255, 238, 208, 255);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sunObject.transform.rotation = Quaternion.Euler(32f, -54f, 0f);

            // Car: the tested arcade cube body, dressed by RaceCarVisuals at runtime.
            var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
            car.name = "PCB Car";
            car.transform.SetPositionAndRotation(start.Offset(-5.25f, 0.95f), start.Rotation);
            car.transform.localScale = new Vector3(1.8f, 1f, 3.6f);
            var body = car.AddComponent<Rigidbody>();
            body.mass = 1200f;
            body.linearDamping = 0.02f;
            body.angularDamping = 0.05f;
            car.AddComponent<ArcadeCarController>();
            var garage = car.AddComponent<LocalGarage>();
            var garageSerialized = new SerializedObject(garage);
            garageSerialized.FindProperty("carRenderer").objectReferenceValue = car.GetComponent<Renderer>();
            garageSerialized.ApplyModifiedPropertiesWithoutUndo();

            var raceObject = new GameObject("PCB Race");
            var race = raceObject.AddComponent<CheckpointRace>();
            race.Configure(garage);
            race.SetCheckpointCount(PcbRoute.GateCount);

            var restart = car.AddComponent<MvpRaceRestart>();
            restart.Configure(race);

            var cameraObject = new GameObject("PCB Chase Camera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 9000f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.SetPositionAndRotation(
                start.Offset(-5.25f, 4.2f) - start.Forward * 9f, start.Rotation);
            cameraObject.AddComponent<ChaseCamera>().SetTarget(car.transform);

            var worldObject = new GameObject("Panama City Beach");
            var runner = worldObject.AddComponent<PcbCoastRunner>();
            runner.Configure(race, garage, car.transform);

            // Global grade for the coast run; see PcbLook for the settings and why.
            var postObject = new GameObject("PCB Post Processing");
            var volume = postObject.AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = PcbLook.EnsureProfile();

            // Sky and atmosphere are saved with the scene so it previews correctly
            // in the editor before Play, and so the skybox shader ships in builds.
            Material sky = EnsureSkyMaterial();
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 380f;
            RenderSettings.fogEndDistance = 3200f;
            RenderSettings.fogColor = new Color32(188, 208, 218, 255);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color32(180, 202, 216, 255);
            RenderSettings.ambientEquatorColor = new Color32(206, 198, 182, 255);
            RenderSettings.ambientGroundColor = new Color32(126, 118, 100, 255);

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            InstallBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("DRIP_KINGS_PCB_SCENE_CREATED: " + ScenePath + " | start "
                + start.Position + " | finish station " + PcbRoute.FinishStation
                + " m | route " + Mathf.RoundToInt(route.Length) + " m");
        }

        private static Material EnsureSkyMaterial()
        {
            var sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (sky == null)
            {
                Shader shader = Shader.Find("Skybox/Procedural");
                if (shader == null) shader = Shader.Find("Skybox/6 Sided");
                sky = new Material(shader);
                Directory.CreateDirectory("Assets/Settings");
                AssetDatabase.CreateAsset(sky, SkyPath);
            }
            if (sky.HasProperty("_SunDisk")) sky.SetFloat("_SunDisk", 2f);
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.045f);
            if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 4f);
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.68f);
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.54f, 0.68f, 0.84f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.34f, 0.38f, 0.40f));
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.35f);
            EditorUtility.SetDirty(sky);
            return sky;
        }

        private static void InstallBuildSettings()
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            if (File.Exists(MenuPath)) scenes.Add(new EditorBuildSettingsScene(MenuPath, true));
            if (File.Exists(TestTrackPath)) scenes.Add(new EditorBuildSettingsScene(TestTrackPath, true));
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path == ScenePath) continue;
                bool known = scenes.Exists(s => s.path == existing.path);
                if (!known) scenes.Add(existing);
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
