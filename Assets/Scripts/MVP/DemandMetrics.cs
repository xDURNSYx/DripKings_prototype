using System;
using System.Collections.Generic;

namespace DripKings.MVP
{
    /// <summary>
    /// The four numbers the demand model exists to produce, computed from a log of
    /// <see cref="ShopDemand.Row"/>: payback days, repeat-visit rate, capture rate and
    /// revenue per day.
    ///
    /// Pure functions over rows, with no state and no PlayerPrefs. That is deliberate: the
    /// metrics have to be computable from the CSV outside Unity as well as from the live log
    /// inside it, so anything they needed from the simulation's keys would be a number the
    /// chart could not reproduce. Give them rows and they answer; the rows can come from
    /// <see cref="ShopDemand.CopyRows"/> or from a file read back later.
    ///
    /// Every rate is a whole percent, and <see cref="Undefined"/> (-1) where the question has
    /// no answer yet — no visits in the window, no sales or lost sales at all, payback never
    /// reached. A zero and an unanswerable question are different findings, and a tuning sweep
    /// that cannot tell them apart will read an empty run as a failed one.
    ///
    /// In-game credits only. Margin here is simulated credit flow; a payback curve is evidence
    /// that the business loop is coherent, not evidence of real-world income.
    /// </summary>
    public static class DemandMetrics
    {
        /// <summary>The spec's rolling window for the repeat-visit rate.</summary>
        public const int RepeatVisitWindowDays = 14;

        /// <summary>A customer counts as repeating at this many visits inside the window.</summary>
        public const int RepeatVisitThreshold = 2;

        /// <summary>Returned where the metric has no answer, as distinct from an answer of zero.</summary>
        public const int Undefined = -1;

        private static readonly DayRevenue[] NoDays = new DayRevenue[0];

        /// <summary>Margin summed over one in-game day: a point on the revenue-per-day line.</summary>
        public struct DayRevenue
        {
            /// <summary>The in-game day.</summary>
            public readonly int Day;

            /// <summary>Margin booked that day. Negative where the shop sold below its own cost.</summary>
            public readonly int Margin;

            /// <summary>Rows logged that day, selling or not.</summary>
            public readonly int Rows;

            public DayRevenue(int day, int margin, int rows)
            {
                Day = day;
                Margin = margin;
                Rows = rows;
            }
        }

        /// <summary>
        /// The four metrics and the counts behind them, over one log. Kept together because
        /// three of the four are only readable next to each other: a payback curve means
        /// nothing without the capture rate, and the capture rate means nothing without
        /// knowing how many visits it was computed from.
        /// </summary>
        public struct Summary
        {
            /// <summary>Earliest day with a row, or <see cref="Undefined"/> for an empty log.</summary>
            public readonly int FirstDay;

            /// <summary>Latest day with a row, or <see cref="Undefined"/> for an empty log.</summary>
            public readonly int LastDay;

            /// <summary>Days from the first to the last inclusive, counting days with no rows.</summary>
            public readonly int DaysCovered;

            /// <summary>Rows that sold.</summary>
            public readonly int SaleCount;

            /// <summary>Rows that left without buying.</summary>
            public readonly int LostSaleCount;

            /// <summary>Rows that were neither, such as the spec's <c>install</c> event.</summary>
            public readonly int OtherCount;

            /// <summary>Margin over the whole log.</summary>
            public readonly int TotalMargin;

            /// <summary>The cumulative-margin target payback was measured against.</summary>
            public readonly int PaybackTarget;

            /// <summary>Metric one: days from the first logged day until cumulative margin reached
            /// the target, or <see cref="Undefined"/> if it never did.</summary>
            public readonly int PaybackDays;

            /// <summary>Metric two: whole percent of customers seen in the trailing window with
            /// two or more visits in it, or <see cref="Undefined"/> if nobody was seen.</summary>
            public readonly int RepeatVisitRatePercent;

            /// <summary>Metric three: whole percent of sales over sales plus lost sales, or
            /// <see cref="Undefined"/> if there were none of either.</summary>
            public readonly int CaptureRatePercent;

            /// <summary>Metric four, as one number: mean margin per day over the span covered.
            /// The day-by-day line is <see cref="DemandMetrics.RevenueByDay"/>.</summary>
            public readonly int MeanRevenuePerDay;

            public Summary(int firstDay, int lastDay, int saleCount, int lostSaleCount,
                int otherCount, int totalMargin, int paybackTarget, int paybackDays,
                int repeatVisitRatePercent, int captureRatePercent, int meanRevenuePerDay)
            {
                FirstDay = firstDay;
                LastDay = lastDay;
                DaysCovered = firstDay == Undefined ? 0 : lastDay - firstDay + 1;
                SaleCount = saleCount;
                LostSaleCount = lostSaleCount;
                OtherCount = otherCount;
                TotalMargin = totalMargin;
                PaybackTarget = paybackTarget;
                PaybackDays = paybackDays;
                RepeatVisitRatePercent = repeatVisitRatePercent;
                CaptureRatePercent = captureRatePercent;
                MeanRevenuePerDay = meanRevenuePerDay;
            }

            /// <summary>Rows the log held.</summary>
            public int RowCount => SaleCount + LostSaleCount + OtherCount;

            /// <summary>Whether the shop earned the target back inside the logged run.</summary>
            public bool PaidBack => PaybackDays != Undefined;
        }

        /// <summary>All four metrics over the live log, against the shop's own purchase price.</summary>
        public static Summary ComputeFromLog() => Compute(ShopDemand.CopyRows());

        /// <summary>
        /// All four metrics over a log, against the shop's own purchase price. The target is
        /// <see cref="ClassifiedsMarket.MechanicShopPrice"/> rather than a literal 500 so that
        /// repricing the shop cannot leave the payback metric measuring the old number.
        /// </summary>
        public static Summary Compute(ShopDemand.Row[] rows) =>
            Compute(rows, ClassifiedsMarket.MechanicShopPrice);

        /// <summary>
        /// All four metrics over a log, against any cumulative-margin target. The repeat-visit
        /// window ends on the last day a row was logged on, which is what makes the figure a
        /// trailing window rather than a whole-run average that cannot show decay.
        /// </summary>
        public static Summary Compute(ShopDemand.Row[] rows, int paybackTarget)
        {
            if (rows == null || rows.Length == 0)
                return new Summary(Undefined, Undefined, 0, 0, 0, 0, paybackTarget,
                    Undefined, Undefined, Undefined, 0);

            int firstDay = int.MaxValue;
            int lastDay = int.MinValue;
            int sales = 0;
            int lostSales = 0;
            int other = 0;
            int totalMargin = 0;

            foreach (ShopDemand.Row row in rows)
            {
                if (row.Day < firstDay) firstDay = row.Day;
                if (row.Day > lastDay) lastDay = row.Day;
                totalMargin += row.Margin;
                if (row.Event == ShopDemand.EventSale) sales++;
                else if (row.Event == ShopDemand.EventLostSale) lostSales++;
                else other++;
            }

            int daysCovered = lastDay - firstDay + 1;
            return new Summary(firstDay, lastDay, sales, lostSales, other, totalMargin,
                paybackTarget,
                PaybackDays(rows, paybackTarget),
                RepeatVisitRatePercent(rows, lastDay),
                CaptureRatePercent(rows),
                RoundedDivide(totalMargin, daysCovered));
        }

        /// <summary>
        /// Metric one. Days from the first logged day up to and including the day cumulative
        /// margin first reached the target, or <see cref="Undefined"/> if it never did.
        ///
        /// Counted from the log's own first day, not from day one, so a run that starts on a
        /// clock someone already advanced reports the length of the run rather than the
        /// reading on the clock. Margins are signed and summed in day order, so a shop selling
        /// below cost walks backwards and can cross the target late or never — which is the
        /// finding, not a bug to clamp away.
        /// </summary>
        public static int PaybackDays(ShopDemand.Row[] rows, int target)
        {
            if (rows == null || rows.Length == 0) return Undefined;

            DayRevenue[] byDay = RevenueByDay(rows);
            if (byDay.Length == 0) return Undefined;

            int firstDay = byDay[0].Day;
            int cumulative = 0;
            foreach (DayRevenue day in byDay)
            {
                cumulative += day.Margin;
                if (cumulative >= target) return day.Day - firstDay + 1;
            }
            return Undefined;
        }

        /// <summary>Metric one against the shop's own purchase price.</summary>
        public static int PaybackDays(ShopDemand.Row[] rows) =>
            PaybackDays(rows, ClassifiedsMarket.MechanicShopPrice);

        /// <summary>
        /// Metric two. The whole percent of customers seen in the window ending on
        /// <paramref name="endDay"/> who visited on two or more separate days inside it, or
        /// <see cref="Undefined"/> when the window holds no customers at all.
        ///
        /// Visits are counted as distinct days, not as rows. A day that drew the same customer
        /// twice would otherwise read as a repeat visit on the strength of one arrival, and
        /// inflating the one metric the whole test turns on is the failure mode worth spending
        /// a dictionary to avoid.
        /// </summary>
        public static int RepeatVisitRatePercent(ShopDemand.Row[] rows, int endDay) =>
            RepeatVisitRatePercent(rows, endDay, RepeatVisitWindowDays);

        /// <summary>Metric two over a window of any length. A window below one day is empty.</summary>
        public static int RepeatVisitRatePercent(ShopDemand.Row[] rows, int endDay, int windowDays)
        {
            if (rows == null || rows.Length == 0 || windowDays < 1) return Undefined;

            int startDay = endDay - windowDays + 1;
            var daysSeen = new Dictionary<int, HashSet<int>>();
            foreach (ShopDemand.Row row in rows)
            {
                if (row.Day < startDay || row.Day > endDay) continue;
                HashSet<int> days;
                if (!daysSeen.TryGetValue(row.CustomerId, out days))
                {
                    days = new HashSet<int>();
                    daysSeen[row.CustomerId] = days;
                }
                days.Add(row.Day);
            }

            if (daysSeen.Count == 0) return Undefined;

            int repeating = 0;
            foreach (KeyValuePair<int, HashSet<int>> pair in daysSeen)
                if (pair.Value.Count >= RepeatVisitThreshold) repeating++;
            return RoundedPercent(repeating, daysSeen.Count);
        }

        /// <summary>
        /// Metric three. Sales over sales plus lost sales, as a whole percent, or
        /// <see cref="Undefined"/> when the log holds neither. Rows that are neither — the
        /// spec's <c>install</c> event — are left out of both sides rather than counted as
        /// captured traffic they never represented.
        /// </summary>
        public static int CaptureRatePercent(ShopDemand.Row[] rows)
        {
            if (rows == null || rows.Length == 0) return Undefined;

            int sales = 0;
            int decided = 0;
            foreach (ShopDemand.Row row in rows)
            {
                if (row.Event == ShopDemand.EventSale) { sales++; decided++; }
                else if (row.Event == ShopDemand.EventLostSale) decided++;
            }
            return decided == 0 ? Undefined : RoundedPercent(sales, decided);
        }

        /// <summary>Metric four for one day: margin summed over the rows logged on it.</summary>
        public static int RevenueOnDay(ShopDemand.Row[] rows, int day)
        {
            if (rows == null) return 0;
            int margin = 0;
            foreach (ShopDemand.Row row in rows)
                if (row.Day == day) margin += row.Margin;
            return margin;
        }

        /// <summary>
        /// Metric four as a line: one point per day that logged a row, oldest first. Days with
        /// no rows are absent rather than zero-filled, so a gap in the line reads as a day the
        /// simulation never ran instead of a day the shop earned nothing.
        /// </summary>
        public static DayRevenue[] RevenueByDay(ShopDemand.Row[] rows)
        {
            if (rows == null || rows.Length == 0) return NoDays;

            var margins = new Dictionary<int, int>();
            var counts = new Dictionary<int, int>();
            var days = new List<int>();
            foreach (ShopDemand.Row row in rows)
            {
                if (!margins.ContainsKey(row.Day))
                {
                    margins[row.Day] = 0;
                    counts[row.Day] = 0;
                    days.Add(row.Day);
                }
                margins[row.Day] += row.Margin;
                counts[row.Day] += 1;
            }

            days.Sort();
            var line = new DayRevenue[days.Count];
            for (int i = 0; i < days.Count; i++)
                line[i] = new DayRevenue(days[i], margins[days[i]], counts[days[i]]);
            return line;
        }

        /// <summary>A whole percent of a over b, rounded, with a zero denominator refused.</summary>
        private static int RoundedPercent(int part, int whole) =>
            whole == 0 ? Undefined : RoundedDivide(part * 100, whole);

        /// <summary>
        /// Integer division rounded to nearest, away from zero on a tie, and symmetric about
        /// zero so a loss-making run is not quietly rounded toward profit.
        /// </summary>
        private static int RoundedDivide(int numerator, int denominator)
        {
            if (denominator == 0) return 0;
            int sign = (numerator < 0) == (denominator < 0) ? 1 : -1;
            long top = Math.Abs((long)numerator);
            long bottom = Math.Abs((long)denominator);
            return (int)(sign * ((top + bottom / 2) / bottom));
        }
    }
}
