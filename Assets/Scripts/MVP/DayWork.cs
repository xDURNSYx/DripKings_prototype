using System;

namespace DripKings.MVP
{
    /// <summary>
    /// Errands and deliveries off the paper: the floor under the economy.
    ///
    /// <para><b>What the queue item asks for, and the one word in it that had to give.</b>
    /// "Always available, covers fuel and repairs, never funds a shop, generous for
    /// beginners." Three of those four are facts this class can hold. The fourth cannot be
    /// held alongside the third: time is free — a player passes a day by pressing a button on
    /// the hub — so any wage that is always available and never refused funds a shop
    /// eventually, and "never" becomes a statement about patience rather than about the
    /// design. So the board is <i>relief</i> work: it is open to anyone holding less than
    /// <see cref="ReliefCeiling"/>, which is enough to get into the cheapest car in the paper
    /// and put the dearest part on it, and it offers nothing to anyone already past that.
    /// Every credit day work can ever produce is bounded by
    /// <see cref="HighestReachableBalance"/>, which the gate pins below
    /// <see cref="ClassifiedsMarket.MechanicShopPrice"/>. That makes "never funds a shop" a
    /// property rather than a tuning hope, and it is the beta one spec's own sentence —
    /// "enough to stay alive, never enough to climb. Climbing has to mean racing."</para>
    ///
    /// <para><b>A round a day, each.</b> Every job can be worked once per in-game day, and
    /// the save records the <i>day</i> it was last worked rather than a flag, so nothing has
    /// to notice a rollover and clear anything: the date is the token. That also gives the
    /// clock its first consequence. Until now a night cost nothing and earned nothing, so the
    /// hub's button was a counter a player could press and nothing more; a board that refills
    /// in the morning is a reason to let the day turn.</para>
    ///
    /// <para><b>Daylight hours, from the table rather than from an <c>if</c> here.</b> The
    /// hours come from <see cref="DayNightCycle"/>, and so does the line that explains a shut
    /// board, so the clock is worded in one place. This is the first lane the cycle table
    /// actually governs; everything in the game before it was open at every hour.</para>
    ///
    /// <para><b>Jobs carry stable ids from birth.</b> Part ownership is keyed off the
    /// catalogue index, which six runs have now flagged: inserting or reordering a listing
    /// rewrites what every existing save owns. A board that will grow — errands are content,
    /// and cheap content — must not repeat that, so what a save records is
    /// <c>Worked.&lt;id&gt;</c> and a reordered board cannot hand a player back a day they
    /// have already worked.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/> and the money moves through
    /// <see cref="ClassifiedsMarket.Receive"/>, the one credit verb, so an isolated run can
    /// ask what a day's work would do to a save without the player's save being in the blast
    /// radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class DayWork
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.DayWork.";

        /// <summary>Where the running total of day-work pay is written down.</summary>
        public const string EarnedKey = Prefix + "EarnedV1";

        /// <summary>
        /// Which lane of the day/night table this board is. Named here rather than looked up
        /// by the screens, so the hours, the reason a shut board gives and the app a player
        /// presses are all one row.
        /// </summary>
        public const DayNightCycle.Activity Lane = DayNightCycle.Activity.PaperJobs;

        /// <summary>One listing on the board: who wants what, and what it pays.</summary>
        public sealed class Job
        {
            internal Job(string id, string name, string description, int pay, int miles)
            {
                Id = id;
                Name = name;
                Description = description;
                Pay = pay;
                Miles = miles;
            }

            /// <summary>
            /// Stable name for this round, written into the save. Never an index: the board
            /// is content and content gets reordered, and a save keyed off a position hands
            /// the player back a different job's day.
            /// </summary>
            public string Id { get; }

            /// <summary>How the row is headed.</summary>
            public string Name { get; }

            /// <summary>The line under it: what the round actually is.</summary>
            public string Description { get; }

            /// <summary>What one round pays, in whole credits.</summary>
            public int Pay { get; }

            /// <summary>
            /// How far the round is driven, in whole miles. Stated per round rather than
            /// derived from <see cref="Pay"/>, which would have been the easy derivation and
            /// the wrong one: the lot shuffle pays best and is the shortest drive of the
            /// three, so pay is not a distance wearing another name. These figures are the
            /// run's judgement and neither doc names them.
            /// </summary>
            public int Miles { get; }
        }

        // Three rounds, cheapest first, so the board reads as a ladder within a day rather
        // than as three prices in no order. The figures are the run's judgement and neither
        // doc names them; what they are measured against is stated in the suite rather than
        // here, because an assertion that moves with the catalogue is worth more than a
        // comment that does not: one round never covers the cheapest part on its own, a full
        // day's board comes in under the opening allowance, and the board as a whole cannot
        // reach the shop. Ids are spelled once, here, and never derived from the name.
        private static readonly Job[] jobs =
        {
            new Job("parts-run", "PARTS COUNTER RUN",
                "Fetch a box from DAUTO ZONE and drop it at the garage.", 18, 4),
            new Job("beach-delivery", "FRONT BEACH DELIVERY",
                "Six drops along Front Beach Road before the traffic builds.", 28, 18),
            new Job("lot-shuffle", "DEALER LOT SHUFFLE",
                "Shift a dealer's trade-ins across the lot. Cash at the end of the day.", 40, 2)
        };

        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>How many rounds the board carries.</summary>
        public static int Count => jobs.Length;

        /// <summary>The round at that position, or null when out of range.</summary>
        public static Job At(int index) => IsValid(index) ? jobs[index] : null;

        /// <summary>Position of the round with that id, or -1. The only bridge back to an index.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < jobs.Length; i++)
                if (jobs[i].Id == id) return i;
            return -1;
        }

        /// <summary>What the best-paid round pays. The figure the money bound is built from.</summary>
        public static int HighestPay
        {
            get
            {
                int best = 0;
                for (int i = 0; i < jobs.Length; i++)
                    if (jobs[i].Pay > best) best = jobs[i].Pay;
                return best;
            }
        }

        /// <summary>What a whole day's board pays if every round is worked.</summary>
        public static int FullBoardPay
        {
            get
            {
                int total = 0;
                for (int i = 0; i < jobs.Length; i++) total += jobs[i].Pay;
                return total;
            }
        }

        /// <summary>
        /// What day work has paid this save, ever. Floors at nought, so a corrupt or
        /// hand-edited key reads as "none that we know of" rather than as a negative that
        /// would let the next round under-report. A counter, not a ceiling — the same call
        /// <see cref="TesterCredits.GrantedTotal"/> makes, and for the same reason: pay is
        /// indistinguishable from winnings once it is in the balance, and an economy report
        /// from a tester who lived off the board is unreadable without this figure.
        /// </summary>
        public static int Earned => Math.Max(0, Store.GetInt(EarnedKey, 0));

        /// <summary>
        /// The balance at which the board stops offering work: the cheapest car in the paper
        /// plus the dearest part fitted to it, at the prices <i>this</i> player pays.
        ///
        /// <para>Derived rather than typed, so it cannot drift away from the prices it is
        /// supposed to describe, and so it says something in words: day work keeps a player
        /// able to get into a cheap car and bolt a part on, and no further. It falls for a
        /// shop owner, whose parts are wholesale and whose labour is free — which is the beta
        /// one spec's "save the squeeze for players who already own a shop", arrived at by
        /// arithmetic rather than by a second rule.</para>
        /// </summary>
        public static int ReliefCeiling
        {
            get
            {
                int dearestPart = 0;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int fitted = ClassifiedsMarket.PartPrice(i) + ClassifiedsMarket.LaborPrice(i);
                    if (fitted > dearestPart) dearestPart = fitted;
                }
                return CarCatalog.CheapestAskingPrice + dearestPart;
            }
        }

        /// <summary>
        /// The most credits day work can ever leave in a balance: one round short of the
        /// ceiling, plus the best-paid round. Stated here rather than worked out by a suite,
        /// because it is the claim the whole design rests on — the gate holds it below the
        /// price of the mechanic shop, which is what makes "never funds a shop" a fact.
        /// </summary>
        public static int HighestReachableBalance => ReliefCeiling - 1 + HighestPay;

        /// <summary>Whether the board is open at all right now: the build and the clock.</summary>
        public static bool OpenNow => DayNightCycle.OpenNow(Lane);

        /// <summary>
        /// The day this round was last worked, or nought for never. A negative reads as
        /// never, following the clock's habit of recovering from a corrupt save rather than
        /// trusting it.
        /// </summary>
        public static int LastWorkedDay(int index) =>
            IsValid(index) ? Math.Max(0, Store.GetInt(WorkedKey(jobs[index].Id), 0)) : 0;

        /// <summary>
        /// Whether this round has already been worked today. A day recorded <i>ahead</i> of
        /// the clock — a save whose clock was reset — reads as not today, so a reset leaves
        /// the board open rather than locking it until the date catches up.
        /// </summary>
        public static bool WorkedToday(int index) =>
            IsValid(index) && LastWorkedDay(index) == SimulationClock.Day;

        /// <summary>How many rounds could be taken right now.</summary>
        public static int AvailableCount
        {
            get
            {
                int open = 0;
                for (int i = 0; i < jobs.Length; i++)
                    if (CanTake(i)) open++;
                return open;
            }
        }

        /// <summary>Whether this round can be taken right now.</summary>
        public static bool CanTake(int index) => WhyUnavailable(index) == null;

        /// <summary>
        /// Why this round cannot be taken, or null when it can. One line in the cue register:
        /// what is true, not what to do about it. The clock's half of it comes from
        /// <see cref="DayNightCycle.WhyShut"/> rather than being worded again here.
        /// </summary>
        public static string WhyUnavailable(int index)
        {
            if (!IsValid(index)) return "There is no such round on the board.";

            string shut = DayNightCycle.WhyShut(Lane);
            if (shut != null) return shut;

            if (WorkedToday(index))
                return "Already worked today. The board refills in the morning.";

            int balance = ClassifiedsMarket.Credits;
            if (balance >= ReliefCeiling)
                return "Day work is relief work. Nothing is going out while you hold " +
                       ReliefCeiling + " CR or more.";

            int pay = jobs[index].Pay;
            if (pay <= 0) return "That round pays nothing.";
            if (balance > int.MaxValue - pay) return "That pay will not fit in the balance.";
            if (Earned > int.MaxValue - pay) return "That pay will not fit in the day-work record.";
            return null;
        }

        /// <summary>
        /// The badge on a row, in two or three words. Kept beside
        /// <see cref="WhyUnavailable"/> rather than in the screen because they are two
        /// registers of one answer — a badge in a 100-pixel slot and a sentence in the notice
        /// line — and a screen writing its own badge would be a second opinion about whether
        /// a round is going.
        /// </summary>
        public static string StatusLabel(int index)
        {
            if (!IsValid(index)) return "";
            if (CanTake(index)) return "GOING";
            if (!OpenNow) return DayNightCycle.KeepsHours(Lane, DayPhase.Daytime) &&
                                 SimulationClock.Phase == DayPhase.Night
                ? "AT SUNRISE"
                : "CLOSED";
            if (WorkedToday(index)) return "DONE TODAY";
            if (ClassifiedsMarket.Credits >= ReliefCeiling) return "NOT SHORT";
            return "CLOSED";
        }

        /// <summary>
        /// What the board says about itself under the rows: what it is for, and what it has
        /// paid this save. Here rather than in the screen so the floor cannot be described
        /// one way on the tablet and another way wherever it is next drawn.
        /// </summary>
        public static string BoardNotice =>
            "Relief work, in daylight, one round each a day. It covers running costs, never a " +
            "business: nothing is going out above " + ReliefCeiling + " CR. Paid so far: " +
            Earned + " CR.";

        /// <summary>What the notice line says after a round is worked.</summary>
        public static string PaidNotice(int index)
        {
            Job job = At(index);
            return job == null
                ? ""
                : job.Name + " paid " + job.Pay + " CR. Day work has paid this save " +
                  Earned + " CR.";
        }

        /// <summary>
        /// Works one round and writes down that it was worked. Returns true only when credits
        /// actually moved.
        ///
        /// <para>The pay goes in before the record is written, so a refused
        /// <see cref="ClassifiedsMarket.Receive"/> leaves a player who has not been paid
        /// still able to work the round, and the counter can only ever under-report a round
        /// that half happened rather than claim one that did not. The only way Receive
        /// refuses is an overflow, which <see cref="WhyUnavailable"/> has already ruled
        /// out.</para>
        /// </summary>
        public static bool Take(int index)
        {
            if (!CanTake(index)) return false;

            Job job = jobs[index];
            if (!ClassifiedsMarket.Receive(job.Pay)) return false;

            Store.SetInt(WorkedKey(job.Id), SimulationClock.Day);
            Store.SetInt(EarnedKey, Earned + job.Pay);
            Store.Save();

            // The round was driven, so the miles go on the odometer here rather than being
            // left to whichever screen pressed the button: miles a caller has to remember to
            // add are miles that get forgotten, and a skill that unlocks on one screen and
            // not another is worse than no skill. The refusal is ignored on purpose - Drive
            // only ever refuses an overflow, and a save two billion miles in passed every
            // threshold in the catalogue a very long time ago, so an ignored refusal cannot
            // cost a player a skill they have not already earned.
            MechanicSkill.Drive(job.Miles);
            return true;
        }

        /// <summary>Forgets what this save has worked and earned. For a test wanting a clean board.</summary>
        public static void ClearRecord()
        {
            for (int i = 0; i < jobs.Length; i++)
                Store.DeleteKey(WorkedKey(jobs[i].Id));
            Store.DeleteKey(EarnedKey);
            Store.Save();
        }

        /// <summary>
        /// Every key this board writes, for a suite that has to put a real save back. The
        /// clock learned this lesson a run ago: four suites named its one key as a literal
        /// and would each have left the second one behind when it gained a phase.
        /// </summary>
        public static string[] Keys()
        {
            var keys = new string[jobs.Length + 1];
            for (int i = 0; i < jobs.Length; i++) keys[i] = WorkedKey(jobs[i].Id);
            keys[jobs.Length] = EarnedKey;
            return keys;
        }

        private static bool IsValid(int index) => index >= 0 && index < jobs.Length;

        private static string WorkedKey(string id) => Prefix + "Worked." + id;
    }
}
