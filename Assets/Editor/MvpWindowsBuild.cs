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
        /// <summary>
        /// Which flavour of player a menu item asks for. Development was hardcoded into
        /// the one build routine here, on every menu item including the coast run, so no
        /// release player could be produced at all: a development player carries the
        /// profiler hook and the managed script debugger, ships Burst debug symbols and
        /// turns on the graphics debug layer. Right for a build being diagnosed, wrong for
        /// one handed to a beta tester. The flavour is now declared per build plan.
        /// </summary>
        internal enum BuildFlavour
        {
            Development,
            Release
        }

        /// <summary>The player flags each flavour builds with.</summary>
        internal static BuildOptions FlagsFor(BuildFlavour flavour) =>
            flavour == BuildFlavour.Release
                ? BuildOptions.None
                : BuildOptions.Development | BuildOptions.AllowDebugging;

        /// <summary>
        /// One menu item's build, declared rather than inlined so the smoke suite can
        /// read every flavour without running a build, which takes minutes and cannot
        /// happen inside the verification gate.
        /// </summary>
        internal sealed class BuildPlan
        {
            public BuildPlan(string menuItemName, string folderPrefix, bool timestamped,
                             BuildFlavour flavour, bool coastRunFirst)
            {
                MenuItemName = menuItemName;
                FolderPrefix = folderPrefix;
                Timestamped = timestamped;
                Flavour = flavour;
                CoastRunFirst = coastRunFirst;
            }

            public string MenuItemName { get; }
            public string FolderPrefix { get; }
            public bool Timestamped { get; }
            public BuildFlavour Flavour { get; }
            public bool CoastRunFirst { get; }

            public BuildOptions Options => FlagsFor(Flavour);

            /// <summary>Where this plan writes, resolved at the moment the build starts.</summary>
            public string ResolveOutputFolder() => Path.Combine(
                "Builds", Timestamped ? FolderPrefix + "-" + Stamp() : FolderPrefix);
        }

        // Every release plan is timestamped on purpose: BuildTo refuses a folder that
        // already exists, so a release build at a fixed path would succeed once on a
        // machine and throw on every attempt after it.
        internal static readonly BuildPlan DevelopmentPlayer =
            new BuildPlan("Build Windows Development Player", "MVP", false, BuildFlavour.Development, false);

        internal static readonly BuildPlan ReleasePlayer =
            new BuildPlan("Build Windows Release Player", "MVP-release", true, BuildFlavour.Release, false);

        internal static readonly BuildPlan MenuPreview =
            new BuildPlan("Build Branded Menu Preview", "MVPMenu", false, BuildFlavour.Development, false);

        internal static readonly BuildPlan TimestampedPreview =
            new BuildPlan("Build Timestamped Windows Preview", "MVP-preview", true, BuildFlavour.Development, false);

        internal static readonly BuildPlan CoastRunPreview =
            new BuildPlan("Build Coast Run Preview", "CoastRun-preview", true, BuildFlavour.Development, true);

        internal static readonly BuildPlan CoastRunRelease =
            new BuildPlan("Build Coast Run Release", "CoastRun-release", true, BuildFlavour.Release, true);

        /// <summary>
        /// Every plan a menu item below drives. The smoke suite counts the class's
        /// <see cref="MenuItem"/> methods against this roster, so a menu item added
        /// without a declared flavour fails the gate rather than quietly inheriting one.
        /// </summary>
        internal static readonly BuildPlan[] Plans =
        {
            DevelopmentPlayer, ReleasePlayer, MenuPreview,
            TimestampedPreview, CoastRunPreview, CoastRunRelease
        };

        [MenuItem("Drip Kings/MVP/Build Windows Development Player")]
        public static void Build() => BuildTo(DevelopmentPlayer);

        // The player a beta tester should be handed: no profiler hook, no script
        // debugger, no Burst debug symbols, no graphics debug layer.
        [MenuItem("Drip Kings/MVP/Build Windows Release Player")]
        public static void BuildRelease() => BuildTo(ReleasePlayer);

        // Keep the previously verified Windows executable intact during menu development.
        [MenuItem("Drip Kings/MVP/Build Branded Menu Preview")]
        public static void BuildMenuPreview() => BuildTo(MenuPreview);

        // Produce a fresh build without touching a running or previously verified executable.
        [MenuItem("Drip Kings/MVP/Build Timestamped Windows Preview")]
        public static void BuildTimestampedPreview() => BuildTo(TimestampedPreview);

        // Boots straight onto the Panama City Beach coast run, skipping the menu, so the
        // track can be driven directly. The menu build reaches only DripKings_MVP_Test.
        [MenuItem("Drip Kings/MVP/Build Coast Run Preview")]
        public static void BuildCoastRunPreview() => BuildTo(CoastRunPreview);

        // The coast run is the thing a tester is actually asked to drive, and it had no
        // release path either.
        [MenuItem("Drip Kings/MVP/Build Coast Run Release")]
        public static void BuildCoastRunRelease() => BuildTo(CoastRunRelease);

        private static string Stamp() => DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");

        private static void BuildTo(BuildPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            const string menuScene = "Assets/DripKings_StartMenu.unity";
            const string raceScene = "Assets/DripKings_MVP_Test.unity";
            if (!File.Exists(menuScene) || !File.Exists(raceScene))
                throw new FileNotFoundException("Install the branded menu and preserve the MVP race scene before building.");

            string outputFolder = plan.ResolveOutputFolder();
            if (Directory.Exists(outputFolder))
                throw new IOException(outputFolder + " already exists. Preserve or rename before generating a new build.");

            Directory.CreateDirectory(outputFolder);
            string executable = Path.Combine(outputFolder, "DripKings.exe");

            // The Panama City Beach coast run ships when its scene has been generated.
            const string coastRunScene = "Assets/Scenes/PanamaCityBeach.unity";
            bool haveCoastRun = File.Exists(coastRunScene);
            if (plan.CoastRunFirst && !haveCoastRun)
                throw new FileNotFoundException("Generate " + coastRunScene + " before building a coast run preview.");

            // Unity opens scene index 0, so putting the coast run first boots straight onto it.
            var scenes = new System.Collections.Generic.List<string>();
            if (plan.CoastRunFirst) scenes.Add(coastRunScene);
            scenes.Add(menuScene);
            scenes.Add(raceScene);
            if (haveCoastRun && !plan.CoastRunFirst) scenes.Add(coastRunScene);

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = executable,
                target = BuildTarget.StandaloneWindows64,
                options = plan.Options
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null || report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed. Inspect the Unity Editor build report.");

            // The flavour is logged because the two players are indistinguishable from the
            // folder alone once a build has been copied somewhere, and handing a tester a
            // development player is the mistake this item exists to prevent.
            Debug.Log("DRIP_KINGS_MVP_BUILD_PASS: " + executable +
                " | flavour: " + plan.Flavour.ToString().ToLowerInvariant() +
                " | options: " + plan.Options +
                " | bytes: " + report.summary.totalSize);
            Debug.Log("DRIP_KINGS_MENU_BUILD_PASS: " + string.Join(", ", scenes));
        }
    }
}
#endif
