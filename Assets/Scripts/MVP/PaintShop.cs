using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The third business a player can own: the paint booth, and the resprays that pass
    /// through it.
    ///
    /// <para><b>What makes this a different business from the other two rather than a third
    /// copy of them.</b> The forecourt is the business whose stock costs money - a tank is
    /// bought before it is sold, which is why <see cref="GasStation"/> carries a tank, a
    /// wholesale price and a refill. The garage is the business with no working capital at
    /// all: <see cref="ShopDemand"/> credits only the margin on a sale because the shelf is
    /// stocked for nothing. A booth is the garage's shape, not the forecourt's - paint is
    /// consumed by the job and never sits in the ground - so there is deliberately no tank
    /// here, no wholesale delivery and no stock verb, and the margin is credited the way the
    /// shelf's is.</para>
    ///
    /// <para><b>What is genuinely new, and the whole reason the item is worth having: this is
    /// the first business whose service the player was already buying from somebody else.</b>
    /// A respray has cost <see cref="ClassifiedsMarket.CustomPaintPrice"/> since the garage
    /// had a swatch row, and the player has been paying it. Owning the booth turns that
    /// recurring cost into a margin: an owner pays for the paint
    /// (<see cref="MaterialCostPerJob"/>) rather than for the job
    /// (<see cref="RetailJobPrice"/>), and the difference is what the booth earns from
    /// everybody else. So the ownership has an effect a player can see on a page they already
    /// use, which is the dead-end control this project has now removed from five directions.
    /// </para>
    ///
    /// <para><b>No clientele of its own, on purpose, and this is the design decision inside
    /// the item.</b> A respray is discretionary: nobody drives across the district for one,
    /// they take one while the car is already on the ramp. So the booth is an upsell on the
    /// customers the garage served - <see cref="TryUpsell"/> takes
    /// <see cref="ShopDemand.Row"/>s and nothing else - rather than a second catchment with
    /// its own roster, its own reputations and its own per-customer keys. Two reasons, and
    /// both are written down elsewhere in this repository. The registry one: an unbounded
    /// per-id collection has already cost this project 866 seconds a sweep, and the booth
    /// adds no per-id key at all. The tuning one: <see cref="CustomerFlow.NeedFor"/> is a
    /// modulus over <see cref="ClassifiedsMarket.PartCount"/> and five runs have been warned
    /// that touching that count moves the 180-day table the demand finding was read off - so
    /// a respray is not a need drawn from the catalogue and this class adds no field to
    /// <see cref="DemandSettings"/>.</para>
    ///
    /// <para><b>And one factor rather than five, because the other four are the garage's.</b>
    /// <see cref="ShopDemand"/> scores price, stock, traffic, turnaround and reputation. A
    /// booth has no stock to be deep or shallow, no queue of its own, no traffic that is not
    /// the garage's, and no price dial - so four of the five would be constants dressed as
    /// factors, which is the inert-weight finding of 2026-12-11 repeated on purpose. What is
    /// left is the one thing that actually decides an upsell: what the customer already
    /// thinks of the shop. <see cref="ScoreFor"/> is that, and
    /// <see cref="DemandSettings.BuyThreshold"/> is still the line it has to clear.</para>
    ///
    /// <para><b>What no build can show yet, stated here rather than left to be discovered.</b>
    /// Nothing in a shipped build ever serves a demand day - <see cref="ShopDemand.TryServeToday"/>
    /// is called from the sweep and the Editor suites and nowhere else - so a player who buys
    /// this booth will see the price of their own resprays drop and will see nought resprays a
    /// day through the booth, for ever, exactly as the forecourt page shows nought fills.
    /// That is a readout with nothing behind it rather than a button that lies, the page says
    /// so in its own words, and the item that would change it - serve a trading day in the
    /// player's game - belongs to the owner and is in neither the queue nor the
    /// owner-decisions section.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PaintShop
    {
        /// <summary>Key prefix. Public so a suite can put the player's save back.</summary>
        public const string Prefix = "DripKings.PaintShop.";

        /// <summary>Whether the booth has been bought.</summary>
        public const string OwnedKey = Prefix + "OwnedV1";

        /// <summary>Which day the booth's job count below belongs to.</summary>
        public const string JobDayKey = Prefix + "JobDayV1";

        /// <summary>How many resprays have gone through the booth on that day.</summary>
        public const string JobCountKey = Prefix + "JobCountV1";

        /// <summary>Margin the booth has taken since it changed hands.</summary>
        public const string TakingsKey = Prefix + "TakingsV1";

        /// <summary>Resprays the booth has done since it changed hands.</summary>
        public const string JobsDoneKey = Prefix + "JobsDoneV1";

        /// <summary>A respray that happened.</summary>
        public const string EventRespray = "respray";

        /// <summary>A respray that was offered and did not happen.</summary>
        public const string EventLostRespray = "lost_respray";

        /// <summary>The booth had no slot left today.</summary>
        public const string LossBoothBusy = "booth_busy";

        /// <summary>The customer did not fancy one.</summary>
        public const string LossLowInterest = "low_interest";

        /// <summary>The takings counter would overflow, so nothing is written.</summary>
        public const string LossTakingsFull = "takings_full";

        /// <summary>
        /// How many resprays one booth turns round in a day. A booth rather than a bay: this
        /// is deliberately not <see cref="DemandSettings.BayCount"/>, because a car on the
        /// ramp for a brake kit is not occupying the paint booth, and sharing the figure would
        /// have made the bay ceiling the paint ceiling too. Stated here as the booth's own
        /// constraint so the owner can see which number binds.
        /// </summary>
        public const int BoothJobsPerDay = 3;

        /// <summary>The highest a score can read, as the demand model's own do.</summary>
        public const int MaxScore = 100;

        private static ISimulationStore Store => SimulationStore.Current;

        private static readonly List<Row> Written = new List<Row>();
        private static readonly Row[] NoRows = new Row[0];

        /// <summary>
        /// One line of the booth's ledger, written whether or not the respray happened - the
        /// lost-job row is the honest half, exactly as it is for the shelf and the pumps.
        /// </summary>
        public struct Row
        {
            /// <summary>The in-game day this line belongs to.</summary>
            public readonly int Day;

            /// <summary>Which of the garage's customers was offered the respray.</summary>
            public readonly int CustomerId;

            /// <summary>What that customer is called on a screen.</summary>
            public readonly string CustomerLabel;

            /// <summary><see cref="EventRespray"/> or <see cref="EventLostRespray"/>.</summary>
            public readonly string Event;

            /// <summary>What the booth asked for the job.</summary>
            public readonly int Price;

            /// <summary>What the paint for it cost.</summary>
            public readonly int Cost;

            /// <summary>What was left: nought on a lost job.</summary>
            public readonly int Margin;

            /// <summary>Why it did not happen, or null when it did.</summary>
            public readonly string LossReason;

            /// <summary>What the customer thought of the shop when asked.</summary>
            public readonly int Score;

            public Row(int day, int customerId, string customerLabel, string eventName,
                int price, int cost, int margin, string lossReason, int score)
            {
                Day = day;
                CustomerId = customerId;
                CustomerLabel = customerLabel;
                Event = eventName;
                Price = price;
                Cost = cost;
                Margin = margin;
                LossReason = lossReason;
                Score = score;
            }

            /// <summary>Whether this line is a respray rather than a lost one.</summary>
            public bool Sold => Event == EventRespray;
        }

        /// <summary>The one tuning set, read through the shop's own loader.</summary>
        public static DemandSettings Settings => ShopDemand.Settings;

        /// <summary>Whether the booth has been taken on.</summary>
        public static bool OwnsPaintShop => Store.GetInt(OwnedKey, 0) == 1;

        /// <summary>
        /// The id the property board and the lease table know the booth by. Spelled once, here,
        /// and read by both of them rather than typed into either.
        /// </summary>
        public const string ListingId = "spray-booth";

        /// <summary>
        /// Whether the player <i>runs</i> the booth, as against whose name is on the deed.
        /// <see cref="ResprayPrice"/> and the two notices read this; <see cref="OwnsPaintShop"/>
        /// stays what decides whether the booth is on the for-sale board and whether it can be
        /// let out.
        ///
        /// <para>The booth is where the split is easiest to see, because its whole return is a
        /// price on one screen: an owner pays <see cref="OwnerJobPrice"/> for a respray and
        /// everybody else pays <see cref="RetailJobPrice"/>. A tenant pays the owner's price -
        /// it is their booth this month - and an owner who has let it out pays retail again,
        /// which is the thing they gave up in exchange for the rent.</para>
        /// </summary>
        public static bool RunsPaintShop => PropertyLeases.Runs(ListingId, OwnsPaintShop);

        /// <summary>
        /// What the booth costs to take on: the garage's price, because it is the garage's
        /// other counter.
        ///
        /// <para>Derived rather than typed, as the forecourt's is, and pegged deliberately
        /// high rather than to what a booth "feels" worth. A paint booth sized off what it
        /// saves its owner would come to a couple of hundred credits, and that would make it
        /// the first business in this build that relief work alone could buy - a line
        /// <see cref="DayWork"/>, the skill ladder and the circuit card all hold against
        /// <see cref="ClassifiedsMarket.MechanicShopPrice"/>, and not one that a paint item
        /// gets to quietly move. Pegging the two keeps them in proportion if either is ever
        /// re-priced.</para>
        /// </summary>
        public static int PurchasePrice => ClassifiedsMarket.MechanicShopPrice;

        /// <summary>What a respray is asked of somebody who does not own the booth.</summary>
        public static int RetailJobPrice => ClassifiedsMarket.CustomPaintPrice;

        /// <summary>
        /// What the paint for one job costs. Priced as a share of the asking price off
        /// <see cref="DemandSettings.CostPercentOfRetail"/>, which is the share the shelf
        /// already uses, rather than as a sixth paint-only field on the tuning set: the queue
        /// has warned five runs that the settings object is load-bearing, and a figure derived
        /// from one that is already swept cannot drift away from it.
        /// </summary>
        public static int MaterialCostPerJob => MaterialCostOf(Settings);

        /// <summary>What one respray leaves the booth once the paint is paid for.</summary>
        public static int MarginPerJob => RetailJobPrice - MaterialCostPerJob;

        /// <summary>
        /// What a respray costs the owner: the paint, not the job. The mechanic shop's own
        /// privilege read across - an owner fits a part for the labour the shop does not
        /// charge itself - and the one effect of this purchase a player can see today.
        /// </summary>
        public static int OwnerJobPrice => MaterialCostPerJob;

        /// <summary>
        /// What this save is charged for a respray right now. The one figure every screen that
        /// sells paint reads, so a booth that changes hands cannot leave a button saying the
        /// old price.
        /// </summary>
        public static int ResprayPrice => RunsPaintShop ? OwnerJobPrice : RetailJobPrice;

        /// <summary>What a respray saves its owner, against what everybody else is asked.</summary>
        public static int OwnerSavingPerJob => RetailJobPrice - OwnerJobPrice;

        /// <summary>How many resprays the booth turns round in a day.</summary>
        public static int DailyJobCapacity => BoothJobsPerDay;

        /// <summary>Resprays through the booth on a given day, nought on any other.</summary>
        public static int JobsOn(int day) =>
            Store.GetInt(JobDayKey, int.MinValue) == day
                ? Mathf.Max(0, Store.GetInt(JobCountKey, 0))
                : 0;

        /// <summary>Margin the booth has taken since it changed hands.</summary>
        public static int Takings => Mathf.Max(0, Store.GetInt(TakingsKey, 0));

        /// <summary>Resprays the booth has done since it changed hands.</summary>
        public static int JobsDone => Mathf.Max(0, Store.GetInt(JobsDoneKey, 0));

        /// <summary>
        /// How many resprays it takes to pay the booth off. Nought when a job leaves nothing,
        /// which is a tuning set that has priced the paint at or above the job and is a
        /// statement about the settings rather than about the booth.
        /// </summary>
        public static int PaybackJobs
        {
            get
            {
                int margin = MarginPerJob;
                if (margin <= 0) return 0;
                return (PurchasePrice + margin - 1) / margin;
            }
        }

        /// <summary>Whether the booth has earned back what it cost.</summary>
        public static bool PaidBack => MarginPerJob > 0 && Takings >= PurchasePrice;

        /// <summary>Lines in this run's ledger.</summary>
        public static int RowCount => Written.Count;

        /// <summary>One line of it.</summary>
        public static Row GetRow(int index) =>
            index >= 0 && index < Written.Count ? Written[index] : default(Row);

        /// <summary>A copy of the ledger, for a report or a suite.</summary>
        public static Row[] CopyRows() => Written.Count > 0 ? Written.ToArray() : NoRows;

        /// <summary>Forgets the ledger. The save is untouched.</summary>
        public static void ClearRows() => Written.Clear();

        /// <summary>Resprays in this run's ledger.</summary>
        public static int JobCount => CountRows(true);

        /// <summary>Lost resprays in it.</summary>
        public static int LostJobCount => CountRows(false);

        /// <summary>
        /// The share of offered resprays that happened. The honesty check the demand doc asks
        /// for, read of the booth: a booth that turns away two customers in three still shows
        /// a tidy margin, and only this number says so.
        /// </summary>
        public static int CaptureRatePercent
        {
            get
            {
                int offered = Written.Count;
                if (offered <= 0) return 0;
                return JobCount * 100 / offered;
            }
        }

        /// <summary>Margin in this run's ledger.</summary>
        public static int NetMargin
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Written.Count; i++) total += Written[i].Margin;
                return total;
            }
        }

        /// <summary>
        /// Takes the booth on. Refuses a second purchase and a balance that will not cover it,
        /// and writes nothing when refused, as every verb in this ledger does.
        ///
        /// <para>A bought booth starts its record at nought rather than inheriting the days
        /// before it changed hands, for the reason the forecourt starts its trading record at
        /// today: a player who buys on day forty is not owed forty days of takings.</para>
        /// </summary>
        public static bool TryBuy()
        {
            if (OwnsPaintShop) return false;
            if (!ClassifiedsMarket.TrySpend(PurchasePrice)) return false;
            Store.SetInt(OwnedKey, 1);
            Store.SetInt(TakingsKey, 0);
            Store.SetInt(JobsDoneKey, 0);
            Store.DeleteKey(JobDayKey);
            Store.DeleteKey(JobCountKey);
            Store.Save();
            return true;
        }

        /// <summary>
        /// What a customer thinks of the shop, which is the whole of whether they take a
        /// respray while the car is in. Read straight off
        /// <see cref="ShopDemand.ReputationFor"/> rather than recomputed, so a booth cannot
        /// hold a different opinion of somebody from the counter twelve feet away.
        /// </summary>
        public static int ScoreFor(int customerId) =>
            Mathf.Clamp(ShopDemand.ReputationFor(customerId), 0, MaxScore);

        /// <summary>
        /// Offers one of the garage's customers a respray and writes the line either way.
        /// Refuses outright - no row at all - for a booth nobody owns: somebody else's
        /// business is not this save's ledger.
        /// </summary>
        public static bool TryServe(int customerId, int day, out Row row)
        {
            row = default(Row);
            if (!RunsPaintShop) return false;

            int price = RetailJobPrice;
            int cost = MaterialCostPerJob;
            int margin = price - cost;
            int score = ScoreFor(customerId);
            string label = CustomerFlow.LabelFor(customerId);
            string loss = LossFor(Settings, day, score, margin);

            if (loss != null)
            {
                row = new Row(day, customerId, label, EventLostRespray, price, cost, 0, loss,
                    score);
                Written.Add(row);
                return false;
            }

            if (!ClassifiedsMarket.Receive(margin))
            {
                row = new Row(day, customerId, label, EventLostRespray, price, cost, 0,
                    LossTakingsFull, score);
                Written.Add(row);
                return false;
            }

            // The new count is read before the day is written, and the order is the whole of
            // it. JobsOn answers "jobs on that day" by comparing the stored day, so writing
            // the day first makes yesterday's count read as today's and the booth fills on
            // its first job of every day after the first. The suite that found it was not the
            // capacity assertion - that passes either way inside one day - but the capture
            // rate in the payback run, which is the honesty check the demand doc asks for
            // doing exactly the job it is there for.
            int countToday = JobsOn(day) + 1;
            Store.SetInt(JobDayKey, day);
            Store.SetInt(JobCountKey, countToday);
            Store.SetInt(TakingsKey, SafeAdd(Takings, margin));
            Store.SetInt(JobsDoneKey, SafeAdd(JobsDone, 1));
            Store.Save();

            row = new Row(day, customerId, label, EventRespray, price, cost, margin, null,
                score);
            Written.Add(row);
            return true;
        }

        /// <summary>
        /// The booth's day: a respray offered to each customer the garage actually served,
        /// in the order it served them, until the booth runs out of slots.
        ///
        /// <para><b>The argument is the garage's day rather than a day number</b>, which is
        /// the one thing worth being strict about here. A booth that fetched its own customers
        /// would be a second catchment pretending to be an upsell, and the number it reported
        /// would double-count the traffic the shop already answered for. Handed the rows, it
        /// can only ever bill somebody the garage had on the ramp.</para>
        ///
        /// <para>A lost sale at the counter is not offered a respray: a customer who left
        /// without the part they came for is not standing there choosing a colour.</para>
        /// </summary>
        public static bool TryUpsell(ShopDemand.Row[] served, int day, out Row[] rows)
        {
            rows = NoRows;
            if (!RunsPaintShop || served == null || served.Length == 0) return false;

            var produced = new List<Row>();
            for (int i = 0; i < served.Length; i++)
            {
                if (!served[i].Sold) continue;
                Row row;
                TryServe(served[i].CustomerId, day, out row);
                produced.Add(row);
            }

            if (produced.Count == 0) return false;
            rows = produced.ToArray();
            return true;
        }

        /// <summary>
        /// The line that sells the booth, or the line that reports it. One sentence from the
        /// class rather than from the screen, so a re-priced booth cannot leave a page saying
        /// something this model does not.
        /// </summary>
        public static string ForSaleNotice =>
            OwnsPaintShop
                ? "Yours. A respray costs you " + OwnerJobPrice + " CR for the paint instead " +
                  "of " + RetailJobPrice + " CR for the job."
                : "A booth of your own: " + PurchasePrice + " CR. After that a respray costs " +
                  "you " + OwnerJobPrice + " CR for the paint rather than " + RetailJobPrice +
                  " CR for the job.";

        /// <summary>
        /// What the counter is charging this save, and who that is. Reads
        /// <see cref="RunsPaintShop"/> rather than the deed, so a tenant is quoted their own
        /// booth's price and a landlord who has let it out is quoted DEP BOYS' - the two halves
        /// of what a lease actually does, on the one screen a player sees it on.
        /// </summary>
        public static string CounterNotice =>
            RunsPaintShop
                ? "YOUR BOOTH: " + OwnerJobPrice + " CR a respray, the paint only. You save " +
                  OwnerSavingPerJob + " CR a colour."
                : "DEP BOYS CHARGE " + RetailJobPrice + " CR A RESPRAY. Owning the booth " +
                  "would make it " + OwnerJobPrice + " CR.";

        /// <summary>What the booth has taken, against what it cost.</summary>
        public static string TakingsNotice =>
            JobsDone + " resprays for other people, " + Takings + " CR of margin against a " +
            PurchasePrice + " CR booth. " + MarginPerJob + " CR a job, so it pays for itself " +
            "over " + PaybackJobs + ".";

        /// <summary>
        /// What the booth did today, and the sentence that keeps the readout honest.
        ///
        /// <para>The second half is not padding. Nothing in a shipped build serves a demand
        /// day, so this counter reads nought every day of every save - the same hole the
        /// forecourt's "0 of N fills" sits in. A page that showed the nought without saying
        /// why would be a readout a player reasonably reads as a broken business.</para>
        /// </summary>
        public static string BoothNotice =>
            JobsOn(SimulationClock.Day) + " of " + DailyJobCapacity + " resprays through the " +
            "booth today. Other people's cars only arrive while a trading day is run, which " +
            "nothing in the game does yet - your own colour is always on sale above.";

        /// <summary>
        /// Every fixed key this class writes, for a suite that has to put a real save back.
        /// There are no per-customer keys and there is not meant to be one: the booth borrows
        /// the garage's clientele rather than keeping its own.
        /// </summary>
        public static string[] Keys() => new[]
        {
            OwnedKey, JobDayKey, JobCountKey, TakingsKey, JobsDoneKey
        };

        /// <summary>
        /// Forgets the booth entirely - the purchase, the day's jobs and the takings - for a
        /// fresh run or a test. Leaves the tuning set alone, as the other two businesses do:
        /// those are a run's inputs, not its state.
        /// </summary>
        public static void Reset()
        {
            string[] keys = Keys();
            for (int i = 0; i < keys.Length; i++) Store.DeleteKey(keys[i]);
            Store.Save();
            Written.Clear();
        }

        // ------------------------------------------------------------------- the internals

        /// <summary>Which gate refuses this respray, or null when it goes through.</summary>
        private static string LossFor(DemandSettings settings, int day, int score, int margin)
        {
            if (JobsOn(day) >= DailyJobCapacity) return LossBoothBusy;
            if (margin <= 0) return LossTakingsFull;
            if (score < settings.BuyThreshold) return LossLowInterest;
            return null;
        }

        /// <summary>
        /// The paint for one job, as a share of the asking price, floored at a credit. Floored
        /// rather than allowed to reach nought because a job whose paint is free is a margin
        /// equal to the price, which would quietly make the booth the best business in the
        /// build the first time somebody swept the cost share down.
        /// </summary>
        private static int MaterialCostOf(DemandSettings settings)
        {
            int retail = RetailJobPrice;
            if (retail <= 0) return 0;
            int share = settings == null ? 75 : settings.CostPercentOfRetail;
            int cost = retail * Mathf.Max(0, share) / 100;
            return Mathf.Clamp(cost, 1, retail);
        }

        private static int CountRows(bool sold)
        {
            int count = 0;
            for (int i = 0; i < Written.Count; i++)
                if (Written[i].Sold == sold) count++;
            return count;
        }

        /// <summary>Adds without wrapping the counter, which a long sweep would otherwise do.</summary>
        private static int SafeAdd(int current, int addition)
        {
            if (addition <= 0) return current;
            if (current > int.MaxValue - addition) return int.MaxValue;
            return current + addition;
        }
    }
}
