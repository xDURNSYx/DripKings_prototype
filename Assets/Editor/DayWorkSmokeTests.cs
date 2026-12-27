#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the day-work board: the floor under the economy.
    ///
    /// Four themes, in the order they matter.
    ///
    /// <para><b>The board cannot fund a shop, and that is proved rather than tuned.</b> The
    /// queue item asks for work that is always available and never funds a shop, and with time
    /// free - a player passes a day by pressing a button - no wage satisfies both. So the
    /// board is relief work with a ceiling, and
    /// <see cref="DayWork.HighestReachableBalance"/> states the most it can ever leave in a
    /// balance. That figure is asserted below the mechanic shop's price in both discount
    /// states, and then the claim is run rather than reasoned about: two hundred days of
    /// working every round, with nothing spent, and the balance never reaches the shop.</para>
    ///
    /// <para><b>The floor still holds.</b> The other half of the same rule: a player who
    /// spends everything can work every round every day, for ever. That is run as a loop too,
    /// because a ceiling written slightly wrong turns the floor off instead of capping it, and
    /// the failure would look identical in a screenshot of a rich save.</para>
    ///
    /// <para><b>Daylight hours, and the clock finally governs something.</b> Day work is the
    /// first lane <see cref="DayNightCycle"/> actually gates, so this is the first suite in
    /// which the phase changes an answer. Both directions are held: a board open at night
    /// makes the phase decorative, and a board shut by day is a floor nobody can stand on.</para>
    ///
    /// <para><b>A round a day, keyed by id.</b> The save records the day a round was last
    /// worked, so nothing has to notice a rollover, and it is keyed by the round's id rather
    /// than its position - the exposure six runs have flagged on part ownership, met here
    /// before the board grows rather than after.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate()"/>, so the player's save is
    /// never in the blast radius, and two assertions at the end check that the owner's balance
    /// is exactly where it was.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class DayWorkSmokeTests
    {
        /// <summary>
        /// How many days the no-spending grind runs. Long past any patience a player would
        /// bring to a button, which is the point: the bound has to hold against grinding, not
        /// against a reasonable session.
        /// </summary>
        private const int GrindDays = 200;

        /// <summary>How many days the keeps-paying loop runs, spending everything each day.</summary>
        private const int FloorDays = 60;

        [MenuItem("Drip Kings/MVP/Run Day Work Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);

            int assertions = 0;
            try
            {
                BoardShape(ref assertions);
                PayScale(ref assertions);
                TheLane(ref assertions);
                Hours(ref assertions);
                OneRoundADay(ref assertions);
                PayAndRecord(ref assertions);
                RefusalsWriteNothing(ref assertions);
                TheCeiling(ref assertions);
                NeverFundsAShop(ref assertions);
                TheFloorKeepsPaying(ref assertions);
                Screens(ref assertions);

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance is exactly where it was: every round in this " +
                    "suite was worked inside an isolated store", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_DAYWORK_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_DAYWORK_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>The board itself, before any save state is involved.</summary>
        private static void BoardShape(ref int count)
        {
            Assert(DayWork.Count > 0, "the board carries rounds", ref count);
            // Until paging landed this said the board was no longer than one screen, which a
            // fourth round would have failed - the same tripwire the car-catalogue and layout
            // suites each carried a copy of. What it asks now is that every round is on some
            // page: the board may outgrow a screen, it may not outgrow its pager.
            int capacity = DripKingsTabletView.CatalogRowCapacity;
            int pages = ListPaging.PageCount(DayWork.Count, capacity);
            int reached = ListPaging.FirstRow(pages - 1, DayWork.Count, capacity) +
                ListPaging.RowsOnPage(pages - 1, DayWork.Count, capacity);
            Assert(reached == DayWork.Count,
                "every round has a page to be drawn on: " + DayWork.Count + " rounds over " +
                pages + " page" + (pages == 1 ? "" : "s") + " at " + capacity +
                " a page reach " + reached + " of them", ref count);
            Assert(ListPaging.RowsOnPage(pages - 1, DayWork.Count, capacity) > 0,
                "the board's last page carries rounds rather than being an empty one",
                ref count);
            Assert(DayWork.At(-1) == null && DayWork.At(DayWork.Count) == null,
                "a position outside the board is nothing", ref count);
            Assert(DayWork.IndexOf(null) < 0 && DayWork.IndexOf("") < 0 &&
                   DayWork.IndexOf("no-such-round") < 0,
                "an id the board does not carry finds nothing", ref count);

            int previousPay = 0;
            for (int i = 0; i < DayWork.Count; i++)
            {
                DayWork.Job job = DayWork.At(i);
                Assert(job != null, "round " + i + " exists", ref count);
                Assert(!string.IsNullOrEmpty(job.Id), "round " + i + " has an id", ref count);
                Assert(!string.IsNullOrWhiteSpace(job.Name), job.Id + " is named", ref count);
                Assert(!string.IsNullOrWhiteSpace(job.Description),
                    job.Id + " says what the round is", ref count);
                Assert(job.Description.EndsWith("."),
                    job.Id + " describes itself in finished sentences", ref count);
                Assert(job.Pay > 0, job.Id + " pays something", ref count);
                Assert(job.Pay >= previousPay,
                    job.Id + " does not pay less than the round above it; the board reads as " +
                    "a ladder within a day rather than as prices in no order", ref count);
                previousPay = job.Pay;

                Assert(DayWork.IndexOf(job.Id) == i, job.Id + " is found by its id", ref count);
                for (int j = i + 1; j < DayWork.Count; j++)
                    Assert(DayWork.At(j).Id != job.Id,
                        "round ids are unique; " + job.Id + " appears twice", ref count);

                Assert(job.Pay <= DayWork.HighestPay,
                    job.Id + " is not better paid than the best-paid round", ref count);
            }

            Assert(DayWork.Keys().Length == DayWork.Count + 1,
                "the key list covers every round and the earnings counter, so the next key " +
                "this board gains is restored without a suite being edited again", ref count);
        }

        /// <summary>
        /// What the figures are measured against. The pay itself is this run's judgement and
        /// neither doc names it; these are the properties that judgement has to keep, so a
        /// later run changing a number is told what it broke rather than left guessing.
        /// </summary>
        private static void PayScale(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                int cheapestPart = int.MaxValue;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int price = ClassifiedsMarket.PartPrice(i);
                    if (price > 0 && price < cheapestPart) cheapestPart = price;
                }

                Assert(DayWork.HighestPay < cheapestPart,
                    "one round never buys the cheapest part outright: " + DayWork.HighestPay +
                    " against " + cheapestPart + ". A round that did would make the board a " +
                    "shop rather than a floor", ref count);
                Assert(DayWork.FullBoardPay <= LocalGarage.StartingAllowance,
                    "a whole day's board comes in at or under the opening allowance: " +
                    DayWork.FullBoardPay + " against " + LocalGarage.StartingAllowance +
                    ". A day that out-earned the allowance would make the opening meaningless",
                    ref count);
                Assert(DayWork.FullBoardPay >= cheapestPart - ClassifiedsMarket.CustomPaintPrice,
                    "and it is generous enough to be worth a beginner's day: " +
                    DayWork.FullBoardPay + " CR", ref count);
                Assert(DayWork.FullBoardPay > DayWork.HighestPay,
                    "the board is worth working through rather than cherry-picking", ref count);
            }
        }

        /// <summary>The row in the day/night table, and the app a player presses to reach it.</summary>
        private static void TheLane(ref int count)
        {
            Assert(DayWork.Lane == DayNightCycle.Activity.PaperJobs,
                "the board is the paper-jobs lane", ref count);

            DayNightCycle.Lane lane = DayNightCycle.For(DayWork.Lane);
            Assert(lane != null, "and that lane has a row", ref count);
            Assert(lane.Reach == DayNightCycle.Reach.Open,
                "the row is open now that the board exists; a built lane left marked planned " +
                "fails the cycle suite from the other side", ref count);
            Assert(lane.PlannedUnder == "",
                "an open row waits on no queue item", ref count);
            Assert(lane.Window == PhaseWindow.DaytimeOnly,
                "the board keeps daylight hours", ref count);
            Assert(lane.DisplayName ==
                   DripKingsTabletView.AppTitle(DripKingsTabletView.App.Jobs),
                "the lane is named after the app a player presses, so the table and the " +
                "launcher cannot drift: '" + lane.DisplayName + "' against '" +
                DripKingsTabletView.AppTitle(DripKingsTabletView.App.Jobs) + "'", ref count);
            Assert(DayNightCycle.KeepsHours(DayWork.Lane, DayPhase.Daytime) &&
                   !DayNightCycle.KeepsHours(DayWork.Lane, DayPhase.Night),
                "written down as a daylight lane, whatever the clock says right now", ref count);
        }

        /// <summary>Nothing is going after dark, and the reason blames the hour.</summary>
        private static void Hours(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                Assert(SimulationClock.Phase == DayPhase.Daytime,
                    "a reset clock stands in daylight", ref count);
                Assert(DayWork.OpenNow, "the board is open in daylight", ref count);

                for (int i = 0; i < DayWork.Count; i++)
                {
                    Assert(DayWork.CanTake(i), "round " + i + " is going by day", ref count);
                    Assert(DayWork.WhyUnavailable(i) == null,
                        "and has no reason to give", ref count);
                    Assert(DayWork.StatusLabel(i) == "GOING",
                        "and says so on its row", ref count);
                }

                Assert(SimulationClock.AdvanceToNextPhase() &&
                       SimulationClock.Phase == DayPhase.Night, "night falls", ref count);
                Assert(!DayWork.OpenNow, "the board is shut after dark", ref count);
                Assert(DayWork.AvailableCount == 0,
                    "and nothing at all is going", ref count);

                for (int i = 0; i < DayWork.Count; i++)
                {
                    Assert(!DayWork.CanTake(i), "round " + i + " is not going at night",
                        ref count);
                    string why = DayWork.WhyUnavailable(i);
                    Assert(why != null && why.Contains("Daylight"),
                        "and blames the hour, in the cycle table's own words: " + why, ref count);
                    Assert(DayWork.StatusLabel(i) == "AT SUNRISE",
                        "the row says when to come back rather than only that it is shut",
                        ref count);
                    Assert(!DayWork.Take(i),
                        "a round taken at night is refused outright", ref count);
                }

                Assert(ClassifiedsMarket.Credits == 0 && DayWork.Earned == 0,
                    "a night of refusals moved no credits", ref count);

                Assert(SimulationClock.AdvanceToNextPhase() &&
                       SimulationClock.Phase == DayPhase.Daytime,
                    "the morning comes", ref count);
                Assert(DayWork.AvailableCount == DayWork.Count,
                    "and the whole board is going again", ref count);
            }
        }

        /// <summary>One round each, once a day, recorded by the date rather than by a flag.</summary>
        private static void OneRoundADay(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int day = SimulationClock.Day;

                Assert(DayWork.LastWorkedDay(0) == 0,
                    "a fresh save has worked nothing", ref count);
                Assert(!DayWork.WorkedToday(0), "and nothing today", ref count);

                Assert(DayWork.Take(0), "the first round is worked", ref count);
                Assert(DayWork.WorkedToday(0) && DayWork.LastWorkedDay(0) == day,
                    "and the save records the day it was worked, not a flag", ref count);
                Assert(!DayWork.CanTake(0), "it cannot be worked twice in a day", ref count);
                Assert(DayWork.StatusLabel(0) == "DONE TODAY",
                    "and the row says which kind of no it is", ref count);
                Assert(!DayWork.Take(0), "a second attempt is refused", ref count);

                for (int i = 1; i < DayWork.Count; i++)
                    Assert(DayWork.CanTake(i),
                        "the other rounds are untouched; the record is per round", ref count);

                Assert(SimulationClock.AdvanceDay(), "a day passes", ref count);
                Assert(!DayWork.WorkedToday(0) && DayWork.CanTake(0),
                    "the board refills in the morning without anything clearing a flag",
                    ref count);
                Assert(DayWork.LastWorkedDay(0) == day,
                    "and the save still remembers when it was last worked", ref count);

                // A clock that went backwards - a reset save - must leave the board open
                // rather than lock it until the date catches up again.
                Assert(DayWork.Take(0), "the round is worked on the new day", ref count);
                SimulationClock.Reset();
                Assert(!DayWork.WorkedToday(0) && DayWork.CanTake(0),
                    "a day recorded ahead of the clock reads as not today, so a reset clock " +
                    "does not lock the board", ref count);
            }
        }

        /// <summary>The money: what lands, and what the save writes down about it.</summary>
        private static void PayAndRecord(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int expected = 0;

                for (int i = 0; i < DayWork.Count; i++)
                {
                    int before = ClassifiedsMarket.Credits;
                    int pay = DayWork.At(i).Pay;
                    Assert(DayWork.Take(i), "round " + i + " is worked", ref count);
                    Assert(ClassifiedsMarket.Credits == before + pay,
                        "the balance rose by exactly the round's pay", ref count);
                    expected += pay;
                    Assert(DayWork.Earned == expected,
                        "and the day-work record counts what it has paid: " + DayWork.Earned +
                        " against " + expected, ref count);
                }

                Assert(ClassifiedsMarket.Credits == DayWork.FullBoardPay,
                    "a whole board worked pays exactly the whole board", ref count);
                Assert(DayWork.PaidNotice(0).Contains(DayWork.At(0).Name),
                    "the notice after a round names it", ref count);
                Assert(DayWork.BoardNotice.Contains(DayWork.Earned.ToString()),
                    "and the board says what it has paid this save", ref count);

                // The counter is the only thing that can tell earned credits from paid ones
                // once they are in the balance, so a corrupt key must read as "none that we
                // know of" rather than as a negative the next round would under-report from.
                SimulationStore.Current.SetInt(DayWork.EarnedKey, -500);
                SimulationStore.Current.Save();
                Assert(DayWork.Earned == 0,
                    "a negative record reads as nothing earned", ref count);

                DayWork.ClearRecord();
                Assert(DayWork.Earned == 0 && !DayWork.WorkedToday(0) && DayWork.CanTake(0),
                    "clearing the record forgets both halves of it", ref count);
            }
        }

        /// <summary>A refused round writes nothing at all, and reading the board writes nothing.</summary>
        private static void RefusalsWriteNothing(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                SimulationClock.Reset();
                Assert(SimulationClock.SetPhase(DayPhase.Night), "stand at night", ref count);

                int keys = store.KeyCount;
                int saves = store.SaveCount;
                for (int i = 0; i < DayWork.Count; i++)
                {
                    DayWork.CanTake(i);
                    DayWork.StatusLabel(i);
                    DayWork.WhyUnavailable(i);
                }
                string unused = DayWork.BoardNotice;
                Assert(unused.Length > 0, "the board has something to say", ref count);
                Assert(store.KeyCount == keys && store.SaveCount == saves,
                    "reading the board writes nothing and flushes nothing", ref count);

                for (int i = 0; i < DayWork.Count; i++)
                    Assert(!DayWork.Take(i), "a round after dark is refused", ref count);
                Assert(store.KeyCount == keys && store.SaveCount == saves,
                    "and a refused round writes nothing and flushes nothing", ref count);

                Assert(!DayWork.Take(-1) && !DayWork.Take(DayWork.Count),
                    "a position that is not a round is refused", ref count);
                Assert(store.KeyCount == keys && store.SaveCount == saves,
                    "without writing anything either", ref count);
                Assert(DayWork.WhyUnavailable(-1) != null && DayWork.StatusLabel(-1) == "",
                    "and answers rather than throwing", ref count);
            }
        }

        /// <summary>The ceiling: the board is for a player who is short, and says so.</summary>
        private static void TheCeiling(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int ceiling = DayWork.ReliefCeiling;

                Assert(ceiling > CarCatalog.CheapestAskingPrice,
                    "the ceiling leaves room for the cheapest car in the paper: " + ceiling +
                    " against " + CarCatalog.CheapestAskingPrice, ref count);
                Assert(ceiling > PlayerCues.CheapestListing,
                    "and for the cheapest thing any shop sells", ref count);

                Assert(ClassifiedsMarket.Receive(ceiling - 1), "stand one credit short of it",
                    ref count);
                Assert(DayWork.CanTake(0),
                    "a player one credit short of the ceiling still gets work", ref count);

                Assert(ClassifiedsMarket.Receive(1), "cross the ceiling", ref count);
                Assert(ClassifiedsMarket.Credits == ceiling, "exactly", ref count);
                for (int i = 0; i < DayWork.Count; i++)
                {
                    Assert(!DayWork.CanTake(i),
                        "nothing is going to a player holding the ceiling", ref count);
                    string why = DayWork.WhyUnavailable(i);
                    Assert(why != null && why.Contains("relief work"),
                        "and the reason says what the board is for rather than blaming the " +
                        "hour: " + why, ref count);
                    Assert(DayWork.StatusLabel(i) == "NOT SHORT",
                        "the row says the same in two words", ref count);
                    Assert(!DayWork.Take(i), "and the round is refused", ref count);
                }
                Assert(ClassifiedsMarket.Credits == ceiling && DayWork.Earned == 0,
                    "a refused board paid nothing", ref count);

                Assert(ClassifiedsMarket.TrySpend(1), "spend a credit", ref count);
                Assert(DayWork.AvailableCount == DayWork.Count,
                    "and the whole board is going again; the ceiling is a cap, not a ban",
                    ref count);

                // A shop owner buys parts at wholesale and fits them free, so the ceiling
                // falls for them without a second rule being written. That is the beta one
                // spec's "save the squeeze for players who already own a shop", arrived at by
                // arithmetic.
                int before = DayWork.ReliefCeiling;
                Assert(ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice),
                    "fund the shop from outside the board", ref count);
                Assert(ClassifiedsMarket.BuyMechanicShop() && ClassifiedsMarket.OwnsShop,
                    "and buy it", ref count);
                Assert(DayWork.ReliefCeiling <= before,
                    "owning the shop cannot raise the ceiling: " + DayWork.ReliefCeiling +
                    " against " + before, ref count);
            }
        }

        /// <summary>
        /// The claim the design rests on, stated and then run. A ceiling arithmetic that is
        /// slightly wrong passes the statement and fails the run.
        /// </summary>
        private static void NeverFundsAShop(ref int count)
        {
            foreach (bool ownsShop in new[] { false, true })
            {
                using (SimulationStore.Isolate())
                {
                    SimulationClock.Reset();
                    if (ownsShop)
                    {
                        ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
                        Assert(ClassifiedsMarket.BuyMechanicShop(),
                            "a shop owner's board is swept too", ref count);
                        DayWork.ClearRecord();
                    }

                    // Read before the grind rather than after it, which the skill item made
                    // load-bearing: the ceiling is priced at what this player pays for a car
                    // and a part, and a player who drives two hundred days of errands learns
                    // to fit the simple ones and so pays less. The bound therefore falls part
                    // way through the loop below, and the balance earned under the old one is
                    // bounded by the old one. Since the ceiling can only ever fall - the next
                    // assertion in TheCeiling holds that for the shop and this one for skill -
                    // the figure read here bounds every day of the grind.
                    int bound = DayWork.HighestReachableBalance;
                    Assert(bound < ClassifiedsMarket.MechanicShopPrice,
                        "the most day work can ever leave in a balance is under the price of " +
                        "a shop: " + bound + " against " +
                        ClassifiedsMarket.MechanicShopPrice + " (shop owned: " + ownsShop + ")",
                        ref count);

                    int highest = 0;
                    for (int day = 0; day < GrindDays; day++)
                    {
                        for (int i = 0; i < DayWork.Count; i++) DayWork.Take(i);
                        int balance = ClassifiedsMarket.Credits;
                        if (balance > highest) highest = balance;
                        Assert(balance < ClassifiedsMarket.MechanicShopPrice,
                            "day " + day + " of grinding the board has not bought a shop: " +
                            balance + " CR", ref count);
                        SimulationClock.AdvanceDay();
                    }

                    Assert(highest <= bound,
                        GrindDays + " days of grinding never passed the stated bound: " +
                        highest + " against " + bound, ref count);
                    Assert(DayWork.HighestReachableBalance <= bound,
                        "and the bound itself only ever fell across the grind: " +
                        DayWork.HighestReachableBalance + " against " + bound +
                        ". A bound that rose while the board was being worked would mean the " +
                        "figure read before the loop stopped bounding it", ref count);
                    Assert(highest > 0, "and the grind did earn something", ref count);
                }
            }
        }

        /// <summary>
        /// The other half of the rule: a player who keeps spending can keep working, for ever.
        /// A ceiling written slightly wrong turns the floor off rather than capping it.
        /// </summary>
        private static void TheFloorKeepsPaying(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                for (int day = 0; day < FloorDays; day++)
                {
                    int earnedBefore = DayWork.Earned;
                    for (int i = 0; i < DayWork.Count; i++)
                        Assert(DayWork.Take(i),
                            "a broke player gets round " + i + " on day " + day, ref count);
                    Assert(DayWork.Earned - earnedBefore == DayWork.FullBoardPay,
                        "and a full day's board pays the full board on day " + day, ref count);

                    // Spend it all, the way fuel and repairs will once they exist.
                    Assert(ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits),
                        "the day's pay goes back out on day " + day, ref count);
                    SimulationClock.AdvanceDay();
                }

                Assert(DayWork.Earned == DayWork.FullBoardPay * FloorDays,
                    "the record counts every credit the floor paid across " + FloorDays +
                    " days", ref count);
                Assert(ClassifiedsMarket.Credits == 0,
                    "and a player living off the board is still broke, which is what a floor " +
                    "is", ref count);
            }
        }

        /// <summary>The screens: the app's two pages, and what a stalled player is told.</summary>
        private static void Screens(ref int count)
        {
            GameObject host = null;
            try
            {
                host = new GameObject("Drip Kings Day Work Screen Smoke");
                var tablet = host.AddComponent<DripKingsTabletView>();

                Assert(tablet.CurrentJobsSection == DripKingsTabletView.JobsSection.DayWork,
                    "DK JOBS opens on the board that pays today", ref count);

                tablet.OpenJobsSection(DripKingsTabletView.JobsSection.Careers);
                Assert(tablet.CurrentJobsSection == DripKingsTabletView.JobsSection.Careers,
                    "and turns to the standing positions", ref count);
                tablet.OpenJobsSection((DripKingsTabletView.JobsSection)99);
                Assert(tablet.CurrentJobsSection == DripKingsTabletView.JobsSection.Careers,
                    "a section that is not one is refused and changes nothing", ref count);
                tablet.OpenJobsSection(DripKingsTabletView.JobsSection.DayWork);
                Assert(tablet.CurrentJobsSection == DripKingsTabletView.JobsSection.DayWork,
                    "and back to the board", ref count);

                foreach (DripKingsTabletView.App app in
                         Enum.GetValues(typeof(DripKingsTabletView.App)))
                {
                    Assert(!string.IsNullOrWhiteSpace(DripKingsTabletView.AppTitle(app)),
                        app + " is named", ref count);
                    Assert(!string.IsNullOrWhiteSpace(DripKingsTabletView.AppSubtitle(app)),
                        app + " says what it is for", ref count);
                }
            }
            finally
            {
                if (host != null) UnityEngine.Object.DestroyImmediate(host);
            }

            // A stalled player has to be told the board exists, and told the hours with it:
            // "DK JOBS pays" alone would send a player at 3am to a shut counter, which is the
            // dead end this project keeps finding from new directions.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                Assert(ClassifiedsMarket.Credits == 0, "a save with nothing in it", ref count);
                PlayerCues.Cue cue = PlayerCues.For(PlayerCues.Place.Hub);
                Assert(cue != null && cue.Id == "broke",
                    "earns the broke cue", ref count);
                Assert(cue.Text.Contains(
                        DripKingsTabletView.AppTitle(DripKingsTabletView.App.Jobs)),
                    "which names the app the board lives in", ref count);
                Assert(cue.Text.IndexOf("daylight", StringComparison.OrdinalIgnoreCase) >= 0,
                    "and the hours it keeps, so it is still true at night", ref count);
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
