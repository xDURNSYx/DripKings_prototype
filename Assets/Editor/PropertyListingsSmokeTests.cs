#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the property board: which businesses are for sale on a given day, and the one
    /// door a player buys one through.
    ///
    /// <para><b>The item's words are "appearing and disappearing over time, so property is
    /// watched for rather than unlocked by a balance", and the two halves of that break in
    /// opposite directions.</b> A window that is too tight locks a player out of a business
    /// for good, which is worse than the balance unlock it replaces; a window that is too
    /// loose never closes, which is the balance unlock wearing a schedule. So the window is
    /// swept rather than spot-checked: every listing is walked day by day over a stretch
    /// several cycles long, and what is asserted is that the days it is up are exactly the
    /// days the cycle says and that it is never more than one cycle away from coming
    /// back.</para>
    ///
    /// <para><b>The floor is checked against the board, not against the garage.</b> The
    /// promise this class makes a player is that there is always something to buy, and today
    /// that is true because the garage is on a cycle of one. Asserting it of the garage would
    /// pass the day somebody put the garage on a cycle of seven; asserting it of the board
    /// fails that day, which is the day it needs to fail.</para>
    ///
    /// <para><b>And the claim that this class saves nothing is measured rather than
    /// commented.</b> A <see cref="MemoryStore"/> is counted before and after two hundred days
    /// of reads of every verb on the board. An unbounded per-id collection has cost this
    /// project 866 seconds a sweep once already, and a board that quietly wrote what it rolled
    /// would be that shape again, one key per listing per cycle.</para>
    ///
    /// <para><b>One assertion here exists to document a decision rather than to catch a
    /// bug.</b> The three businesses' own purchase verbs are deliberately <i>not</i> gated by
    /// the window - the gate is on the route a player takes, not on the mechanics - so the
    /// suite buys off-board through the raw verb and asserts it still works. Without that
    /// line, a later run reading only the board would reasonably "fix" the verbs and would
    /// break every suite's setup and the layout walk's second save with it.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate()"/>, and the player's own
    /// balance and the three businesses' ownership keys are checked at the end to be exactly
    /// where they were.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PropertyListingsSmokeTests
    {
        /// <summary>
        /// How many days every sweep in here walks. Several cycles of the longest listing on
        /// the board, so a window that drifts has somewhere to drift to rather than being
        /// asked about once.
        /// </summary>
        private const int SweepDays = 200;

        /// <summary>
        /// The ids the tablet looks a listing up by. Spelled here as well as in the board
        /// because that lookup is the one way this feature fails silently: an id renamed on
        /// one side leaves <c>IndexOf</c> returning -1, and every read on -1 answers with a
        /// false or an empty string, so three rows would quietly draw a blank label where a
        /// BUY used to be and no suite that only read the board would notice.
        /// </summary>
        private static readonly string[] DrawnIds =
        {
            "mechanic-shop", "gas-station", "spray-booth"
        };

        /// <summary>
        /// What the board actually came out as, carried into the marker line so the owner
        /// reads the shape rather than only that a gate went green.
        /// </summary>
        private static string findings = string.Empty;

        [MenuItem("Drip Kings/MVP/Run Property Listing Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);
            bool ownedShop = ClassifiedsMarket.OwnsShop;
            bool ownedStation = GasStation.OwnsStation;
            bool ownedBooth = PaintShop.OwnsPaintShop;

            int assertions = 0;
            findings = string.Empty;
            try
            {
                TheTable(ref assertions);
                TheWindow(ref assertions);
                TheFloor(ref assertions);
                NothingIsSaved(ref assertions);
                TheOneDoor(ref assertions);
                TheRawVerbsAreNotGated(ref assertions);
                OwnedComesOffTheBoard(ref assertions);
                Screens(ref assertions);

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits &&
                       ClassifiedsMarket.OwnsShop == ownedShop &&
                       GasStation.OwnsStation == ownedStation &&
                       PaintShop.OwnsPaintShop == ownedBooth,
                    "the player's own balance and the three businesses they do or do not own " +
                    "are exactly where they were: every purchase in this suite happened " +
                    "inside an isolated store", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_PROPERTY_PASS: " + assertions + " assertions passed. " +
                    findings);
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_PROPERTY_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // --------------------------------------------------------------------- the table

        /// <summary>
        /// The board itself: the invariants a row has to satisfy before any of the arithmetic
        /// below it means anything.
        /// </summary>
        private static void TheTable(ref int count)
        {
            // Isolated even though nothing here buys anything: a listing's price and line are
            // read off its business, and two of those read the one tuning set through the
            // store. A read that loads a default is still a write.
            using (SimulationStore.Isolate())
            {
                TheTableRows(ref count);
            }
        }

        private static void TheTableRows(ref int count)
        {
            Assert(PropertyListings.Count > 0, "the board has listings on it", ref count);
            Assert(PropertyListings.At(-1) == null &&
                   PropertyListings.At(PropertyListings.Count) == null,
                "a position off the end of the board is nothing, not the nearest row",
                ref count);
            Assert(PropertyListings.IndexOf(null) < 0 &&
                   PropertyListings.IndexOf("") < 0 &&
                   PropertyListings.IndexOf("no-such-business") < 0,
                "an id the board does not carry resolves to nothing", ref count);

            for (int i = 0; i < PropertyListings.Count; i++)
            {
                PropertyListings.Listing listing = PropertyListings.At(i);
                string where = "listing " + i;

                Assert(!string.IsNullOrEmpty(listing.Id), where + " is spelled", ref count);
                Assert(!string.IsNullOrEmpty(listing.Title), where + " is named", ref count);
                Assert(PropertyListings.IndexOf(listing.Id) == i,
                    listing.Id + " resolves back to its own position", ref count);

                // A cycle of nought is a listing that exists and never appears, which is the
                // refusal the yard's cast makes of a cadence of nought rather than dividing
                // by it.
                Assert(listing.EveryDays >= 1,
                    listing.Id + " comes round: a cycle of " + listing.EveryDays, ref count);
                Assert(listing.RunsForDays >= 1,
                    listing.Id + " stays at least a day once it arrives", ref count);

                // And a run longer than its own cycle is a listing that never comes off,
                // which is the balance unlock this item replaces wearing a schedule.
                Assert(listing.RunsForDays <= listing.EveryDays,
                    listing.Id + " comes off the board again: it runs " + listing.RunsForDays +
                    " days of every " + listing.EveryDays, ref count);
                Assert(listing.FirstDay >= SimulationClock.FirstDay,
                    listing.Id + " first appears on a day a save can reach: day " +
                    listing.FirstDay, ref count);

                Assert(listing.Price > 0,
                    listing.Id + " is asking something: " + listing.Price + " CR", ref count);
                Assert(!string.IsNullOrEmpty(listing.Line),
                    listing.Id + " carries a line off its own business", ref count);
                Assert(!string.IsNullOrEmpty(listing.Bought),
                    listing.Id + " has something to say when it is bought", ref count);
            }

            // Ids are unique, because the tablet looks three of them up by hand and a
            // duplicate would hand two rows the same window.
            for (int i = 0; i < PropertyListings.Count; i++)
                for (int j = i + 1; j < PropertyListings.Count; j++)
                    Assert(PropertyListings.At(i).Id != PropertyListings.At(j).Id,
                        "no two listings share an id: " + PropertyListings.At(i).Id, ref count);

            // The three the screens draw by name.
            for (int i = 0; i < DrawnIds.Length; i++)
                Assert(PropertyListings.IndexOf(DrawnIds[i]) >= 0,
                    "the tablet draws a row for " + DrawnIds[i] + ", so the board has to " +
                    "carry that id: a rename here draws a blank label instead of a BUY",
                    ref count);
        }

        // -------------------------------------------------------------------- the window

        /// <summary>
        /// The arithmetic, walked day by day rather than asked about once. For every listing
        /// and every day of a long stretch: the days it is up are the days its cycle says, it
        /// is never more than one cycle from coming back, and the three derived reads - the
        /// next day, the last day of a run and the days left on one - all agree with the walk.
        /// </summary>
        private static void TheWindow(ref int count)
        {
            int first = SimulationClock.FirstDay;

            for (int i = 0; i < PropertyListings.Count; i++)
            {
                PropertyListings.Listing listing = PropertyListings.At(i);
                int upDays = 0;
                int longestGap = 0;
                int gap = 0;

                for (int day = first; day < first + SweepDays; day++)
                {
                    bool up = PropertyListings.IsListedOn(i, day);

                    // The window, stated the other way round from the way it is computed.
                    bool expected = day >= listing.FirstDay &&
                                    (day - listing.FirstDay) % listing.EveryDays <
                                        listing.RunsForDays;
                    Assert(up == expected,
                        listing.Id + " on day " + day + ": the board and the cycle agree",
                        ref count);

                    if (up)
                    {
                        upDays++;
                        if (gap > longestGap) longestGap = gap;
                        gap = 0;
                    }
                    else if (day >= listing.FirstDay)
                    {
                        gap++;
                    }

                    // The next-listed read, against the walk rather than against itself.
                    int next = PropertyListings.NextListedDayFrom(i, day);
                    Assert(next >= day,
                        listing.Id + " is never next listed in the past: day " + day +
                        " answered " + next, ref count);
                    Assert(PropertyListings.IsListedOn(i, next),
                        listing.Id + " is actually on the board on the day it names: " + next,
                        ref count);
                    for (int between = day; between < next; between++)
                        Assert(!PropertyListings.IsListedOn(i, between),
                            listing.Id + " names the first such day, not a later one: day " +
                            between + " against " + next, ref count);

                    // Nothing on this board is ever gone for good. One cycle is the bound,
                    // and it is the bound a player is owed rather than a comfortable one.
                    Assert(next - day <= listing.EveryDays,
                        listing.Id + " is never more than a cycle away: day " + day +
                        " waits " + (next - day) + " against a cycle of " + listing.EveryDays,
                        ref count);
                    Assert(PropertyListings.DaysUntilListed(i, day) == next - day,
                        listing.Id + " counts the wait the same way it names the day",
                        ref count);

                    int last = PropertyListings.LastListedDayOfRun(i, day);
                    int left = PropertyListings.DaysLeftListed(i, day);
                    if (!up)
                    {
                        Assert(last < 0 && left == 0,
                            listing.Id + " has no run to be in on day " + day, ref count);
                        continue;
                    }

                    Assert(last >= day && left == last - day + 1 && left >= 1,
                        listing.Id + " on day " + day + " is in a run ending day " + last,
                        ref count);
                    Assert(PropertyListings.IsListedOn(i, last),
                        listing.Id + " is on the board on the last day of its own run",
                        ref count);

                    // Only a listing that comes off has a day after its run. A cycle of one
                    // runs into the next run with no gap between them, which is what the
                    // board's floor row is for - see TheFloor - and the first version of this
                    // assertion claimed otherwise and failed on it.
                    if (listing.RunsForDays < listing.EveryDays)
                        Assert(!PropertyListings.IsListedOn(i, last + 1),
                            listing.Id + " is off the board the day after its run ends: " +
                            (last + 1), ref count);
                    else
                        Assert(PropertyListings.IsListedOn(i, last + 1),
                            listing.Id + " runs every day, so there is no day after its run: " +
                            (last + 1), ref count);
                    Assert(left <= listing.RunsForDays,
                        listing.Id + " never has more days left than its run is long",
                        ref count);
                }

                // What the sweep came out as, which is the sentence an owner can read and
                // argue with - these are the only tuning numbers this item has.
                Assert(upDays > 0, listing.Id + " is on the board at all", ref count);
                Assert(longestGap <= listing.EveryDays - listing.RunsForDays,
                    listing.Id + " is never off the board longer than its cycle leaves: " +
                    longestGap + " days", ref count);

                findings += listing.Id + " " + upDays + "/" + SweepDays + " days (every " +
                            listing.EveryDays + " for " + listing.RunsForDays + ", from day " +
                            listing.FirstDay + "). ";
            }
        }

        // --------------------------------------------------------------------- the floor

        /// <summary>
        /// There is always something to buy. Asserted of the board rather than of the garage,
        /// for the reason in the class note: the garage is only why it is true today.
        /// </summary>
        private static void TheFloor(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                int first = SimulationClock.FirstDay;
                int busiest = 0;

                for (int day = first; day < first + SweepDays; day++)
                {
                    int live = PropertyListings.AvailableCountOn(day);
                    Assert(live >= 1,
                        "something is for sale on day " + day + ": an empty board is a stall " +
                        "with a schedule on it", ref count);
                    if (live > busiest) busiest = live;

                    int[] rows = PropertyListings.AvailableOn(day);
                    Assert(rows.Length == live,
                        "the board's rows and its count agree on day " + day, ref count);
                    for (int r = 0; r < rows.Length; r++)
                        Assert(PropertyListings.IsAvailableOn(rows[r], day),
                            "every row the board hands over on day " + day + " is on it",
                            ref count);
                    for (int r = 1; r < rows.Length; r++)
                        Assert(rows[r] > rows[r - 1],
                            "the board keeps its table's order on day " + day + ", so a row " +
                            "does not move under a finger when a second listing arrives",
                            ref count);
                }

                Assert(busiest >= 2,
                    "the board is more than one row on some days: " + busiest + " at its " +
                    "busiest over " + SweepDays + " days", ref count);
                findings += "at most " + busiest + " at once. ";
            }
        }

        // ----------------------------------------------------------------- nothing saved

        /// <summary>
        /// The board writes nothing. Counted rather than claimed: a store is measured before
        /// and after a long sweep of every read on the class.
        /// </summary>
        private static void NothingIsSaved(ref int count)
        {
            Assert(PropertyListings.Keys().Length == 0,
                "the board declares no keys of its own", ref count);

            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                SimulationClock.Reset();
                int before = store.KeyCount;

                for (int day = SimulationClock.FirstDay;
                     day < SimulationClock.FirstDay + SweepDays; day++)
                {
                    for (int i = 0; i < PropertyListings.Count; i++)
                    {
                        PropertyListings.IsListedOn(i, day);
                        PropertyListings.IsAvailableOn(i, day);
                        PropertyListings.NextListedDayFrom(i, day);
                        PropertyListings.LastListedDayOfRun(i, day);
                        PropertyListings.DaysLeftListed(i, day);
                    }
                    PropertyListings.AvailableOn(day);
                    PropertyListings.AvailableCountOn(day);
                    PropertyListings.NextArrivalDayFrom(day);
                }

                Assert(store.KeyCount == before,
                    "two hundred days of reading the board wrote nothing: " + store.KeyCount +
                    " keys against " + before + ". A board that rolled itself and saved what " +
                    "it rolled would be one key per listing per cycle, which is the shape " +
                    "that cost this project 866 seconds a sweep once", ref count);
            }
        }

        // ------------------------------------------------------------------- the one door

        /// <summary>
        /// The purchase route: what it refuses, what it allows, and that an allowed press goes
        /// through the business's own verb rather than round it.
        /// </summary>
        private static void TheOneDoor(ref int count)
        {
            int station = PropertyListings.IndexOf("gas-station");
            PropertyListings.Listing listing = PropertyListings.At(station);

            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(1000000);

                Assert(!PropertyListings.TryBuy(-1) &&
                       !PropertyListings.TryBuy(PropertyListings.Count),
                    "a position off the board buys nothing", ref count);

                // Day one, with the money in hand and the forecourt not yet listed. This is
                // the assertion the whole item turns on: a balance that covers it is no
                // longer enough.
                Assert(!PropertyListings.IsListedOn(station, SimulationClock.Day),
                    "the forecourt is not on the board on the first day, so the refusal " +
                    "below is about the window rather than about the balance", ref count);
                Assert(ClassifiedsMarket.Credits >= listing.Price,
                    "and the balance would cover it twice over", ref count);
                Assert(!PropertyListings.TryBuy(station),
                    "a business that is not on the board cannot be bought, however full the " +
                    "balance", ref count);
                Assert(!GasStation.OwnsStation,
                    "and the refusal left no forecourt behind it", ref count);
                Assert(!PropertyListings.CanBuy(station) &&
                       PropertyListings.WhyUnavailable(station) != null,
                    "the model says why before the press rather than after it", ref count);

                // Forward to the day it is listed, through the clock a player actually turns.
                int listed = PropertyListings.NextListedDayFrom(station, SimulationClock.Day);
                Assert(SimulationClock.AdvanceDays(listed - SimulationClock.Day),
                    "the days pass to day " + listed, ref count);
                Assert(PropertyListings.IsAvailableToday(station) &&
                       PropertyListings.CanBuy(station),
                    "the forecourt is on the board on day " + listed, ref count);

                int before = ClassifiedsMarket.Credits;
                int price = listing.Price;
                Assert(PropertyListings.TryBuy(station),
                    "and it can be bought on the day it is listed", ref count);
                Assert(GasStation.OwnsStation,
                    "the board's door hands the purchase to the forecourt's own verb: the " +
                    "station is owned, not merely marked sold", ref count);
                Assert(ClassifiedsMarket.Credits == before - price,
                    "and the price came out of the balance exactly once: " + before + " to " +
                    ClassifiedsMarket.Credits + " against " + price + " CR", ref count);
                Assert(GasStation.FillsInTank > 0,
                    "with the fuel the forecourt's own verb puts in the ground, which a " +
                    "purchase written here instead would have missed", ref count);

                Assert(!PropertyListings.TryBuy(station),
                    "a business already owned cannot be bought again", ref count);
                Assert(PropertyListings.WhyUnavailable(station) != null,
                    "and says so rather than failing silently", ref count);
            }

            // A balance that will not cover it is still a refusal, and still a different one.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int shop = PropertyListings.IndexOf("mechanic-shop");
                Assert(PropertyListings.IsAvailableToday(shop),
                    "the garage is on the board on day one", ref count);
                Assert(ClassifiedsMarket.Credits < PropertyListings.PriceOf(shop),
                    "a fresh save cannot cover it", ref count);
                Assert(!PropertyListings.CanBuy(shop) && !PropertyListings.TryBuy(shop),
                    "so the board refuses it on the balance", ref count);
                Assert(!ClassifiedsMarket.OwnsShop,
                    "and nothing changed hands", ref count);
            }
        }

        /// <summary>
        /// The three businesses' own purchase verbs are not gated by the window, and that is a
        /// decision rather than an oversight - see the class note. This assertion is here so
        /// that a later run reading only the board does not "fix" it and break every other
        /// suite's setup and the layout walk's second save at the same time.
        /// </summary>
        private static void TheRawVerbsAreNotGated(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(1000000);

                int station = PropertyListings.IndexOf("gas-station");
                int booth = PropertyListings.IndexOf("spray-booth");
                Assert(!PropertyListings.IsListedToday(station) &&
                       !PropertyListings.IsListedToday(booth),
                    "neither the forecourt nor the booth is on the board on day one",
                    ref count);

                Assert(GasStation.TryBuy() && PaintShop.TryBuy(),
                    "and both still answer their own purchase verbs, which is the " +
                    "simulation's door rather than the player's: the window is on the route, " +
                    "not on the mechanics", ref count);
                Assert(GasStation.OwnsStation && PaintShop.OwnsPaintShop,
                    "so a suite, a sweep or the layout walk can still stock a save on any day",
                    ref count);
            }
        }

        // ------------------------------------------------------------ owned comes off

        /// <summary>
        /// A bought business leaves the board. The board is what is for sale, and a row that
        /// said "YOURS" beside a price would be a listing nobody can act on.
        /// </summary>
        private static void OwnedComesOffTheBoard(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(1000000);

                int shop = PropertyListings.IndexOf("mechanic-shop");
                int before = PropertyListings.AvailableCount;

                Assert(PropertyListings.TryBuy(shop), "the garage is bought", ref count);
                Assert(PropertyListings.IsListedToday(shop),
                    "its listing is still in its window", ref count);
                Assert(!PropertyListings.IsAvailableToday(shop),
                    "but it is no longer on the board, because the board is what is for sale",
                    ref count);
                Assert(PropertyListings.AvailableCount == before - 1,
                    "and the board is one row shorter: " + PropertyListings.AvailableCount +
                    " against " + before, ref count);
                Assert(Array.IndexOf(PropertyListings.AvailableToday(), shop) < 0,
                    "a bought business is not among the rows the board hands a screen",
                    ref count);
                Assert(!PropertyListings.AllOwned,
                    "and two businesses are still somebody else's", ref count);

                // Everything bought: the board empties, and says so rather than going blank.
                GasStation.TryBuy();
                PaintShop.TryBuy();
                Assert(PropertyListings.AllOwned, "every business is owned", ref count);
                Assert(PropertyListings.AvailableCount == 0,
                    "so the board is empty", ref count);
                Assert(PropertyListings.NextArrivalDayFrom(SimulationClock.Day) < 0,
                    "and nothing is due to arrive, because there is nothing left to arrive",
                    ref count);
                Assert(PropertyListings.BoardNotice.Contains("yours"),
                    "the empty board says why it is empty: " + PropertyListings.BoardNotice,
                    ref count);
            }
        }

        // -------------------------------------------------------------------- the screens

        /// <summary>
        /// Every line a screen draws off this class, on the days each of them is drawn on.
        /// Lines rather than layout - the layout walk measures where they land - and what is
        /// checked is that none of them is empty, none names a day in the past, and the one
        /// that stands in for a button names the day a player has to reach.
        /// </summary>
        private static void Screens(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();

                for (int day = SimulationClock.FirstDay;
                     day < SimulationClock.FirstDay + 40; day++)
                {
                    Assert(SimulationClock.Day == day, "the sweep is on day " + day, ref count);
                    Assert(!string.IsNullOrEmpty(PropertyListings.BoardNotice),
                        "the board says something on day " + day, ref count);

                    for (int i = 0; i < PropertyListings.Count; i++)
                    {
                        string wait = PropertyListings.WaitNotice(i);
                        Assert(!string.IsNullOrEmpty(wait),
                            "listing " + i + " says where it stands on day " + day, ref count);

                        string status = PropertyListings.StatusLabel(i);
                        Assert(!string.IsNullOrEmpty(status),
                            "listing " + i + " has a label for the column a button would be " +
                            "in on day " + day, ref count);

                        if (PropertyListings.IsAvailableToday(i))
                        {
                            // A listing that is up gets a button, so the label is only ever
                            // read off-board; the run label is what the row carries beside it.
                            Assert(PropertyListings.RunLabel(i).Length > 0,
                                "a listed business says how long it is up for on day " + day,
                                ref count);
                            Assert(wait.Contains(PropertyListings.PriceOf(i).ToString()),
                                "and its line carries what it is asking", ref count);
                        }
                        else
                        {
                            Assert(PropertyListings.RunLabel(i).Length == 0,
                                "a business off the board has no run left to report on day " +
                                day, ref count);

                            // The one thing a label standing in for a button must do: name a
                            // day a player can actually reach, with a control that exists.
                            int next = PropertyListings.NextListedDayFrom(i, day);
                            Assert(status == "LISTED DAY " + next,
                                "an unlisted business names the day it is back: '" + status +
                                "' on day " + day, ref count);
                            Assert(next > day,
                                "and that day is ahead of this one", ref count);
                            Assert(wait.Contains("press"),
                                "and the line beside it names what moves a day, because a " +
                                "player told to wait with no idea what waiting is made of " +
                                "has been handed a dead end in a sentence", ref count);
                        }
                    }

                    if (day + 1 < SimulationClock.FirstDay + 40)
                        Assert(SimulationClock.AdvanceDay(), "a day passes", ref count);
                }
            }

            // And the bought line is each business's own rather than the board's, which is
            // what keeps one door from costing three sentences.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(1000000);

                int booth = PropertyListings.IndexOf("spray-booth");
                PaintShop.TryBuy();
                string bought = PropertyListings.BoughtNotice(booth);
                Assert(bought.Contains(PaintShop.OwnerJobPrice.ToString()) &&
                       bought.Contains(PaintShop.RetailJobPrice.ToString()),
                    "the booth's bought line still names what a respray costs its owner, " +
                    "which is the one effect of that purchase a player can see: " + bought,
                    ref count);

                int station = PropertyListings.IndexOf("gas-station");
                int listed = PropertyListings.NextListedDayFrom(station, SimulationClock.Day);
                SimulationClock.AdvanceDays(listed - SimulationClock.Day);
                PropertyListings.TryBuy(station);
                Assert(PropertyListings.BoughtNotice(station)
                           .Contains(GasStation.TankFills.ToString()),
                    "and the forecourt's still names the fuel that came with it, because the " +
                    "fuel is most of the price", ref count);
            }
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
