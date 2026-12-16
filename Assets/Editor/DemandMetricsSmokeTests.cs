#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Exercises the CSV writer and the four metrics.
    ///
    /// Most of this runs on hand-built rows rather than on a simulated run, on purpose: a
    /// metric checked only against whatever the simulation happened to produce is a metric
    /// pinned to today's tuning numbers, and item 7 is about to move all of them. Rows built
    /// by hand pin the arithmetic instead — a payback day, a window boundary, a rounding
    /// direction — so a tuning sweep that changes every figure in the log cannot change what
    /// these assertions mean. One block at the end does run the live simulation, to check the
    /// log and the file agree about how many rows there were.
    ///
    /// Files are written to a temporary directory, never to the real save folder, and the
    /// directory is removed afterwards. The save keys this touches are snapshotted and
    /// restored, as the other suites do, so a repeat run stays hermetic.
    /// </summary>
    public static class DemandMetricsSmokeTests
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

        [MenuItem("Drip Kings/MVP/Run Demand Metrics Tests")]
        public static void Run()
        {
            var saved = new Dictionary<string, int>();
            var absent = new List<string>();
            bool hadSettings = PlayerPrefs.HasKey(SettingsKey);
            string savedSettings = PlayerPrefs.GetString(SettingsKey, string.Empty);
            Snapshot(saved, absent);

            string scratch = Path.Combine(Path.GetTempPath(),
                "DripKingsDemandCsvTests-" + Guid.NewGuid().ToString("N"));
            int assertions = 0;
            try
            {
                FreshRun();
                CsvShape(ref assertions);
                CsvFiles(scratch, ref assertions);
                MetricArithmetic(ref assertions);
                LiveRun(scratch, ref assertions);

                Debug.Log("DRIP_KINGS_METRICS_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_METRICS_FAIL: " + exception);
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
                RemoveScratch(scratch);
            }
        }

        /// <summary>The schema, the spec's own sample rows, and the escaping behind them.</summary>
        private static void CsvShape(ref int assertions)
        {
            Assert(DemandCsv.Header ==
                   "day,customer_id,event,part,qty,price,cost,margin,wait_days,loss_reason",
                "the header is the spec's schema, column for column", ref assertions);

            ShopDemand.Row sale = Row(14, 831, ShopDemand.EventSale, 0, "Street Intake",
                54, 45, 0, string.Empty);
            Assert(DemandCsv.FormatRow(sale) == "14,c_0831,sale,Street Intake,1,54,45,9,0,",
                "a sale writes the spec's sample row exactly", ref assertions);

            ShopDemand.Row lost = Row(14, 902, ShopDemand.EventLostSale, 1, "Sport Brake Kit",
                0, 0, 0, ShopDemand.LossNoStock);
            Assert(DemandCsv.FormatRow(lost) ==
                   "14,c_0902,lost_sale,Sport Brake Kit,1,,,,0,no_stock",
                "a lost sale leaves the money columns blank, as the spec's sample does",
                ref assertions);

            ShopDemand.Row install = Row(15, 831, "install", 0, "Street Intake",
                20, 0, 1, string.Empty);
            Assert(DemandCsv.FormatRow(install) == "15,c_0831,install,Street Intake,1,20,0,20,1,",
                "an event that is neither keeps its money columns", ref assertions);

            ShopDemand.Row undercut = Row(20, 5, ShopDemand.EventSale, 0, "Street Intake",
                40, 45, 0, string.Empty);
            Assert(DemandCsv.FormatRow(undercut).Contains(",-5,"),
                "a sale below cost writes a negative margin rather than a zero", ref assertions);

            ShopDemand.Row commaName = Row(1, 7, ShopDemand.EventSale, 0, "Intake, Street",
                54, 45, 0, string.Empty);
            string commaLine = DemandCsv.FormatRow(commaName);
            Assert(commaLine.Contains("\"Intake, Street\"") && CountCommas(commaLine) == 9,
                "a part name with a comma is quoted and shifts no columns", ref assertions);

            ShopDemand.Row quoteName = Row(1, 8, ShopDemand.EventSale, 0, "The \"Beast\" Kit",
                54, 45, 0, string.Empty);
            Assert(DemandCsv.FormatRow(quoteName).Contains("\"The \"\"Beast\"\" Kit\""),
                "a quote in a part name is doubled, not dropped", ref assertions);

            string built = DemandCsv.Build(new[] { sale, lost });
            Assert(built.StartsWith(DemandCsv.Header + "\n") && built.EndsWith("\n"),
                "a built file leads with the header and terminates its last row", ref assertions);
            Assert(DataLines(built) == 2,
                "a built file holds one data line per row", ref assertions);
            Assert(DemandCsv.Build(new[] { sale }, false) == DemandCsv.FormatRow(sale) + "\n",
                "a headerless build is the rows alone", ref assertions);
            Assert(DemandCsv.Build(new ShopDemand.Row[0]) == DemandCsv.Header + "\n",
                "an empty log still writes a readable header", ref assertions);
            Assert(DemandCsv.Build(null) == DemandCsv.Header + "\n",
                "a null row array is the same as an empty one", ref assertions);
        }

        /// <summary>Writing, appending, replacing and deleting, in a scratch directory.</summary>
        private static void CsvFiles(string scratch, ref int assertions)
        {
            Assert(DemandCsv.DefaultPath.StartsWith(Application.persistentDataPath) &&
                   DemandCsv.DefaultPath.EndsWith(DemandCsv.FileName),
                "the default path is the file name inside the save folder", ref assertions);

            string path = Path.Combine(scratch, "written.csv");
            ShopDemand.Row[] first =
            {
                Row(1, 1, ShopDemand.EventSale, 0, "Street Intake", 54, 45, 0, string.Empty),
                Row(1, 2, ShopDemand.EventLostSale, 0, "Street Intake", 0, 0, 0,
                    ShopDemand.LossNoStock)
            };
            ShopDemand.Row[] second =
            {
                Row(2, 3, ShopDemand.EventSale, 1, "Sport Brake Kit", 76, 64, 1, string.Empty)
            };

            Assert(DemandCsv.TryWrite(first, path) && File.Exists(path),
                "a write creates the file, directory and all", ref assertions);
            Assert(File.ReadAllText(path) == DemandCsv.Build(first),
                "the file on disk is what the builder produced", ref assertions);

            Assert(DemandCsv.TryWrite(first, path) && DataLines(File.ReadAllText(path)) == 2,
                "a second write replaces the file rather than doubling it", ref assertions);

            string appendPath = Path.Combine(scratch, "appended.csv");
            Assert(DemandCsv.TryAppend(first, appendPath) &&
                   File.ReadAllText(appendPath).StartsWith(DemandCsv.Header),
                "an append to a missing file writes the header first", ref assertions);
            Assert(DemandCsv.TryAppend(second, appendPath),
                "a second append succeeds", ref assertions);
            string appended = File.ReadAllText(appendPath);
            Assert(HeaderCount(appended) == 1 && DataLines(appended) == 3,
                "the header is written once and both batches are kept", ref assertions);

            Assert(!DemandCsv.TryWrite(first, string.Empty) && !DemandCsv.TryAppend(first, null),
                "a write with no path is refused rather than guessed at", ref assertions);

            Assert(DemandCsv.TryDelete(path) && !File.Exists(path),
                "a delete removes the file", ref assertions);
            Assert(DemandCsv.TryDelete(path),
                "deleting a file that is already gone is success, not a failure", ref assertions);
        }

        /// <summary>
        /// The four metrics, on rows built by hand so the arithmetic is pinned rather than the
        /// tuning. Each block is one of the spec's definitions and one boundary around it.
        /// </summary>
        private static void MetricArithmetic(ref int assertions)
        {
            DemandMetrics.Summary empty = DemandMetrics.Compute(new ShopDemand.Row[0]);
            Assert(empty.RowCount == 0 && !empty.PaidBack && empty.DaysCovered == 0 &&
                   empty.PaybackDays == DemandMetrics.Undefined &&
                   empty.CaptureRatePercent == DemandMetrics.Undefined &&
                   empty.RepeatVisitRatePercent == DemandMetrics.Undefined &&
                   empty.MeanRevenuePerDay == 0,
                "an empty log answers 'no answer', not zero", ref assertions);
            Assert(DemandMetrics.Compute(null).RowCount == 0,
                "a null log reads as an empty one", ref assertions);
            Assert(empty.PaybackTarget == ClassifiedsMarket.MechanicShopPrice,
                "payback is measured against the shop's own price, not a literal 500",
                ref assertions);

            // Metric three: capture rate.
            ShopDemand.Row[] mixed = { Sale(1, 1, 10), Sale(1, 2, 10), Sale(2, 3, 10), Lost(2, 4) };
            Assert(DemandMetrics.CaptureRatePercent(mixed) == 75,
                "capture rate is sales over sales plus lost sales", ref assertions);
            Assert(DemandMetrics.Compute(mixed).CaptureRatePercent == 75,
                "the summary and the function agree on the capture rate", ref assertions);
            ShopDemand.Row[] withInstall =
            {
                Sale(1, 1, 10), Sale(1, 2, 10), Sale(2, 3, 10), Lost(2, 4),
                Row(2, 3, "install", 0, "Street Intake", 20, 0, 0, string.Empty)
            };
            Assert(DemandMetrics.CaptureRatePercent(withInstall) == 75,
                "an install row is neither captured traffic nor lost traffic", ref assertions);
            Assert(DemandMetrics.CaptureRatePercent(
                       new[] { Row(1, 1, "install", 0, "Street Intake", 20, 0, 0, string.Empty) }) ==
                   DemandMetrics.Undefined,
                "a log with nothing decided has no capture rate to report", ref assertions);
            Assert(DemandMetrics.CaptureRatePercent(new[] { Lost(1, 1) }) == 0,
                "a shop that captured nothing scores zero, which is an answer", ref assertions);

            // Metric one: payback days.
            ShopDemand.Row[] fiveDays =
            {
                Sale(1, 1, 100), Sale(2, 2, 100), Sale(3, 3, 100), Sale(4, 4, 100), Sale(5, 5, 100)
            };
            Assert(DemandMetrics.PaybackDays(fiveDays, 500) == 5,
                "payback is the day cumulative margin first reaches the target", ref assertions);
            Assert(DemandMetrics.PaybackDays(fiveDays, 400) == 4,
                "a lower target pays back sooner", ref assertions);
            Assert(DemandMetrics.PaybackDays(fiveDays, 501) == DemandMetrics.Undefined,
                "a target the run never reaches is reported as unreached, not as the last day",
                ref assertions);
            Assert(DemandMetrics.PaybackDays(fiveDays) == 5,
                "the default target is the shop's purchase price", ref assertions);

            ShopDemand.Row[] shifted =
            {
                Sale(11, 1, 100), Sale(12, 2, 100), Sale(13, 3, 100), Sale(14, 4, 100),
                Sale(15, 5, 100)
            };
            Assert(DemandMetrics.PaybackDays(shifted, 500) == 5,
                "payback counts days of run, not the reading on the clock", ref assertions);

            ShopDemand.Row[] walkingBack = { Sale(1, 1, 300), Loss(2, 2, 100), Sale(3, 3, 300) };
            Assert(DemandMetrics.PaybackDays(walkingBack, 500) == 3,
                "a day of selling below cost pushes payback out rather than being ignored",
                ref assertions);

            // Metric two: repeat-visit rate.
            ShopDemand.Row[] window =
            {
                Sale(10, 1, 10), Sale(12, 1, 10), Sale(11, 2, 10), Sale(13, 2, 10),
                Sale(14, 3, 10), Sale(9, 4, 10)
            };
            Assert(DemandMetrics.RepeatVisitRatePercent(window, 14) == 50,
                "repeat-visit rate is the share of the window's customers who came twice",
                ref assertions);
            Assert(DemandMetrics.Compute(window).RepeatVisitRatePercent == 50,
                "the summary measures the window ending on the log's last day", ref assertions);

            ShopDemand.Row[] twiceOneDay = { Sale(14, 5, 10), Lost(14, 5), Sale(14, 3, 10) };
            Assert(DemandMetrics.RepeatVisitRatePercent(twiceOneDay, 14) == 0,
                "two rows on one day are one visit, not a repeat visit", ref assertions);

            ShopDemand.Row[] straddling =
            {
                Sale(1, 6, 10), Sale(30, 6, 10), Sale(20, 7, 10), Sale(25, 7, 10)
            };
            Assert(DemandMetrics.RepeatVisitRatePercent(straddling, 30) == 50,
                "a visit older than the window does not make a customer a repeat one",
                ref assertions);
            Assert(DemandMetrics.RepeatVisitRatePercent(straddling, 30, 30) == 100,
                "the same log over the whole run reads differently, which is why the window is rolling",
                ref assertions);
            Assert(DemandMetrics.RepeatVisitRatePercent(new[] { Sale(1, 1, 10) }, 100) ==
                   DemandMetrics.Undefined,
                "a window with nobody in it has no rate, as distinct from a rate of zero",
                ref assertions);
            Assert(DemandMetrics.RepeatVisitRatePercent(window, 14, 0) == DemandMetrics.Undefined,
                "a window shorter than a day is refused", ref assertions);

            // Metric four: revenue per day.
            ShopDemand.Row[] scattered = { Sale(3, 1, 10), Sale(1, 2, 20), Sale(3, 3, 5), Sale(5, 4, 1) };
            DemandMetrics.DayRevenue[] line = DemandMetrics.RevenueByDay(scattered);
            Assert(line.Length == 3 && line[0].Day == 1 && line[1].Day == 3 && line[2].Day == 5,
                "the revenue line holds one point per day with rows, oldest first, gaps left out",
                ref assertions);
            Assert(line[1].Margin == 15 && line[1].Rows == 2,
                "a point sums its own day's margin and counts its rows", ref assertions);
            Assert(DemandMetrics.RevenueOnDay(scattered, 3) == 15 &&
                   DemandMetrics.RevenueOnDay(scattered, 4) == 0,
                "a day with no rows earned nothing", ref assertions);

            DemandMetrics.Summary span = DemandMetrics.Compute(scattered);
            Assert(span.FirstDay == 1 && span.LastDay == 5 && span.DaysCovered == 5,
                "the span runs from the first logged day to the last, inclusive", ref assertions);
            Assert(span.TotalMargin == 36 && span.MeanRevenuePerDay == 7,
                "revenue per day averages over the span, including the days that earned nothing",
                ref assertions);

            ShopDemand.Row[] losing = { Loss(1, 1, 10), Sale(4, 2, 0) };
            Assert(DemandMetrics.Compute(losing).MeanRevenuePerDay == -3,
                "a losing run rounds away from zero rather than toward profit", ref assertions);

            ShopDemand.Row[] counted =
            {
                Sale(1, 1, 10), Lost(1, 2),
                Row(1, 1, "install", 0, "Street Intake", 20, 0, 0, string.Empty)
            };
            DemandMetrics.Summary tally = DemandMetrics.Compute(counted);
            Assert(tally.SaleCount == 1 && tally.LostSaleCount == 1 && tally.OtherCount == 1 &&
                   tally.RowCount == 3 && tally.TotalMargin == 30,
                "the summary counts each kind of row and sums every margin", ref assertions);
        }

        /// <summary>
        /// One pass of the real simulation, to check the log, the metrics and the file agree
        /// about how many rows there were — and that writing the file does not empty the log.
        /// </summary>
        private static void LiveRun(string scratch, ref int assertions)
        {
            FreshRun();
            for (int part = 0; part < ClassifiedsMarket.PartCount; part++)
                ClassifiedsMarket.Restock(part, 50);
            CustomerFlow.SetTrafficPerDay(4);

            ShopDemand.Row[] dayRows;
            Assert(ShopDemand.TryServeToday(out dayRows) && dayRows.Length > 0,
                "the run's first day brings customers and writes rows", ref assertions);
            for (int step = 0; step < 5; step++)
            {
                SimulationClock.AdvanceDay();
                ShopDemand.TryServeToday(out dayRows);
            }

            ShopDemand.Row[] log = ShopDemand.CopyRows();
            Assert(log.Length == ShopDemand.RowCount && log.Length > 0,
                "a simulated run leaves rows to measure", ref assertions);

            DemandMetrics.Summary summary = DemandMetrics.Compute(log);
            Assert(summary.RowCount == log.Length &&
                   summary.FirstDay == SimulationClock.FirstDay &&
                   summary.LastDay <= SimulationClock.Day,
                "the summary covers the days the run actually logged", ref assertions);
            Assert(summary.CaptureRatePercent >= 0 && summary.CaptureRatePercent <= 100,
                "a real run reports a capture rate, whatever the tuning", ref assertions);

            string path = Path.Combine(scratch, "live.csv");
            Assert(DemandCsv.TryWrite(log, path),
                "the run's log writes out to a file", ref assertions);
            Assert(DataLines(File.ReadAllText(path)) == log.Length,
                "the file holds one data line per logged row", ref assertions);
            Assert(ShopDemand.RowCount == log.Length,
                "writing the CSV leaves the log the metrics are computed from intact",
                ref assertions);
        }

        private static ShopDemand.Row Row(int day, int customerId, string eventName, int partIndex,
            string partName, int price, int cost, int waitDays, string lossReason) =>
            new ShopDemand.Row(day, customerId,
                "c_" + customerId.ToString("0000", CultureInfo.InvariantCulture), eventName,
                partIndex, partName, 1, price, cost, waitDays, lossReason, 0);

        private static ShopDemand.Row Sale(int day, int customerId, int margin) =>
            Row(day, customerId, ShopDemand.EventSale, 0, "Street Intake",
                margin, 0, 0, string.Empty);

        /// <summary>A sale below cost: the margin comes out negative, as the row computes it.</summary>
        private static ShopDemand.Row Loss(int day, int customerId, int amount) =>
            Row(day, customerId, ShopDemand.EventSale, 0, "Street Intake",
                0, amount, 0, string.Empty);

        private static ShopDemand.Row Lost(int day, int customerId) =>
            Row(day, customerId, ShopDemand.EventLostSale, 0, "Street Intake",
                0, 0, 0, ShopDemand.LossNoStock);

        private static int CountCommas(string line)
        {
            int count = 0;
            bool quoted = false;
            foreach (char character in line)
            {
                if (character == '"') quoted = !quoted;
                else if (character == ',' && !quoted) count++;
            }
            return count;
        }

        private static int DataLines(string text)
        {
            int count = 0;
            foreach (string line in text.Split('\n'))
                if (line.Length > 0 && line != DemandCsv.Header) count++;
            return count;
        }

        private static int HeaderCount(string text)
        {
            int count = 0;
            foreach (string line in text.Split('\n'))
                if (line == DemandCsv.Header) count++;
            return count;
        }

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

        private static void RemoveScratch(string scratch)
        {
            try
            {
                if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Demand metrics tests left " + scratch + ": " + exception.Message);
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
