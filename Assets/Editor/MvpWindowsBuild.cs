#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using DripKings.MVP;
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
                             BuildFlavour flavour, bool coastRunFirst, bool testerTools)
            {
                MenuItemName = menuItemName;
                FolderPrefix = folderPrefix;
                Timestamped = timestamped;
                Flavour = flavour;
                CoastRunFirst = coastRunFirst;
                TesterTools = testerTools;
            }

            public string MenuItemName { get; }
            public string FolderPrefix { get; }
            public bool Timestamped { get; }
            public BuildFlavour Flavour { get; }
            public bool CoastRunFirst { get; }

            /// <summary>
            /// Whether this player carries the beta tester tools — today, the free-credits
            /// button on the tablet. A second axis from <see cref="Flavour"/> on purpose:
            /// the flavour decides debug flags and a beta player is a <i>release</i> player,
            /// so folding the two together is how the development refill ended up being the
            /// only credit tap in a game whose testers are handed a release build. Stated by
            /// every plan rather than defaulted, so a plan added later cannot say nothing and
            /// be read as a launch player by accident — or, worse, inherit the define.
            /// </summary>
            public bool TesterTools { get; }

            public BuildOptions Options => FlagsFor(Flavour);

            /// <summary>
            /// The defines compiled into this player on top of the project's own. The beta
            /// define is taken from <see cref="TesterCredits.BetaDefine"/> rather than spelled
            /// here, so the build and the button it switches on cannot drift apart over a
            /// rename. Passed per build rather than written into ProjectSettings, so building
            /// a beta player does not leave the define switched on for every build after it.
            /// </summary>
            public string[] ExtraScriptingDefines => TesterTools
                ? new[] { TesterCredits.BetaDefine }
                : Array.Empty<string>();

            /// <summary>Where this plan writes, resolved at the moment the build starts.</summary>
            public string ResolveOutputFolder() => Path.Combine(
                "Builds", Timestamped ? FolderPrefix + "-" + Stamp() : FolderPrefix);
        }

        // Every release plan is timestamped on purpose: BuildTo refuses a folder that
        // already exists, so a release build at a fixed path would succeed once on a
        // machine and throw on every attempt after it.
        internal static readonly BuildPlan DevelopmentPlayer =
            new BuildPlan("Build Windows Development Player", "MVP", false, BuildFlavour.Development, false, false);

        internal static readonly BuildPlan ReleasePlayer =
            new BuildPlan("Build Windows Release Player", "MVP-release", true, BuildFlavour.Release, false, false);

        internal static readonly BuildPlan MenuPreview =
            new BuildPlan("Build Branded Menu Preview", "MVPMenu", false, BuildFlavour.Development, false, false);

        internal static readonly BuildPlan TimestampedPreview =
            new BuildPlan("Build Timestamped Windows Preview", "MVP-preview", true, BuildFlavour.Development, false, false);

        internal static readonly BuildPlan CoastRunPreview =
            new BuildPlan("Build Coast Run Preview", "CoastRun-preview", true, BuildFlavour.Development, true, false);

        internal static readonly BuildPlan CoastRunRelease =
            new BuildPlan("Build Coast Run Release", "CoastRun-release", true, BuildFlavour.Release, true, false);

        // The player a beta tester is actually handed. Release flavour, because a tester
        // should not be sent a development player, plus the one thing a release player was
        // missing: a way to get credits. It opens on the menu rather than on the coast run,
        // because the tester tools live on the tablet and a player booted straight onto the
        // track never sees them; every plan ships the coast run scene, so the hub's track
        // buttons still reach it.
        internal static readonly BuildPlan BetaPlayer =
            new BuildPlan("Build Windows Beta Player", "MVP-beta", true, BuildFlavour.Release, false, true);

        /// <summary>
        /// Every plan a menu item below drives. The smoke suite counts the class's
        /// <see cref="MenuItem"/> methods against this roster, so a menu item added
        /// without a declared flavour fails the gate rather than quietly inheriting one.
        /// </summary>
        internal static readonly BuildPlan[] Plans =
        {
            DevelopmentPlayer, ReleasePlayer, MenuPreview,
            TimestampedPreview, CoastRunPreview, CoastRunRelease, BetaPlayer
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
        // track can be driven directly. Every plan carries the coast run scene, so the menu
        // builds reach it too, through the hub's track buttons; this plan only changes which
        // scene loads first.
        [MenuItem("Drip Kings/MVP/Build Coast Run Preview")]
        public static void BuildCoastRunPreview() => BuildTo(CoastRunPreview);

        // The coast run is the thing a tester is actually asked to drive, and it had no
        // release path either.
        [MenuItem("Drip Kings/MVP/Build Coast Run Release")]
        public static void BuildCoastRunRelease() => BuildTo(CoastRunRelease);

        // The beta build: a release player with the tester top-up compiled in. The define
        // is what makes "the button goes at launch" a fact about the build rather than
        // something to remember on the day.
        [MenuItem("Drip Kings/MVP/Build Windows Beta Player")]
        public static void BuildBeta() => BuildTo(BetaPlayer);

        private static string Stamp() => DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");

        /// <summary>
        /// How many timestamped build folders survive a prune. Every build mints a new
        /// one and nothing removed the old ones, so <c>Builds/</c> reached 3.05 GB across
        /// 20 folders on a machine with 8 GB of RAM before it was pruned by hand. Two
        /// leaves the previous player to compare a fresh one against.
        /// </summary>
        internal const int BuildsKept = 2;

        /// <summary>Where every build plan writes, and the only folder a build prunes.</summary>
        internal const string BuildsRoot = "Builds";

        /// <summary>
        /// The floor under any requested keep count. A caller asking to keep fewer than
        /// this gets this, because a prune that can empty <c>Builds/</c> is a different
        /// and much worse tool than the one wanted here.
        /// </summary>
        internal const int MinimumBuildsKept = 2;

        /// <summary>A folder under <c>Builds/</c> as the prune selector sees it.</summary>
        internal sealed class BuildFolderInfo
        {
            public BuildFolderInfo(string path, DateTime lastWriteUtc)
            {
                Path = path;
                LastWriteUtc = lastWriteUtc;
            }

            public string Path { get; }
            public DateTime LastWriteUtc { get; }
        }

        /// <summary>
        /// Folders a prune never removes: the output of every plan that writes to a fixed
        /// path rather than a timestamped one. Those are the deliberately named builds —
        /// <c>Builds/MVP</c> is the previously verified player the preview plans exist to
        /// keep intact — and they cannot be what grew, because <see cref="BuildTo"/>
        /// refuses a folder that already exists, so there can only ever be one of each.
        /// Derived from <see cref="Plans"/> so a plan added later cannot drift out of it.
        /// </summary>
        internal static HashSet<string> ProtectedFolderNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BuildPlan plan in Plans)
                if (plan != null && !plan.Timestamped && !string.IsNullOrEmpty(plan.FolderPrefix))
                    names.Add(plan.FolderPrefix);
            return names;
        }

        /// <summary>
        /// Which folders a prune removes. Kept apart from the disk walk so the gate can
        /// check the policy without creating or deleting a single folder: a test that had
        /// to produce real builds could not run inside the gate at all, and one that
        /// deletes real build folders is not a test anyone would run twice.
        /// </summary>
        internal static List<BuildFolderInfo> SelectFoldersToPrune(
            IEnumerable<BuildFolderInfo> folders, string justBuiltFolder, int keepNewest,
            ICollection<string> protectedNames)
        {
            if (keepNewest < MinimumBuildsKept) keepNewest = MinimumBuildsKept;

            var all = new List<BuildFolderInfo>();
            if (folders != null)
                foreach (BuildFolderInfo folder in folders)
                    if (folder != null && !string.IsNullOrEmpty(folder.Path)) all.Add(folder);

            // Newest first, with the path breaking ties, so two folders written inside the
            // same second are ordered the same way on every run instead of by whatever
            // order the file system happened to hand back.
            all.Sort((a, b) =>
            {
                int byTime = b.LastWriteUtc.CompareTo(a.LastWriteUtc);
                return byTime != 0
                    ? byTime
                    : string.Compare(b.Path, a.Path, StringComparison.OrdinalIgnoreCase);
            });

            // The folder this build just wrote is kept by name, never on the strength of
            // its timestamp. A clock the build does not own deciding whether the player it
            // has just produced survives is the one failure this must not be able to have.
            BuildFolderInfo justBuilt = null;
            if (!string.IsNullOrEmpty(justBuiltFolder))
                justBuilt = all.Find(folder => SamePath(folder.Path, justBuiltFolder));

            var keep = new List<BuildFolderInfo>();
            if (justBuilt != null) keep.Add(justBuilt);

            var prunable = new List<BuildFolderInfo>();
            foreach (BuildFolderInfo folder in all)
            {
                if (ReferenceEquals(folder, justBuilt)) continue;
                bool isProtected = protectedNames != null &&
                                   protectedNames.Contains(System.IO.Path.GetFileName(
                                       folder.Path.TrimEnd(System.IO.Path.DirectorySeparatorChar,
                                                           System.IO.Path.AltDirectorySeparatorChar)));
                if (isProtected) keep.Add(folder);
                else prunable.Add(folder);
            }

            var drop = new List<BuildFolderInfo>();
            int kept = justBuilt != null ? 1 : 0;
            foreach (BuildFolderInfo folder in prunable)
            {
                if (kept < keepNewest) { kept++; keep.Add(folder); continue; }
                drop.Add(folder);
            }
            return drop;
        }

        /// <summary>Whether two paths name the same folder, however each was spelled.</summary>
        internal static bool SamePath(string left, string right)
        {
            if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right)) return false;
            try
            {
                char[] trailing =
                {
                    System.IO.Path.DirectorySeparatorChar,
                    System.IO.Path.AltDirectorySeparatorChar
                };
                string a = System.IO.Path.GetFullPath(left).TrimEnd(trailing);
                string b = System.IO.Path.GetFullPath(right).TrimEnd(trailing);
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                // An unusable path is not the same folder as anything; fall back to the
                // spelling rather than letting a prune throw out of a finished build.
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>
        /// Remove all but the newest few timestamped build folders. Called at the end of a
        /// successful build and deliberately quiet: the player is already on disk by then,
        /// so nothing here may turn a build that worked into a build that reports failure.
        /// <c>Tools/prune-builds.ps1</c> is the same policy by hand, for pruning without
        /// building; the two state the keep count separately, which is the one place this
        /// can drift.
        /// <para>
        /// <paramref name="root"/> is a parameter so the gate can run this against a
        /// throwaway folder of its own making. The selector above can be checked without
        /// touching a disk, but the recursive delete is the half that can destroy
        /// something, and the only alternative way to exercise it is to run a real build
        /// and let it remove real builds.
        /// </para>
        /// </summary>
        internal static void PruneBuildFolders(string justBuiltFolder, int keepNewest, string root)
        {
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;

            var folders = new List<BuildFolderInfo>();
            foreach (string folder in Directory.GetDirectories(root))
                folders.Add(new BuildFolderInfo(folder, Directory.GetLastWriteTimeUtc(folder)));

            List<BuildFolderInfo> drop = SelectFoldersToPrune(
                folders, justBuiltFolder, keepNewest, ProtectedFolderNames());

            if (drop.Count == 0)
            {
                Debug.Log("DRIP_KINGS_BUILD_PRUNE_PASS: " + folders.Count +
                          " build folder(s) under Builds, none to remove.");
                return;
            }

            int removed = 0;
            var stuck = new List<string>();
            foreach (BuildFolderInfo folder in drop)
            {
                try
                {
                    Directory.Delete(folder.Path, true);
                    removed++;
                }
                catch (Exception error)
                {
                    stuck.Add(Path.GetFileName(folder.Path));
                    // A recursive delete can remove part of a folder before it meets a file
                    // it cannot have - a player still running out of it, an open log - and
                    // what it leaves behind looks like a build and will not start. Name it
                    // plainly rather than retry it or hide it.
                    Debug.LogWarning("DRIP_KINGS_BUILD_PRUNE: could not remove " + folder.Path +
                                     " (" + error.GetType().Name + ": " + error.Message +
                                     "). It may be part-deleted and should be removed by hand.");
                }
            }

            string left = stuck.Count > 0
                ? ", left behind: " + string.Join(", ", stuck.ToArray())
                : ".";
            Debug.Log("DRIP_KINGS_BUILD_PRUNE_PASS: removed " + removed + " of " + drop.Count +
                      " old build folder(s), kept " + (folders.Count - removed) + left);
        }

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
                options = plan.Options,
                // Per-build rather than through PlayerSettings: a define written into
                // ProjectSettings to make one beta player would stay switched on for every
                // build after it, which is precisely how a launch player ends up shipping
                // a free-credits button.
                extraScriptingDefines = plan.ExtraScriptingDefines
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null || report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed. Inspect the Unity Editor build report.");

            // The flavour is logged because the two players are indistinguishable from the
            // folder alone once a build has been copied somewhere, and handing a tester a
            // development player is the mistake this item exists to prevent.
            // The defines are logged beside the flavour for the same reason: a beta player
            // and a launch player are both release builds and are indistinguishable from
            // the folder alone, and handing out the wrong one is the mistake to catch here
            // rather than after it has been zipped and sent.
            string defines = plan.ExtraScriptingDefines.Length == 0
                ? "none"
                : string.Join(", ", plan.ExtraScriptingDefines);
            Debug.Log("DRIP_KINGS_MVP_BUILD_PASS: " + executable +
                " | flavour: " + plan.Flavour.ToString().ToLowerInvariant() +
                " | options: " + plan.Options +
                " | tester tools: " + (plan.TesterTools ? "yes" : "no") +
                " | extra defines: " + defines +
                // The build's own GUID, which is the only thing tying a pasted bug report
                // to a folder on this disk. A tester's report carries it as
                // Application.buildGUID; nothing else in a player identifies which build it
                // is, because the version string is never bumped and every beta build is
                // just another timestamped folder. Logged here rather than stamped into
                // ProjectSettings for the reason the beta define is passed per build: a
                // version written into the project stays written. See FeedbackReport.
                " | build id: " + report.summary.guid +
                " | bytes: " + report.summary.totalSize);
            Debug.Log("DRIP_KINGS_MENU_BUILD_PASS: " + string.Join(", ", scenes));

            // Housekeeping, and deliberately behind the markers above rather than in front
            // of them: the build has succeeded and the player is on disk, so a problem
            // tidying up after it must not read as a failed build, and must not stop the
            // markers a harness greps for from being written. Builds/ grew to 3.05 GB
            // across 20 folders on an 8 GB machine because every build mints a folder and
            // nothing ever removed one.
            try
            {
                PruneBuildFolders(outputFolder, BuildsKept, BuildsRoot);
            }
            catch (Exception error)
            {
                Debug.LogWarning("DRIP_KINGS_BUILD_PRUNE: skipped after a successful build (" +
                                 error.GetType().Name + ": " + error.Message + ").");
            }
        }
    }
}
#endif
