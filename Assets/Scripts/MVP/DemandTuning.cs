using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The tuning pass. Runs the demand simulation over a span of in-game days under one set
    /// of numbers, measures it with <see cref="DemandMetrics"/>, and reports whether that run
    /// answers the spec's question or fails it.
    ///
    /// This is the last item in the spec's build order, and the one it says to be willing to
    /// lose: if repeat visits decay however the weights move, that is a finding about the
    /// design and not a bug to code around. So the four criteria are checked and reported
    /// rather than clamped, a failing run is a result this class returns rather than something
    /// it tries to rescue, and <see cref="DefaultSweep"/> deliberately varies the structural
    /// gates as well as the five weights — a sweep that only moves weights cannot tell a bad
    /// weighting from a design that has no weighting that works.
    ///
    /// A run is reproducible. Arrivals come from a deterministic mixer over the day and the
    /// arrival's position, so the same plan produces the same log on any machine, and two
    /// tuning passes diff cleanly.
    ///
    /// The simulation writes through PlayerPrefs, which is the live save, so a sweep would
    /// otherwise leave the player richer by every simulated sale and the shop mid-run. Every
    /// entry point here captures the save state it disturbs and puts it back: an instrument
    /// that changes what it measures is worse than no instrument. What it restores exactly is
    /// the credit balance, the day, the tuning set and the site's traffic and return share;
    /// what it tears down rather than restores is the run state itself — the roster, the work
    /// queue, the shelf and the logged rows — which has no meaning outside a run.
    ///
    /// In-game credits only. Margin here is simulated credit flow. A payback curve is evidence
    /// that the business loop is coherent, not evidence of real-world income, and nothing here
    /// exchanges, converts or creates anything of real-world value.
    /// </summary>
    public static class DemandTuning
    {
        /// <summary>
        /// The credit balance key. Spelled here rather than read from a constant because the
        /// market keeps it private and exposes only a read and an inflow; this class needs to
        /// put the balance back exactly as it found it. The same string is also spelled in
        /// <c>ClassifiedsMarket</c>, <c>LocalGarage</c> and the editor suites, which is one
        /// place too many and worth collapsing into a public constant.
        /// </summary>
        private const string CreditsKey = "DripKings.MVP.Credits";

        /// <summary>In-game days a default tuning run covers, matching the spec's harness figure.</summary>
        public const int DefaultDays = 180;

        /// <summary>Upper bound on a run, so a bad plan cannot spin for an hour.</summary>
        public const int MaxDays = 3650;

        /// <summary>Shelf depth every part is topped up to each morning of a run.</summary>
        public const int DefaultStockTargetPerPart = 6;

        /// <summary>
        /// Payback has to happen inside a span a player would sit through. Ninety in-game days
        /// is a judgement rather than a number from the spec, and it is a named constant so
        /// that moving it is a decision instead of an edit to a comparison buried in the code.
        /// </summary>
        public const int PaybackDayLimit = 90;

        /// <summary>
        /// The spec's honesty check: below this the shop is quietly turning away most of its
        /// traffic, however good the payback curve looks.
        /// </summary>
        public const int CaptureRateFloorPercent = 50;

        /// <summary>Points the trailing repeat-visit rate may give up before it reads as decay.</summary>
        public const int RepeatVisitDecayTolerancePercent = 5;

        /// <summary>Share of early revenue per day the late half may give up before it reads as falling.</summary>
        public const int RevenueDecayTolerancePercent = 10;

        /// <summary>Header for the sweep report, one line per run.</summary>
        public const string ReportHeader =
            "label,days,rows,sales,lost_sales,capture_pct,payback_days,repeat_early_pct," +
            "repeat_late_pct,revenue_early,revenue_late,total_margin,clientele,verdict,failed";

        /// <summary>The line separator, fixed rather than platform-dependent, as the CSV writer's is.</summary>
        public const string NewLine = "\n";

        private static readonly RunResult[] NoResults = new RunResult[0];
        private static readonly int[] NoSamples = new int[0];

        /// <summary>
        /// Everything that decides one run: how long it is, the site it happens at, how the
        /// shelf is kept, and the tuning set in force. Serializable and copied on the way in,
        /// so a sweep holding fourteen plans cannot have one of them altered by the run before
        /// it, and a plan can later come from an inspector or a file without this changing.
        /// </summary>
        [Serializable]
        public class RunPlan
        {
            /// <summary>What this run varies, for the report. The simulation never reads it.</summary>
            public string Label = "baseline";

            /// <summary>In-game days to simulate.</summary>
            public int Days = DefaultDays;

            /// <summary>Arrivals per in-game day at this site.</summary>
            public int TrafficPerDay = CustomerFlow.DefaultTrafficPerDay;

            /// <summary>Share of arrivals drawn from customers the shop has served before.</summary>
            public int ReturnChancePercent = CustomerFlow.DefaultReturnChancePercent;

            /// <summary>
            /// Shelf depth every part is topped up to each morning. Restocking costs nothing
            /// here on purpose: a sale credits the margin rather than the asking price, so the
            /// cost of goods is already out of the payback curve, and charging for the shelf as
            /// well would subtract it twice.
            /// </summary>
            public int StockTargetPerPart = DefaultStockTargetPerPart;

            /// <summary>The weights, gates and shares in force for this run.</summary>
            public DemandSettings Settings = new DemandSettings();

            /// <summary>Whether this plan can be run as it stands.</summary>
            public bool IsValid =>
                Days >= 1 && Days <= MaxDays &&
                TrafficPerDay >= 0 && TrafficPerDay <= CustomerFlow.MaxTrafficPerDay &&
                ReturnChancePercent >= 0 && ReturnChancePercent <= 100 &&
                StockTargetPerPart >= 0 &&
                StockTargetPerPart <= ClassifiedsMarket.MaxShopStockPerListing &&
                Settings != null && Settings.IsValid;

            /// <summary>A detached copy, settings included.</summary>
            public RunPlan Copy()
            {
                var copy = (RunPlan)MemberwiseClone();
                copy.Settings = Settings != null ? Settings.Copy() : null;
                return copy;
            }
        }

        /// <summary>
        /// What one run produced: the four metrics, the trailing repeat-visit line behind the
        /// second of them, and the verdict on each of the spec's four criteria.
        ///
        /// Both halves of each trend are kept rather than a single slope, because the useful
        /// reading is not "it fell" but "it fell from this to that". A rate that settles at 30%
        /// and one that collapses from 30% to 2% both fail a decay test, and only one of them
        /// is a finding about the design.
        /// </summary>
        public struct RunResult
        {
            /// <summary>The plan's label.</summary>
            public readonly string Label;

            /// <summary>False when the plan was invalid and nothing was simulated.</summary>
            public readonly bool Ran;

            /// <summary>Days the plan asked for.</summary>
            public readonly int Days;

            /// <summary>The four metrics over the run's whole log.</summary>
            public readonly DemandMetrics.Summary Summary;

            /// <summary>
            /// The trailing repeat-visit rate at the end of each simulated day, oldest first.
            /// <see cref="DemandMetrics.Undefined"/> on the days before the 14-day window has
            /// filled, and on any day the window held no customers at all.
            /// </summary>
            public readonly int[] RepeatVisitSamples;

            /// <summary>Mean trailing repeat-visit rate over the first half of the eligible days.</summary>
            public readonly int EarlyRepeatVisitPercent;

            /// <summary>Mean trailing repeat-visit rate over the last half of the eligible days.</summary>
            public readonly int LateRepeatVisitPercent;

            /// <summary>Mean margin per day over the first half of the days that logged a row.</summary>
            public readonly int EarlyRevenuePerDay;

            /// <summary>Mean margin per day over the last half of the days that logged a row.</summary>
            public readonly int LateRevenuePerDay;

            /// <summary>
            /// Regulars still on the books when the run ended, each with a return date ahead
            /// of it. Reported because it is the number that says whether the demand model is
            /// sound rather than merely producing a number: a clientele that settles is what
            /// makes a steady repeat-visit rate mean something, and one that climbs for the
            /// whole run is the symptom the return schedule was written to cure.
            /// </summary>
            public readonly int ActiveClienteleCount;

            public RunResult(string label, bool ran, int days, DemandMetrics.Summary summary,
                int[] repeatVisitSamples, int earlyRepeatVisitPercent, int lateRepeatVisitPercent,
                int earlyRevenuePerDay, int lateRevenuePerDay, int activeClienteleCount)
            {
                ActiveClienteleCount = activeClienteleCount;
                Label = string.IsNullOrEmpty(label) ? "unlabelled" : label;
                Ran = ran;
                Days = days;
                Summary = summary;
                RepeatVisitSamples = repeatVisitSamples ?? NoSamples;
                EarlyRepeatVisitPercent = earlyRepeatVisitPercent;
                LateRepeatVisitPercent = lateRepeatVisitPercent;
                EarlyRevenuePerDay = earlyRevenuePerDay;
                LateRevenuePerDay = lateRevenuePerDay;
            }

            /// <summary>A result for a plan that could not be run.</summary>
            public static RunResult Invalid(string label) =>
                new RunResult(label, false, 0, DemandMetrics.Compute(null), NoSamples,
                    DemandMetrics.Undefined, DemandMetrics.Undefined, 0, 0, 0);

            /// <summary>Metric one: the shop earned its price back inside a span worth playing.</summary>
            public bool PaybackHolds => Summary.PaidBack && Summary.PaybackDays <= PaybackDayLimit;

            /// <summary>
            /// Metric two: the trailing rate flattened rather than decaying. A late half that
            /// has reached zero fails whatever the early half was — a clientele that has
            /// stopped returning is not a steady level.
            /// </summary>
            public bool RepeatVisitsHold =>
                LateRepeatVisitPercent > 0 &&
                LateRepeatVisitPercent >= EarlyRepeatVisitPercent - RepeatVisitDecayTolerancePercent;

            /// <summary>Metric three: the shop is not turning away most of its traffic.</summary>
            public bool CaptureHolds =>
                Summary.CaptureRatePercent >= CaptureRateFloorPercent;

            /// <summary>Metric four: revenue per day flat or rising, within a tenth of itself.</summary>
            public bool RevenueHolds =>
                LateRevenuePerDay >= EarlyRevenuePerDay - RevenueTolerance(EarlyRevenuePerDay);

            /// <summary>Whether this run answers the spec's question in the affirmative.</summary>
            public bool Passed =>
                Ran && PaybackHolds && RepeatVisitsHold && CaptureHolds && RevenueHolds;

            /// <summary>The criteria this run failed, space-separated, or empty on a pass.</summary>
            public string Failures
            {
                get
                {
                    if (!Ran) return "not_run";
                    var failed = new StringBuilder(48);
                    if (!PaybackHolds) Add(failed, "payback");
                    if (!RepeatVisitsHold) Add(failed, "repeat_visits");
                    if (!CaptureHolds) Add(failed, "capture_rate");
                    if (!RevenueHolds) Add(failed, "revenue_per_day");
                    return failed.ToString();
                }
            }

            private static void Add(StringBuilder text, string name)
            {
                if (text.Length > 0) text.Append(' ');
                text.Append(name);
            }
        }

        /// <summary>
        /// Runs one plan and puts the save back as it was. An invalid plan is refused rather
        /// than clamped into range, matching the rest of the simulation's verbs: a sweep value
        /// out of range should surface as a refusal and not quietly become a different run.
        /// </summary>
        public static RunResult Run(RunPlan plan)
        {
            if (plan == null) return RunResult.Invalid("null");
            if (!plan.IsValid) return RunResult.Invalid(plan.Label);

            SaveState saved = SaveState.Capture();
            try
            {
                return Simulate(plan.Copy());
            }
            finally
            {
                saved.Restore();
            }
        }

        /// <summary>
        /// Runs a set of plans in order and puts the save back once, at the end. Each run
        /// starts from a cleared roster, shelf, queue and clock, so one plan cannot inherit
        /// the clientele the plan before it earned or ruined.
        /// </summary>
        public static RunResult[] Sweep(RunPlan[] plans)
        {
            if (plans == null || plans.Length == 0) return NoResults;

            SaveState saved = SaveState.Capture();
            try
            {
                var results = new RunResult[plans.Length];
                for (int i = 0; i < plans.Length; i++)
                {
                    RunPlan plan = plans[i];
                    results[i] = plan != null && plan.IsValid
                        ? Simulate(plan.Copy())
                        : RunResult.Invalid(plan == null ? "null" : plan.Label);
                }
                return results;
            }
            finally
            {
                saved.Restore();
            }
        }

        /// <summary>
        /// The tuning sweep: a baseline and then one variable moved at a time, over the
        /// default span.
        ///
        /// Weights alone are not enough to sweep. The five of them decide how much a customer
        /// likes the shop, but a customer refused by a gate never reaches the score, so a
        /// sweep that moved only weights would report that nothing helps while never touching
        /// what was doing the deciding. The structural numbers — bays, patience, traffic, the
        /// price share and how hard a refusal hits reputation — are in here for that reason.
        /// </summary>
        public static RunPlan[] DefaultSweep() => DefaultSweep(DefaultDays);

        /// <summary>The tuning sweep over a span of any length, for a quicker pass.</summary>
        public static RunPlan[] DefaultSweep(int days)
        {
            var plans = new List<RunPlan>(14);

            plans.Add(Plan("baseline", days));

            RunPlan priceHeavy = Plan("weights: price 70", days);
            Weights(priceHeavy, 70, 10, 5, 5, 10);
            plans.Add(priceHeavy);

            RunPlan reputationHeavy = Plan("weights: reputation 70", days);
            Weights(reputationHeavy, 10, 10, 5, 5, 70);
            plans.Add(reputationHeavy);

            RunPlan reputationOnly = Plan("weights: reputation only", days);
            Weights(reputationOnly, 0, 0, 0, 0, 100);
            plans.Add(reputationOnly);

            RunPlan turnaroundHeavy = Plan("weights: turnaround 70", days);
            Weights(turnaroundHeavy, 10, 10, 5, 70, 5);
            plans.Add(turnaroundHeavy);

            RunPlan undercut = Plan("price: 80% of retail", days);
            undercut.Settings.ShopPricePercentOfRetail = 80;
            plans.Add(undercut);

            RunPlan premium = Plan("price: 130% of retail", days);
            premium.Settings.ShopPricePercentOfRetail = 130;
            plans.Add(premium);

            RunPlan quiet = Plan("traffic: 4 a day", days);
            quiet.TrafficPerDay = 4;
            plans.Add(quiet);

            RunPlan busy = Plan("traffic: 16 a day", days);
            busy.TrafficPerDay = 16;
            plans.Add(busy);

            RunPlan sixBays = Plan("bays: 6", days);
            sixBays.Settings.BayCount = 6;
            plans.Add(sixBays);

            RunPlan twelveBays = Plan("bays: 12", days);
            twelveBays.Settings.BayCount = 12;
            plans.Add(twelveBays);

            RunPlan patient = Plan("patience: 7 days", days);
            patient.Settings.MaxWaitDays = 7;
            plans.Add(patient);

            RunPlan forgiving = Plan("reputation: no loss on refusal", days);
            forgiving.Settings.ReputationLossOnLostSale = 0;
            forgiving.Settings.ReputationLossPerWaitDay = 0;
            plans.Add(forgiving);

            RunPlan loyal = Plan("site: 80% returning", days);
            loyal.ReturnChancePercent = 80;
            plans.Add(loyal);

            // The return schedule itself. These two numbers decide how large the clientele
            // settles at and how fast a badly served customer leaves it, which between them
            // set the repeat-visit rate's ceiling and its floor. A sweep that left them out
            // would be back to reporting that nothing helps while never touching what was
            // deciding — the same mistake as sweeping weights alone.
            RunPlan weekly = Plan("return interval: 3 days", days);
            Interval(weekly, 3, 3);
            plans.Add(weekly);

            RunPlan fortnightly = Plan("return interval: 14 days", days);
            Interval(fortnightly, 14, 14);
            plans.Add(fortnightly);

            RunPlan forgivingFloor = Plan("loyalty floor: 20", days);
            forgivingFloor.Settings.LoyaltyReputationFloor = 20;
            plans.Add(forgivingFloor);

            RunPlan strictFloor = Plan("loyalty floor: 60", days);
            strictFloor.Settings.LoyaltyReputationFloor = 60;
            plans.Add(strictFloor);

            return plans.ToArray();
        }

        /// <summary>One run as a report line, with no trailing newline.</summary>
        public static string FormatRunLine(RunResult result)
        {
            var line = new StringBuilder(128);
            line.Append(Field(result.Label)).Append(',');
            line.Append(Number(result.Days)).Append(',');
            line.Append(Number(result.Summary.RowCount)).Append(',');
            line.Append(Number(result.Summary.SaleCount)).Append(',');
            line.Append(Number(result.Summary.LostSaleCount)).Append(',');
            line.Append(Number(result.Summary.CaptureRatePercent)).Append(',');
            line.Append(Number(result.Summary.PaybackDays)).Append(',');
            line.Append(Number(result.EarlyRepeatVisitPercent)).Append(',');
            line.Append(Number(result.LateRepeatVisitPercent)).Append(',');
            line.Append(Number(result.EarlyRevenuePerDay)).Append(',');
            line.Append(Number(result.LateRevenuePerDay)).Append(',');
            line.Append(Number(result.Summary.TotalMargin)).Append(',');
            line.Append(Number(result.ActiveClienteleCount)).Append(',');
            line.Append(result.Passed ? "pass" : "fail").Append(',');
            line.Append(Field(result.Failures));
            return line.ToString();
        }

        /// <summary>The whole sweep as text: the header, then one terminated line per run.</summary>
        public static string FormatReport(RunResult[] results)
        {
            var text = new StringBuilder(1024);
            text.Append(ReportHeader).Append(NewLine);
            if (results != null)
                foreach (RunResult result in results)
                    text.Append(FormatRunLine(result)).Append(NewLine);
            return text.ToString();
        }

        /// <summary>How many of a sweep's runs met all four criteria.</summary>
        public static int PassCount(RunResult[] results)
        {
            if (results == null) return 0;
            int passed = 0;
            foreach (RunResult result in results)
                if (result.Passed) passed++;
            return passed;
        }

        private static RunPlan Plan(string label, int days)
        {
            var plan = new RunPlan();
            plan.Label = label;
            plan.Days = Mathf.Clamp(days, 1, MaxDays);
            return plan;
        }

        private static void Interval(RunPlan plan, int shortest, int longest)
        {
            plan.Settings.MinReturnIntervalDays = shortest;
            plan.Settings.MaxReturnIntervalDays = longest;
        }

        private static void Weights(RunPlan plan, int price, int stock, int traffic,
            int turnaround, int reputation)
        {
            plan.Settings.PriceWeight = price;
            plan.Settings.StockWeight = stock;
            plan.Settings.TrafficWeight = traffic;
            plan.Settings.TurnaroundWeight = turnaround;
            plan.Settings.ReputationWeight = reputation;
        }

        /// <summary>
        /// One run, start to finish. The trailing repeat-visit rate is sampled at the end of
        /// every day rather than once at the end, because the question is not what the rate
        /// settled at but whether it settled at all, and a single figure over a whole run
        /// cannot tell a flat line from a collapse.
        /// </summary>
        private static RunResult Simulate(RunPlan plan)
        {
            Prepare(plan);

            var samples = new List<int>(plan.Days);
            for (int step = 0; step < plan.Days; step++)
            {
                if (step > 0 && !SimulationClock.AdvanceDay()) break;
                Restock(plan);

                ShopDemand.Row[] dayRows;
                ShopDemand.TryServeToday(out dayRows);
                samples.Add(DemandMetrics.RepeatVisitRatePercent(
                    ShopDemand.CopyRows(), SimulationClock.Day));
            }

            ShopDemand.Row[] log = ShopDemand.CopyRows();
            DemandMetrics.Summary summary = DemandMetrics.Compute(log);

            // Read before the caller's finally block tears the run state down, which is the
            // only moment this figure exists.
            int clientele = CustomerFlow.ActiveClienteleCount;

            int earlyRepeat, lateRepeat;
            RepeatVisitHalves(samples, out earlyRepeat, out lateRepeat);

            int earlyRevenue, lateRevenue;
            RevenueHalves(DemandMetrics.RevenueByDay(log), out earlyRevenue, out lateRevenue);

            return new RunResult(plan.Label, true, samples.Count, summary, samples.ToArray(),
                earlyRepeat, lateRepeat, earlyRevenue, lateRevenue, clientele);
        }

        /// <summary>
        /// Clears the run state and applies the plan. The tuning set goes in through
        /// <see cref="ShopDemand.SaveSettings"/>, which refuses an invalid set, but the plan
        /// has already been validated, so a refusal here would mean the two disagree about
        /// what is valid rather than a bad plan slipping through.
        /// </summary>
        private static void Prepare(RunPlan plan)
        {
            CustomerFlow.Reset();
            ShopDemand.Reset();
            SimulationClock.Reset();
            ClassifiedsMarket.ClearShopStock();
            ShopDemand.SaveSettings(plan.Settings);
            CustomerFlow.SetTrafficPerDay(plan.TrafficPerDay);
            CustomerFlow.SetReturnChancePercent(plan.ReturnChancePercent);
        }

        /// <summary>
        /// Tops every shelf back up to the plan's target. Topping up rather than adding a fixed
        /// quantity keeps the stock factor steady, so a sweep moving one variable is not also
        /// quietly moving stock depth and the score that reads it.
        /// </summary>
        private static void Restock(RunPlan plan)
        {
            for (int part = 0; part < ClassifiedsMarket.PartCount; part++)
            {
                int shortfall = plan.StockTargetPerPart - ClassifiedsMarket.ShopStock(part);
                if (shortfall > 0) ClassifiedsMarket.Restock(part, shortfall);
            }
        }

        /// <summary>
        /// Means of the first and last halves of the days whose trailing window had an answer.
        /// Days before the window fills are skipped rather than counted as zero: a rate that
        /// does not exist yet is not a low rate, and counting it as one would make every run
        /// look like it was improving.
        /// </summary>
        private static void RepeatVisitHalves(List<int> samples, out int early, out int late)
        {
            early = DemandMetrics.Undefined;
            late = DemandMetrics.Undefined;
            if (samples == null || samples.Count == 0) return;

            int start = Mathf.Min(samples.Count, DemandMetrics.RepeatVisitWindowDays - 1);
            var eligible = new List<int>(samples.Count);
            for (int i = start; i < samples.Count; i++)
                if (samples[i] != DemandMetrics.Undefined) eligible.Add(samples[i]);

            // Two halves need two samples. One sample is a reading, not a trend.
            if (eligible.Count < 2) return;

            int half = eligible.Count / 2;
            early = MeanOf(eligible, 0, half);
            late = MeanOf(eligible, eligible.Count - half, half);
        }

        /// <summary>Means of the first and last halves of the days that logged a row.</summary>
        private static void RevenueHalves(DemandMetrics.DayRevenue[] line, out int early, out int late)
        {
            early = 0;
            late = 0;
            if (line == null || line.Length == 0) return;
            if (line.Length == 1)
            {
                early = line[0].Margin;
                late = line[0].Margin;
                return;
            }

            var margins = new List<int>(line.Length);
            foreach (DemandMetrics.DayRevenue day in line) margins.Add(day.Margin);

            int half = margins.Count / 2;
            early = MeanOf(margins, 0, half);
            late = MeanOf(margins, margins.Count - half, half);
        }

        /// <summary>The mean of a run of values, rounded to nearest and symmetric about zero.</summary>
        private static int MeanOf(List<int> values, int from, int count)
        {
            if (values == null || count <= 0) return 0;
            long total = 0;
            for (int i = from; i < from + count && i < values.Count; i++) total += values[i];
            int sign = total < 0 ? -1 : 1;
            long magnitude = total < 0 ? -total : total;
            return (int)(sign * ((magnitude + count / 2) / count));
        }

        /// <summary>
        /// How much revenue per day may fall before it reads as falling: a tenth of where it
        /// started, and never less than one credit, so a run earning a handful of credits a day
        /// is not failed by a rounding step.
        /// </summary>
        private static int RevenueTolerance(int early) =>
            Mathf.Max(1, Mathf.Abs(early) * RevenueDecayTolerancePercent / 100);

        /// <summary>
        /// A report field, quoted only when it has to be. The same rule as the CSV writer's,
        /// spelled again because that one is private to it; the labels are written by hand here
        /// and a comma in one would otherwise shift every column after it.
        /// </summary>
        private static string Field(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            bool needsQuotes = value.IndexOf(',') >= 0 || value.IndexOf('"') >= 0 ||
                               value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0;
            if (!needsQuotes) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// The save state a run disturbs, captured before it and put back after it.
        ///
        /// The credit balance is the one that has to be exact, and the one most easily got
        /// wrong: an absent key reads as the starter balance rather than as zero, so writing
        /// back what was read would hand a save with no balance a thousand credits it never
        /// had. Whether the key was there is captured alongside its value for that reason.
        /// </summary>
        private struct SaveState
        {
            private bool hadCredits;
            private int credits;
            private int day;
            private int trafficPerDay;
            private int returnChancePercent;
            private bool hadSettings;
            private DemandSettings settings;

            public static SaveState Capture()
            {
                var state = new SaveState();
                state.hadCredits = PlayerPrefs.HasKey(CreditsKey);
                state.credits = PlayerPrefs.GetInt(CreditsKey, 0);
                state.day = SimulationClock.Day;
                state.trafficPerDay = CustomerFlow.TrafficPerDay;
                state.returnChancePercent = CustomerFlow.ReturnChancePercent;
                state.hadSettings = ShopDemand.HasStoredSettings;
                state.settings = ShopDemand.Settings;
                return state;
            }

            public void Restore()
            {
                // The run state goes rather than coming back: a roster, a work queue, a shelf
                // and a row log belong to one run and mean nothing outside it. Reset forgets
                // the roster's customers properly, so this leaves no orphan keys behind.
                CustomerFlow.Reset();
                ShopDemand.Reset();
                ClassifiedsMarket.ClearShopStock();

                SimulationClock.Reset();
                if (day > SimulationClock.FirstDay)
                    SimulationClock.AdvanceDays(day - SimulationClock.FirstDay);

                CustomerFlow.SetTrafficPerDay(trafficPerDay);
                CustomerFlow.SetReturnChancePercent(returnChancePercent);

                if (hadSettings && settings != null) ShopDemand.SaveSettings(settings);
                else ShopDemand.ResetSettings();

                if (hadCredits) PlayerPrefs.SetInt(CreditsKey, credits);
                else PlayerPrefs.DeleteKey(CreditsKey);
                PlayerPrefs.Save();
            }
        }
    }
}
