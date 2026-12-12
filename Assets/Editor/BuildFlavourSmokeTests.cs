#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using BuildFlavour = DripKings.EditorTools.MvpWindowsBuild.BuildFlavour;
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

            Debug.Log("DRIP_KINGS_BUILD_FLAVOUR_PASS: " + assertions + " assertions passed");
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
