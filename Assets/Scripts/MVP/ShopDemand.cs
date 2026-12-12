using System;
using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// Scoring and logging for one NPC customer's visit to the player's shop.
    ///
    /// A customer with a need scores the shop on the spec's five factors — price, stock,
    /// traffic, turnaround and reputation — and buys only if the shop clears the gates and the
    /// weighted score passes the buy threshold. Every number behind that decision lives in
    /// <see cref="DemandSettings"/>, in one place, because a weight scattered through the
    /// scoring code is a weight that never gets tuned.
    ///
    /// Every visit writes a row, bought or not. A customer who leaves because the shelf was
    /// empty, the queue was long or the price was high is the most useful event in the system:
    /// demand you failed to capture is invisible unless you record it, and a shop that looks
    /// profitable while turning away half its traffic is a misleading result. The rows are the
    /// record the capture rate and the payback curve are computed from: <see cref="DemandMetrics"/>
    /// reads them for the four metrics and <see cref="DemandCsv"/> writes them out. Nothing here
    /// opens a file, and nothing here clears the log on its own — the caller decides when, after
    /// it has the numbers it came for.
    ///
    /// Reputation is the factor that matters. The other four decide whether this customer buys
    /// today; reputation decides whether this customer exists again next week, and it is read
    /// back by <see cref="CustomerFlow"/> as a multiplier on return probability rather than as
    /// a one-off bonus on the sale.
    ///
    /// In-game credits only. A sale moves credits inside the simulation and nothing else. There
    /// is no exchange, no convertibility and no real-world value. Writes go through
    /// <see cref="SimulationStore"/>, which is the player's PlayerPrefs save in the game and a
    /// run's own in-memory store inside a tuning run. PlayerPrefs is a prototype store,
    /// matching the rest of the MVP ledger, and is not suitable for a real economy.
    /// </summary>
    public static class ShopDemand
    {
        private const string Prefix = "DripKings.Simulation.";
        private const string SettingsKey = Prefix + "DemandSettings";
        private const string JobsKey = Prefix + "JobsWaiting";

        /// <summary>
        /// The store in force. Read through a property rather than held in a field, so a run
        /// that isolates the simulation takes effect on the next call instead of on the next
        /// domain reload.
        /// </summary>
        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>CSV <c>event</c> value for a visit that bought.</summary>
        public const string EventSale = "sale";

        /// <summary>CSV <c>event</c> value for a visit that left without buying.</summary>
        public const string EventLostSale = "lost_sale";

        /// <summary>CSV <c>loss_reason</c>: the shelf was empty.</summary>
        public const string LossNoStock = "no_stock";

        /// <summary>CSV <c>loss_reason</c>: the queue was longer than the customer would wait.</summary>
        public const string LossWaitTooLong = "wait_too_long";

        /// <summary>CSV <c>loss_reason</c>: the shop was asking more than the customer would pay.</summary>
        public const string LossPriceTooHigh = "price_too_high";

        /// <summary>CSV <c>loss_reason</c>: nothing single was wrong; the shop simply did not appeal.</summary>
        public const string LossLowInterest = "low_interest";

        /// <summary>Ceiling on the work queue, so a runaway run cannot overflow the counter.</summary>
        public const int MaxJobsWaiting = 9999;

        /// <summary>A score runs 0 to 100, as every factor does.</summary>
        public const int MaxScore = 100;

        private static readonly List<Row> Written = new List<Row>();
        private static readonly Row[] NoRows = new Row[0];

        /// <summary>
        /// One logged interaction, in the shape of the spec's CSV row: a sale or a lost sale,
        /// with the money on it when there was any and the reason when there was not.
        /// </summary>
        public struct Row
        {
            /// <summary>The in-game day the visit happened on.</summary>
            public readonly int Day;

            /// <summary>The customer's persistent id.</summary>
            public readonly int CustomerId;

            /// <summary>The id as the CSV writes it, for example <c>c_0831</c>.</summary>
            public readonly string CustomerLabel;

            /// <summary><see cref="EventSale"/> or <see cref="EventLostSale"/>.</summary>
            public readonly string Event;

            /// <summary>Catalog index of the part the customer came for.</summary>
            public readonly int PartIndex;

            /// <summary>Catalog name of that part, as the CSV writes it.</summary>
            public readonly string PartName;

            /// <summary>Units involved. One per visit for now.</summary>
            public readonly int Quantity;

            /// <summary>What the shop charged. Zero on a lost sale, where the CSV leaves it blank.</summary>
            public readonly int Price;

            /// <summary>What the part cost the shop. Zero on a lost sale.</summary>
            public readonly int Cost;

            /// <summary>Price less cost. Zero on a lost sale. Negative when the shop undercuts its own cost.</summary>
            public readonly int Margin;

            /// <summary>Days the customer was told to wait, recorded on a lost sale too.</summary>
            public readonly int WaitDays;

            /// <summary>Why the sale was lost, or empty on a sale.</summary>
            public readonly string LossReason;

            /// <summary>
            /// The weighted score behind the decision. Not a CSV column in the spec's schema,
            /// kept on the row because it is the number a tuning pass is actually moving.
            /// </summary>
            public readonly int Score;

            public Row(int day, int customerId, string customerLabel, string eventName, int partIndex,
                string partName, int quantity, int price, int cost, int waitDays, string lossReason, int score)
            {
                Day = day;
                CustomerId = customerId;
                CustomerLabel = customerLabel;
                Event = eventName;
                PartIndex = partIndex;
                PartName = partName;
                Quantity = quantity;
                Price = price;
                Cost = cost;
                Margin = price - cost;
                WaitDays = waitDays;
                LossReason = lossReason;
                Score = score;
            }

            /// <summary>Whether this visit bought anything.</summary>
            public bool Sold => Event == EventSale;
        }

        /// <summary>
        /// The tuning numbers in force, as a detached copy. Change one on the copy and pass it
        /// back through <see cref="SaveSettings"/>; mutating what this returns changes nothing,
        /// which is the safer way round for a value read inside a scoring loop.
        /// </summary>
        public static DemandSettings Settings => LoadSettings();

        /// <summary>
        /// Whether a tuning set has been stored, as opposed to the defaults being in force.
        /// <see cref="Settings"/> cannot answer this, because it answers with the defaults in
        /// both cases, and a caller putting the save back as it found it needs to know whether
        /// to write a set back or to delete the key.
        /// </summary>
        public static bool HasStoredSettings => Store.HasKey(SettingsKey);

        /// <summary>
        /// Stores a tuning set. Refuses a null or invalid set outright rather than clamping it
        /// into range, so a bad sweep value surfaces instead of silently becoming a different
        /// run, and writes nothing when refused.
        /// </summary>
        public static bool SaveSettings(DemandSettings settings)
        {
            if (settings == null || !settings.IsValid) return false;
            Store.SetString(SettingsKey, JsonUtility.ToJson(settings));
            Store.Save();
            return true;
        }

        /// <summary>Drops the stored tuning set, so the defaults apply again.</summary>
        public static void ResetSettings()
        {
            Store.DeleteKey(SettingsKey);
            Store.Save();
        }

        /// <summary>Jobs sold but not yet finished. Rises on a sale, falls as bays free up.</summary>
        public static int JobsWaiting =>
            Mathf.Clamp(Store.GetInt(JobsKey, 0), 0, MaxJobsWaiting);

        /// <summary>
        /// Days a customer arriving now would be told to wait: the queue against the bays.
        /// Integer division on purpose — a queue shorter than the bays is same-day work.
        /// </summary>
        public static int WaitDays => WaitDaysFor(LoadSettings());

        /// <summary>
        /// Marks jobs finished, freeing bays. Refuses a non-positive count, like the rest of
        /// the simulation's verbs, but clamps at an empty queue rather than refusing: bays
        /// standing idle is a legitimate day, not a caller's mistake.
        /// </summary>
        public static bool CompleteJobs(int count)
        {
            if (count <= 0) return false;
            Store.SetInt(JobsKey, Mathf.Max(0, JobsWaiting - count));
            Store.Save();
            return true;
        }

        /// <summary>How many rows have been logged this run.</summary>
        public static int RowCount => Written.Count;

        /// <summary>One logged row, or a default row for an index outside the log.</summary>
        public static Row GetRow(int index) =>
            index >= 0 && index < Written.Count ? Written[index] : default;

        /// <summary>The whole log, oldest first, as a copy the caller can keep.</summary>
        public static Row[] CopyRows() => Written.Count > 0 ? Written.ToArray() : NoRows;

        /// <summary>
        /// Empties the log. Writing the CSV does not call this: a long run that needs to bound
        /// memory clears the log itself, after <see cref="DemandMetrics"/> has had it, because
        /// nothing reads the file back in and a cleared log is a metric that cannot be recomputed.
        /// </summary>
        public static void ClearRows() => Written.Clear();

        /// <summary>This customer's reputation, 0 to 100, or the starting figure if never served.</summary>
        public static int ReputationFor(int customerId) =>
            CustomerFlow.ReputationFor(customerId, LoadSettings().StartingReputation);

        /// <summary>What the shop asks for a listing: the retail baseline times the price share.</summary>
        public static int ShopPrice(int partIndex) =>
            Percent(ClassifiedsMarket.GetPart(partIndex).Price, LoadSettings().ShopPricePercentOfRetail);

        /// <summary>What a listing costs the shop: the retail baseline times the cost share.</summary>
        public static int WholesaleCost(int partIndex) =>
            Percent(ClassifiedsMarket.GetPart(partIndex).Price, LoadSettings().CostPercentOfRetail);

        /// <summary>
        /// What this customer thinks of the shop for this part right now, 0 to 100, or -1 for a
        /// part outside the catalog. The weighted average of the five factors; the gates that
        /// can refuse a sale outright are not part of it.
        /// </summary>
        public static int ScoreFor(int customerId, int partIndex)
        {
            if (partIndex < 0 || partIndex >= ClassifiedsMarket.PartCount) return -1;
            DemandSettings settings = LoadSettings();
            return ScoreOf(settings, partIndex, customerId);
        }

        /// <summary>
        /// Scores the shop for one arriving customer, sells or refuses, and logs the row either
        /// way. Returns false only when there was no interaction to evaluate — an invalid
        /// customer, a day before the first day, or a need outside the catalog — and in that
        /// case nothing is written and nothing moves.
        ///
        /// The gates run before the score, in the order the spec puts them in: you cannot sell
        /// what you do not have, then the wait, then the price, and only then whether the shop
        /// appealed at all. Each refusal names itself in the row's reason, which is what makes
        /// the capture rate readable afterwards.
        /// </summary>
        public static bool TryServe(CustomerFlow.Customer customer, int day, out Row row)
        {
            row = default;
            if (!customer.IsValid) return false;
            if (day < SimulationClock.FirstDay) return false;

            int partIndex = customer.NeedIndex;
            if (partIndex < 0 || partIndex >= ClassifiedsMarket.PartCount) return false;

            DemandSettings settings = LoadSettings();
            ClassifiedsMarket.Part part = ClassifiedsMarket.GetPart(partIndex);
            int waitDays = WaitDaysFor(settings);
            int stock = ClassifiedsMarket.ShopStock(partIndex);
            int score = ScoreOf(settings, partIndex, customer.Id);

            string loss = LossFor(settings, stock, waitDays, score);
            if (loss != null)
            {
                MoveReputation(customer.Id, settings, -settings.ReputationLossOnLostSale);
                row = Write(day, customer, EventLostSale, partIndex, part.Name,
                    0, 0, waitDays, loss, score);
                return true;
            }

            if (!ClassifiedsMarket.TryTakeFromStock(partIndex))
            {
                // The shelf emptied between the read and the take. Still a visit, still a row.
                MoveReputation(customer.Id, settings, -settings.ReputationLossOnLostSale);
                row = Write(day, customer, EventLostSale, partIndex, part.Name,
                    0, 0, waitDays, LossNoStock, score);
                return true;
            }

            int price = Percent(part.Price, settings.ShopPricePercentOfRetail);
            int cost = Percent(part.Price, settings.CostPercentOfRetail);
            int margin = price - cost;

            // The shelf was stocked for nothing, so crediting the full asking price would book
            // revenue the shop never paid for. The margin is what the sale actually adds, which
            // also keeps the credit balance and the logged margin telling the same story. A
            // sale below cost credits nothing: the market has no outflow verb outside its own
            // spending, so the loss shows in the row rather than in the balance.
            if (margin > 0) ClassifiedsMarket.Receive(margin);

            AddJob();
            MoveReputation(customer.Id, settings,
                settings.ReputationGainOnSale - settings.ReputationLossPerWaitDay * waitDays);
            row = Write(day, customer, EventSale, partIndex, part.Name,
                price, cost, waitDays, string.Empty, score);
            return true;
        }

        /// <summary>
        /// Generates today's arrivals and serves each one, returning the rows written. Refuses
        /// a day whose arrivals have already been generated, so a re-step cannot double a
        /// metric, and in that case clears no bays and writes no rows.
        ///
        /// The day's bays clear after the arrivals are drawn and before anyone is served, so a
        /// customer sees the queue as it stands once the shop has done its day's work.
        /// </summary>
        public static bool TryServeToday(out Row[] rows)
        {
            rows = NoRows;
            CustomerFlow.Customer[] arrivals;
            if (!CustomerFlow.TryGenerateArrivalsForToday(out arrivals)) return false;

            DemandSettings settings = LoadSettings();
            CompleteJobs(settings.BayCount);

            int day = SimulationClock.Day;
            var served = new List<Row>(arrivals.Length);
            foreach (CustomerFlow.Customer customer in arrivals)
            {
                Row row;
                if (TryServe(customer, day, out row)) served.Add(row);
            }
            rows = served.Count > 0 ? served.ToArray() : NoRows;
            return true;
        }

        /// <summary>
        /// Clears the work queue and the logged rows, for a fresh run or a test. Leaves the
        /// tuning settings alone, as <see cref="CustomerFlow.Reset"/> leaves the traffic figure:
        /// those are the run's inputs, not its state, and wiping them would undo the tuning
        /// between runs.
        /// </summary>
        public static void Reset()
        {
            Store.DeleteKey(JobsKey);
            Store.Save();
            Written.Clear();
        }

        /// <summary>Which gate refuses this visit, or null when the sale goes through.</summary>
        private static string LossFor(DemandSettings settings, int stock, int waitDays, int score)
        {
            if (stock <= 0) return LossNoStock;
            if (waitDays > settings.MaxWaitDays) return LossWaitTooLong;
            if (settings.ShopPricePercentOfRetail > settings.MaxPricePercentOfRetail) return LossPriceTooHigh;
            if (score < settings.BuyThreshold) return LossLowInterest;
            return null;
        }

        /// <summary>
        /// The weighted average of the five factors. Each turns shop state into 0 to 100 first,
        /// so a weight is a share of appeal rather than a unit conversion:
        /// price scores 100 at half the retail baseline, 50 at retail and 0 at half again over;
        /// stock scores by shelf depth; traffic stands in for the quality of the site; turnaround
        /// falls with every day of queue; reputation is the customer's own figure.
        /// </summary>
        private static int ScoreOf(DemandSettings settings, int partIndex, int customerId)
        {
            int priceScore = Mathf.Clamp(150 - settings.ShopPricePercentOfRetail, 0, MaxScore);
            int stockScore = Mathf.Clamp(
                ClassifiedsMarket.ShopStock(partIndex) * settings.StockScorePerUnit, 0, MaxScore);
            int trafficScore = Mathf.Clamp(
                CustomerFlow.TrafficPerDay * settings.TrafficScorePerArrival, 0, MaxScore);
            int turnaroundScore = Mathf.Clamp(
                MaxScore - WaitDaysFor(settings) * settings.TurnaroundScorePerWaitDay, 0, MaxScore);
            int reputationScore = Mathf.Clamp(
                CustomerFlow.ReputationFor(customerId, settings.StartingReputation), 0, MaxScore);

            int total = Mathf.Max(1, settings.WeightTotal);
            int weighted = priceScore * settings.PriceWeight +
                           stockScore * settings.StockWeight +
                           trafficScore * settings.TrafficWeight +
                           turnaroundScore * settings.TurnaroundWeight +
                           reputationScore * settings.ReputationWeight;
            return Mathf.Clamp(weighted / total, 0, MaxScore);
        }

        private static int WaitDaysFor(DemandSettings settings) =>
            JobsWaiting / Mathf.Max(1, settings.BayCount);

        /// <summary>A share of a baseline, rounded to the nearest credit.</summary>
        private static int Percent(int value, int percent) => (value * percent + 50) / 100;

        private static void AddJob()
        {
            int waiting = JobsWaiting;
            if (waiting >= MaxJobsWaiting) return; // The wait gate refuses long before this.
            Store.SetInt(JobsKey, waiting + 1);
            Store.Save();
        }

        /// <summary>
        /// Moves a customer's reputation and saturates at the ends. Clamped rather than refused,
        /// unlike the settings: a reputation walking past 100 or below 0 is the model working,
        /// not a caller's bad argument.
        /// </summary>
        private static void MoveReputation(int customerId, DemandSettings settings, int delta)
        {
            int current = CustomerFlow.ReputationFor(customerId, settings.StartingReputation);
            CustomerFlow.SetReputation(customerId, Mathf.Clamp(current + delta, 0, 100));
        }

        private static Row Write(int day, CustomerFlow.Customer customer, string eventName,
            int partIndex, string partName, int price, int cost, int waitDays,
            string lossReason, int score)
        {
            var row = new Row(day, customer.Id, customer.Label, eventName, partIndex, partName,
                1, price, cost, waitDays, lossReason, score);
            Written.Add(row);
            return row;
        }

        /// <summary>
        /// Reads the stored tuning set, falling back to the defaults when there is none, when it
        /// will not parse, or when it is out of range. A corrupt settings blob reading as the
        /// defaults is the same recovery the clock makes from a corrupt day.
        /// </summary>
        private static DemandSettings LoadSettings()
        {
            string json = Store.GetString(SettingsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return new DemandSettings();

            DemandSettings loaded = null;
            try
            {
                loaded = JsonUtility.FromJson<DemandSettings>(json);
            }
            catch (Exception)
            {
                loaded = null; // Hand-edited or truncated save; the defaults are the safe read.
            }
            return loaded != null && loaded.IsValid ? loaded : new DemandSettings();
        }
    }
}
