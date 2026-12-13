#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the hub's track choice: the catalogue's shape, the saved selection and its
    /// refusals, and the one thing that decides whether a chosen track can be raced at all
    /// - whether its scene is in the build's scene list.
    ///
    /// Before this suite the choice lived in a private field on a <see cref="MonoBehaviour"/>,
    /// which the batch gate cannot reach, so the menu's track buttons were the only
    /// player-facing behaviour in the project with no assertion behind them.
    ///
    /// Restores the player's own selection key, so running the gate does not change which
    /// track the owner's save is pointing at.
    /// </summary>
    public static class TrackSelectionSmokeTests
    {
        [MenuItem("Drip Kings/MVP/Run Track Selection Tests")]
        public static void Run()
        {
            string key = TrackCatalog.SelectedTrackKey;
            bool existed = PlayerPrefs.HasKey(key);
            int saved = PlayerPrefs.GetInt(key, 0);

            int assertions = 0;
            try
            {
                TrackCatalog.ResetSelection();

                // ------------------------------------------------- the catalogue's shape
                Assert(TrackCatalog.Count >= 2,
                    "the catalogue offers more than one track, or there is nothing to choose",
                    ref assertions);

                var scenes = new HashSet<string>();
                for (int i = 0; i < TrackCatalog.Count; i++)
                {
                    TrackCatalog.Track track = TrackCatalog.TrackAt(i);
                    Assert(track != null, "track " + i + " is present", ref assertions);
                    Assert(!string.IsNullOrEmpty(track.SceneName),
                        "track " + i + " names a scene", ref assertions);
                    Assert(!string.IsNullOrEmpty(track.DisplayName),
                        "track " + i + " has a button caption", ref assertions);
                    Assert(!string.IsNullOrEmpty(track.Caption),
                        "track " + i + " has a line under the button", ref assertions);
                    Assert(scenes.Add(track.SceneName),
                        "track " + i + " does not repeat another track's scene", ref assertions);
                    Assert(TrackCatalog.IndexOfScene(track.SceneName) == i,
                        "track " + i + " is found by its own scene name", ref assertions);
                }

                Assert(TrackCatalog.TrackAt(-1) == null &&
                       TrackCatalog.TrackAt(TrackCatalog.Count) == null,
                    "an index outside the catalogue reads as no track rather than throwing",
                    ref assertions);
                Assert(!TrackCatalog.IsValidIndex(-1) &&
                       !TrackCatalog.IsValidIndex(TrackCatalog.Count) &&
                       TrackCatalog.IsValidIndex(0),
                    "the valid range is the catalogue's own range", ref assertions);

                // Both courses are named for the two places that must talk about a specific
                // scene: the hub's route line and the menu's test-district props.
                Assert(TrackCatalog.IndexOfScene(TrackCatalog.CoastRunScene) >= 0,
                    "the coast run is in the catalogue", ref assertions);
                Assert(TrackCatalog.IndexOfScene(TrackCatalog.StreetTrackScene) >= 0,
                    "the street track is in the catalogue", ref assertions);
                Assert(TrackCatalog.IsTrackScene(TrackCatalog.CoastRunScene) &&
                       TrackCatalog.IsTrackScene(TrackCatalog.StreetTrackScene),
                    "both courses read as track scenes", ref assertions);
                Assert(!TrackCatalog.IsTrackScene(DripKingsMenuController.StartupScene),
                    "the start menu is not a track scene", ref assertions);
                Assert(!TrackCatalog.IsTrackScene("NoSuchScene") &&
                       !TrackCatalog.IsTrackScene(null) && !TrackCatalog.IsTrackScene(""),
                    "an unknown, null or empty scene name is not a track", ref assertions);
                Assert(TrackCatalog.IndexOfScene("NoSuchScene") == -1 &&
                       TrackCatalog.IndexOfScene(null) == -1 &&
                       TrackCatalog.IndexOfScene("") == -1,
                    "an unknown, null or empty scene name has no index", ref assertions);

                // ------------------------------------------------------------- the default
                Assert(TrackCatalog.IsValidIndex(TrackCatalog.DefaultIndex),
                    "the default index is inside the catalogue", ref assertions);
                Assert(TrackCatalog.TrackAt(TrackCatalog.DefaultIndex).SceneName ==
                       TrackCatalog.DefaultSceneName,
                    "the default index resolves to the default scene", ref assertions);
                Assert(TrackCatalog.SelectedIndex == TrackCatalog.DefaultIndex,
                    "a save with no choice in it reads as the default", ref assertions);
                Assert(TrackCatalog.SelectedScene == TrackCatalog.DefaultSceneName,
                    "the unchosen selection loads the default scene", ref assertions);

                // ------------------------------------------------- choosing and persistence
                for (int i = 0; i < TrackCatalog.Count; i++)
                {
                    Assert(TrackCatalog.Select(i), "track " + i + " can be chosen",
                        ref assertions);
                    Assert(TrackCatalog.SelectedIndex == i,
                        "choosing track " + i + " is what is read back", ref assertions);
                    Assert(TrackCatalog.SelectedScene == TrackCatalog.TrackAt(i).SceneName,
                        "track " + i + " loads its own scene", ref assertions);
                    Assert(PlayerPrefs.GetInt(TrackCatalog.SelectedTrackKey, -1) == i,
                        "track " + i + " persists to its own save key", ref assertions);
                }

                // The whole point of the catalogue: the choice outlives the menu object, so
                // it is readable without one and survives a quit.
                Assert(TrackCatalog.SelectScene(TrackCatalog.CoastRunScene) &&
                       TrackCatalog.SelectedScene == TrackCatalog.CoastRunScene,
                    "a track can be chosen by scene name", ref assertions);
                Assert(TrackCatalog.SelectScene(TrackCatalog.StreetTrackScene) &&
                       TrackCatalog.SelectedScene == TrackCatalog.StreetTrackScene,
                    "choosing by scene name replaces the previous choice", ref assertions);

                // ------------------------------------------------------------- refusals
                int before = TrackCatalog.SelectedIndex;
                Assert(!TrackCatalog.Select(-1) && !TrackCatalog.Select(TrackCatalog.Count) &&
                       !TrackCatalog.Select(int.MinValue) &&
                       !TrackCatalog.Select(int.MaxValue) &&
                       TrackCatalog.SelectedIndex == before,
                    "an out-of-range choice is refused and changes nothing", ref assertions);
                Assert(!TrackCatalog.SelectScene("NoSuchScene") &&
                       !TrackCatalog.SelectScene(null) && !TrackCatalog.SelectScene("") &&
                       TrackCatalog.SelectedIndex == before,
                    "a choice naming an unknown scene is refused and changes nothing",
                    ref assertions);

                // ------------------------------------------- a corrupt or stale saved value
                PlayerPrefs.SetInt(TrackCatalog.SelectedTrackKey, TrackCatalog.Count + 5);
                PlayerPrefs.Save();
                Assert(TrackCatalog.SelectedIndex == TrackCatalog.DefaultIndex,
                    "a saved index past the end of the catalogue reads as the default",
                    ref assertions);
                PlayerPrefs.SetInt(TrackCatalog.SelectedTrackKey, -9);
                PlayerPrefs.Save();
                Assert(TrackCatalog.SelectedIndex == TrackCatalog.DefaultIndex,
                    "a negative saved index reads as the default", ref assertions);
                Assert(TrackCatalog.Select(0) && TrackCatalog.SelectedIndex == 0,
                    "a choice still lands after a bad saved value", ref assertions);

                TrackCatalog.ResetSelection();
                Assert(!PlayerPrefs.HasKey(TrackCatalog.SelectedTrackKey) &&
                       TrackCatalog.SelectedIndex == TrackCatalog.DefaultIndex,
                    "forgetting the choice returns the default", ref assertions);

                // ------------------------------------------------ reachable from a build
                // What the queue item was actually for. A track the menu offers but the
                // build does not carry makes SceneManager.LoadScene throw, which is why
                // every catalogue scene has to be in the scene list. Checked against
                // EditorBuildSettings rather than Application.CanStreamedLevelBeLoaded
                // because the editor's list is the thing a person edits and breaks.
                var inBuild = new HashSet<string>();
                foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                    if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                        inBuild.Add(Path.GetFileNameWithoutExtension(scene.path));

                for (int i = 0; i < TrackCatalog.Count; i++)
                {
                    TrackCatalog.Track track = TrackCatalog.TrackAt(i);
                    Assert(inBuild.Contains(track.SceneName),
                        "the hub offers '" + track.DisplayName + "' but scene '" +
                        track.SceneName + "' is not an enabled entry in the build's scene " +
                        "list, so choosing it would throw on load. Add it under " +
                        "File > Build Profiles, or take the track out of TrackCatalog.",
                        ref assertions);
                }

                Assert(!TrackCatalog.IsAvailable(-1) &&
                       !TrackCatalog.IsAvailable(TrackCatalog.Count),
                    "a track outside the catalogue is never reported as loadable",
                    ref assertions);

                // The menu's choice is a course, not an economy verb: it must move nothing.
                int credits = ClassifiedsMarket.Credits;
                int stock = ClassifiedsMarket.ShopStock(0);
                int day = SimulationClock.Day;
                TrackCatalog.Select(TrackCatalog.Count - 1);
                Assert(ClassifiedsMarket.Credits == credits &&
                       ClassifiedsMarket.ShopStock(0) == stock && SimulationClock.Day == day,
                    "choosing a track moves no credits, no stock and no days", ref assertions);

                Debug.Log("DRIP_KINGS_TRACK_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_TRACK_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(TrackCatalog.SelectedTrackKey, saved);
                else PlayerPrefs.DeleteKey(TrackCatalog.SelectedTrackKey);
                PlayerPrefs.Save();
            }
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
