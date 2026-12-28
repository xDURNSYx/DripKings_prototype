#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the third business a player can own: the spray booth, and the resprays that pass
    /// through it.
    ///
    /// <para><b>The item's two words are held as two separate properties, as the forecourt's
    /// were.</b> "Purchasable" is a price and a refusal, and the way it breaks is quietly - a
    /// business bought for nothing, bought twice, or bought and then indistinguishable from
    /// not owning it. "As a business" is a margin with customers behind it, and the way it
    /// breaks is by looking like one: a takings line that moves without anybody having had a
    /// car painted.</para>
    ///
    /// <para><b>So the payback is run rather than computed.</b> The long section buys the
    /// booth on an isolated store and then works it, day after day against the booth's own
    /// capacity, until the margin covers what it cost. Two figures multiplied would pass on a
    /// build where no car was ever painted; this fails unless the resprays actually
    /// happened.</para>
    ///
    /// <para><b>And the one thing this business must not have is checked for directly.</b> The
    /// booth borrows the garage's clientele rather than keeping one of its own, which is the
    /// whole reason it can be an upsell rather than a second catchment. That is a claim about
    /// the save, not about the design, so it is measured against the save: fifty customers are
    /// billed inside a <see cref="MemoryStore"/> and the key count has to be where it was after
    /// the first one. An unbounded per-id collection has already cost this project 866 seconds
    /// a sweep once, and a comment would not have caught it.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate()"/>, and the player's own
    /// balance, paint and booth keys are checked at the end to be exactly where they were.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PaintShopSmokeTests
    {
        /// <summary>
        /// How many days the booth is given to pay for itself before it is called a business
        /// that does not. Far past the span the defaults need, which is the point: the bound
        /// rules out a booth that never pays back, not one that is slow.
        /// </summary>
        private const int PaybackDayBound = 400;

        /// <summary>How many customers the per-id key sweep bills.</summary>
        private const int KeySweepCustomers = 50;

        /// <summary>
        /// The figures the long run actually produced, carried into the marker line, so the
        /// owner reads what the booth earns rather than only that a gate went green.
        /// </summary>
        private static string findings = string.Empty;

        [MenuItem("Drip Kings/MVP/Run Paint Shop Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);
            int savedColour = LocalGarage.SavedPaintIndex;
            string[] boothKeys = PaintShop.Keys();
            var hadKey = new bool[boothKeys.Length];
            var savedKey = new int[boothKeys.Length];
            for (int i = 0; i < boothKeys.Length; i++)
            {
                hadKey[i] = PlayerPrefs.HasKey(boothKeys[i]);
                savedKey[i] = PlayerPrefs.GetInt(boothKeys[i], -1);
            }

            int assertions = 0;
            findings = string.Empty;
            try
            {
                ThePrice(ref assertions);
                BuyingIt(ref assertions);
                OneRespray(ref assertions);
                TheGates(ref assertions);
                TheUpsell(ref assertions);
                NoKeyPerCustomer(ref assertions);
                ItPaysForItself(ref assertions);
                TheSave(ref assertions);
                Screens(ref assertions);

                bool keysIntact = true;
                for (int i = 0; i < boothKeys.Length; i++)
                    keysIntact &= PlayerPrefs.HasKey(boothKeys[i]) == hadKey[i] &&
                                  PlayerPrefs.GetInt(boothKeys[i], -1) == savedKey[i];
                Assert(keysIntact &&
                       PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits &&
                       LocalGarage.SavedPaintIndex == savedColour,
                    "the player's own balance, colour and booth keys are exactly where they " +
                    "were: every credit in this suite moved inside an isolated store",
                    ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_PAINTSHOP_PASS: " + assertions + " assertions passed. " +
                    findings);
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_PAINTSHOP_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // --------------------------------------------------------------------- the price

        /// <summary>
        /// What the booth costs and what it charges, and the two bounds either of those is
        /// allowed to move inside.
        /// </summary>
        private static void ThePrice(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                PaintShop.Reset();

                Assert(PaintShop.RetailJobPrice == ClassifiedsMarket.CustomPaintPrice,
                    "the booth charges the paint price the catalogue spells, not one of its " +
                    "own: " + PaintShop.RetailJobPrice + " against " +
                    ClassifiedsMarket.CustomPaintPrice, ref count);
                Assert(PaintShop.RetailJobPrice == LocalGarage.PaintCost,
                    "and the same price the garage's swatch row has always asked", ref count);

                Assert(PaintShop.MaterialCostPerJob >= 1 &&
                       PaintShop.MaterialCostPerJob < PaintShop.RetailJobPrice,
                    "the paint for a job costs something and less than the job: " +
                    PaintShop.MaterialCostPerJob + " against " + PaintShop.RetailJobPrice,
                    ref count);
                Assert(PaintShop.MarginPerJob ==
                       PaintShop.RetailJobPrice - PaintShop.MaterialCostPerJob &&
                       PaintShop.MarginPerJob > 0,
                    "a respray leaves the booth something: " + PaintShop.MarginPerJob + " CR",
                    ref count);
                Assert(PaintShop.OwnerJobPrice == PaintShop.MaterialCostPerJob &&
                       PaintShop.OwnerSavingPerJob == PaintShop.MarginPerJob,
                    "an owner pays for the paint and not for the job, so what they save is " +
                    "exactly what the booth would have earned", ref count);

                // The line three other suites hold against the garage's price, read of the
                // third business: a booth cheap enough to grind for would be the first
                // business in this build that relief work alone could buy.
                Assert(PaintShop.PurchasePrice == ClassifiedsMarket.MechanicShopPrice,
                    "the booth is priced as the garage, derived rather than typed: " +
                    PaintShop.PurchasePrice + " against " +
                    ClassifiedsMarket.MechanicShopPrice, ref count);
                Assert(PaintShop.PurchasePrice > DayWork.HighestReachableBalance,
                    "relief work alone can never buy the booth: a full board tops out at " +
                    DayWork.HighestReachableBalance + " against " + PaintShop.PurchasePrice,
                    ref count);
                Assert(PaintShop.PurchasePrice > LocalGarage.StartingAllowance,
                    "and a fresh save cannot open owning one: " +
                    LocalGarage.StartingAllowance + " against " + PaintShop.PurchasePrice,
                    ref count);

                Assert(!PaintShop.OwnsPaintShop &&
                       PaintShop.ResprayPrice == PaintShop.RetailJobPrice,
                    "a save that owns no booth is charged what it was charged before",
                    ref count);
                Assert(PaintShop.PaybackJobs > 0 &&
                       PaintShop.PaybackJobs * PaintShop.MarginPerJob >=
                           PaintShop.PurchasePrice,
                    "the stated payback actually covers the price: " + PaintShop.PaybackJobs +
                    " jobs at " + PaintShop.MarginPerJob + " CR", ref count);
                Assert(!PaintShop.PaidBack,
                    "and a booth nobody owns has paid nothing back", ref count);

                PaintShop.Reset();
            }
        }

        // -------------------------------------------------------------------- buying it

        /// <summary>
        /// Taking the booth on: refused without the money, refused twice, and visible on the
        /// counter the moment it goes through.
        /// </summary>
        private static void BuyingIt(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                PaintShop.Reset();
                int price = PaintShop.PurchasePrice;

                ClassifiedsMarket.Receive(price - 1);
                Assert(!PaintShop.TryBuy() && !PaintShop.OwnsPaintShop &&
                       ClassifiedsMarket.Credits == price - 1,
                    "a credit short buys nothing and spends nothing", ref count);

                ClassifiedsMarket.Receive(1);
                Assert(PaintShop.TryBuy() && PaintShop.OwnsPaintShop &&
                       ClassifiedsMarket.Credits == 0,
                    "the exact price takes the booth on and leaves the balance at nought",
                    ref count);

                Assert(PaintShop.ResprayPrice == PaintShop.OwnerJobPrice &&
                       PaintShop.ResprayPrice < PaintShop.RetailJobPrice,
                    "and the counter drops to the paint price the same moment: " +
                    PaintShop.ResprayPrice + " against " + PaintShop.RetailJobPrice,
                    ref count);
                Assert(PaintShop.Takings == 0 && PaintShop.JobsDone == 0 &&
                       PaintShop.JobsOn(SimulationClock.Day) == 0,
                    "a bought booth starts its record at nought rather than inheriting the " +
                    "days before it changed hands", ref count);

                ClassifiedsMarket.Receive(price);
                Assert(!PaintShop.TryBuy() && ClassifiedsMarket.Credits == price,
                    "a second purchase is refused and spends nothing", ref count);

                PaintShop.Reset();
                Assert(!PaintShop.OwnsPaintShop &&
                       PaintShop.ResprayPrice == PaintShop.RetailJobPrice,
                    "and forgetting the booth puts the counter back", ref count);
            }
        }

        // ------------------------------------------------------------------ one respray

        /// <summary>
        /// One respray, billed end to end: the credits that moved, the row that was written
        /// and the three counters that stepped.
        /// </summary>
        private static void OneRespray(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Ready();
                int day = SimulationClock.Day;
                int id = CustomerFlow.FirstCustomerId;
                CustomerFlow.SetReputation(id, 100);

                int before = ClassifiedsMarket.Credits;
                PaintShop.Row row;
                Assert(PaintShop.TryServe(id, day, out row),
                    "a customer who thinks well of the shop takes a respray", ref count);
                Assert(ClassifiedsMarket.Credits - before == PaintShop.MarginPerJob,
                    "and the booth is credited the margin and not the price, exactly as the " +
                    "shelf is: " + (ClassifiedsMarket.Credits - before) + " against " +
                    PaintShop.MarginPerJob, ref count);

                Assert(row.Sold && row.Day == day && row.CustomerId == id &&
                       row.LossReason == null,
                    "the row says what happened and to whom", ref count);
                Assert(row.Price == PaintShop.RetailJobPrice &&
                       row.Cost == PaintShop.MaterialCostPerJob &&
                       row.Margin == PaintShop.MarginPerJob,
                    "and carries the price, the paint and what was left", ref count);
                Assert(row.CustomerLabel == CustomerFlow.LabelFor(id),
                    "named the way every other ledger in this project names a customer: " +
                    row.CustomerLabel, ref count);

                Assert(PaintShop.JobsOn(day) == 1 && PaintShop.JobsDone == 1 &&
                       PaintShop.Takings == PaintShop.MarginPerJob,
                    "and the day's count, the lifetime count and the takings all stepped once",
                    ref count);
                Assert(PaintShop.JobsOn(day + 1) == 0,
                    "the day's count belongs to its day and no other", ref count);
                Assert(PaintShop.RowCount == 1 && PaintShop.JobCount == 1 &&
                       PaintShop.LostJobCount == 0 &&
                       PaintShop.NetMargin == PaintShop.MarginPerJob &&
                       PaintShop.CaptureRatePercent == 100,
                    "and the ledger reads one job captured", ref count);

                PaintShop.ClearRows();
                PaintShop.Reset();
            }
        }

        // ---------------------------------------------------------------------- the gates

        /// <summary>
        /// Every way a respray is refused, and the one way it is refused without a row: a
        /// booth nobody owns is somebody else's business and not this save's ledger.
        /// </summary>
        private static void TheGates(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                PaintShop.Reset();
                PaintShop.ClearRows();
                ClassifiedsMarket.Receive(100000);

                int day = SimulationClock.Day;
                int id = CustomerFlow.FirstCustomerId;
                CustomerFlow.SetReputation(id, 100);

                int before = ClassifiedsMarket.Credits;
                PaintShop.Row row;
                Assert(!PaintShop.TryServe(id, day, out row) && PaintShop.RowCount == 0 &&
                       ClassifiedsMarket.Credits == before,
                    "a booth nobody owns writes no row and moves no credits", ref count);

                Assert(PaintShop.TryBuy(), "the booth is taken on for the gates", ref count);

                int shy = Mathf.Max(0, PaintShop.Settings.BuyThreshold - 1);
                CustomerFlow.SetReputation(id, shy);
                before = ClassifiedsMarket.Credits;
                Assert(!PaintShop.TryServe(id, day, out row) && !row.Sold &&
                       row.LossReason == PaintShop.LossLowInterest &&
                       ClassifiedsMarket.Credits == before && row.Margin == 0,
                    "a customer below the threshold is a lost respray with a reason on it, " +
                    "not a silent nothing: " + row.LossReason, ref count);
                Assert(PaintShop.JobsOn(day) == 0,
                    "and a lost respray does not use up a slot in the booth", ref count);

                // The booth's own ceiling, which is deliberately not the bay count.
                CustomerFlow.SetReputation(id, 100);
                for (int i = 0; i < PaintShop.DailyJobCapacity; i++)
                {
                    int other = CustomerFlow.FirstCustomerId + i;
                    CustomerFlow.SetReputation(other, 100);
                    Assert(PaintShop.TryServe(other, day, out row),
                        "the booth turns round respray " + (i + 1) + " of the day", ref count);
                }

                Assert(PaintShop.JobsOn(day) == PaintShop.DailyJobCapacity,
                    "the booth is full at its own capacity of " + PaintShop.DailyJobCapacity,
                    ref count);
                before = ClassifiedsMarket.Credits;
                Assert(!PaintShop.TryServe(id, day, out row) &&
                       row.LossReason == PaintShop.LossBoothBusy &&
                       ClassifiedsMarket.Credits == before,
                    "and one more is turned away as a full booth rather than quietly served",
                    ref count);
                Assert(PaintShop.DailyJobCapacity == PaintShop.BoothJobsPerDay,
                    "the ceiling that stopped it is the booth's own figure and not the bay " +
                    "count the garage queues against: " + PaintShop.DailyJobCapacity +
                    " resprays against " + PaintShop.Settings.BayCount + " bays", ref count);

                // A whole day's worth on the next day, not one. The single respray this used
                // to ask for passed while the day's counter was carrying over from the day
                // before, which left the booth turning round one car a day for ever after its
                // first - a bug the capacity assertion above cannot see, because inside one
                // day the counter is right.
                for (int i = 0; i < PaintShop.DailyJobCapacity; i++)
                {
                    int other = CustomerFlow.FirstCustomerId + i;
                    Assert(PaintShop.TryServe(other, day + 1, out row) && row.Sold,
                        "a new day empties the booth: respray " + (i + 1) + " of " +
                        PaintShop.DailyJobCapacity + " goes through", ref count);
                }

                Assert(PaintShop.JobsOn(day + 1) == PaintShop.DailyJobCapacity,
                    "and the second day counts its own jobs rather than inheriting " +
                    "yesterday's: " + PaintShop.JobsOn(day + 1) + " against a capacity of " +
                    PaintShop.DailyJobCapacity, ref count);
                Assert(PaintShop.JobsOn(day) == 0,
                    "while the day before reads nought, because the booth keeps the day in " +
                    "hand and not a history: the lifetime count is JobsDone and the ledger " +
                    "is the rows", ref count);
                Assert(PaintShop.JobsDone == 2 * PaintShop.DailyJobCapacity,
                    "and the lifetime count is every respray both days, which is the figure " +
                    "the takings are measured against: " + PaintShop.JobsDone, ref count);

                PaintShop.ClearRows();
                PaintShop.Reset();
            }
        }

        // --------------------------------------------------------------------- the upsell

        /// <summary>
        /// The booth's day, which is the garage's day read one step on. The load-bearing
        /// assertion is the negative one: a customer the garage turned away is not standing in
        /// the booth choosing a colour.
        /// </summary>
        private static void TheUpsell(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Ready();
                int day = SimulationClock.Day;
                PaintShop.ClearRows();

                PaintShop.Row[] rows;
                Assert(!PaintShop.TryUpsell(null, day, out rows) && rows.Length == 0,
                    "no garage day is no booth day", ref count);
                Assert(!PaintShop.TryUpsell(new ShopDemand.Row[0], day, out rows) &&
                       rows.Length == 0,
                    "and an empty one is the same", ref count);

                int sold = CustomerFlow.FirstCustomerId;
                int lost = CustomerFlow.FirstCustomerId + 1;
                CustomerFlow.SetReputation(sold, 100);
                CustomerFlow.SetReputation(lost, 100);

                var served = new[]
                {
                    GarageRow(day, lost, ShopDemand.EventLostSale, ShopDemand.LossNoStock),
                    GarageRow(day, sold, ShopDemand.EventSale, null)
                };

                int before = ClassifiedsMarket.Credits;
                Assert(PaintShop.TryUpsell(served, day, out rows) && rows.Length == 1,
                    "one of the two customers is offered a respray", ref count);
                Assert(rows[0].CustomerId == sold && rows[0].Sold,
                    "and it is the one the garage actually served: " + rows[0].CustomerId,
                    ref count);
                Assert(ClassifiedsMarket.Credits - before == PaintShop.MarginPerJob,
                    "one margin, once", ref count);

                bool billedTheLostOne = false;
                for (int i = 0; i < PaintShop.RowCount; i++)
                    if (PaintShop.GetRow(i).CustomerId == lost) billedTheLostOne = true;
                Assert(!billedTheLostOne,
                    "a customer who left without the part they came for is never offered a " +
                    "respray, not even as a lost one", ref count);

                PaintShop.ClearRows();
                PaintShop.Reset();
            }
        }

        // ------------------------------------------------------------- no key per customer

        /// <summary>
        /// The claim the class makes about the save, measured against the save: billing fifty
        /// customers adds no key at all, because the booth keeps no reputation, no interval
        /// and no visit count of its own.
        /// </summary>
        private static void NoKeyPerCustomer(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                Ready();
                int day = SimulationClock.Day;

                for (int i = 0; i < KeySweepCustomers; i++)
                    CustomerFlow.SetReputation(CustomerFlow.FirstCustomerId + i, 100);

                PaintShop.Row row;
                PaintShop.TryServe(CustomerFlow.FirstCustomerId, day, out row);
                int afterFirst = store.KeyCount;

                for (int i = 1; i < KeySweepCustomers; i++)
                    PaintShop.TryServe(CustomerFlow.FirstCustomerId + i, day + i, out row);

                Assert(store.KeyCount == afterFirst,
                    "billing " + KeySweepCustomers + " customers adds no key to the save: " +
                    store.KeyCount + " against " + afterFirst + ". The booth borrows the " +
                    "garage's clientele rather than minting a record per car", ref count);

                PaintShop.ClearRows();
                PaintShop.Reset();
            }
        }

        // -------------------------------------------------------------- it pays for itself

        /// <summary>
        /// The booth is bought and then worked, day after day against its own capacity, until
        /// the margin covers what it cost. Run rather than computed, for the reason the
        /// forecourt's payback is: two figures multiplied would pass on a build where no car
        /// was ever painted.
        /// </summary>
        private static void ItPaysForItself(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Ready();
                PaintShop.ClearRows();

                int price = PaintShop.PurchasePrice;
                int startDay = SimulationClock.Day;
                int days = 0;
                while (!PaintShop.PaidBack && days < PaybackDayBound)
                {
                    int day = SimulationClock.Day;
                    for (int slot = 0; slot < PaintShop.DailyJobCapacity; slot++)
                    {
                        int id = CustomerFlow.FirstCustomerId + slot;
                        CustomerFlow.SetReputation(id, 100);
                        PaintShop.Row row;
                        PaintShop.TryServe(id, day, out row);
                    }

                    days++;
                    if (!SimulationClock.AdvanceDay()) break;
                }

                Assert(PaintShop.PaidBack,
                    "the booth pays for itself inside " + PaybackDayBound + " days: " +
                    PaintShop.Takings + " CR of margin against a " + price + " CR booth after " +
                    days + " days", ref count);
                Assert(PaintShop.JobsDone > 0 && PaintShop.JobCount > 0,
                    "and it paid for itself by painting cars rather than by arithmetic: " +
                    PaintShop.JobsDone + " resprays", ref count);
                Assert(PaintShop.JobsDone >= PaintShop.PaybackJobs,
                    "it took at least as many jobs as the booth says it would: " +
                    PaintShop.JobsDone + " against " + PaintShop.PaybackJobs, ref count);
                Assert(SimulationClock.Day > startDay,
                    "and the days actually passed while it happened", ref count);

                // The capacity is deliberately not reported as though it were the rate. A
                // booth that turns away two offers in three still pays itself off eventually,
                // and a findings line that read "3 a day" would have hidden exactly that -
                // which is the false success the demand doc warns about, one business on.
                findings = "Booth " + price + " CR, respray " + PaintShop.RetailJobPrice +
                    " CR less " + PaintShop.MaterialCostPerJob + " CR of paint, " +
                    PaintShop.MarginPerJob + " CR a job; paid back after " +
                    PaintShop.JobsDone + " resprays over " + days + " days (" +
                    PaintShop.LostJobCount + " offers refused, " +
                    PaintShop.CaptureRatePercent + "% captured against a booth capacity of " +
                    PaintShop.DailyJobCapacity + " a day). An owner's own respray costs " +
                    PaintShop.OwnerJobPrice + " CR.";

                PaintShop.ClearRows();
                PaintShop.Reset();
            }
        }

        // ---------------------------------------------------------------------- the save

        /// <summary>
        /// Every key the booth writes is named by <see cref="PaintShop.Keys"/> and torn up by
        /// <see cref="PaintShop.Reset"/> - the lesson the clock taught, where four suites each
        /// named one key as a literal and would each have left the second behind.
        /// </summary>
        private static void TheSave(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                Ready();

                // A worked booth rather than a bought one: TryBuy writes the ownership, the
                // takings and the lifetime count, and only a respray writes the day and the
                // day's count. A section that checked a bought booth would have left two of
                // the five keys untested, which is the exact shape of the bug this section
                // exists for.
                int id = CustomerFlow.FirstCustomerId;
                CustomerFlow.SetReputation(id, 100);
                PaintShop.Row row;
                Assert(PaintShop.TryServe(id, SimulationClock.Day, out row) && row.Sold,
                    "the booth is worked before its save is read", ref count);

                string[] keys = PaintShop.Keys();
                Assert(keys.Length > 0, "the booth names the keys it writes", ref count);

                bool allPresent = true;
                for (int i = 0; i < keys.Length; i++)
                    allPresent &= store.HasKey(keys[i]);
                Assert(allPresent,
                    "and a worked booth has written every one of them", ref count);

                PaintShop.Reset();
                bool allGone = true;
                for (int i = 0; i < keys.Length; i++)
                    allGone &= !store.HasKey(keys[i]);
                Assert(allGone, "and forgetting the booth tears up every one", ref count);

                Assert(ShopDemand.Settings.IsValid,
                    "while the tuning set is left alone, as the other two businesses leave it: " +
                    "those are a run's inputs, not its state", ref count);
            }
        }

        // --------------------------------------------------------------------- the screens

        /// <summary>
        /// What the booth says about itself, and the page it says it on. Every line is checked
        /// for carrying the model's own numbers rather than for its wording, which belongs to
        /// whoever writes the page.
        /// </summary>
        private static void Screens(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                PaintShop.Reset();

                Assert(PaintShop.ForSaleNotice.Contains(PaintShop.PurchasePrice.ToString()),
                    "the listing names what the booth costs", ref count);
                Assert(PaintShop.CounterNotice.Contains(PaintShop.RetailJobPrice.ToString()),
                    "the counter names what a respray is asked of everybody else", ref count);
                Assert(PaintShop.TakingsNotice.Contains(PaintShop.PaybackJobs.ToString()),
                    "and the takings line names how many jobs pay the booth off", ref count);

                Assert(PaintShop.BoothNotice.Contains("trading day"),
                    "the booth's own page says plainly that nothing in the game serves a " +
                    "trading day, rather than showing a nought and leaving a player to read " +
                    "it as a broken business", ref count);

                // The owned wording is a different sentence rather than the same one with a
                // number swapped, so both halves are read.
                ClassifiedsMarket.Receive(PaintShop.PurchasePrice);
                Assert(PaintShop.TryBuy(), "the booth is taken on for the owned wording",
                    ref count);
                Assert(PaintShop.ForSaleNotice.Contains(PaintShop.OwnerJobPrice.ToString()) &&
                       PaintShop.CounterNotice.Contains(PaintShop.OwnerJobPrice.ToString()),
                    "an owner's listing and counter both name the paint price they are " +
                    "actually charged", ref count);
                PaintShop.Reset();

                Assert(DripKingsTabletView.TabCapacity >= 3,
                    "DEP BOYS has room for the booth's tab beside the other two: " +
                    DripKingsTabletView.TabCapacity, ref count);
                Assert(Enum.GetValues(typeof(DripKingsTabletView.ServiceSection)).Length <=
                       DripKingsTabletView.TabCapacity,
                    "and no more sections than the heading has tabs for", ref count);
                Assert(DripKingsTabletView.NoticeFor(
                           DripKingsTabletView.ServiceSection.Paint) ==
                       PaintShop.CounterNotice,
                    "the page's notice is the booth's own line rather than a second wording " +
                    "of it", ref count);

                var host = new GameObject("Drip Kings Paint Shop Page Smoke");
                try
                {
                    var tablet = host.AddComponent<DripKingsTabletView>();
                    Assert(tablet.CurrentServiceSection ==
                           DripKingsTabletView.ServiceSection.Fitting,
                        "DEP BOYS still opens on the fitting counter", ref count);
                    tablet.OpenServiceSection(DripKingsTabletView.ServiceSection.Paint);
                    Assert(tablet.CurrentServiceSection ==
                           DripKingsTabletView.ServiceSection.Paint,
                        "and turns to the booth", ref count);
                    tablet.OpenServiceSection((DripKingsTabletView.ServiceSection)999);
                    Assert(tablet.CurrentServiceSection ==
                           DripKingsTabletView.ServiceSection.Paint,
                        "a section that is not one changes nothing", ref count);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(host);
                }
            }
        }

        // --------------------------------------------------------------------- the helpers

        /// <summary>
        /// A booth, bought, with money in the till: the state most of the sections above start
        /// from. The balance is deliberately far more than the booth costs, because what a
        /// purchase is allowed to refuse belongs to <see cref="BuyingIt"/> and a section that
        /// re-proved it would hide its own subject.
        /// </summary>
        private static void Ready()
        {
            PaintShop.Reset();
            PaintShop.ClearRows();
            ClassifiedsMarket.Receive(1000000);
            if (!PaintShop.OwnsPaintShop && !PaintShop.TryBuy())
                throw new InvalidOperationException("the booth would not be bought");
        }

        /// <summary>
        /// One line of the garage's day, built for the upsell section. The booth only ever
        /// reads the customer id and whether the visit sold, so the rest is filled with
        /// figures that are true of the catalogue rather than invented.
        /// </summary>
        private static ShopDemand.Row GarageRow(int day, int customerId, string eventName,
            string lossReason) =>
            new ShopDemand.Row(day, customerId, CustomerFlow.LabelFor(customerId), eventName,
                0, ClassifiedsMarket.GetPart(0).Name, 1, ShopDemand.ShopPrice(0),
                ShopDemand.WholesaleCost(0), 0, lossReason, 100);

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
