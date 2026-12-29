using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DripKings.MVP
{
    /// <summary>Persistent offline title screen, navigation hub, and in-game pause menu.</summary>
    public sealed partial class DripKingsMenuController : MonoBehaviour
    {
        public const string StartupScene = "DripKings_StartMenu";

        private enum Page
        {
            Title, Hub, Race, Garage, Newspaper, Circuit, Hangout, Wager, PinkSlip
        }

        private static DripKingsMenuController instance;
        private Page page = Page.Title;
        private bool raceLoaded;
        private GarageVehiclePreview garagePreview;
        private DripKingsTabletView tabletView;
        private int selectedPaint = -1;

        // What the circuit card last said back: an entry taken, or the reason one was not.
        // A field rather than a read, because a refusal is an answer to something the player
        // just pressed; what is true of the save is read from CircuitRacing every rebuild.
        private string circuitNotice = "";

        // The same, for the yard: what it said back when the player last pressed something
        // there. Its own field rather than one shared with the circuit, because a refusal from
        // one card must not surface on the other after a page change.
        private string hangoutNotice = "";

        // Which racer the haggle page is standing in front of, and the number the stepper is
        // currently showing. Both are screen state rather than save state: what was agreed is
        // written down by StreetWager and read back from it, but a number a player has not
        // named yet is nobody's business but this page's, and a half-typed figure surviving a
        // quit would be a save recording a sentence that was never said.
        private int wagerRacer = -1;
        private int wagerOffer;

        // What the racer last said back. Its own field rather than the yard's, so a refusal
        // from a haggle does not surface on the yard's page after a back press.
        private string wagerNotice = "";

        // Which of the player's cars the slip page is currently offering, as a place in the
        // roster, and what he last said about it. Screen state for the same reason the haggle's
        // number is: a car a player is looking at is not a car they have put up, and a save
        // recording a stake nobody made would be a save recording a sentence never said.
        private int slipCarIndex = -1;
        private string slipNotice = "";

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

            // The yard is a fixed spot on one course, so it is built wherever that course is
            // loaded - driven out to deliberately or raced through on the way past - rather
            // than only when the hub sent the player there. A place that exists only when you
            // arrive by the front door is not a place.
            if (scene.name == StreetHangout.SceneName &&
                FindFirstObjectByType<HangoutGathering>() == null)
                new GameObject("DRIP KINGS " + StreetHangout.VenueName)
                    .AddComponent<HangoutGathering>();
            ArcadeCarController car = FindFirstObjectByType<ArcadeCarController>();
            if (car != null)
            {
                if (car.GetComponent<RaceCarVisuals>() == null)
                    car.gameObject.AddComponent<RaceCarVisuals>();
                if (car.GetComponent<RaceHandlingFeedback>() == null)
                    car.gameObject.AddComponent<RaceHandlingFeedback>();
                // Beside the handling feedback rather than in a scene, for the same reason:
                // a course that damaged nothing would leave the repair bill a page no car
                // ever earns, and wiring it per scene is how one course ends up being the
                // only one where crashing costs anything.
                if (car.GetComponent<RaceCollisionDamage>() == null)
                    car.gameObject.AddComponent<RaceCollisionDamage>();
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
                // The haggle page backs out to the yard rather than to the hub, because it was
                // opened from a row there: a player stepping away from one racer is still
                // standing in the lot, and dropping them on the hub would make them drive out
                // again to talk to the next man.
                else if (page == Page.Wager) OpenHangout();
                else if (page == Page.Garage || page == Page.Newspaper || page == Page.Circuit ||
                         page == Page.Hangout) OpenHub();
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

        /// <summary>
        /// Opens the circuit sign-up card: today's sanctioned events, what each costs and
        /// what each pays, before any credit changes hands. The hub is where this lives
        /// rather than the tablet, because entering an event ends with a course being loaded
        /// and the hub is the only screen in the game that loads one.
        /// </summary>
        private void OpenCircuit()
        {
            if (raceLoaded) Time.timeScale = 0f;
            circuitNotice = "";
            page = Page.Circuit;
        }

        /// <summary>
        /// Pays into an event and drives to its grid, or returns to a grid already paid for.
        ///
        /// <para>The build check comes before the money, which is the whole reason this is a
        /// method rather than a call straight to <see cref="CircuitRacing.TryEnter"/>: an
        /// event whose course is missing from this build would otherwise take an entry fee
        /// and hand the player to <see cref="EnsureSelectedTrackIsInThisBuild"/>, which would
        /// fall back to a course the entry does not name - a fee paid for a race that cannot
        /// be collected on. Nothing trims the scene list today, which is exactly why this is
        /// cheap to leave in.</para>
        ///
        /// <para>A player already on this grid is not charged again. They drove off, or
        /// stepped back to the menu, and the entry they bought is still good for the day.</para>
        /// </summary>
        private void EnterCircuitEvent(int index)
        {
            int track = CircuitRacing.TrackIndexOf(index);
            if (track < 0 || !TrackCatalog.IsAvailable(track))
            {
                circuitNotice = "That course is not in this build, so the entry is closed.";
                MarkUiDirty();
                return;
            }

            if (CircuitRacing.OpenEntryIndex != index)
            {
                if (!CircuitRacing.TryEnter(index))
                {
                    circuitNotice = CircuitRacing.WhyUnavailable(index) ??
                                    "That entry could not be taken.";
                    MarkUiDirty();
                    return;
                }

                circuitNotice = CircuitRacing.EnteredNotice(index);
            }

            StartTrack(track);
        }

        /// <summary>
        /// Hands over as much of the outstanding fines as the balance covers, and says what
        /// happened in the card's own notice slot.
        ///
        /// <para>On the circuit card rather than anywhere else because that is the only screen
        /// in the build a suspension is felt on, so it is where a player comes looking. A part
        /// payment is allowed and reported: a player working their way back out of a ban should
        /// see the figure fall rather than be told to come back with all of it.</para>
        /// </summary>
        private void PayFines()
        {
            int paid = PolicePenalty.PayOff();
            circuitNotice = paid <= 0
                ? "Nothing was handed over. " + PolicePenalty.LicenceLine()
                : "Paid " + paid + " CR of fines. " + PolicePenalty.LicenceLine();
            MarkUiDirty();
        }

        /// <summary>
        /// Opens the yard's page: who is out there tonight, who the player has met, and the
        /// way out to it. On the hub rather than the tablet for the circuit's reason - arriving
        /// ends with a course being loaded, and the hub is the only screen that loads one.
        /// </summary>
        private void OpenHangout()
        {
            if (raceLoaded) Time.timeScale = 0f;
            hangoutNotice = "";
            page = Page.Hangout;
        }

        /// <summary>
        /// Drives out to the yard: records the night and then loads its course.
        ///
        /// <para>The build check comes before the record, which is the whole reason this is a
        /// method rather than a call straight to <see cref="StreetHangout.Visit"/>. A course
        /// missing from this build would otherwise have the player written down as having
        /// stood in a yard they never reached, and then handed to
        /// <see cref="EnsureSelectedTrackIsInThisBuild"/>, which would fall back to a different
        /// course entirely. Nothing trims the scene list today, which is exactly why this is
        /// cheap to leave in - the same guard the circuit entry takes before it charges
        /// anybody.</para>
        /// </summary>
        private void DriveOutToHangout()
        {
            string shut = StreetHangout.WhyShut();
            if (shut != null)
            {
                hangoutNotice = shut;
                MarkUiDirty();
                return;
            }

            int track = StreetHangout.TrackIndex;
            if (track < 0 || !TrackCatalog.IsAvailable(track))
            {
                hangoutNotice = "That course is not in this build, so there is no way out there.";
                MarkUiDirty();
                return;
            }

            StreetHangout.Visit();
            hangoutNotice = StreetHangout.ArrivedNotice();
            StartTrack(track);
        }

        /// <summary>
        /// Stands in front of one racer to talk numbers. Opened from his row in the yard rather
        /// than from the hub, because a haggle is with somebody who is parked up tonight and
        /// the yard is the only screen that knows who that is.
        ///
        /// <para>The stepper opens where <see cref="StreetWager.SuggestedOpening"/> says, which
        /// is under his floor and over what the player has already had laughed at. A page that
        /// opened inside the band would hand over the answer the whole item exists to make a
        /// player read.</para>
        /// </summary>
        private void OpenWager(int index)
        {
            if (StreetHangout.At(index) == null) return;
            if (raceLoaded) Time.timeScale = 0f;
            wagerRacer = index;
            wagerOffer = StreetWager.HasAgreement && StreetWager.AgreedRacerIndex == index
                ? StreetWager.AgreedStake
                : StreetWager.SuggestedOpening(index);
            wagerNotice = "";
            page = Page.Wager;
        }

        /// <summary>
        /// Moves the number by one step. Floors at a single step rather than at nought, because
        /// nought is not an offer and a stepper that can reach it would have the player press
        /// OFFER on nothing and be told so.
        /// </summary>
        private void StepOffer(int steps)
        {
            long moved = (long)wagerOffer + (long)steps * StreetWager.Step;
            if (moved < StreetWager.Step) moved = StreetWager.Step;
            if (moved > int.MaxValue) moved = int.MaxValue;
            wagerOffer = (int)moved;
            MarkUiDirty();
        }

        /// <summary>
        /// Names the number. What comes back is his answer, in his own words, in the one slot
        /// the player is already looking at - the same shape the circuit card's refusals take.
        /// </summary>
        private void MakeOffer()
        {
            StreetWager.Reply reply = StreetWager.Offer(wagerRacer, wagerOffer);
            wagerNotice = StreetWager.ReplyLine(wagerRacer, reply, wagerOffer);
            if (reply == StreetWager.Reply.Agreed && ShowPoliceIfTheyCame()) return;
            MarkUiDirty();
        }

        /// <summary>
        /// Walks away from a handshake. Costs nothing: nothing was staked, because nothing
        /// settles a wager in this build yet.
        /// </summary>
        private void WalkAwayFromWager()
        {
            StreetWager.WalkAway();
            wagerNotice = "You walk away from it. Nothing was staked.";
            if (wagerRacer >= 0) wagerOffer = StreetWager.SuggestedOpening(wagerRacer);
            MarkUiDirty();
        }

        /// <summary>
        /// Opens the slip card: his car, what he wants to see against it, and the player's own
        /// fleet priced beside both. Reached from the haggle page rather than from the yard row,
        /// because cash and slips are two things to talk about with the same man standing in the
        /// same place, and a second button on a row already carrying one would be the yard
        /// telling a player there are two men there.
        ///
        /// <para>The page opens on <see cref="PinkSlip.SuggestedCarIndex"/>: the cheapest car
        /// they own that he will race, or the dearest one they own when none of them clears his
        /// bar. Unlike the haggle's stepper, which deliberately opens outside the band, there is
        /// nothing to give away here - both cars are priced on the page, which is the whole
        /// difference between weighing a trade and reading an opponent.</para>
        /// </summary>
        private void OpenPinkSlip(int index)
        {
            if (StreetHangout.At(index) == null) return;
            if (raceLoaded) Time.timeScale = 0f;
            wagerRacer = index;
            slipCarIndex = PinkSlip.HasStake && PinkSlip.StakedRacerIndex == index
                ? RosterIndexOf(PinkSlip.StakedCarId)
                : PinkSlip.SuggestedCarIndex(index);
            slipNotice = "";
            page = Page.PinkSlip;
        }

        /// <summary>
        /// Moves the selection through the fleet, wrapping, so a player with four cars does not
        /// reach the end of a list and stop. Nothing happens on an empty fleet, which is a save
        /// that cannot reach this page's one control in the first place.
        /// </summary>
        private void StepSlipCar(int steps)
        {
            int owned = CarOwnership.Count;
            if (owned <= 0)
            {
                slipCarIndex = -1;
                MarkUiDirty();
                return;
            }

            int moved = (slipCarIndex < 0 ? 0 : slipCarIndex) + steps;
            slipCarIndex = ((moved % owned) + owned) % owned;
            MarkUiDirty();
        }

        /// <summary>
        /// Puts the selected car up. What comes back is his answer, in his own words, in the one
        /// slot the player is already looking at - the shape every card in this build uses.
        /// </summary>
        private void OfferPinkSlip()
        {
            string carId = CarOwnership.IdAt(slipCarIndex);
            PinkSlip.Reply reply = PinkSlip.Offer(wagerRacer, carId);
            slipNotice = PinkSlip.ReplyLine(wagerRacer, reply, carId);
            if (reply == PinkSlip.Reply.Agreed && ShowPoliceIfTheyCame()) return;
            MarkUiDirty();
        }

        /// <summary>
        /// Puts the player in front of the lights if a stake has just brought them. Both
        /// staking cards call it, because a stop belongs to the night rather than to whichever
        /// card arranged it, and both of those cards are one level down from the lot where the
        /// choice is drawn.
        ///
        /// <para>The page is changed rather than a line being printed where the player is
        /// standing. A notice on the slip card saying the police have arrived, with the two
        /// buttons one BACK away, is the dead control this project keeps finding from the other
        /// side: a thing a player is told about and cannot act on where they are told.</para>
        /// </summary>
        private bool ShowPoliceIfTheyCame()
        {
            if (!StreetPolice.ShowsUpTonight) return false;
            OpenHangout();
            hangoutNotice = StreetPolice.ArrivalNotice();
            MarkUiDirty();
            return true;
        }

        /// <summary>
        /// Takes the stop. The race is off and the night out there is over; nothing is charged,
        /// because what a stop costs is the next item on the queue.
        /// </summary>
        private void PullOverForPolice()
        {
            hangoutNotice = StreetPolice.OutcomeLine(StreetPolice.PullOver());
            MarkUiDirty();
        }

        /// <summary>
        /// Drives off. Whether it works depends on what the law already has on this car and on
        /// the night, which is the gamble rather than a dice roll - see
        /// <see cref="StreetPolice.Run"/>.
        /// </summary>
        private void RunFromPolice()
        {
            hangoutNotice = StreetPolice.OutcomeLine(StreetPolice.Run());
            MarkUiDirty();
        }

        /// <summary>
        /// Takes the car back off the line. Costs nothing: nothing is settled by a slip in this
        /// build yet, so there is no race to be a no-show for.
        /// </summary>
        private void WalkAwayFromPinkSlip()
        {
            PinkSlip.WalkAway();
            slipNotice = "You take the keys back off the bonnet. Nothing was staked.";
            if (wagerRacer >= 0) slipCarIndex = PinkSlip.SuggestedCarIndex(wagerRacer);
            MarkUiDirty();
        }

        /// <summary>
        /// Where a car sits in the roster, or -1. Position is a thing to draw a row at and never
        /// a thing to write down, which is why this is worked out from the id each time rather
        /// than remembered.
        /// </summary>
        private static int RosterIndexOf(string carId)
        {
            if (string.IsNullOrEmpty(carId)) return -1;
            for (int i = 0; i < CarOwnership.Count; i++)
                if (CarOwnership.IdAt(i) == carId) return i;
            return -1;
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
        /// <para><b>Time now earns, for one thing only, and this is where it does it.</b> A
        /// forecourt trades whether or not its owner is standing on it, so
        /// <see cref="GasStation.SettleDueDays"/> is called here - the one verb in the game
        /// that moves the day - rather than from whichever screen happens to read the tank.
        /// A screen that settled a day as a side effect of being drawn would make a player's
        /// takings depend on which page they opened, and a settle nobody called would lose
        /// them silently; settling is idempotent per day, so the only thing that can go wrong
        /// here is nothing. Everything else is still earned: the board, the card and the yard
        /// all want a press. See <see cref="GasStation"/>.</para>
        ///
        /// <para><b>And time now costs, which is the other half of the same sentence - two
        /// things, since the rental counter landed.</b>
        /// <see cref="RentalCars.SettleDueDays"/> charges a day of whatever car is out on hire,
        /// and is called last of the three: a lease that goes unpaid ends in eviction and a
        /// hire that goes unpaid merely stands owed, so a balance that cannot meet both should
        /// spend itself on the business. The rest of this note is about the rent, and the hire
        /// sits behind it for the same reason the rent sits behind the
        /// takings.</para>
        ///
        /// <para><see cref="PropertyLeases.SettleDueDays"/> moves a day's rent in
        /// whichever direction a lease runs, and it is called <i>after</i> the forecourt's
        /// settle rather than before it. That ordering is load-bearing and invisible: a player
        /// renting a forecourt on a thin balance pays the rent out of the day's takings this
        /// way round, and is evicted at dawn for want of credits that arrive at noon the other.
        /// Both settles are idempotent per day, so the order is the only thing about this pair
        /// that can decide anything - see <see cref="PropertyLeases"/>.</para>
        /// </summary>
        private void AdvanceClock()
        {
            SimulationClock.AdvanceToNextPhase();
            // The yard answers to the hour, and the course it sits on may be loaded behind this
            // menu, so the cars come out or go home with the phase rather than at the next
            // scene load. The clock has no tick by design, so this is the moment it moved.
            HangoutGathering.RefreshLive();
            GasStation.SettleDueDays();
            // Rent after takings, deliberately. See the note above: this order is the
            // difference between a leased forecourt that pays its own rent and one evicted
            // before the day it owes for has earned anything.
            PropertyLeases.SettleDueDays();
            // And the hire last of the three, for the same kind of reason one step further
            // on. A lease that goes unpaid ends in eviction and costs a player a business; a
            // hire that goes unpaid costs them nothing yet and simply stands owed, so on a
            // balance that cannot meet both the rent must be the one that gets paid. What is
            // left owed is shown on the counter's own page and settles there or on the way
            // out of the hire - see RentalCars.SettleDueDays.
            RentalCars.SettleDueDays();
            MarkUiDirty();
        }

        /// <summary>
        /// Takes FREE ROAM's DRIVE OUT off the tablet and onto the chosen course. Says whether
        /// it went, so the page that drew the control can own up to a refusal rather than
        /// leaving a player pressing something that does nothing.
        ///
        /// <para><b>It goes through <see cref="OpenRace"/> rather than loading a scene, which
        /// is the whole of why this method exists on the menu.</b> The hub is the only screen
        /// in the game that loads one - the same reason the circuit's sign-up card lives here
        /// and not on the tablet - and three things have to happen in the right order on the
        /// way out: the build check, so a course missing from the scene list falls back
        /// instead of throwing and stranding a player on a dead menu; the time scale, which is
        /// nought while the tablet is open over a loaded race; and the page itself. A tablet
        /// page calling <c>SceneManager.LoadScene</c> would be a second place all three are
        /// dealt with, and the first to drift.</para>
        ///
        /// <para><b>No new course and no new page, deliberately.</b> This drives whatever
        /// <see cref="TrackCatalog"/> says the player last chose, which is the choice the hub's
        /// own lanes record - a free drive with no race objective would be a new
        /// <c>Page</c> and world work, and the queue's sizing says so in as many words. What
        /// FREE ROAM adds here is a second door to the course a player already picked, from the
        /// screen where they picked the car.</para>
        /// </summary>
        private bool DriveOutFromTablet()
        {
            if (!EnsureSelectedTrackIsInThisBuild()) return false;
            OpenRace();
            MarkUiDirty();
            return true;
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
