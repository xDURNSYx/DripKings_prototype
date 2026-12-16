#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the legal circuit: sanctioned daytime racing with an entry, a stated purse and
    /// no police.
    ///
    /// Five themes, in the order they matter.
    ///
    /// <para><b>The printer this item closed stays closed.</b> Before today a finish paid a
    /// flat 50 credits through the garage, every time the last gate was crossed, and the R key
    /// resets the race - 50 credits a lap, for ever, with no day spent and nothing written
    /// down. The purse now needs an entry that was paid today, for this course, and it is
    /// paid once. Both halves are run rather than reasoned about: a hundred finishes on one
    /// entry pay once, and a season of racing every event every day is walked day by day with
    /// the balance checked against what the card could possibly have paid.</para>
    ///
    /// <para><b>An entry names its course.</b> A finish on a course the open entry does not
    /// name pays nothing, which is what stops an entry into the long coast event being
    /// collected on the four-gate district. Not a tuning question: a hole of that shape has to
    /// be unsayable, the same way a part resale priced off retail had to be.</para>
    ///
    /// <para><b>Daylight hours, from the cycle table.</b> The circuit is the second lane
    /// <see cref="DayNightCycle"/> governs. Both directions are held: a card open at night
    /// makes the phase decorative, and a card shut by day is a lane nobody can race.</para>
    ///
    /// <para><b>What the figures are measured against.</b> The entries and purses are this
    /// run's judgement and neither doc names them. What they have to keep is asserted: an
    /// event never costs more than it pays, a day of racing out-earns a day of relief work -
    /// the spec's "climbing has to mean racing" - and a day of racing cannot buy the mechanic
    /// shop on its own, so climbing takes days rather than an afternoon.</para>
    ///
    /// <para><b>Practice is free and says so.</b> A finish with no entry behind it pays
    /// nothing and the finish line explains why, rather than reading as winnings gone
    /// missing.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate()"/>, so the player's save is
    /// never in the blast radius, and two assertions at the end check that the owner's balance
    /// is exactly where it was.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CircuitRacingSmokeTests
    {
        /// <summary>How many days the race-every-event grind runs.</summary>
        private const int SeasonDays = 120;

        /// <summary>How many finishes are driven on one entry, to prove it pays once.</summary>
        private const int RepeatFinishes = 100;

        [MenuItem("Drip Kings/MVP/Run Circuit Racing Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);

            int assertions = 0;
            try
            {
                CardShape(ref assertions);
                TheLane(ref assertions);
                Hours(ref assertions);
                EntryTakesTheFee(ref assertions);
                EntryNamesItsCourse(ref assertions);
                OnePursePerEventPerDay(ref assertions);
                PracticePaysNothing(ref assertions);
                RefusalsWriteNothing(ref assertions);
                TheSeason(ref assertions);
                MoneyScale(ref assertions);
                Screens(ref assertions);

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance is exactly where it was: every entry and purse " +
                    "in this suite moved inside an isolated store", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_CIRCUIT_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_CIRCUIT_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>The card itself, before any save state is involved.</summary>
        private static void CardShape(ref int count)
        {
            Assert(CircuitRacing.Count > 0, "the card carries events", ref count);
            Assert(CircuitRacing.At(-1) == null && CircuitRacing.At(CircuitRacing.Count) == null,
                "a position outside the card is nothing", ref count);
            Assert(CircuitRacing.IndexOf(null) < 0 && CircuitRacing.IndexOf("") < 0 &&
                   CircuitRacing.IndexOf("no-such-event") < 0,
                "an id the card does not carry finds nothing", ref count);
            Assert(CircuitRacing.TrackIndexOf(-1) < 0 && !CircuitRacing.TrackLoadable(-1),
                "an event that is not on the card runs on no course", ref count);

            int previousFee = 0;
            for (int i = 0; i < CircuitRacing.Count; i++)
            {
                CircuitRacing.Event race = CircuitRacing.At(i);
                Assert(race != null, "event " + i + " exists", ref count);
                Assert(!string.IsNullOrEmpty(race.Id), "event " + i + " has an id", ref count);
                Assert(!string.IsNullOrWhiteSpace(race.Name), race.Id + " is billed", ref count);
                Assert(!string.IsNullOrWhiteSpace(race.Description),
                    race.Id + " says what the course is", ref count);
                Assert(race.Description.EndsWith("."),
                    race.Id + " describes itself in finished sentences", ref count);
                Assert(race.EntryFee > 0, race.Id + " charges to enter", ref count);
                Assert(race.Purse > race.EntryFee,
                    race.Id + " pays more than it costs: " + race.Purse + " against " +
                    race.EntryFee + ". An event that cost more than it paid would be a trap " +
                    "drawn as an opportunity", ref count);
                Assert(race.NetPurse == race.Purse - race.EntryFee,
                    race.Id + " nets the purse less the entry", ref count);
                Assert(race.EntryFee >= previousFee,
                    race.Id + " does not cost less than the event above it; the card reads " +
                    "as a ladder rather than as prices in no order", ref count);
                previousFee = race.EntryFee;

                Assert(CircuitRacing.IndexOf(race.Id) == i, race.Id + " is found by its id",
                    ref count);
                Assert(race.Id != race.SceneName,
                    race.Id + " is its own id rather than its scene name, so a course can be " +
                    "renamed without rewriting what a save has entered", ref count);
                for (int j = i + 1; j < CircuitRacing.Count; j++)
                {
                    Assert(CircuitRacing.At(j).Id != race.Id,
                        "event ids are unique; " + race.Id + " appears twice", ref count);
                    Assert(CircuitRacing.At(j).SceneName != race.SceneName,
                        "no two events share a course; " + race.SceneName + " is run twice, " +
                        "and a finish could then satisfy either", ref count);
                }

                // The course has to be a course. An event naming a scene the track catalogue
                // does not carry would take an entry fee for a race that cannot be loaded.
                Assert(TrackCatalog.IndexOfScene(race.SceneName) >= 0,
                    race.Id + " runs on a course the track catalogue carries: " +
                    race.SceneName, ref count);
                Assert(CircuitRacing.TrackIndexOf(i) == TrackCatalog.IndexOfScene(race.SceneName),
                    race.Id + " reports that course's position", ref count);
                Assert(CircuitRacing.TrackLoadable(i) == TrackCatalog.IsAvailable(
                           TrackCatalog.IndexOfScene(race.SceneName)),
                    race.Id + " is loadable exactly when its course is in this build",
                    ref count);

                Assert(race.Purse <= CircuitRacing.HighestPurse,
                    race.Id + " is not better paid than the best-paid event", ref count);
                Assert(race.EntryFee >= CircuitRacing.CheapestEntryFee,
                    race.Id + " is not cheaper than the cheapest way onto a grid", ref count);
            }

            Assert(CircuitRacing.Keys().Length == CircuitRacing.Count + 3,
                "the key list covers every event, the winnings counter and both halves of the " +
                "entry, so the next key this card gains is restored without a suite being " +
                "edited again", ref count);
        }

        /// <summary>The row in the day/night table, and the button a player presses.</summary>
        private static void TheLane(ref int count)
        {
            Assert(CircuitRacing.Lane == DayNightCycle.Activity.LegalCircuitRace,
                "the card is the legal-circuit lane", ref count);

            DayNightCycle.Lane lane = DayNightCycle.For(CircuitRacing.Lane);
            Assert(lane != null, "and that lane has a row", ref count);
            Assert(lane.Reach == DayNightCycle.Reach.Open,
                "the lane is open now that the card exists; a feature in the build behind a " +
                "planned row is a door nobody can find", ref count);
            Assert(lane.Window == PhaseWindow.DaytimeOnly,
                "and it keeps daylight hours, which is the queue item's own word", ref count);
            Assert(Array.IndexOf(DripKingsMenuController.HubLaneNames(), lane.DisplayName) >= 0,
                "the hub draws a button named exactly as the lane names itself: " +
                lane.DisplayName, ref count);
        }

        /// <summary>The clock, which decides whether an entry can be taken at all.</summary>
        private static void Hours(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(CircuitRacing.FullCardPurse);

                Assert(SimulationClock.SetPhase(DayPhase.Daytime), "stand the clock at noon",
                    ref count);
                Assert(CircuitRacing.OpenNow, "the card is open in daylight", ref count);
                Assert(CircuitRacing.AvailableCount == CircuitRacing.Count,
                    "and every event on it can be entered", ref count);
                for (int i = 0; i < CircuitRacing.Count; i++)
                    Assert(CircuitRacing.WhyUnavailable(i) == null,
                        "an open event has no reason to give in daylight", ref count);

                Assert(SimulationClock.SetPhase(DayPhase.Night), "stand the clock at night",
                    ref count);
                Assert(!CircuitRacing.OpenNow, "the card is shut after dark", ref count);
                Assert(CircuitRacing.AvailableCount == 0,
                    "and nothing on it can be entered", ref count);
                for (int i = 0; i < CircuitRacing.Count; i++)
                {
                    string why = CircuitRacing.WhyUnavailable(i);
                    Assert(why != null && why.Contains("Daylight"),
                        "a shut card blames the hour rather than the build, because the build " +
                        "does carry it now", ref count);
                    Assert(!CircuitRacing.TryEnter(i),
                        "and refuses an entry taken after dark", ref count);
                    Assert(CircuitRacing.StatusLabel(i) == "AT SUNRISE",
                        "the badge says when it reopens rather than only that it is shut",
                        ref count);
                }
                Assert(!CircuitRacing.HasOpenEntry,
                    "nothing was entered after dark", ref count);

                SimulationClock.Reset();
            }
        }

        /// <summary>The entry: credits out, a place on the grid, nothing paid yet.</summary>
        private static void EntryTakesTheFee(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                CircuitRacing.Event race = CircuitRacing.At(0);
                ClassifiedsMarket.Receive(race.EntryFee);

                Assert(!CircuitRacing.HasOpenEntry, "a fresh save is on no grid", ref count);
                Assert(CircuitRacing.OpenEntryIndex < 0, "and holds no entry", ref count);
                Assert(CircuitRacing.Earned == 0, "and has won nothing", ref count);

                Assert(CircuitRacing.TryEnter(0), "the entry is taken", ref count);
                Assert(ClassifiedsMarket.Credits == 0,
                    "and the fee left the balance: " + race.EntryFee + " CR", ref count);
                Assert(CircuitRacing.OpenEntryIndex == 0, "the player is on that grid",
                    ref count);
                Assert(CircuitRacing.HasOpenEntry, "and the card says so", ref count);
                Assert(CircuitRacing.Earned == 0,
                    "an entry pays nothing by itself; the purse is for finishing", ref count);
                Assert(CircuitRacing.StatusLabel(0) == "ON THE GRID",
                    "the row reads as entered rather than as open", ref count);
                Assert(!CircuitRacing.CanEnter(0),
                    "and cannot be entered a second time, which would charge twice for one " +
                    "place", ref count);
                Assert(CircuitRacing.WhyUnavailable(0).Contains(race.Purse.ToString()),
                    "the row tells an entered player what there is to collect", ref count);

                // An entry is good for its own day. A save left on a grid overnight comes back
                // to a card that has forgotten it, rather than to a purse it can still claim.
                Assert(SimulationClock.AdvanceDay(), "a day passes", ref count);
                Assert(CircuitRacing.OpenEntryIndex < 0,
                    "yesterday's entry is not today's grid", ref count);
                Assert(CircuitRacing.Settle(race.SceneName) == 0,
                    "and finishing on it pays nothing", ref count);

                // Entering a second event abandons the first, and the first fee is gone.
                if (CircuitRacing.Count > 1)
                {
                    SimulationClock.Reset();
                    CircuitRacing.ClearRecord();
                    ClassifiedsMarket.Receive(CircuitRacing.At(0).EntryFee +
                                              CircuitRacing.At(1).EntryFee);
                    Assert(CircuitRacing.TryEnter(0), "enter the first event", ref count);
                    Assert(CircuitRacing.TryEnter(1), "then walk to the second", ref count);
                    Assert(CircuitRacing.OpenEntryIndex == 1,
                        "only the latest entry is live; two grids at once would let one finish " +
                        "satisfy both", ref count);
                    Assert(ClassifiedsMarket.Credits == 0,
                        "and the abandoned entry was not refunded", ref count);
                    Assert(CircuitRacing.Settle(CircuitRacing.At(0).SceneName) == 0,
                        "the abandoned course pays nothing", ref count);
                }

                CircuitRacing.ClearRecord();
                Assert(!CircuitRacing.HasOpenEntry && CircuitRacing.Earned == 0,
                    "the record clears", ref count);
            }
        }

        /// <summary>
        /// The hole this would be without a course check: enter the long event, drive the
        /// short one, collect. Run rather than reasoned about.
        /// </summary>
        private static void EntryNamesItsCourse(ref int count)
        {
            if (CircuitRacing.Count < 2)
            {
                Assert(true, "only one event on the card, so no course can be swapped",
                    ref count);
                return;
            }

            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                CircuitRacing.Event dear = CircuitRacing.At(CircuitRacing.Count - 1);
                CircuitRacing.Event cheap = CircuitRacing.At(0);
                ClassifiedsMarket.Receive(dear.EntryFee);

                Assert(CircuitRacing.TryEnter(CircuitRacing.Count - 1),
                    "enter the dearest event", ref count);
                Assert(CircuitRacing.Settle(cheap.SceneName) == 0,
                    "finishing a course the entry does not name pays nothing: " +
                    dear.Purse + " CR was not paid for a lap of " + cheap.SceneName, ref count);
                Assert(ClassifiedsMarket.Credits == 0,
                    "and the balance did not move", ref count);
                Assert(CircuitRacing.OpenEntryIndex == CircuitRacing.Count - 1,
                    "the entry is still open, because nothing was collected on it", ref count);
                Assert(CircuitRacing.Settle("") == 0 && CircuitRacing.Settle(null) == 0,
                    "a finish on no course at all pays nothing", ref count);
                Assert(CircuitRacing.Settle("DripKings_StartMenu") == 0,
                    "and neither does one on a scene that is not a course", ref count);

                Assert(CircuitRacing.Settle(dear.SceneName) == dear.Purse,
                    "the course the entry named pays its stated purse", ref count);
                Assert(ClassifiedsMarket.Credits == dear.Purse,
                    "and the purse is in the balance", ref count);
            }
        }

        /// <summary>One purse per event per day, however many times the last gate is crossed.</summary>
        private static void OnePursePerEventPerDay(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                CircuitRacing.Event race = CircuitRacing.At(0);
                ClassifiedsMarket.Receive(race.EntryFee);

                Assert(CircuitRacing.TryEnter(0), "enter", ref count);
                Assert(CircuitRacing.Settle(race.SceneName) == race.Purse,
                    "the first finish pays the purse", ref count);
                Assert(CircuitRacing.Earned == race.Purse,
                    "and the winnings are written down", ref count);
                Assert(!CircuitRacing.HasOpenEntry,
                    "the entry is spent; the grid is given up by collecting on it", ref count);
                Assert(CircuitRacing.WonToday(0), "the event has run today", ref count);
                Assert(WonDayIsToday(0),
                    "and it is written down against today's date", ref count);

                // The R key resets the race, which is how the old flat 50 was minted. Cross
                // the line a hundred more times and the card pays nothing more.
                int balance = ClassifiedsMarket.Credits;
                for (int i = 0; i < RepeatFinishes; i++)
                    Assert(CircuitRacing.Settle(race.SceneName) == 0,
                        "finish " + (i + 2) + " on a spent entry pays nothing", ref count);
                Assert(ClassifiedsMarket.Credits == balance,
                    "and " + RepeatFinishes + " laps later the balance has not moved: this is " +
                    "the restart printer the old finish reward was", ref count);

                Assert(!CircuitRacing.CanEnter(0),
                    "the event cannot be re-entered the same day", ref count);
                Assert(CircuitRacing.WhyUnavailable(0).Contains("morning"),
                    "and the row says when it comes back", ref count);
                Assert(CircuitRacing.StatusLabel(0) == "RUN TODAY",
                    "the badge agrees with it", ref count);

                // Paying in again and entering tomorrow works, which is what makes the card a
                // living and not a one-off.
                ClassifiedsMarket.Receive(race.EntryFee);
                Assert(SimulationClock.AdvanceDay(), "a day passes", ref count);
                Assert(!CircuitRacing.WonToday(0), "the card is redrawn", ref count);
                Assert(CircuitRacing.CanEnter(0), "and the event is open again", ref count);
                Assert(CircuitRacing.TryEnter(0) &&
                       CircuitRacing.Settle(race.SceneName) == race.Purse,
                    "a second day pays a second purse", ref count);
                Assert(CircuitRacing.Earned == race.Purse * 2,
                    "and the record carries both", ref count);
            }
        }

        /// <summary>A lap with no entry behind it: the hub's own track buttons.</summary>
        private static void PracticePaysNothing(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(CircuitRacing.FullCardPurse);
                int balance = ClassifiedsMarket.Credits;

                for (int i = 0; i < CircuitRacing.Count; i++)
                {
                    Assert(CircuitRacing.Settle(CircuitRacing.At(i).SceneName) == 0,
                        "a practice lap of " + CircuitRacing.At(i).Name + " pays nothing",
                        ref count);
                    Assert(!CircuitRacing.WonToday(i),
                        "and does not use up the event's day", ref count);
                }
                Assert(ClassifiedsMarket.Credits == balance,
                    "practice moved no credits at all", ref count);
                Assert(CircuitRacing.Earned == 0, "and won nothing", ref count);

                Assert(CircuitRacing.FinishNotice(0).Contains("PRACTICE"),
                    "and the finish line says so, rather than reading as winnings gone " +
                    "missing - which, for anybody who played this build before today, they " +
                    "have", ref count);
                Assert(CircuitRacing.FinishNotice(0).Contains("CIRCUIT"),
                    "and points at where a purse comes from", ref count);
                Assert(CircuitRacing.FinishNotice(50).Contains("50"),
                    "a paid finish names what it paid", ref count);
            }
        }

        /// <summary>Every refusal leaves the save exactly as it found it.</summary>
        private static void RefusalsWriteNothing(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                CircuitRacing.Event race = CircuitRacing.At(0);

                // Broke: the entry is the floor under this lane, and day work is the floor
                // under that.
                Assert(ClassifiedsMarket.Credits == 0, "start broke", ref count);
                Assert(!CircuitRacing.CanEnter(0), "a broke player cannot enter", ref count);
                string why = CircuitRacing.WhyUnavailable(0);
                Assert(why != null && why.Contains(race.EntryFee.ToString()),
                    "and is told what the entry costs", ref count);
                Assert(CircuitRacing.StatusLabel(0) == "ENTRY UNPAID",
                    "the badge says the entry is the problem, not the hour", ref count);
                Assert(!CircuitRacing.TryEnter(0), "the entry is refused", ref count);
                Assert(!CircuitRacing.HasOpenEntry && ClassifiedsMarket.Credits == 0,
                    "and nothing was written", ref count);

                // One credit short is still short.
                ClassifiedsMarket.Receive(race.EntryFee - 1);
                Assert(!CircuitRacing.TryEnter(0),
                    "one credit short of the entry is refused", ref count);
                Assert(ClassifiedsMarket.Credits == race.EntryFee - 1,
                    "and costs nothing to be refused", ref count);

                // An event that is not on the card.
                Assert(!CircuitRacing.TryEnter(-1) &&
                       !CircuitRacing.TryEnter(CircuitRacing.Count),
                    "a position outside the card cannot be entered", ref count);
                Assert(CircuitRacing.WhyUnavailable(-1) != null,
                    "and still answers rather than returning null", ref count);
                Assert(CircuitRacing.StatusLabel(-1) == "",
                    "with no badge to draw", ref count);
                Assert(CircuitRacing.EnteredNotice(-1) == "",
                    "and no entry notice", ref count);

                // Settling with nothing open.
                Assert(CircuitRacing.Settle(race.SceneName) == 0,
                    "a finish with no entry pays nothing", ref count);

                // Giving up a grid without collecting: the fee bought a place, and the place
                // was taken.
                ClassifiedsMarket.Receive(1);
                Assert(CircuitRacing.TryEnter(0), "enter", ref count);
                int afterFee = ClassifiedsMarket.Credits;
                CircuitRacing.ClearEntry();
                Assert(!CircuitRacing.HasOpenEntry, "the grid is given up", ref count);
                Assert(ClassifiedsMarket.Credits == afterFee,
                    "and the entry fee is not refunded", ref count);
            }
        }

        /// <summary>
        /// A season: every event, every day, for <see cref="SeasonDays"/> days. The balance is
        /// checked against the most the card could have paid on every one of them, so an
        /// arithmetic that is slightly wrong fails the walk rather than passing a sentence.
        /// </summary>
        private static void TheSeason(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(CircuitRacing.FullCardPurse);
                int opening = ClassifiedsMarket.Credits;
                int wonTotal = 0;

                for (int day = 0; day < SeasonDays; day++)
                {
                    for (int i = 0; i < CircuitRacing.Count; i++)
                    {
                        Assert(CircuitRacing.CanEnter(i),
                            "day " + day + ": " + CircuitRacing.At(i).Name + " is open to a " +
                            "player who can pay the entry", ref count);
                        Assert(CircuitRacing.TryEnter(i), "day " + day + ": entered", ref count);
                        int paid = CircuitRacing.Settle(CircuitRacing.At(i).SceneName);
                        Assert(paid == CircuitRacing.At(i).Purse,
                            "day " + day + ": the stated purse was paid", ref count);
                        wonTotal += paid;
                    }

                    Assert(ClassifiedsMarket.Credits ==
                           opening + CircuitRacing.FullCardNet * (day + 1),
                        "day " + day + ": the balance is the opening plus a day's net racing " +
                        "per day, exactly - no purse paid twice and no entry uncharged",
                        ref count);
                    Assert(CircuitRacing.Earned == wonTotal,
                        "day " + day + ": the winnings counter carries every purse", ref count);
                    Assert(SimulationClock.AdvanceDay(), "day " + day + ": the day turns",
                        ref count);
                }

                Assert(CircuitRacing.Earned == CircuitRacing.FullCardPurse * SeasonDays,
                    "a season of racing everything won every purse once a day: " +
                    CircuitRacing.Earned + " CR", ref count);
            }
        }

        /// <summary>
        /// What the figures have to keep. The entries and purses are this run's judgement;
        /// these are the properties that judgement answers to, so a later run changing a
        /// number is told what it broke rather than left guessing.
        /// </summary>
        private static void MoneyScale(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(CircuitRacing.CheapestEntryFee <= LocalGarage.StartingAllowance,
                    "a new player can afford a grid on the opening allowance: " +
                    CircuitRacing.CheapestEntryFee + " against " +
                    LocalGarage.StartingAllowance, ref count);
                Assert(CircuitRacing.FullCardNet > DayWork.FullBoardPay,
                    "a day of racing out-earns a day of relief work: " +
                    CircuitRacing.FullCardNet + " against " + DayWork.FullBoardPay +
                    ". This is the beta one spec's 'climbing has to mean racing'; a board " +
                    "that paid better than the circuit would make racing the hobby",
                    ref count);
                Assert(CircuitRacing.FullCardNet < ClassifiedsMarket.MechanicShopPrice,
                    "and a day of it cannot buy the mechanic shop: " +
                    CircuitRacing.FullCardNet + " against " +
                    ClassifiedsMarket.MechanicShopPrice + ". Climbing takes days rather than " +
                    "an afternoon", ref count);
                Assert(DayWork.FullBoardPay > CircuitRacing.CheapestEntryFee,
                    "a day on the relief board covers the cheapest entry, so a player who " +
                    "loses everything can work their way back onto a grid in a day: " +
                    DayWork.FullBoardPay + " against " + CircuitRacing.CheapestEntryFee,
                    ref count);
                Assert(DayWork.ReliefCeiling > CircuitRacing.CheapestEntryFee,
                    "and the board is still open to them while they do", ref count);
                Assert(CircuitRacing.HighestPurse > DayWork.HighestPay,
                    "the best purse beats the best-paid round: " + CircuitRacing.HighestPurse +
                    " against " + DayWork.HighestPay, ref count);

                // The old flat finish reward, named rather than forgotten: the district sprint
                // nets exactly what every lap used to mint, which is the continuity this item
                // is allowed to keep.
                Assert(CircuitRacing.At(0).NetPurse == 50,
                    "the cheapest event nets what the old unbounded finish reward paid, once " +
                    "a day for an entry instead of once a lap for nothing", ref count);
            }
        }

        /// <summary>The wording the screens draw, which is where "known payout" is kept.</summary>
        private static void Screens(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                Assert(CircuitRacing.CardNotice.Contains("No police"),
                    "the card says there are no police in it, which is the queue item's own " +
                    "promise", ref count);
                Assert(CircuitRacing.CardNotice.Contains("once a day"),
                    "and that an event pays once a day", ref count);
                Assert(CircuitRacing.CardNotice.Contains(CircuitRacing.Earned.ToString()),
                    "and what it has paid this save", ref count);

                for (int i = 0; i < CircuitRacing.Count; i++)
                {
                    CircuitRacing.Event race = CircuitRacing.At(i);
                    string notice = CircuitRacing.EnteredNotice(i);
                    Assert(notice.Contains(race.EntryFee.ToString()) &&
                           notice.Contains(race.Purse.ToString()),
                        race.Id + " tells a player what they paid and what they stand to " +
                        "collect", ref count);
                    Assert(notice.Contains(race.Name), "and which event they are in", ref count);
                    Assert(!string.IsNullOrEmpty(CircuitRacing.StatusLabel(i)),
                        race.Id + " has a badge to draw in every state", ref count);
                }
            }
        }

        /// <summary>
        /// Whether the day written against the event just won is today's. A named read rather
        /// than an inline one, because the date being the token is the whole reason nothing
        /// has to notice a rollover and clear a flag.
        /// </summary>
        private static bool WonDayIsToday(int index) =>
            CircuitRacing.LastWonDay(index) == SimulationClock.Day;

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
