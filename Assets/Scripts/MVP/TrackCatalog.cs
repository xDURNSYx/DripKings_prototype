using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The tracks a player can race, and which one they last chose, persisted.
    ///
    /// Exists as its own class rather than two constants on the menu because the choice
    /// outlives the menu: a private field on a <see cref="MonoBehaviour"/> is lost on quit,
    /// so a player who picked the coast run was put back on the street track by the next
    /// launch, and a private field cannot be reached by the batch gate either, which is why
    /// nothing has ever covered the one behaviour the menu's track buttons deliver.
    ///
    /// Adding a track is one entry here. The menu lays its buttons out from
    /// <see cref="Count"/> and labels them from the entries, so the scene name, the button
    /// caption and the line under it cannot drift apart across two files.
    ///
    /// Selection lives in the player's own save, under the menu's
    /// <c>DripKings.MVP.*</c> convention, not in <see cref="ISimulationStore"/>: that seam
    /// exists so a demand sweep can run without touching the player's save, and the chosen
    /// track is the player's save.
    /// </summary>
    public static class TrackCatalog
    {
        /// <summary>Where the chosen track is kept. Public so a test can restore it.</summary>
        public const string SelectedTrackKey = "DripKings.MVP.Track";

        /// <summary>One raceable course: the scene to load and how the menu names it.</summary>
        public sealed class Track
        {
            public Track(string sceneName, string displayName, string caption)
            {
                SceneName = sceneName;
                DisplayName = displayName;
                Caption = caption;
            }

            /// <summary>Scene name as <c>SceneManager.LoadScene</c> takes it.</summary>
            public string SceneName { get; }

            /// <summary>Button caption in the hub.</summary>
            public string DisplayName { get; }

            /// <summary>The line under the button.</summary>
            public string Caption { get; }
        }

        /// <summary>
        /// Panama City Beach, Front Beach Road west end to the Hathaway Bridge. Named
        /// because the hub prints the route under the buttons and the build plans put this
        /// scene first for a coast run player.
        /// </summary>
        public const string CoastRunScene = "PanamaCityBeach";

        /// <summary>
        /// The four-gate prototype district. Named because the menu builds that scene's
        /// street props on load and no other scene gets them.
        /// </summary>
        public const string StreetTrackScene = "DripKings_MVP_Test";

        // Hub order. U+203A, not U+2192: the SDF font carries no arrow glyph.
        private static readonly Track[] tracks =
        {
            new Track(CoastRunScene, "COAST RUN", "WEST END › EAST BRIDGE"),
            new Track(StreetTrackScene, "STREET TRACK", "4-GATE TEST DISTRICT"),
        };

        /// <summary>
        /// What a save with no choice in it reads as. The coast run, because it is the
        /// course the project is built around and the one the hub already presents first.
        /// Named by scene rather than by index so reordering the array above cannot
        /// silently move the default to a different course.
        /// </summary>
        public const string DefaultSceneName = CoastRunScene;

        public static int Count => tracks.Length;

        public static bool IsValidIndex(int index) => index >= 0 && index < tracks.Length;

        /// <summary>The entry at <paramref name="index"/>, or null when out of range.</summary>
        public static Track TrackAt(int index) => IsValidIndex(index) ? tracks[index] : null;

        /// <summary>Index of the entry loading <paramref name="sceneName"/>, else -1.</summary>
        public static int IndexOfScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return -1;
            for (int i = 0; i < tracks.Length; i++)
                if (tracks[i].SceneName == sceneName) return i;
            return -1;
        }

        /// <summary>True when the scene is one of the courses, rather than the menu.</summary>
        public static bool IsTrackScene(string sceneName) => IndexOfScene(sceneName) >= 0;

        /// <summary>
        /// The default's index. Falls back to the first entry if
        /// <see cref="DefaultSceneName"/> is ever edited to a scene no entry loads, so a
        /// typo in a constant cannot leave the menu with no track at all.
        /// </summary>
        public static int DefaultIndex
        {
            get
            {
                int index = IndexOfScene(DefaultSceneName);
                return index >= 0 ? index : 0;
            }
        }

        /// <summary>
        /// The chosen track. A saved index that is out of range - a hand-edited save, or a
        /// save written when the catalogue was longer - reads as the default rather than
        /// throwing on the way into a race.
        /// </summary>
        public static int SelectedIndex
        {
            get
            {
                int saved = PlayerPrefs.GetInt(SelectedTrackKey, DefaultIndex);
                return IsValidIndex(saved) ? saved : DefaultIndex;
            }
        }

        public static Track Selected => tracks[SelectedIndex];

        public static string SelectedScene => Selected.SceneName;

        /// <summary>
        /// Records a choice. Refuses an out-of-range index and writes nothing, following
        /// the refusal style of <c>ClassifiedsMarket.TrySpend</c> rather than clamping:
        /// a caller asking for a track that does not exist has a bug, and quietly racing
        /// a different course would hide it.
        /// </summary>
        public static bool Select(int index)
        {
            if (!IsValidIndex(index)) return false;
            PlayerPrefs.SetInt(SelectedTrackKey, index);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Records a choice by scene name. Refuses a scene no entry loads.</summary>
        public static bool SelectScene(string sceneName) => Select(IndexOfScene(sceneName));

        /// <summary>Forgets the choice, so the next read returns the default.</summary>
        public static void ResetSelection()
        {
            PlayerPrefs.DeleteKey(SelectedTrackKey);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Whether this build can actually load the track. The menu offers every entry, but
        /// a scene left out of <c>EditorBuildSettings</c> makes
        /// <c>SceneManager.LoadScene</c> throw, and a player who presses a button that
        /// throws has no way back. Kept apart from the selection logic above so the choice
        /// can be tested without a build's scene list.
        /// </summary>
        public static bool IsAvailable(int index)
        {
            Track track = TrackAt(index);
            return track != null && Application.CanStreamedLevelBeLoaded(track.SceneName);
        }

        /// <summary>
        /// The first track this build can load, or -1 when it can load none. The fallback
        /// when the chosen one is missing from the build.
        /// </summary>
        public static int FirstAvailableIndex()
        {
            for (int i = 0; i < tracks.Length; i++)
                if (IsAvailable(i)) return i;
            return -1;
        }
    }
}
