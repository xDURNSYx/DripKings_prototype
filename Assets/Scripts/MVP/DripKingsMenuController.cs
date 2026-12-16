using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DripKings.MVP
{
    /// <summary>Persistent offline title screen, navigation hub, and in-game pause menu.</summary>
    public sealed partial class DripKingsMenuController : MonoBehaviour
    {
        public const string StartupScene = "DripKings_StartMenu";

        private enum Page { Title, Hub, Race, Garage, Newspaper }

        private static DripKingsMenuController instance;
        private Page page = Page.Title;
        private bool raceLoaded;
        private GarageVehiclePreview garagePreview;
        private DripKingsTabletView tabletView;
        private int selectedPaint = -1;

        // Other MVP components can keep their existing HUD and controls while a race is running.
        public static bool IsGameplayActive => instance == null || instance.page == Page.Race;
        public static bool IsGarageOpen => instance != null && instance.page == Page.Garage;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            // A brand-new save opens with a thin allowance, once, and an existing save is left
            // exactly as it is - including one sitting at nought, which is a player who spent
            // their money rather than a new player. The automatic 1000-credit testing grant
            // that used to fire here is gone; testing money is now an explicit click in the
            // Editor. See LocalGarage.EnsureStartingAllowance.
            LocalGarage.EnsureStartingAllowance();
            DontDestroyOnLoad(gameObject);
            page = Page.Title;
            string activeScene = SceneManager.GetActiveScene().name;
            raceLoaded = IsRaceScene(activeScene);
            // A build that boots straight onto a course - the coast run player does - records
            // that course as the choice, so the hub opens on what is already running rather
            // than on whatever was picked last time.
            if (raceLoaded) TrackCatalog.SelectScene(activeScene);
            Time.timeScale = 1f;
            SceneManager.sceneLoaded += OnSceneLoaded;
            garagePreview = gameObject.AddComponent<GarageVehiclePreview>();
            tabletView = gameObject.AddComponent<DripKingsTabletView>();
            tabletView.Changed += MarkUiDirty;
            BuildMenuUi();
        }

        private static bool IsRaceScene(string sceneName) => TrackCatalog.IsTrackScene(sceneName);

        /// <summary>
        /// The course a race will load. Reads the player's saved choice rather than a field,
        /// so it survives a quit; see <see cref="TrackCatalog"/>.
        /// </summary>
        private static string ActiveRaceScene => TrackCatalog.SelectedScene;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsRaceScene(scene.name))
            {
                raceLoaded = false;
                return;
            }

            raceLoaded = true;
            TrackCatalog.SelectScene(scene.name);

            // The short test district belongs to the prototype race scene only.
            if (scene.name == TrackCatalog.StreetTrackScene &&
                FindFirstObjectByType<RaceDistrictStreets>() == null)
                new GameObject("DRIP KINGS Test Commercial District")
                    .AddComponent<RaceDistrictStreets>();
            ArcadeCarController car = FindFirstObjectByType<ArcadeCarController>();
            if (car != null)
            {
                if (car.GetComponent<RaceCarVisuals>() == null)
                    car.gameObject.AddComponent<RaceCarVisuals>();
                if (car.GetComponent<RaceHandlingFeedback>() == null)
                    car.gameObject.AddComponent<RaceHandlingFeedback>();
            }
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (tabletView != null) tabletView.Changed -= MarkUiDirty;
            Time.timeScale = 1f;
            instance = null;
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (page == Page.Race) OpenHub();
                else if (page == Page.Newspaper && tabletView != null && !tabletView.AtHome) tabletView.GoHome();
                else if (page == Page.Garage || page == Page.Newspaper) OpenHub();
                else if (page == Page.Hub && raceLoaded) OpenRace();
            }
            else if (page == Page.Title && keyboard.enterKey.wasPressedThisFrame)
            {
                OpenHub();
            }
        }

        private void LateUpdate()
        {
            // Runs after the EventSystem has dispatched this frame's clicks, so a handler
            // that changed the page or the save has already done so. Rebuilding inside the
            // handler would destroy the button mid-dispatch.
            UpdateUi();
        }

        private void OpenHub()
        {
            if (raceLoaded) Time.timeScale = 0f;
            page = Page.Hub;
        }

        private void OpenRace()
        {
            if (!EnsureSelectedTrackIsInThisBuild()) return;

            page = Page.Race;
            Time.timeScale = 1f;
            // Load only when the wanted course is not already the live scene, so
            // RESUME keeps the car where it is.
            if (!raceLoaded || SceneManager.GetActiveScene().name != ActiveRaceScene)
                SceneManager.LoadScene(ActiveRaceScene, LoadSceneMode.Single);
            raceLoaded = true;
        }

        /// <summary>
        /// Holds the menu back from loading a course this build does not carry.
        /// <c>SceneManager.LoadScene</c> throws on a scene missing from the build's scene
        /// list, and a thrown load leaves the player on a dead menu with no way back, so
        /// the choice falls back to a course that is present. Nothing trims the scene list
        /// today, which is exactly why this is cheap to leave in: it costs one lookup and
        /// turns a hard failure into a playable race.
        /// </summary>
        private bool EnsureSelectedTrackIsInThisBuild()
        {
            if (TrackCatalog.IsAvailable(TrackCatalog.SelectedIndex)) return true;

            string missing = ActiveRaceScene;
            int fallback = TrackCatalog.FirstAvailableIndex();
            if (fallback < 0)
            {
                Debug.LogError("No track in this build can be loaded. Wanted '" + missing +
                    "'. Add the track scenes to the build's scene list.");
                return false;
            }

            TrackCatalog.Select(fallback);
            Debug.LogWarning("Track '" + missing + "' is not in this build; racing '" +
                ActiveRaceScene + "' instead.");
            MarkUiDirty();
            return true;
        }

        private void StartNewRace()
        {
            if (!raceLoaded || SceneManager.GetActiveScene().name != ActiveRaceScene)
            {
                OpenRace();
                return;
            }

            // Restart the current race without erasing Garage, credits, or tablet purchases.
            MvpRaceRestart restart = FindFirstObjectByType<MvpRaceRestart>();
            if (restart != null)
                restart.Restart();
            else
                SceneManager.LoadScene(ActiveRaceScene, LoadSceneMode.Single);
            OpenRace();
        }

        /// <summary>
        /// Chooses a course and races it. One entry point for every track rather than one
        /// method per track, so a track added to <see cref="TrackCatalog"/> needs no method
        /// here and no button wired by hand in the UI file.
        /// </summary>
        private void StartTrack(int index)
        {
            if (!TrackCatalog.Select(index)) return;
            OpenRace();
        }

        private void OpenGarage()
        {
            if (raceLoaded) Time.timeScale = 0f;
            selectedPaint = LocalGarage.SavedPaintIndex;
            if (garagePreview != null) garagePreview.PreviewPaint(selectedPaint);
            page = Page.Garage;
        }

        private void OpenNewspaper()
        {
            if (raceLoaded) Time.timeScale = 0f;
            page = Page.Newspaper;
            if (tabletView != null) tabletView.GoHome();
        }

        /// <summary>
        /// Lets the clock run on to the next half of the day: daytime to that night, night to
        /// the next morning. The only thing in the game that moves the day on - the demand
        /// simulation steps days of its own accord, but a player has never been able to.
        ///
        /// <para>An explicit choice rather than a timer, which is the clock's whole design:
        /// <see cref="SimulationClock"/> has no real-time tick, no coroutine and no
        /// <c>Update</c>, so a run stays reproducible and a batch gate can step a hundred days
        /// without waiting a hundred frames. A player pressing a button is the same verb the
        /// gate calls, which is why what the hub does here is covered rather than merely
        /// plausible.</para>
        ///
        /// <para>Nothing is spent and nothing is earned by time passing. Income arrives with
        /// the jobs and races the next queue items add; until then a night is a night.</para>
        /// </summary>
        private void AdvanceClock()
        {
            SimulationClock.AdvanceToNextPhase();
            MarkUiDirty();
        }

        private bool BuySelectedPaint(int index)
        {
            if (!LocalGarage.BuySavedPaint(index)) return false;
            LocalGarage garage = FindFirstObjectByType<LocalGarage>();
            if (garage != null) garage.RefreshFromSave();
            if (garagePreview != null) garagePreview.ShowSavedPaint();
            return true;
        }
    }
}
