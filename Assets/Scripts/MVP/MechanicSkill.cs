using System;

namespace DripKings.MVP
{
    /// <summary>
    /// What the player has learned to do with a spanner, and the miles that taught them.
    ///
    /// <para><b>The item, and the word in it that had no backing.</b> "Simple installs unlock
    /// as miles accumulate. Heavier jobs stay with the shops until the player owns one." Two
    /// halves, and the first one named something this build did not have: nothing in the
    /// project counted a mile. The only "miles" in the codebase before this class was
    /// <c>MvpRaceRestart.MilesPerHour</c>, which converts a velocity for a speed readout and
    /// accumulates nothing. So this class carries the odometer, and the two verbs that resolve
    /// having driven somewhere call it.</para>
    ///
    /// <para><b>Miles are added from inside the verbs, not by their callers.</b>
    /// <see cref="DayWork.Take"/> and <see cref="CircuitRacing.Settle"/> call
    /// <see cref="Drive"/> as their last act, the way a stop calls its own price in
    /// <see cref="PolicePenalty"/>. Miles a caller has to remember to add are miles that get
    /// forgotten, and a skill that unlocks for some players and not others depending on which
    /// screen they pressed is worse than no skill at all. Every round on the board and every
    /// event on the card states its own distance, so re-pricing the board does not silently
    /// re-pace the skill.</para>
    ///
    /// <para><b>Simple and heavy are derived from the catalogue's own labour figures, not
    /// typed.</b> The dividing line is the midpoint between the lightest and the heaviest
    /// labour charge in <see cref="ClassifiedsMarket"/>; at or below it is a driveway job,
    /// above it is a shop job. That is a judgement call and neither doc names it, but the
    /// alternative - a bool on each entry - would have let a later listing say nothing and be
    /// read as simple, which is the same trap fitment was given a stated enum to avoid.
    /// Derived also means it says something in words: a job is heavy <i>relative to the
    /// hardest job in the book</i>, so re-pricing labour moves the line with it rather than
    /// leaving a flag behind that describes last month's catalogue. The suite holds the one
    /// property that makes the item demonstrable at all - that the catalogue carries at least
    /// one of each - so a book that drifted to all-simple fails there rather than shipping an
    /// item whose second sentence is about nothing.</para>
    ///
    /// <para><b>A skill and a free fitting are different questions, and this class answers
    /// them separately.</b> <see cref="CanSelfInstall"/> is about the player's hands:
    /// miles only, simple jobs only, and never true for a heavy job however far the car has
    /// been driven. <see cref="NoLabourCharge"/> is about the bill, and a shop owner pays
    /// nothing for anything because the job is done on their own lift. Folding the two
    /// together would have made "heavier jobs stay with the shops" unsayable: a shop owner
    /// would have read as having learned a job they have in fact bought their way out of.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/>, so a tuning run's odometer cannot
    /// reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class MechanicSkill
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.Skill.";

        /// <summary>Where the odometer is written down.</summary>
        public const string MilesKey = Prefix + "MilesV1";

        /// <summary>
        /// Miles of driving needed per credit of labour before a simple job can be done at
        /// home. This run's judgement; neither doc names a figure. What it is measured
        /// against is asserted in the suite rather than stated here - that the first skill is
        /// days of driving away rather than hours, and that the whole ladder is reachable -
        /// because an assertion that moves with the board is worth more than a comment that
        /// does not.
        /// </summary>
        public const int MilesPerLabourCredit = 10;

        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>
        /// How far this save has driven. Floors at nought, so a corrupt or hand-edited key
        /// reads as "none that we know of" rather than as a negative that would put an
        /// already-earned skill back behind a threshold.
        /// </summary>
        public static int Miles => Math.Max(0, Store.GetInt(MilesKey, 0));

        /// <summary>
        /// Writes down miles driven. Mirrors <see cref="ClassifiedsMarket.Receive"/>: a
        /// non-positive figure or one that would overflow the odometer is refused outright
        /// and nothing is written, rather than clamped.
        ///
        /// <para>Public because the board and the card call it from outside this class, the
        /// same way they pay through the one credit verb. Nothing else should: a screen that
        /// awarded miles would be a second answer to the question of what counts as driving.</para>
        /// </summary>
        public static bool Drive(int miles)
        {
            if (miles <= 0) return false;
            int driven = Miles;
            if (miles > int.MaxValue - driven) return false; // Refuse rather than wrap.
            Store.SetInt(MilesKey, driven + miles);
            Store.Save();
            return true;
        }

        /// <summary>
        /// The labour charge at or below which a job can be learned: the midpoint between the
        /// cheapest and dearest labour in the catalogue, rounded down.
        ///
        /// Read off <see cref="ClassifiedsMarket.RetailLaborPrice"/> rather than
        /// <see cref="ClassifiedsMarket.LaborPrice"/>, which is not a style preference: the
        /// discounted figure asks this class whether the job is free, so reading it here
        /// would be an unbounded recursion rather than a wrong answer.
        /// </summary>
        public static int SimpleLabourLimit
        {
            get
            {
                int lightest = int.MaxValue;
                int heaviest = 0;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int labour = ClassifiedsMarket.RetailLaborPrice(i);
                    if (labour < lightest) lightest = labour;
                    if (labour > heaviest) heaviest = labour;
                }
                if (lightest == int.MaxValue) return 0; // An empty catalogue teaches nothing.
                return (lightest + heaviest) / 2;
            }
        }

        /// <summary>A driveway job: one the player can learn. False for anything that is not a listing.</summary>
        public static bool IsSimple(int index) =>
            ClassifiedsMarket.IsListing(index) &&
            ClassifiedsMarket.RetailLaborPrice(index) <= SimpleLabourLimit;

        /// <summary>A shop job: one no amount of driving will teach. False for anything that is not a listing.</summary>
        public static bool IsHeavy(int index) =>
            ClassifiedsMarket.IsListing(index) && !IsSimple(index);

        /// <summary>
        /// Miles needed before this job can be done at home, or -1 when driving will never do
        /// it - a heavy job, or an index that is not a listing. Nothing rather than a refusal,
        /// following the market's habit of answering an impossible question with nothing.
        /// </summary>
        public static int MilesToUnlock(int index) =>
            IsSimple(index) ? ClassifiedsMarket.RetailLaborPrice(index) * MilesPerLabourCredit : -1;

        /// <summary>
        /// Miles still to drive before this job can be done at home: nought once it can be,
        /// and -1 when driving will never do it. The figure a screen needs to tell a player
        /// what they are working towards.
        /// </summary>
        public static int MilesRemaining(int index)
        {
            int needed = MilesToUnlock(index);
            if (needed < 0) return -1;
            int owing = needed - Miles;
            return owing > 0 ? owing : 0;
        }

        /// <summary>
        /// Whether the player has learned to fit this part themselves. Miles only: owning a
        /// shop buys the job, it does not teach it, which is what keeps "heavier jobs stay
        /// with the shops" a sentence about skill rather than about price.
        /// </summary>
        public static bool CanSelfInstall(int index)
        {
            int needed = MilesToUnlock(index);
            return needed >= 0 && Miles >= needed;
        }

        /// <summary>
        /// Whether fitting this part costs nothing: the player's own hands, or their own
        /// shop. The one answer <see cref="ClassifiedsMarket.LaborPrice"/> asks.
        ///
        /// <para>The shop half is <see cref="ClassifiedsMarket.RunsShop"/> rather than the deed,
        /// because a lift is used by whoever holds the keys: a tenant fits on the lift they
        /// rent, and a landlord who has let the place out is a customer in it again.</para>
        /// </summary>
        public static bool NoLabourCharge(int index) =>
            ClassifiedsMarket.IsListing(index) &&
            (CanSelfInstall(index) || ClassifiedsMarket.RunsShop);

        /// <summary>
        /// Who is fitting this part, in its own right. The words live here rather than in a
        /// screen, so the paper and the service page cannot spell them two ways - the habit
        /// <see cref="ClassifiedsMarket.FitmentLabel"/> set.
        /// </summary>
        public static string FitterLabel(int index)
        {
            if (!ClassifiedsMarket.IsListing(index)) return string.Empty;
            if (CanSelfInstall(index)) return "YOU CAN FIT THIS";
            if (ClassifiedsMarket.RunsShop) return "YOUR SHOP FITS THIS";
            if (IsHeavy(index)) return "SHOP JOB";
            return MilesRemaining(index) + " MI TO LEARN";
        }

        /// <summary>How far this save has driven, as a line for a screen.</summary>
        public static string OdometerLine => Miles + " MI DRIVEN";

        /// <summary>Forgets the odometer. For a test wanting a save that has never driven.</summary>
        public static void ClearRecord()
        {
            Store.DeleteKey(MilesKey);
            Store.Save();
        }

        /// <summary>
        /// Every key this class writes, for a suite that has to put a real save back. One so
        /// far; a list rather than the constant because the board and the card both learned
        /// that lesson the hard way when the clock gained a second key.
        /// </summary>
        public static string[] Keys() => new[] { MilesKey };
    }
}
