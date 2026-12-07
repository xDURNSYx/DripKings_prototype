#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>Standalone game builds always open on the branded title menu.</summary>
    public static class MvpWindowsBuild
    {
        [MenuItem("Drip Kings/MVP/Build Windows Development Player")]
        public static void Build() => BuildTo(Path.Combine("Builds", "MVP"));

        // Keep the previously verified Windows executable intact during menu development.
        [MenuItem("Drip Kings/MVP/Build Branded Menu Preview")]
        public static void BuildMenuPreview() => BuildTo(Path.Combine("Builds", "MVPMenu"));

        // Produce a fresh build without touching a running or previously verified executable.
        [MenuItem("Drip Kings/MVP/Build Timestamped Windows Preview")]
        public static void BuildTimestampedPreview() => BuildTo(Path.Combine("Builds", "MVP-preview-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")));

        private static void BuildTo(string outputFolder)
        {
            const string menuScene = "Assets/DripKings_StartMenu.unity";
            const string raceScene = "Assets/DripKings_MVP_Test.unity";
            if (!File.Exists(menuScene) || !File.Exists(raceScene))
                throw new FileNotFoundException("Install the branded menu and preserve the MVP race scene before building.");

            if (Directory.Exists(outputFolder))
                throw new IOException(outputFolder + " already exists. Preserve or rename before generating a new build.");

            Directory.CreateDirectory(outputFolder);
            string executable = Path.Combine(outputFolder, "DripKings.exe");

            var scenes = new System.Collections.Generic.List<string> { menuScene, raceScene };
            // The Panama City Beach coast run ships when its scene has been generated.
            const string coastRunScene = "Assets/Scenes/PanamaCityBeach.unity";
            if (File.Exists(coastRunScene)) scenes.Add(coastRunScene);

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = executable,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development | BuildOptions.AllowDebugging
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null || report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed. Inspect the Unity Editor build report.");

            Debug.Log("DRIP_KINGS_MVP_BUILD_PASS: " + executable + " | bytes: " + report.summary.totalSize);
            Debug.Log("DRIP_KINGS_MENU_BUILD_PASS: " + string.Join(", ", scenes));
        }
    }
}
#endif
