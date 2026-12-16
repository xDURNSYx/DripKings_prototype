#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Exercises the demand scoring, the five factors, the tuning settings object and the
    /// lost-sale row. Snapshots and restores every key it touches — the credit balance, shop
    /// stock, the simulation keys and the per-customer reputation keys — so a repeat run stays
    /// hermetic and the player's own save survives a test pass.
    /// </summary>
    public static class ShopDemandSmokeTests
    {
        private const string Prefix = "DripKings.Simulation.";
        private const string SettingsKey = Prefix + "DemandSettings";
        private const string CreditsKey = "DripKings.MVP.Credits";
        private const string StockPrefix = "DripKings.Classifieds.ShopStock.";
        private const string TrafficKey = Prefix + "TrafficPerDay";
        private const string ReturnChanceKey = Prefix + "ReturnChancePercent";

        /// <summary>Test customer ids stay well inside this, so their keys are all restored.</summary>
        private const int TestIdCeiling = 64;

        private static readonly string[] ScalarKeys =
        {
            CreditsKey,
            Prefix + "Day",
            // Added with the clock's phase: this suite resets the clock against the player's
            // own save, and a reset writes both keys. See SimulationClock.Keys.
            Prefix + "Phase",
            Prefix + "CustomerCounter",
            Prefix + "CustomerLastDay",
            Prefix + "RosterCount",
            Prefix + "RosterNext",
            Prefix + "JobsWaiting",
            TrafficKey,
            ReturnChanceKey
        };

        [MenuItem("Drip Kings/MVP/Run Shop Demand Tests")]
        public static void Run()
        {
            var saved = new Dictionary<string, int>();
            var absent = new List<string>();
            bool hadSettings = PlayerPrefs.HasKey(SettingsKey);
            string savedSettings = PlayerPrefs.GetString(SettingsKey, string.Empty);
            Snapshot(saved, absent);

            int assertions = 0;
            try
            {
                FreshRun();

                // The tuning object: one place for every number, and it refuses nonsense.
                Assert(new DemandSettings().IsValid,
                    "the default tuning set is usable as it stands", ref assertions);
                Assert(ShopDemand.Settings.WeightTotal == 100,
                    "the default weights read as shares of a hundred", ref assertions);
                Assert(ShopDemand.Settings.BayCount == 2 && ShopDemand.Settings.MaxWaitDays == 2,
                    "an untuned shop uses the default capacity and patience", ref assertions);

                DemandSettings tuned = ShopDemand.Settings;
                tuned.ShopPricePercentOfRetail = 90;
                Assert(ShopDemand.SaveSettings(tuned) &&
                       ShopDemand.Settings.ShopPricePercentOfRetail == 90,
                    "a tuned weight is stored and read back", ref assertions);
                Assert(ShopDemand.ShopPrice(0) == 54 && ShopDemand.WholesaleCost(0) == 45,
                    "the shop's price and cost match the spec's sample row", ref assertions);

                Assert(!ShopDemand.SaveSettings(null) &&
                       ShopDemand.Settings.ShopPricePercentOfRetail == 90,
                    "a null tuning set is refused and changes nothing", ref assertions);

                DemandSettings noBays = ShopDemand.Settings;
                noBays.BayCount = 0;
                DemandSettings noWeights = ShopDemand.Settings;
                noWeights.PriceWeight = 0;
                noWeights.StockWeight = 0;
                noWeights.TrafficWeight = 0;
                noWeights.TurnaroundWeight = 0;
                noWeights.ReputationWeight = 0;
                DemandSettings badThreshold = ShopDemand.Settings;
                badThreshold.BuyThreshold = 101;
                Assert(!ShopDemand.SaveSettings(noBays) && !ShopDemand.SaveSettings(noWeights) &&
                       !ShopDemand.SaveSettings(badThreshold) &&
                       ShopDemand.Settings.ShopPricePercentOfRetail == 90,
                    "a tuning set out of range is refused outright and writes nothing", ref assertions);

                DemandSettings detached = ShopDemand.Settings;
                detached.BayCount = 7;
                Assert(ShopDemand.Settings.BayCount != 7,
                    "the settings property hands back a copy, not the live object", ref assertions);

                PlayerPrefs.SetString(SettingsKey, "{ this is not json");
                PlayerPrefs.Save();
                Assert(ShopDemand.Settings.BayCount == 2 &&
                       ShopDemand.Settings.ShopPricePercentOfRetail == 100,
                    "a corrupt tuning blob reads as the defaults", ref assertions);
                ShopDemand.ResetSettings();

                // Scoring: the five factors, each 0 to 100, weighted into one number.
                ClassifiedsMarket.Restock(0, 10);
                CustomerFlow.SetTrafficPerDay(8);
                Assert(ShopDemand.ScoreFor(1, -1) == -1 &&
                       ShopDemand.ScoreFor(1, ClassifiedsMarket.PartCount) == -1,
                    "a part outside the catalog has no score", ref assertions);
                Assert(ShopDemand.ScoreFor(1, 0) == 68,
                    "a stocked shop at retail scores 68 for a new customer", ref assertions);

                int atRetail = ShopDemand.ScoreFor(1, 0);
                tuned = ShopDemand.Settings;
                tuned.ShopPricePercentOfRetail = 90;
                ShopDemand.SaveSettings(tuned);
                int undercutting = ShopDemand.ScoreFor(1, 0);
                Assert(undercutting > atRetail,
                    "undercutting the retail baseline scores better than matching it", ref assertions);

                tuned.ShopPricePercentOfRetail = 140;
                ShopDemand.SaveSettings(tuned);
                Assert(ShopDemand.ScoreFor(1, 0) < atRetail,
                    "gouging scores worse than matching the baseline", ref assertions);

                tuned.ShopPricePercentOfRetail = 90;
                ShopDemand.SaveSettings(tuned);
                CustomerFlow.SetReputation(1, 100);
                int wellRegarded = ShopDemand.ScoreFor(1, 0);
                CustomerFlow.SetReputation(1, 0);
                int illRegarded = ShopDemand.ScoreFor(1, 0);
                Assert(wellRegarded > undercutting && illRegarded < undercutting,
                    "the customer's own reputation moves the score both ways", ref assertions);

                ClassifiedsMarket.ClearShopStock();
                ClassifiedsMarket.Restock(0, 1);
                int thinShelf = ShopDemand.ScoreFor(1, 0);
                ClassifiedsMarket.Restock(0, 9);
                Assert(ShopDemand.ScoreFor(1, 0) > thinShelf,
                    "a deeper shelf scores better than one unit", ref assertions);

                CustomerFlow.SetTrafficPerDay(1);
                int deadSite = ShopDemand.ScoreFor(1, 0);
                CustomerFlow.SetTrafficPerDay(8);
                Assert(ShopDemand.ScoreFor(1, 0) > deadSite,
                    "a busier site scores better than a dead one", ref assertions);
                Assert(ShopDemand.ScoreFor(1, 0) >= 0 && ShopDemand.ScoreFor(1, 0) <= 100,
                    "a score stays inside nought to a hundred", ref assertions);

                // A sale: the spec's own sample row, down to the numbers on it.
                FreshRun();
                tuned = ShopDemand.Settings;
                tuned.ShopPricePercentOfRetail = 90;
                ShopDemand.SaveSettings(tuned);
                ClassifiedsMarket.Restock(0, 10);
                CustomerFlow.SetTrafficPerDay(8);

                ShopDemand.Row row;
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(1, 0, 1, 1), 1, out row) && row.Sold,
                    "a stocked shop at a fair price sells", ref assertions);
                Assert(row.Event == ShopDemand.EventSale && row.Day == 1 && row.Quantity == 1 &&
                       row.PartName == "Street Intake" && row.CustomerLabel == "c_0001",
                    "the sale row names the day, the customer and the part", ref assertions);
                Assert(row.Price == 54 && row.Cost == 45 && row.Margin == 9 &&
                       row.WaitDays == 0 && row.LossReason == string.Empty,
                    "the sale row carries the money and no loss reason", ref assertions);
                Assert(ClassifiedsMarket.Credits == 9,
                    "a sale credits the margin, not the asking price", ref assertions);
                Assert(ClassifiedsMarket.ShopStock(0) == 9,
                    "a sale takes one unit off the shelf", ref assertions);
                Assert(ShopDemand.JobsWaiting == 1,
                    "a sale puts a job in the queue", ref assertions);
                Assert(ShopDemand.ReputationFor(1) == 60,
                    "a served customer thinks better of the shop", ref assertions);
                Assert(ShopDemand.RowCount == 1 && ShopDemand.GetRow(0).CustomerId == 1,
                    "the sale is in the log", ref assertions);

                // A lost sale: the row the spec calls the most useful event in the system.
                int credits = ClassifiedsMarket.Credits;
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(2, 1, 1, 1), 1, out row) && !row.Sold,
                    "an empty shelf still logs the visit", ref assertions);
                Assert(row.Event == ShopDemand.EventLostSale && row.LossReason == ShopDemand.LossNoStock,
                    "the lost sale names its reason", ref assertions);
                Assert(row.Price == 0 && row.Cost == 0 && row.Margin == 0,
                    "a lost sale carries no money, which is what the CSV leaves blank", ref assertions);
                Assert(ClassifiedsMarket.Credits == credits && ClassifiedsMarket.ShopStock(1) == 0,
                    "a lost sale moves no credits and takes no stock", ref assertions);
                Assert(ShopDemand.ReputationFor(2) == 35,
                    "a turned-away customer thinks worse of the shop", ref assertions);
                Assert(ShopDemand.RowCount == 2,
                    "a row is written whether or not the sale happens", ref assertions);

                // Turnaround: the queue against the bays.
                tuned = ShopDemand.Settings;
                tuned.BayCount = 1;
                tuned.MaxWaitDays = 0;
                ShopDemand.SaveSettings(tuned);
                Assert(ShopDemand.JobsWaiting == 1 && ShopDemand.WaitDays == 1,
                    "one job on one bay is a day of waiting", ref assertions);
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(3, 0, 1, 1), 1, out row) &&
                       !row.Sold && row.LossReason == ShopDemand.LossWaitTooLong && row.WaitDays == 1,
                    "a queue past the customer's patience loses the sale and records the wait", ref assertions);
                Assert(!ShopDemand.CompleteJobs(0) && !ShopDemand.CompleteJobs(-2) &&
                       ShopDemand.JobsWaiting == 1,
                    "a non-positive completion is refused and frees nothing", ref assertions);
                Assert(ShopDemand.CompleteJobs(5) && ShopDemand.JobsWaiting == 0,
                    "finishing more jobs than are waiting empties the queue rather than refusing", ref assertions);
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(3, 0, 1, 2), 1, out row) && row.Sold,
                    "the customer it turned away buys once a bay is free", ref assertions);

                // Price: past what the customer will pay, nothing else matters.
                tuned = ShopDemand.Settings;
                tuned.BayCount = 2;
                tuned.MaxWaitDays = 2;
                tuned.ShopPricePercentOfRetail = 200;
                tuned.MaxPricePercentOfRetail = 150;
                ShopDemand.SaveSettings(tuned);
                ShopDemand.CompleteJobs(99);
                credits = ClassifiedsMarket.Credits;
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(4, 0, 1, 1), 1, out row) &&
                       !row.Sold && row.LossReason == ShopDemand.LossPriceTooHigh &&
                       ClassifiedsMarket.Credits == credits,
                    "a price past what the customer will pay loses the sale", ref assertions);

                // Every gate cleared and the shop still does not appeal.
                tuned.ShopPricePercentOfRetail = 100;
                tuned.BuyThreshold = 100;
                ShopDemand.SaveSettings(tuned);
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(5, 0, 1, 1), 1, out row) &&
                       !row.Sold && row.LossReason == ShopDemand.LossLowInterest && row.Score < 100,
                    "a shop that clears every gate but scores too low still loses the sale", ref assertions);

                // Undercutting its own cost is a legal tuning value and an honest row.
                tuned.ShopPricePercentOfRetail = 50;
                tuned.BuyThreshold = 0;
                ShopDemand.SaveSettings(tuned);
                credits = ClassifiedsMarket.Credits;
                int stockBefore = ClassifiedsMarket.ShopStock(0);
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(6, 0, 1, 1), 1, out row) &&
                       row.Sold && row.Margin == -15,
                    "a sale below cost books the loss on the row", ref assertions);
                Assert(ClassifiedsMarket.Credits == credits &&
                       ClassifiedsMarket.ShopStock(0) == stockBefore - 1,
                    "a loss-making sale credits nothing and still takes the stock", ref assertions);

                // Nothing to evaluate is not a lost sale, and must not be logged as one.
                int logged = ShopDemand.RowCount;
                ShopDemand.Row ignored;
                Assert(!ShopDemand.TryServe(default(CustomerFlow.Customer), 1, out ignored) &&
                       ShopDemand.RowCount == logged,
                    "a customer that is not a customer is not an interaction", ref assertions);
                Assert(!ShopDemand.TryServe(new CustomerFlow.Customer(7, 0, 1, 1), 0, out ignored) &&
                       ShopDemand.RowCount == logged,
                    "a day before the first day is refused and logs nothing", ref assertions);
                Assert(!ShopDemand.TryServe(
                           new CustomerFlow.Customer(7, ClassifiedsMarket.PartCount, 1, 1), 1, out ignored) &&
                       ShopDemand.RowCount == logged,
                    "a need outside the catalog is refused and logs nothing", ref assertions);
                Assert(ShopDemand.GetRow(-1).CustomerId == 0 &&
                       ShopDemand.GetRow(logged + 10).CustomerId == 0,
                    "a row outside the log reads as nothing", ref assertions);
                Assert(ShopDemand.CopyRows().Length == logged,
                    "the log copies out whole", ref assertions);
                ShopDemand.ClearRows();
                Assert(ShopDemand.RowCount == 0,
                    "clearing the log empties it", ref assertions);

                // Reputation: how a wait, a sale and a refusal move it, and where it stops.
                FreshRun();
                tuned = ShopDemand.Settings;
                tuned.ShopPricePercentOfRetail = 90;
                tuned.BayCount = 1;
                tuned.MaxWaitDays = 3;
                ShopDemand.SaveSettings(tuned);
                ClassifiedsMarket.Restock(0, 10);
                CustomerFlow.SetTrafficPerDay(8);
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(1, 0, 1, 1), 1, out row) && row.Sold &&
                       ShopDemand.TryServe(new CustomerFlow.Customer(2, 0, 1, 1), 1, out row) && row.Sold &&
                       row.WaitDays == 1,
                    "the second sale of the day is queued behind the first", ref assertions);
                Assert(ShopDemand.ReputationFor(1) == 60 && ShopDemand.ReputationFor(2) == 55,
                    "a sale after a wait earns less goodwill than one straight off the shelf", ref assertions);

                CustomerFlow.SetReputation(1, 95);
                ShopDemand.CompleteJobs(99);
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(1, 0, 1, 2), 1, out row) && row.Sold &&
                       ShopDemand.ReputationFor(1) == 100,
                    "reputation saturates at full marks rather than running past them", ref assertions);
                CustomerFlow.SetReputation(2, 5);
                ClassifiedsMarket.ClearShopStock();
                Assert(ShopDemand.TryServe(new CustomerFlow.Customer(2, 0, 1, 2), 1, out row) && !row.Sold &&
                       ShopDemand.ReputationFor(2) == 0,
                    "reputation floors at nothing rather than going negative", ref assertions);
                Assert(!CustomerFlow.SetReputation(0, 50) && !CustomerFlow.SetReputation(1, -1) &&
                       !CustomerFlow.SetReputation(1, 101) && ShopDemand.ReputationFor(1) == 100,
                    "a reputation for nobody, or outside range, is refused and writes nothing", ref assertions);
                Assert(!CustomerFlow.HasReputation(60) &&
                       ShopDemand.ReputationFor(60) == ShopDemand.Settings.StartingReputation,
                    "a customer the shop never served reads as the starting reputation", ref assertions);

                // Reputation has to die with the customer, or a long run leaks keys.
                FreshRun();
                CustomerFlow.SetTrafficPerDay(1);
                CustomerFlow.SetReturnChancePercent(0);
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++) ClassifiedsMarket.Restock(i, 10);
                CustomerFlow.Customer[] arrivals;
                Assert(CustomerFlow.TryGenerateArrivals(1, out arrivals) && arrivals.Length == 1,
                    "a minted customer arrives for the forgetting check", ref assertions);
                int mintedId = arrivals[0].Id;
                Assert(ShopDemand.TryServe(arrivals[0], 1, out row) &&
                       CustomerFlow.HasReputation(mintedId),
                    "serving a customer records what it thinks of the shop", ref assertions);
                CustomerFlow.Reset();
                Assert(!CustomerFlow.HasReputation(mintedId),
                    "a forgotten customer loses its reputation with its visits", ref assertions);

                // A customer served badly stops coming back. That is the edge the whole
                // question rests on, and the reputation floor is what enforces it: a customer
                // under the floor leaves the clientele rather than staying in it as someone
                // who might turn up.
                //
                // The return band is pinned to a single day so the schedule is exact here. The
                // point under test is who is eligible to come back, not how the interval is
                // drawn, and a customer whose own interval happened to be six days would make
                // this read as a pass for the wrong reason.
                FreshRun();
                tuned = ShopDemand.Settings;
                tuned.MinReturnIntervalDays = 1;
                tuned.MaxReturnIntervalDays = 1;
                ShopDemand.SaveSettings(tuned);
                CustomerFlow.SetTrafficPerDay(1);
                CustomerFlow.SetReturnChancePercent(100);
                Assert(CustomerFlow.TryGenerateArrivals(1, out arrivals) && arrivals.Length == 1,
                    "one arrival opens the roster", ref assertions);
                int loyal = arrivals[0].Id;
                Assert(CustomerFlow.WillReturn(loyal) &&
                       CustomerFlow.NextVisitDayFor(loyal) == 2,
                    "a customer that joins the clientele leaves with a date to come back on",
                    ref assertions);
                CustomerFlow.SetReputation(loyal, 100);
                Assert(CustomerFlow.TryGenerateArrivals(2, out arrivals) &&
                       arrivals[0].Id == loyal && arrivals[0].IsReturning,
                    "a customer that thinks well of the shop comes back on its date",
                    ref assertions);
                CustomerFlow.SetReputation(loyal, 0);
                Assert(CustomerFlow.TryGenerateArrivals(3, out arrivals) &&
                       arrivals[0].Id != loyal && !arrivals[0].IsReturning,
                    "a customer that thinks nothing of the shop stays away and a stranger comes instead",
                    ref assertions);
                Assert(!CustomerFlow.HasReputation(loyal) && CustomerFlow.VisitsFor(loyal) == 0,
                    "a customer dropped under the floor is forgotten rather than left in the pool",
                    ref assertions);

                // A day of trade, which is what the metrics will be computed over.
                FreshRun();
                tuned = ShopDemand.Settings;
                tuned.ShopPricePercentOfRetail = 90;
                ShopDemand.SaveSettings(tuned);
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++) ClassifiedsMarket.Restock(i, 20);
                CustomerFlow.SetTrafficPerDay(4);
                CustomerFlow.SetReturnChancePercent(0);

                ShopDemand.Row[] dayRows;
                Assert(ShopDemand.TryServeToday(out dayRows) && dayRows.Length == 4,
                    "every arrival of the day is served and logged", ref assertions);
                int sales = 0, lost = 0;
                bool daysMatch = true;
                foreach (ShopDemand.Row served in dayRows)
                {
                    if (served.Sold) sales++; else lost++;
                    if (served.Day != SimulationClock.Day) daysMatch = false;
                }
                Assert(sales + lost == dayRows.Length && ShopDemand.RowCount == dayRows.Length,
                    "every visit is a sale or a lost sale, so the capture rate is computable", ref assertions);
                Assert(sales > 0,
                    "a stocked shop at a fair price captures some of its traffic", ref assertions);
                Assert(daysMatch,
                    "every row carries the in-game day it happened on", ref assertions);

                ShopDemand.Row[] refusedRows;
                Assert(!ShopDemand.TryServeToday(out refusedRows) && refusedRows.Length == 0 &&
                       ShopDemand.RowCount == dayRows.Length,
                    "the same day cannot be served twice, so a metric cannot be doubled", ref assertions);

                CustomerFlow.SetTrafficPerDay(0);
                int waiting = ShopDemand.JobsWaiting;
                Assert(waiting > 0,
                    "the day's sales leave work in the queue", ref assertions);
                Assert(SimulationClock.AdvanceDay() && ShopDemand.TryServeToday(out dayRows) &&
                       dayRows.Length == 0,
                    "a day with no traffic still runs and brings nobody", ref assertions);
                Assert(ShopDemand.JobsWaiting == Mathf.Max(0, waiting - ShopDemand.Settings.BayCount),
                    "the day's bays clear the queue by their capacity", ref assertions);

                ShopDemand.Reset();
                Assert(ShopDemand.JobsWaiting == 0 && ShopDemand.RowCount == 0,
                    "a reset empties the queue and the log", ref assertions);
                Assert(ShopDemand.Settings.ShopPricePercentOfRetail == 90,
                    "a reset leaves the tuning settings alone, as the traffic figure is left alone",
                    ref assertions);

                Debug.Log("DRIP_KINGS_DEMAND_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_DEMAND_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                ShopDemand.Reset();
                ShopDemand.ResetSettings();
                CustomerFlow.Reset();
                if (hadSettings) PlayerPrefs.SetString(SettingsKey, savedSettings);
                Restore(saved, absent);
            }
        }

        /// <summary>Puts the simulation back to a known, empty state before a block of assertions.</summary>
        private static void FreshRun()
        {
            CustomerFlow.Reset();
            ShopDemand.Reset();
            ShopDemand.ResetSettings();
            SimulationClock.Reset();
            ClassifiedsMarket.ClearShopStock();
            PlayerPrefs.DeleteKey(TrafficKey);
            PlayerPrefs.DeleteKey(ReturnChanceKey);
            PlayerPrefs.SetInt(CreditsKey, 0);

            // A reset only forgets customers the roster knows about, so the ids these
            // assertions build by hand are cleared here. Without this a reputation left on the
            // real save would shift a pinned score and fail a run for the wrong reason.
            for (int id = CustomerFlow.FirstCustomerId; id <= TestIdCeiling; id++)
            {
                PlayerPrefs.DeleteKey(Prefix + "Customer." + id + ".Visits");
                PlayerPrefs.DeleteKey(Prefix + "Customer." + id + ".FirstSeen");
                PlayerPrefs.DeleteKey(Prefix + "Customer." + id + ".Reputation");
            }
            PlayerPrefs.Save();
        }

        private static void Snapshot(Dictionary<string, int> saved, List<string> absent)
        {
            foreach (string key in ScalarKeys) Capture(key, saved, absent);
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                Capture(StockPrefix + i, saved, absent);
            for (int id = CustomerFlow.FirstCustomerId; id <= TestIdCeiling; id++)
                CaptureCustomer(id, saved, absent);
            for (int slot = 0; slot < CustomerFlow.MaxRosterSize; slot++)
            {
                string slotKey = Prefix + "Roster." + slot;
                Capture(slotKey, saved, absent);
                int id = PlayerPrefs.GetInt(slotKey, 0);
                if (id > TestIdCeiling) CaptureCustomer(id, saved, absent);
            }
        }

        private static void CaptureCustomer(int id, Dictionary<string, int> saved, List<string> absent)
        {
            Capture(Prefix + "Customer." + id + ".Visits", saved, absent);
            Capture(Prefix + "Customer." + id + ".FirstSeen", saved, absent);
            Capture(Prefix + "Customer." + id + ".Reputation", saved, absent);
            Capture(Prefix + "Customer." + id + ".NextVisit", saved, absent);
        }

        private static void Capture(string key, Dictionary<string, int> saved, List<string> absent)
        {
            if (saved.ContainsKey(key) || absent.Contains(key)) return;
            if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetInt(key, 0);
            else absent.Add(key);
        }

        private static void Restore(Dictionary<string, int> saved, List<string> absent)
        {
            foreach (KeyValuePair<string, int> pair in saved)
                PlayerPrefs.SetInt(pair.Key, pair.Value);
            foreach (string key in absent)
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
