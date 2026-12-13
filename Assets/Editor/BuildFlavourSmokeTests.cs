#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using BuildFlavour = DripKings.EditorTools.MvpWindowsBuild.BuildFlavour;
using BuildFolderInfo = DripKings.EditorTools.MvpWindowsBuild.BuildFolderInfo;
using BuildPlan = DripKings.EditorTools.MvpWindowsBuild.BuildPlan;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Checks that a release player can actually be produced, and that no build path
    /// quietly carries debug flags. Running a build takes minutes and cannot happen
    /// inside the verification gate, so the flags are declared per plan and this suite
    /// reads the declarations instead. That is the whole reason the plans exist as data.
    /// </summary>
    public static class BuildFlavourSmokeTests
    {
        [MenuItem("Drip Kings/MVP/Run Build Flavour Tests")]
        public static void Run()
        {
            int assertions = 0;

            BuildOptions release = MvpWindowsBuild.FlagsFor(BuildFlavour.Release);
            BuildOptions development = MvpWindowsBuild.FlagsFor(BuildFlavour.Development);

            Assert((release & BuildOptions.Development) == 0,
                "a release player is not a development build", ref assertions);
            Assert((release & BuildOptions.AllowDebugging) == 0,
                "a release player does not allow script debugging", ref assertions);
            Assert(release == BuildOptions.None,
                "a release player carries no build flags at all", ref assertions);
            Assert((development & BuildOptions.Development) != 0,
                "the development player keeps its development flag", ref assertions);
            Assert((development & BuildOptions.AllowDebugging) != 0,
                "the development player keeps script debugging", ref assertions);
            Assert(release != development,
                "the two flavours are not the same build", ref assertions);

            Assert(MvpWindowsBuild.Plans != null && MvpWindowsBuild.Plans.Length > 0,
                "build plans are declared", ref assertions);

            // The two gaps the queue item named: no release player, and no release coast
            // run, which is the build a tester is asked to drive.
            bool haveReleasePlayer = false;
            bool haveReleaseCoastRun = false;
            var prefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (BuildPlan plan in MvpWindowsBuild.Plans)
            {
                Assert(plan != null, "every plan is declared", ref assertions);
                string where = " [" + plan.MenuItemName + "]";

                bool namedRelease = plan.MenuItemName.IndexOf(
                    "Release", StringComparison.OrdinalIgnoreCase) >= 0;
                Assert(namedRelease == (plan.Flavour == BuildFlavour.Release),
                    "the menu item's name and its flavour agree" + where, ref assertions);

                if (plan.Flavour == BuildFlavour.Release)
                {
                    Assert(plan.Options == BuildOptions.None,
                        "a release plan builds with no debug flags" + where, ref assertions);
                    // A fixed release folder would build once and then throw for good,
                    // because BuildTo refuses a folder that already exists.
                    Assert(plan.Timestamped,
                        "a release plan can be built more than once" + where, ref assertions);
                    if (plan.CoastRunFirst) haveReleaseCoastRun = true;
                    else haveReleasePlayer = true;
                }
                else
                {
                    Assert((plan.Options & BuildOptions.Development) != 0 &&
                           (plan.Options & BuildOptions.AllowDebugging) != 0,
                        "a development plan keeps both debug flags" + where, ref assertions);
                }

                Assert(prefixes.Add(plan.FolderPrefix),
                    "no two plans write to the same folder" + where, ref assertions);

                string resolved = plan.ResolveOutputFolder();
                Assert(resolved.StartsWith("Builds", StringComparison.Ordinal),
                    "a build stays under Builds" + where, ref assertions);
                bool stamped = resolved != Path.Combine("Builds", plan.FolderPrefix);
                Assert(stamped == plan.Timestamped,
                    "a timestamped plan resolves to a stamped folder and a fixed one does not"
                    + where, ref assertions);
            }

            Assert(haveReleasePlayer, "a release Windows player can be built", ref assertions);
            Assert(haveReleaseCoastRun, "a release coast run can be built", ref assertions);

            // Nothing moved for the builds that already existed.
            Assert(MvpWindowsBuild.DevelopmentPlayer.ResolveOutputFolder() ==
                   Path.Combine("Builds", "MVP"),
                "the development player still writes to Builds/MVP", ref assertions);
            Assert(MvpWindowsBuild.MenuPreview.ResolveOutputFolder() ==
                   Path.Combine("Builds", "MVPMenu"),
                "the branded menu preview still writes to Builds/MVPMenu", ref assertions);
            Assert(MvpWindowsBuild.CoastRunPreview.Flavour == BuildFlavour.Development &&
                   MvpWindowsBuild.CoastRunPreview.CoastRunFirst,
                "the existing coast run preview is unchanged", ref assertions);

            // A menu item added without a declared plan would inherit a flavour silently,
            // which is the shape of the bug this item fixed. Fail the gate instead.
            MethodInfo[] methods = typeof(MvpWindowsBuild).GetMethods(
                BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            int menuItems = 0;
            foreach (MethodInfo method in methods)
                if (method.GetCustomAttributes(typeof(MenuItem), false).Length > 0)
                    menuItems++;
            Assert(menuItems == MvpWindowsBuild.Plans.Length,
                "every build menu item has a declared plan: " + menuItems + " items, " +
                MvpWindowsBuild.Plans.Length + " plans", ref assertions);

            CheckBuildPruning(ref assertions);

            Debug.Log("DRIP_KINGS_BUILD_FLAVOUR_PASS: " + assertions + " assertions passed");
        }

        /// <summary>
        /// The prune that now runs at the end of a successful build. Checked against the
        /// selector rather than against disk: a test that produced real builds could not
        /// run inside the gate, which is why the policy was separated from the walk, and a
        /// test that deleted real build folders would be worse than no test at all.
        /// </summary>
        private static void CheckBuildPruning(ref int assertions)
        {
            Assert(MvpWindowsBuild.BuildsKept >= 2,
                "a prune keeps at least two builds, as the queue item asks", ref assertions);
            Assert(MvpWindowsBuild.MinimumBuildsKept >= 2,
                "the floor under any keep count is at least two", ref assertions);

            // Five timestamped folders, handed over out of order on purpose: the selector
            // sorts, and must not depend on the order the file system returns.
            var folders = new List<BuildFolderInfo>
            {
                Folder("CoastRun-preview-3", 300),
                Folder("MVP-preview-1", 10),
                Folder("CoastRun-release-2", 120),
                Folder("MVP-preview-4", 1440),
                Folder("CoastRun-preview-5", 4320),
            };

            // Nothing to remove while there are no more than the keep count.
            List<BuildFolderInfo> none = MvpWindowsBuild.SelectFoldersToPrune(
                new List<BuildFolderInfo> { Folder("a", 10), Folder("b", 20) },
                null, 2, null);
            Assert(none.Count == 0, "two folders and a keep of two prunes nothing", ref assertions);

            Assert(MvpWindowsBuild.SelectFoldersToPrune(null, null, 2, null).Count == 0,
                "no folders at all prunes nothing and does not throw", ref assertions);
            Assert(MvpWindowsBuild.SelectFoldersToPrune(
                       new List<BuildFolderInfo>(), "Builds/whatever", 2, null).Count == 0,
                "an empty Builds prunes nothing", ref assertions);

            // The ordinary case: keep the two newest, drop the rest, oldest included.
            HashSet<string> dropped = Names(MvpWindowsBuild.SelectFoldersToPrune(folders, null, 2, null));
            Assert(dropped.Count == 3, "five folders and a keep of two drops three", ref assertions);
            Assert(!dropped.Contains("MVP-preview-1") && !dropped.Contains("CoastRun-release-2"),
                "the two newest folders survive a prune", ref assertions);
            Assert(dropped.Contains("CoastRun-preview-5") && dropped.Contains("MVP-preview-4") &&
                   dropped.Contains("CoastRun-preview-3"),
                "the three oldest folders are the ones removed", ref assertions);

            // The build's own output survives whatever its timestamp says. This is the one
            // failure the prune must not be able to have, so it is asserted against the
            // oldest folder in the list rather than a middling one.
            HashSet<string> withJustBuilt = Names(MvpWindowsBuild.SelectFoldersToPrune(
                folders, Path.Combine("Builds", "CoastRun-preview-5"), 2, null));
            Assert(!withJustBuilt.Contains("CoastRun-preview-5"),
                "the folder just built is never pruned, even when it is the oldest", ref assertions);
            Assert(withJustBuilt.Count == 3,
                "keeping the just-built folder does not raise the number kept", ref assertions);
            Assert(!withJustBuilt.Contains("MVP-preview-1") &&
                   withJustBuilt.Contains("CoastRun-release-2"),
                "the just-built folder takes a place from the oldest survivor, not the newest",
                ref assertions);

            // A just-built path spelled differently is still the same folder.
            Assert(!Names(MvpWindowsBuild.SelectFoldersToPrune(
                       folders, "Builds/CoastRun-preview-5/", 2, null)).Contains("CoastRun-preview-5"),
                "the just-built folder is matched however its path is spelled", ref assertions);
            Assert(MvpWindowsBuild.SamePath("Builds/MVP", Path.Combine("Builds", "MVP")),
                "slash direction does not make two paths different folders", ref assertions);
            Assert(MvpWindowsBuild.SamePath(Path.Combine("Builds", "MVP") +
                                            Path.DirectorySeparatorChar, "Builds/MVP"),
                "a trailing separator does not make two paths different folders", ref assertions);
            Assert(!MvpWindowsBuild.SamePath("Builds/MVP", "Builds/MVPMenu"),
                "a folder whose name is a prefix of another is not the same folder", ref assertions);
            Assert(!MvpWindowsBuild.SamePath(null, "Builds/MVP") &&
                   !MvpWindowsBuild.SamePath("Builds/MVP", ""),
                "a missing path is not the same folder as anything", ref assertions);

            // A keep count below the floor is raised to it rather than honoured. A prune
            // that can empty Builds/ is a different tool from the one wanted here.
            Assert(Names(MvpWindowsBuild.SelectFoldersToPrune(folders, null, 0, null)).Count ==
                   folders.Count - MvpWindowsBuild.MinimumBuildsKept,
                "a keep count of zero is raised to the floor", ref assertions);
            Assert(Names(MvpWindowsBuild.SelectFoldersToPrune(folders, null, -5, null)).Count ==
                   folders.Count - MvpWindowsBuild.MinimumBuildsKept,
                "a negative keep count is raised to the floor", ref assertions);
            Assert(MvpWindowsBuild.SelectFoldersToPrune(folders, null, 99, null).Count == 0,
                "a keep count larger than the folder count prunes nothing", ref assertions);

            // The fixed-path builds are not what grew - BuildTo refuses a folder that
            // already exists, so there can only ever be one of each - and Builds/MVP is
            // the verified player the preview plans exist to keep intact. They are held
            // back from the prune and do not spend the keep budget.
            HashSet<string> guarded = MvpWindowsBuild.ProtectedFolderNames();
            Assert(guarded.Contains("MVP"),
                "the fixed-path development player is protected from pruning", ref assertions);
            Assert(guarded.Contains("MVPMenu"),
                "the fixed-path menu preview is protected from pruning", ref assertions);
            foreach (BuildPlan plan in MvpWindowsBuild.Plans)
            {
                Assert(guarded.Contains(plan.FolderPrefix) != plan.Timestamped,
                    "a plan is protected exactly when it writes to a fixed path [" +
                    plan.MenuItemName + "]", ref assertions);
            }

            var withFixed = new List<BuildFolderInfo>(folders)
            {
                Folder("MVP", 10080),
                Folder("MVPMenu", 20160),
            };
            HashSet<string> afterFixed = Names(MvpWindowsBuild.SelectFoldersToPrune(
                withFixed, null, 2, guarded));
            Assert(!afterFixed.Contains("MVP") && !afterFixed.Contains("MVPMenu"),
                "the oldest folders on disk survive when they are the protected ones",
                ref assertions);
            Assert(afterFixed.Count == 3,
                "protected folders do not spend the keep budget the timestamped ones share",
                ref assertions);

            // Determinism: folders written inside the same second must not be ordered by
            // whatever the file system happened to return.
            DateTime tie = DateTime.UtcNow;
            var sameSecond = new List<BuildFolderInfo>
            {
                new BuildFolderInfo(Path.Combine("Builds", "tie-a"), tie),
                new BuildFolderInfo(Path.Combine("Builds", "tie-b"), tie),
                new BuildFolderInfo(Path.Combine("Builds", "tie-c"), tie),
                new BuildFolderInfo(Path.Combine("Builds", "tie-d"), tie),
            };
            HashSet<string> firstPass = Names(MvpWindowsBuild.SelectFoldersToPrune(sameSecond, null, 2, null));
            sameSecond.Reverse();
            HashSet<string> secondPass = Names(MvpWindowsBuild.SelectFoldersToPrune(sameSecond, null, 2, null));
            Assert(firstPass.Count == 2 && secondPass.Count == 2,
                "a tie on write time still drops the right number", ref assertions);
            Assert(firstPass.SetEquals(secondPass),
                "the same folders in a different order prune the same way", ref assertions);

            CheckPruneOnDisk(ref assertions);
        }

        /// <summary>
        /// The recursive delete, run for real. Everything above checks which folders a
        /// prune picks; this checks that the picking and the deleting agree, which is the
        /// half that can destroy something. It runs against a folder of its own making
        /// under the system temp path, never under the project's own <c>Builds/</c>: the
        /// alternative way to exercise this is to run a real build and let it remove real
        /// builds, and a test that does that is not one anyone would run twice.
        /// </summary>
        private static void CheckPruneOnDisk(ref int assertions)
        {
            string root = Path.Combine(Path.GetTempPath(),
                                       "DripKingsPruneTest-" + Guid.NewGuid().ToString("N"));
            try
            {
                // Oldest to newest, with a file inside each so the delete has to recurse
                // rather than remove an empty folder, and a nested folder under one of
                // them so it has to recurse more than one level.
                string[] names = { "old-1", "old-2", "old-3", "MVP", "new-1", "new-2" };
                DateTime now = DateTime.UtcNow;
                for (int i = 0; i < names.Length; i++)
                {
                    string folder = Path.Combine(root, names[i]);
                    Directory.CreateDirectory(Path.Combine(folder, "nested"));
                    File.WriteAllText(Path.Combine(folder, "DripKings.exe"), names[i]);
                    File.WriteAllText(Path.Combine(folder, "nested", "data.bin"), names[i]);
                    Directory.SetLastWriteTimeUtc(folder, now.AddMinutes(i - names.Length));
                }

                // "MVP" is a protected fixed-path name and is deliberately older than the
                // two newest, so if protection were not honoured on disk it would go.
                Directory.SetLastWriteTimeUtc(Path.Combine(root, "MVP"), now.AddDays(-30));

                string justBuilt = Path.Combine(root, "old-1");
                MvpWindowsBuild.PruneBuildFolders(justBuilt, 2, root);

                var left = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string folder in Directory.GetDirectories(root))
                    left.Add(Path.GetFileName(folder));

                Assert(left.Contains("old-1"),
                       "the prune did not delete the folder it was told was just built",
                       ref assertions);
                Assert(left.Contains("MVP"),
                       "the prune did not delete a protected fixed-path folder", ref assertions);
                Assert(left.Contains("new-2"),
                       "the prune kept the newest folder", ref assertions);
                Assert(!left.Contains("old-2") && !left.Contains("old-3"),
                       "the prune actually removed the folders it selected", ref assertions);
                // The just-built folder is one of the two kept, so the second newest goes
                // with the old ones. Keeping it is not a bonus place.
                Assert(!left.Contains("new-1"),
                       "the just-built folder spends one of the two places", ref assertions);
                Assert(left.Count == 3,
                       "the prune left the just-built folder, the newest, and the protected one: " +
                       string.Join(", ", new List<string>(left).ToArray()), ref assertions);
                Assert(File.Exists(Path.Combine(root, "old-1", "nested", "data.bin")),
                       "a kept folder was left whole, contents and all", ref assertions);
                Assert(!Directory.Exists(Path.Combine(root, "old-3")),
                       "a removed folder is gone from disk, not merely emptied", ref assertions);

                // Running it twice must be a no-op rather than eating into what it kept.
                MvpWindowsBuild.PruneBuildFolders(justBuilt, 2, root);
                Assert(Directory.GetDirectories(root).Length == left.Count,
                       "pruning again removes nothing further", ref assertions);

                // A root that is not there is not an error. A build on a fresh clone can
                // reach the prune before anything has ever written to Builds/.
                MvpWindowsBuild.PruneBuildFolders(justBuilt, 2,
                    Path.Combine(root, "no-such-folder"));
                MvpWindowsBuild.PruneBuildFolders(justBuilt, 2, null);
                Assert(Directory.Exists(root),
                       "a missing or empty root is ignored rather than thrown over",
                       ref assertions);
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (Exception) { /* a temp folder left behind is not worth failing a gate over */ }
            }
        }

        private static BuildFolderInfo Folder(string name, int minutesOld) =>
            new BuildFolderInfo(Path.Combine("Builds", name),
                                DateTime.UtcNow.AddMinutes(-minutesOld));

        private static HashSet<string> Names(List<BuildFolderInfo> folders)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BuildFolderInfo folder in folders) names.Add(Path.GetFileName(folder.Path));
            return names;
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
