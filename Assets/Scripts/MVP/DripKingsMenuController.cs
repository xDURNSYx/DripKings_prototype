using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DripKings.MVP
{
    /// <summary>Persistent offline title screen, navigation hub, and in-game pause menu.</summary>
    public sealed partial class DripKingsMenuController : MonoBehaviour
    {
        public const string StartupScene = "DripKings_StartMenu";
        public const string RacingScene = "DripKings_MVP_Test";
        public const string CoastRunScene = "PanamaCityBeach";

        private enum Page { Title, Hub, Race, Garage, Newspaper }

        private static DripKingsMenuController instance;
        private Page page = Page.Title;
        private bool raceLoaded;
        private string activeRaceScene = RacingScene;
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
            // The operator needs enough saved offline credits to test all tablet apps.
            // One-time grant does not recur after purchases or affect existing ownership.
            LocalGarage.EnsureStarterTestCredits();
            DontDestroyOnLoad(gameObject);
            page = Page.Title;
            raceLoaded = IsRaceScene(SceneManager.GetActiveScene().name);
            if (SceneManager.GetActiveScene().name == CoastRunScene) activeRaceScene = CoastRunScene;
            Time.timeScale = 1f;
            SceneManager.sceneLoaded += OnSceneLoaded;
            garagePreview = gameObject.AddComponent<GarageVehiclePreview>();
            tabletView = gameObject.AddComponent<DripKingsTabletView>();
            tabletView.Changed += MarkUiDirty;
            BuildMenuUi();
        }

        private static bool IsRaceScene(string sceneName)
            => sceneName == RacingScene || sceneName == CoastRunScene;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsRaceScene(scene.name))
            {
                raceLoaded = false;
                return;
            }

            raceLoaded = true;
            activeRaceScene = scene.name;

            // The short test district belongs to the prototype race scene only.
            if (scene.name == RacingScene && FindFirstObjectByType<RaceDistrictStreets>() == null)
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
            page = Page.Race;
            Time.timeScale = 1f;
            // Load only when the wanted course is not already the live scene, so
            // RESUME keeps the car where it is.
            if (!raceLoaded || SceneManager.GetActiveScene().name != activeRaceScene)
                SceneManager.LoadScene(activeRaceScene, LoadSceneMode.Single);
            raceLoaded = true;
        }

        private void StartNewRace()
        {
            if (!raceLoaded || SceneManager.GetActiveScene().name != activeRaceScene)
            {
                OpenRace();
                return;
            }

            // Restart the current race without erasing Garage, credits, or tablet purchases.
            MvpRaceRestart restart = FindFirstObjectByType<MvpRaceRestart>();
            if (restart != null)
                restart.Restart();
            else
                SceneManager.LoadScene(activeRaceScene, LoadSceneMode.Single);
            OpenRace();
        }

        /// <summary>Panama City Beach coast run: west end to the east end bridge.</summary>
        private void StartCoastRun()
        {
            activeRaceScene = CoastRunScene;
            OpenRace();
        }

        private void StartStreetTrack()
        {
            activeRaceScene = RacingScene;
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
