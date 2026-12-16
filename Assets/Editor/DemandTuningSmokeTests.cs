#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Exercises the tuning harness: plan validation, the four criteria, the report shape,
    /// determinism, and that a run leaves the save as it found it.
    ///
    /// What this suite does not do is pin the answer the sweep gives. Whatever the sweep finds
    /// about the four criteria belongs in the log and the spec's run log, not in an assertion:
    /// an assertion on it would fail the gate on the day somebody changes the model, which is
    /// exactly backwards, and the rule has already earned its keep — the first sweep's finding
    /// was that repeat visits decayed under every configuration tried, and a run since has
    /// replaced the draw that was causing it. So the criteria are checked against results
    /// built by hand, at their boundaries, and the live runs are kept short and checked for
    /// shape and repeatability rather than for particular numbers.
    ///
    /// The runs here are deliberately tiny, because the gate runs this suite on every
    /// unattended run and has to stay quick. They are no longer tiny out of necessity: a run
    /// used to write every verb through <c>PlayerPrefs</c>, which on Windows is the registry,
    /// and a full 180-day sweep took minutes for that reason alone. A run now happens on an
    /// in-memory store, and the full sweep belongs to <see cref="DemandTuningReport"/>.
    ///
    /// The save keys this suite touches are snapshotted and restored, as the other suites do.
    /// That is about this suite's own setup rather than about the harness now: the runs it
    /// starts cannot reach the save, but the lines that stage a save state before them write
    /// PlayerPrefs directly.
    /// </summary>
    public static class DemandTuningSmokeTests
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

        [MenuItem("Drip Kings/MVP/Run Demand Tuning Tests")]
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
                PlanValidation(ref assertions);
                Criteria(ref assertions);
                ReportShape(ref assertions);
                SweepPlans(ref assertions);
                LiveRuns(ref assertions);
                SaveIsUntouched(ref assertions);

                Debug.Log("DRIP_KINGS_TUNING_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_TUNING_FAIL: " + exception);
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
                else PlayerPrefs.DeleteKey(SettingsKey);
                Restore(saved, absent);
            }
        }

        /// <summary>A plan is refused rather than clamped, as the rest of the simulation's verbs are.</summary>
        private static void PlanValidation(ref int assertions)
        {
            Assert(new DemandTuning.RunPlan().IsValid,
                "the default plan is runnable as it stands", ref assertions);

            DemandTuning.RunPlan plan = Plan(1, 1);
            Assert(plan.IsValid, "a one-day run of a one-arrival site is valid", ref assertions);

            plan = Plan(0, 4);
            Assert(!plan.IsValid, "a run of no days is refused", ref assertions);

            plan = Plan(DemandTuning.MaxDays + 1, 4);
            Assert(!plan.IsValid, "a run past the day cap is refused", ref assertions);

            plan = Plan(5, CustomerFlow.MaxTrafficPerDay + 1);
            Assert(!plan.IsValid, "traffic past the cap is refused", ref assertions);

            plan = Plan(5, 0);
            Assert(plan.IsValid, "a site nobody visits is a valid run, not a refusal", ref assertions);

            plan = Plan(5, 4);
            plan.ReturnChancePercent = 101;
            Assert(!plan.IsValid, "a return share over 100 is refused", ref assertions);

            plan = Plan(5, 4);
            plan.StockTargetPerPart = ClassifiedsMarket.MaxShopStockPerListing + 1;
            Assert(!plan.IsValid, "a shelf target past the listing cap is refused", ref assertions);

            plan = Plan(5, 4);
            plan.Settings = null;
            Assert(!plan.IsValid, "a plan with no settings is refused", ref assertions);

            plan = Plan(5, 4);
            plan.Settings.BayCount = 0;
            Assert(!plan.IsValid, "a plan carrying invalid settings is refused", ref assertions);

            plan = Plan(5, 4);
            plan.Settings.MinReturnIntervalDays = 0;
            Assert(!plan.IsValid,
                "a return interval of no days is refused, since it would make a regular arrive forever",
                ref assertions);

            plan = Plan(5, 4);
            plan.Settings.MaxReturnIntervalDays = plan.Settings.MinReturnIntervalDays - 1;
            Assert(!plan.IsValid,
                "a return band whose longest is shorter than its shortest is refused", ref assertions);

            plan = Plan(5, 4);
            plan.Settings.LoyaltyReputationFloor = 101;
            Assert(!plan.IsValid, "a loyalty floor outside 0 to 100 is refused", ref assertions);

            plan = Plan(5, 4);
            plan.Settings.PriceWeight = 11;
            DemandTuning.RunPlan copy = plan.Copy();
            copy.Settings.PriceWeight = 99;
            Assert(plan.Settings.PriceWeight == 11,
                "copying a plan detaches its settings, so a sweep cannot alter its own plans",
                ref assertions);

            DemandTuning.RunResult refused = DemandTuning.Run(null);
            Assert(!refused.Ran && !refused.Passed && refused.Failures == "not_run",
                "a null plan reports not_run rather than a failing run", ref assertions);

            DemandTuning.RunPlan bad = Plan(0, 4);
            bad.Label = "bad plan";
            refused = DemandTuning.Run(bad);
            Assert(!refused.Ran && refused.Label == "bad plan",
                "a refused plan comes back labelled, so a sweep line is still readable",
                ref assertions);
        }

        /// <summary>
        /// The four criteria at their boundaries, on results built by hand. Built rather than
        /// simulated on purpose: a boundary checked against a live run is a boundary pinned to
        /// today's tuning numbers.
        /// </summary>
        private static void Criteria(ref int assertions)
        {
            Assert(Result(DemandTuning.PaybackDayLimit, 100, 50, 50, 100, 100).PaybackHolds,
                "payback on the last allowed day holds", ref assertions);
            Assert(!Result(DemandTuning.PaybackDayLimit + 1, 100, 50, 50, 100, 100).PaybackHolds,
                "payback one day past the limit fails", ref assertions);
            Assert(!Result(DemandMetrics.Undefined, 100, 50, 50, 100, 100).PaybackHolds,
                "payback that never happened fails rather than reading as day zero", ref assertions);

            Assert(Result(10, DemandTuning.CaptureRateFloorPercent, 50, 50, 100, 100).CaptureHolds,
                "a capture rate exactly at the floor holds", ref assertions);
            Assert(!Result(10, DemandTuning.CaptureRateFloorPercent - 1, 50, 50, 100, 100).CaptureHolds,
                "a capture rate one point under the floor fails", ref assertions);
            Assert(!Result(10, DemandMetrics.Undefined, 50, 50, 100, 100).CaptureHolds,
                "a run that decided nothing has no capture rate and fails", ref assertions);

            Assert(Result(10, 100, 30, 30, 100, 100).RepeatVisitsHold,
                "a flat repeat-visit rate holds", ref assertions);
            Assert(Result(10, 100, 30, 35, 100, 100).RepeatVisitsHold,
                "a rising repeat-visit rate holds", ref assertions);
            Assert(Result(10, 100, 30,
                    30 - DemandTuning.RepeatVisitDecayTolerancePercent, 100, 100).RepeatVisitsHold,
                "a repeat-visit rate at the edge of tolerance holds", ref assertions);
            Assert(!Result(10, 100, 30,
                    29 - DemandTuning.RepeatVisitDecayTolerancePercent, 100, 100).RepeatVisitsHold,
                "a repeat-visit rate one point past tolerance reads as decay", ref assertions);
            Assert(!Result(10, 100, 30, 0, 100, 100).RepeatVisitsHold,
                "a repeat-visit rate that reached zero fails whatever it started at", ref assertions);
            Assert(!Result(10, 100, DemandMetrics.Undefined,
                    DemandMetrics.Undefined, 100, 100).RepeatVisitsHold,
                "a run too short to hold a window reports no trend and fails", ref assertions);

            Assert(Result(10, 100, 30, 30, 100, 100).RevenueHolds,
                "flat revenue per day holds", ref assertions);
            Assert(Result(10, 100, 30, 30, 100, 90).RevenueHolds,
                "revenue per day a tenth down is inside tolerance", ref assertions);
            Assert(!Result(10, 100, 30, 30, 100, 89).RevenueHolds,
                "revenue per day past a tenth down reads as falling", ref assertions);
            Assert(Result(10, 100, 30, 30, 4, 3).RevenueHolds,
                "a shop earning a handful a day is not failed by a rounding step", ref assertions);

            Assert(Result(10, 100, 30, 30, 100, 100).Passed,
                "a run meeting all four criteria passes", ref assertions);
            Assert(Result(10, 100, 30, 30, 100, 100).Failures.Length == 0,
                "a passing run names no failures", ref assertions);
            DemandTuning.RunResult failing = Result(DemandMetrics.Undefined, 10, 30, 0, 100, 50);
            Assert(!failing.Passed && failing.Failures.Contains("payback") &&
                   failing.Failures.Contains("repeat_visits") &&
                   failing.Failures.Contains("capture_rate") &&
                   failing.Failures.Contains("revenue_per_day"),
                "a run failing all four names all four", ref assertions);
        }

        /// <summary>The report is a table a spreadsheet can open without losing a column.</summary>
        private static void ReportShape(ref int assertions)
        {
            int headerCommas = CountCommas(DemandTuning.ReportHeader);
            Assert(headerCommas == 14,
                "the report header carries fifteen columns", ref assertions);
            Assert(DemandTuning.ReportHeader.Contains("clientele"),
                "the report names the clientele a run ended with", ref assertions);

            DemandTuning.RunResult passing = Result(10, 100, 30, 30, 100, 100);
            Assert(CountCommas(DemandTuning.FormatRunLine(passing)) == headerCommas,
                "a passing line has as many columns as the header", ref assertions);
            Assert(DemandTuning.FormatRunLine(passing).EndsWith(",pass,"),
                "a passing line ends in its verdict and an empty failure column", ref assertions);

            DemandTuning.RunResult failing = Result(DemandMetrics.Undefined, 10, 30, 0, 100, 50);
            Assert(CountCommas(DemandTuning.FormatRunLine(failing)) == headerCommas,
                "a failing line keeps its columns though its failure list has spaces in it",
                ref assertions);

            DemandTuning.RunResult awkward = Result(10, 100, 30, 30, 100, 100, "bays: 6, patience: 7");
            string line = DemandTuning.FormatRunLine(awkward);
            Assert(line.StartsWith("\"bays: 6, patience: 7\""),
                "a label with a comma in it is quoted rather than shifting every column",
                ref assertions);
            Assert(CountCommas(line) == headerCommas,
                "a quoted label does not add a column", ref assertions);

            var results = new[] { passing, failing };
            string report = DemandTuning.FormatReport(results);
            Assert(DataLines(report) == results.Length,
                "the report holds one line per run under the header", ref assertions);
            Assert(report.StartsWith(DemandTuning.ReportHeader),
                "the report leads with the header", ref assertions);
            Assert(DemandTuning.PassCount(results) == 1,
                "the pass count counts the runs that met every criterion", ref assertions);
            Assert(DemandTuning.PassCount(null) == 0,
                "no results is no passes rather than a throw", ref assertions);
            Assert(DemandTuning.FormatReport(null) == DemandTuning.ReportHeader + DemandTuning.NewLine,
                "an empty report is still a readable table", ref assertions);
        }

        /// <summary>
        /// The sweep varies the structural gates and not only the weights. This is the one
        /// assertion here that is about the finding rather than the machinery: a customer
        /// refused by a gate never reaches the weighted score, so a sweep that moved only
        /// weights would report that nothing helps without ever touching what was deciding.
        /// </summary>
        private static void SweepPlans(ref int assertions)
        {
            DemandTuning.RunPlan[] plans = DemandTuning.DefaultSweep();
            Assert(plans.Length >= 10, "the sweep runs a useful number of plans", ref assertions);

            var labels = new HashSet<string>();
            bool movesBays = false;
            bool movesTraffic = false;
            bool movesPrice = false;
            bool movesWeights = false;
            bool movesPatience = false;
            bool movesReturnInterval = false;
            bool movesLoyaltyFloor = false;
            var defaults = new DemandSettings();
            foreach (DemandTuning.RunPlan plan in plans)
            {
                Assert(plan.IsValid, "sweep plan '" + plan.Label + "' is runnable", ref assertions);
                Assert(labels.Add(plan.Label),
                    "sweep plan labels are unique, so a report line names one run", ref assertions);
                Assert(plan.Days == DemandTuning.DefaultDays,
                    "sweep plan '" + plan.Label + "' runs the default span", ref assertions);

                if (plan.Settings.BayCount != defaults.BayCount) movesBays = true;
                if (plan.TrafficPerDay != CustomerFlow.DefaultTrafficPerDay) movesTraffic = true;
                if (plan.Settings.ShopPricePercentOfRetail != defaults.ShopPricePercentOfRetail)
                    movesPrice = true;
                if (plan.Settings.MaxWaitDays != defaults.MaxWaitDays) movesPatience = true;
                if (plan.Settings.PriceWeight != defaults.PriceWeight ||
                    plan.Settings.ReputationWeight != defaults.ReputationWeight) movesWeights = true;
                if (plan.Settings.MinReturnIntervalDays != defaults.MinReturnIntervalDays ||
                    plan.Settings.MaxReturnIntervalDays != defaults.MaxReturnIntervalDays)
                    movesReturnInterval = true;
                if (plan.Settings.LoyaltyReputationFloor != defaults.LoyaltyReputationFloor)
                    movesLoyaltyFloor = true;
            }

            Assert(movesWeights, "the sweep varies the weights", ref assertions);
            Assert(movesBays, "the sweep varies bay count, which is a gate and not a weight",
                ref assertions);
            Assert(movesPatience, "the sweep varies how long a customer will wait", ref assertions);
            Assert(movesTraffic, "the sweep varies the site's traffic", ref assertions);
            Assert(movesPrice, "the sweep varies the shop's price share", ref assertions);
            Assert(movesReturnInterval,
                "the sweep varies how often a regular comes back, which is what bounds the clientele",
                ref assertions);
            Assert(movesLoyaltyFloor,
                "the sweep varies how far a customer's reputation may fall before it leaves",
                ref assertions);

            DemandTuning.RunPlan[] quick = DemandTuning.DefaultSweep(20);
            Assert(quick.Length == plans.Length && quick[0].Days == 20,
                "the same sweep can be run over a shorter span", ref assertions);

            Assert(DemandTuning.Sweep(null).Length == 0,
                "no plans is no results rather than a throw", ref assertions);
            Assert(DemandTuning.Sweep(new DemandTuning.RunPlan[0]).Length == 0,
                "an empty sweep returns an empty report", ref assertions);
        }

        /// <summary>
        /// Short live runs: the shape of what comes back, and that the same plan twice gives
        /// the same run. Determinism is the property the whole tuning pass rests on — two
        /// sweeps that disagree about the same numbers cannot be compared, and a conclusion
        /// drawn from one of them is worth nothing.
        /// </summary>
        private static void LiveRuns(ref int assertions)
        {
            DemandTuning.RunPlan plan = Plan(6, 2);
            DemandTuning.RunResult result = DemandTuning.Run(plan);
            Assert(result.Ran && result.Days == 6,
                "a six-day run reports six days", ref assertions);
            Assert(result.Summary.RowCount == 12,
                "every arrival writes a row, bought or not", ref assertions);
            Assert(result.Summary.FirstDay == SimulationClock.FirstDay &&
                   result.Summary.LastDay == 6,
                "a run starts on day one and ends on its last day", ref assertions);
            Assert(result.RepeatVisitSamples.Length == 6,
                "the trailing rate is sampled once a day", ref assertions);
            Assert(result.EarlyRepeatVisitPercent == DemandMetrics.Undefined &&
                   result.LateRepeatVisitPercent == DemandMetrics.Undefined,
                "a run shorter than the 14-day window reports no repeat-visit trend",
                ref assertions);
            Assert(!result.Passed && result.Failures.Contains("repeat_visits"),
                "a run with no trend to read cannot pass on repeat visits", ref assertions);

            DemandTuning.RunResult again = DemandTuning.Run(Plan(6, 2));
            Assert(again.Summary.RowCount == result.Summary.RowCount &&
                   again.Summary.SaleCount == result.Summary.SaleCount &&
                   again.Summary.LostSaleCount == result.Summary.LostSaleCount &&
                   again.Summary.TotalMargin == result.Summary.TotalMargin &&
                   again.Summary.CaptureRatePercent == result.Summary.CaptureRatePercent,
                "the same plan run twice produces the same metrics", ref assertions);
            Assert(SameSamples(result.RepeatVisitSamples, again.RepeatVisitSamples),
                "the same plan run twice produces the same trailing rate, day for day",
                ref assertions);
            Assert(again.ActiveClienteleCount == result.ActiveClienteleCount,
                "the same plan run twice ends with the same clientele", ref assertions);

            DemandTuning.RunPlan empty = Plan(5, 0);
            DemandTuning.RunResult nobody = DemandTuning.Run(empty);
            Assert(nobody.Ran && nobody.Summary.RowCount == 0,
                "a site nobody visits runs and logs nothing", ref assertions);
            Assert(nobody.Summary.CaptureRatePercent == DemandMetrics.Undefined,
                "a run that decided nothing reports no capture rate rather than zero",
                ref assertions);
            Assert(nobody.EarlyRevenuePerDay == 0 && nobody.LateRevenuePerDay == 0 &&
                   !nobody.Passed,
                "an empty run earns nothing and passes nothing", ref assertions);
            Assert(nobody.ActiveClienteleCount == 0,
                "a site nobody visits ends with no clientele", ref assertions);

            DemandTuning.RunPlan bare = Plan(4, 2);
            bare.StockTargetPerPart = 0;
            DemandTuning.RunResult unstocked = DemandTuning.Run(bare);
            Assert(unstocked.Summary.SaleCount == 0 && unstocked.Summary.LostSaleCount == 8,
                "an empty shelf turns every arrival away and logs each one", ref assertions);
            Assert(unstocked.Summary.CaptureRatePercent == 0 && !unstocked.PaybackHolds,
                "a shop with nothing to sell captures nothing and never pays back",
                ref assertions);
            // A shop that refuses everybody keeps nobody: every customer's reputation falls
            // under the floor on its one visit and it has left before the next day opens, so
            // the only regulars left at the end are the last day's, who have not been pruned
            // yet. One day's traffic is the whole bound, whatever the run's length.
            Assert(unstocked.ActiveClienteleCount <= 2,
                "a shop that turns everyone away keeps no clientele beyond the day's arrivals",
                ref assertions);

            DemandTuning.RunPlan roomy = Plan(10, 2);
            roomy.Settings.BayCount = 12;
            DemandTuning.RunResult served = DemandTuning.Run(roomy);
            Assert(served.Summary.SaleCount == 20 && served.Summary.LostSaleCount == 0,
                "a stocked shop with bays to spare serves everyone who turns up", ref assertions);
            Assert(served.Summary.CaptureRatePercent == 100 && served.Summary.TotalMargin > 0,
                "serving everyone is a full capture rate and a positive margin", ref assertions);
            Assert(served.EarlyRevenuePerDay > 0,
                "a selling run reports revenue per day", ref assertions);
        }

        /// <summary>
        /// A run leaves the save alone. The balance is the one worth testing hard: the
        /// simulation pays the shop through the live credit key, so a sweep that reached it
        /// would hand the player every credit of eighteen simulated runs.
        ///
        /// What this section asserts changed with the store seam, and it is worth being plain
        /// about it. It used to check that a sweep put five captured values back and tore the
        /// run state down, because the harness wrote the save and could not tell the player's
        /// roster, queue and shelf from its own. A run now happens on a store of its own, so
        /// the player's values are not written at all — a stronger property, and the two
        /// assertions about the queue and the shelf are inverted accordingly: they used to
        /// read zero because the harness had cleared them, and now they read what the player
        /// left there.
        /// </summary>
        private static void SaveIsUntouched(ref int assertions)
        {
            PlayerPrefs.SetInt(CreditsKey, 777);
            SimulationClock.Reset();
            SimulationClock.AdvanceDays(8);
            CustomerFlow.SetTrafficPerDay(5);
            CustomerFlow.SetReturnChancePercent(22);
            PlayerPrefs.SetInt(Prefix + "JobsWaiting", 3);
            PlayerPrefs.SetInt(StockPrefix + "0", 2);
            var stored = new DemandSettings();
            stored.BayCount = 7;
            ShopDemand.SaveSettings(stored);
            PlayerPrefs.Save();

            DemandTuning.Sweep(new[] { Plan(4, 2), Plan(3, 3) });

            Assert(PlayerPrefs.GetInt(CreditsKey, 0) == 777,
                "a sweep leaves the credit balance exactly as it found it", ref assertions);
            Assert(SimulationClock.Day == 9,
                "a sweep leaves the clock on the day it was on", ref assertions);
            Assert(CustomerFlow.TrafficPerDay == 5 && CustomerFlow.ReturnChancePercent == 22,
                "a sweep leaves the site's traffic and return share alone", ref assertions);
            Assert(ShopDemand.HasStoredSettings && ShopDemand.Settings.BayCount == 7,
                "a sweep leaves the tuning set that was in force", ref assertions);
            Assert(ShopDemand.JobsWaiting == 3 && ClassifiedsMarket.ShopStock(0) == 2,
                "a sweep leaves the player's work queue and shelf as they were, where it " +
                "used to clear them to put the save back", ref assertions);
            Assert(ShopDemand.RowCount == 0,
                "a sweep clears the logged rows, which are a static list no store holds",
                ref assertions);

            // The trap the old capture-and-restore had to handle: an absent balance reads as
            // the starter credits, so writing back what was read would invent a thousand
            // credits on a save that had none. A run that never writes the save cannot have
            // that bug, and the assertion stays, because the behaviour is what matters and not
            // the mechanism behind it.
            PlayerPrefs.DeleteKey(CreditsKey);
            ShopDemand.ResetSettings();
            PlayerPrefs.Save();
            DemandTuning.Run(Plan(3, 2));
            Assert(!PlayerPrefs.HasKey(CreditsKey),
                "a save with no balance still has none after a run", ref assertions);
            Assert(!ShopDemand.HasStoredSettings,
                "a save with no tuning set still has none after a run", ref assertions);
        }

        private static DemandTuning.RunPlan Plan(int days, int trafficPerDay)
        {
            var plan = new DemandTuning.RunPlan();
            plan.Label = "test " + days + "d " + trafficPerDay + "/day";
            plan.Days = days;
            plan.TrafficPerDay = trafficPerDay;
            plan.StockTargetPerPart = 6;
            return plan;
        }

        private static DemandTuning.RunResult Result(int paybackDays, int capturePercent,
            int earlyRepeat, int lateRepeat, int earlyRevenue, int lateRevenue) =>
            Result(paybackDays, capturePercent, earlyRepeat, lateRepeat, earlyRevenue,
                lateRevenue, "test");

        /// <summary>
        /// A result built rather than simulated, so a criterion can be checked at its exact
        /// boundary. The summary's own figures beyond the two the criteria read are filled with
        /// plausible values and are not what any assertion here turns on.
        /// </summary>
        private static DemandTuning.RunResult Result(int paybackDays, int capturePercent,
            int earlyRepeat, int lateRepeat, int earlyRevenue, int lateRevenue, string label)
        {
            var summary = new DemandMetrics.Summary(1, 60, 100, 20, 0, 2000,
                ClassifiedsMarket.MechanicShopPrice, paybackDays, lateRepeat, capturePercent,
                lateRevenue);
            return new DemandTuning.RunResult(label, true, 60, summary, new int[0],
                earlyRepeat, lateRepeat, earlyRevenue, lateRevenue, 12);
        }

        private static bool SameSamples(int[] first, int[] second)
        {
            if (first == null || second == null || first.Length != second.Length) return false;
            for (int i = 0; i < first.Length; i++)
                if (first[i] != second[i]) return false;
            return true;
        }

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
            if (string.IsNullOrEmpty(text)) return 0;
            string[] lines = text.Split('\n');
            int count = 0;
            for (int i = 1; i < lines.Length; i++)
                if (lines[i].Length > 0) count++;
            return count;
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

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
