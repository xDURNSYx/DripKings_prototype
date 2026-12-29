using System;

namespace DripKings.MVP
{
    /// <summary>
    /// What a stop costs. <see cref="StreetPolice"/> decided what happened; this prices it:
    /// a fine, a suspended licence, and a wreck - and only the third of those ever happens
    /// for a player who pulled over.
    ///
    /// <para><b>The two picks are different kinds of thing rather than two sizes of one.</b>
    /// The queue asks that "running and getting caught costs more than pulling over: heavier
    /// fines, suspension, worse wreck". Read as three escalations, that puts a ticket on one
    /// side and a ticket plus a ban plus a bent car on the other, which is what is built here.
    /// Pulling over is a roadside fine and nothing else; being caught is a heavier fine, a
    /// licence off the road for <see cref="SuspensionNights"/> nights, and a car in a worse
    /// state than anything a course can do to it. Getting away costs nothing at all - the
    /// price of running is the heat <see cref="StreetPolice.Run"/> already writes.</para>
    ///
    /// <para><b>Fines are priced off the stake, and capped by what the game can pay.</b> A
    /// share of what was on the line, because the stake is what drew them and because the
    /// stake is the half of this a player steers. But a share alone is a trap: a pink slip on
    /// the dearest car in the paper would fine a broke player more than the economy can
    /// produce in a month, and a punishment nobody can work off is not a punishment, it is the
    /// end of the save. So every fine is capped at a stated number of days of
    /// <see cref="DayWork.FullBoardPay"/> - the one income in this build that is always there,
    /// because the board is relief work and refills every morning. One day's board for a
    /// pull-over, <see cref="CaughtFineDaysCap"/> days for a catch. Derived rather than typed,
    /// so re-pricing the jobs moves the ceiling with them instead of making this a lie.</para>
    ///
    /// <para><b>A pull-over can never leave a debt, and that is load-bearing.</b> It is capped
    /// a second time, at what the player is actually holding: a roadside fine takes what is on
    /// you. Which means debt can only ever come from a catch, and a catch always imposes a ban
    /// - so "the licence stays off the road while anything is owed" needs no second flag and
    /// cannot leak a suspension out of a pull-over. The gate asserts both halves.</para>
    ///
    /// <para><b>What suspension blocks is the one real design decision here, and it is the
    /// legal circuit and nothing else.</b> Three answers were available. Blocking everything
    /// bricks the save: a suspended player with no income has no way back, which is the trap
    /// the repair item closed and the relief ceiling exists to prevent. Blocking the yard is
    /// self-defeating twice over - it would mean the law's punishment for street racing is
    /// that you may not street race, removing the tension instead of creating it, and it would
    /// strand a player whose only asset is a stake. Blocking
    /// <see cref="CircuitRacing"/> is the answer with teeth and no softlock: the sanctioned
    /// card is the best legal income in the build and a sanctioned card is exactly the thing
    /// you need a licence for, while <see cref="DayWork"/> stays open because it is the floor
    /// under the whole economy, and the tablet never shuts, so selling a car or a part back
    /// stays reachable at any hour. A suspended player is pushed toward the two things the
    /// game has always offered a broke one, and the one thing they lose is the thing they were
    /// caught abusing. That also keeps the circuit's own promise intact: there are still no
    /// police at a sanctioned race, there is a gate that reads your licence.</para>
    ///
    /// <para><b>The wreck is damage, not a rebuild.</b> It writes the condition down and
    /// nothing else, so it arrives at the shop as a bill through <see cref="CarRepair"/>
    /// rather than as a second currency, and it leaves no mark on the car's rebuild record
    /// because nobody rebuilt anything. Sized at twice
    /// <see cref="CarRepair.WorstImpactDamage"/>, so "worse wreck" is worse than the worst
    /// thing a course can do to a car, stated against that item's own scale rather than as a
    /// figure of its own.</para>
    ///
    /// <para><b>Nothing here is ticked.</b> The ban is a date the licence comes back, read
    /// against the clock, the way <see cref="StreetPolice.Heat"/> is read rather than stepped.
    /// A save left alone comes back legal without those nights being played, and no verb can
    /// forget to count one down.</para>
    ///
    /// <para><b>What this still cannot do is price a race, because there is no race.</b> Five
    /// runs have now said it: the yard's cars are parked blocks and the queue carries no item
    /// for the street race itself. So a fine is charged for a stake that was interrupted
    /// rather than for a race that was run, and the suspension takes away a circuit the player
    /// could have entered rather than one they were going to. The prices are real and the
    /// record is real; what they are attached to is still a handshake.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/>, so a suite can serve a season of bans
    /// without the player's save being in the blast radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PolicePenalty
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.Penalty.";

        /// <summary>What is still owed on fines, in whole credits.</summary>
        public const string OwedKey = Prefix + "Owed";

        /// <summary>
        /// The day the licence can come back. Nought for a save that has never been banned,
        /// which is also what makes a ban distinguishable from a debt that has been paid off.
        /// </summary>
        public const string SuspendedUntilKey = Prefix + "Suspended.Until";

        /// <summary>Every credit this save has handed over in fines. For the record line.</summary>
        public const string PaidKey = Prefix + "Paid";

        /// <summary>How many times the licence has been taken.</summary>
        public const string SuspensionsKey = Prefix + "Count.Suspended";

        /// <summary>What tonight's stop was fined, in whole credits.</summary>
        public const string ChargeKey = Prefix + "Charge";

        /// <summary>How much condition tonight's stop took off the car.</summary>
        public const string WreckKey = Prefix + "Charge.Wreck";

        /// <summary>The night that charge was written, so it expires with its night.</summary>
        public const string ChargeNightKey = Prefix + "Charge.Night";

        /// <summary>
        /// What share of the stake a roadside fine takes, per mille. Light, because pulling
        /// over is the pick that cooperates and the one the build should not punish into
        /// irrelevance - a player who always runs has learnt the wrong lesson from this item.
        /// </summary>
        public const int StoppedFinePermille = 150;

        /// <summary>
        /// What share of the stake a catch takes, per mille. Four times the roadside share,
        /// which is the "heavier fines" half of the queue item said as a ratio rather than as
        /// a second figure.
        /// </summary>
        public const int CaughtFinePermille = 600;

        /// <summary>How many days of the board a roadside fine can reach. One: it is a ticket.</summary>
        public const int StoppedFineDaysCap = 1;

        /// <summary>
        /// How many days of the board a catch can reach. A week of relief work is the worst
        /// hole this item is allowed to dig, because the board is what a player climbs out of
        /// it with and a fine deeper than that is a save nobody finishes.
        /// </summary>
        public const int CaughtFineDaysCap = 7;

        /// <summary>
        /// How many nights the licence is off the road for a catch. A judgement call: neither
        /// doc names a length. A week of no sanctioned racing is long enough to be felt across
        /// several of the card's daily redraws and short enough to be waited out.
        /// </summary>
        public const int SuspensionNights = 7;

        /// <summary>
        /// What a catch takes off the car's condition, in the same permille the repair item
        /// counts damage in. Twice the worst single impact a course can produce, so the queue's
        /// "worse wreck" is stated against that item's scale.
        /// </summary>
        public const int WreckDamage = CarRepair.WorstImpactDamage * 2;

        private static ISimulationStore Store => SimulationStore.Current;

        // ------------------------------------------------------------------- the prices

        /// <summary>
        /// The most a fine of that kind can be: that many days of a full board off the paper.
        /// Nought for an outcome nothing is charged for.
        /// </summary>
        public static int FineCeilingFor(StreetPolice.Outcome outcome)
        {
            int days = DaysCapFor(outcome);
            if (days <= 0) return 0;

            long board = (long)Math.Max(0, DayWork.FullBoardPay) * days;
            return board > int.MaxValue ? int.MaxValue : (int)board;
        }

        /// <summary>
        /// What that outcome costs for that stake, before the player's pocket is looked at.
        /// Pure, so the gate can sweep every stake in the paper against both picks without a
        /// save. Floored at a credit for anything chargeable, following the repair bill:
        /// a stop that cost nothing is a stop that did not happen.
        /// </summary>
        public static int FineOf(StreetPolice.Outcome outcome, int stakeValue)
        {
            int permille = PermilleFor(outcome);
            if (permille <= 0 || stakeValue <= 0) return 0;

            long share = (long)stakeValue * permille / 1000L;
            if (share < 1) share = 1;

            int ceiling = FineCeilingFor(outcome);
            if (ceiling <= 0) return 0;
            return share > ceiling ? ceiling : (int)share;
        }

        /// <summary>
        /// Whether an outcome can leave credits owed. Only a catch can, which is what lets the
        /// licence read "banned, or in debt" as one condition - see the class note.
        /// </summary>
        public static bool CanLeaveDebt(StreetPolice.Outcome outcome) =>
            outcome == StreetPolice.Outcome.Caught;

        // -------------------------------------------------------------------- the record

        /// <summary>What is still owed. Floors at nought, so a hand-edited save reads as clear.</summary>
        public static int Owed => Math.Max(0, Store.GetInt(OwedKey, 0));

        /// <summary>Whether anything is outstanding.</summary>
        public static bool InDebt => Owed > 0;

        /// <summary>Every credit handed over in fines on this save.</summary>
        public static int FinesPaid => Math.Max(0, Store.GetInt(PaidKey, 0));

        /// <summary>How many times the licence has been taken.</summary>
        public static int TimesSuspended => Math.Max(0, Store.GetInt(SuspensionsKey, 0));

        /// <summary>
        /// The day the ban can lift, or nought for a save that has never had one. A date
        /// recorded behind the clock reads as served rather than as a ban nobody can end.
        /// </summary>
        public static int SuspendedUntilDay => Math.Max(0, Store.GetInt(SuspendedUntilKey, 0));

        /// <summary>Whether the licence has ever been taken on this save.</summary>
        public static bool EverSuspended => SuspendedUntilDay > 0 || TimesSuspended > 0;

        /// <summary>
        /// Nights of the ban still to serve, before the debt is looked at. Nought once the
        /// date is behind the clock.
        /// </summary>
        public static int SuspensionNightsLeft =>
            Math.Max(0, SuspendedUntilDay - SimulationClock.Day);

        /// <summary>
        /// Whether the licence is off the road right now: the nights are not served, or
        /// something is still owed. One condition, written once, so no screen forms a second
        /// opinion about whether a player may enter a sanctioned event.
        /// </summary>
        public static bool Suspended => SuspensionNightsLeft > 0 || InDebt;

        /// <summary>
        /// Why the licence is no good, or null when it is. One line in the cue style: what is
        /// true, and - because a ban a player cannot see the end of reads as a broken game -
        /// what ends it.
        /// </summary>
        public static string WhyNoLicence()
        {
            int nights = SuspensionNightsLeft;
            if (nights > 0)
                return "Your licence is suspended for another " + nights +
                       (nights == 1 ? " night" : " nights") +
                       (InDebt ? ", and there is " + Owed + " CR of fines on it." : ".");
            if (InDebt)
                return "Your licence is held until the " + Owed + " CR of fines is paid.";
            return null;
        }

        /// <summary>
        /// What the licence is worth, in words, for a screen that wants to say so before a
        /// player drives anywhere. Carries figures, unlike
        /// <see cref="StreetPolice.HeatTell"/>: a ban is a fact a player is entitled to read
        /// exactly, where the heat is a gamble that stops being one the moment it is printed.
        /// </summary>
        public static string LicenceLine() =>
            WhyNoLicence() ?? (EverSuspended
                ? "Your licence is good again. Paid out so far: " + FinesPaid + " CR."
                : "Your licence is clean.");

        // ------------------------------------------------------------------ what it cost

        /// <summary>What tonight's stop was fined, or nought when it was not tonight's.</summary>
        public static int ChargedTonight =>
            Store.GetInt(ChargeNightKey, -1) == SimulationClock.Day
                ? Math.Max(0, Store.GetInt(ChargeKey, 0))
                : 0;

        /// <summary>How much condition tonight's stop took off the car.</summary>
        public static int WreckedTonight =>
            Store.GetInt(ChargeNightKey, -1) == SimulationClock.Day
                ? Math.Max(0, Store.GetInt(WreckKey, 0))
                : 0;

        /// <summary>
        /// What tonight's stop cost, in a sentence, for the notice slot the yard already
        /// draws. Empty when tonight carried no stop, so a quiet night says nothing rather
        /// than announcing that nothing happened.
        /// </summary>
        public static string ChargeLine()
        {
            if (Store.GetInt(ChargeNightKey, -1) != SimulationClock.Day) return "";

            string line = ChargedTonight > 0
                ? "Fined " + ChargedTonight + " CR."
                : "Nothing was charged.";

            if (InDebt) line += " " + Owed + " CR of it is still owed.";
            if (WreckedTonight > 0) line += " The car came off badly.";

            int nights = SuspensionNightsLeft;
            if (nights > 0)
                line += " Your licence is gone for " + nights +
                        (nights == 1 ? " night" : " nights") +
                        " - no sanctioned racing until it is back.";
            return line;
        }

        // -------------------------------------------------------------------- the verbs

        /// <summary>
        /// Prices a stop. Called by <see cref="StreetPolice.PullOver"/> and
        /// <see cref="StreetPolice.Run"/> rather than by a screen, which is the point: a price
        /// a caller has to remember to apply is a price that gets forgotten, and the gate can
        /// only prove that every stop costs something if no stop can go round this.
        ///
        /// <para>Returns what was actually charged. Writes nothing for an outcome nothing is
        /// charged for, except the night's record, so the notice line can say that running
        /// cost nothing rather than leaving the player to find out.</para>
        /// </summary>
        public static int Settle(StreetPolice.Outcome outcome, int stakeValue)
        {
            int fine = FineOf(outcome, stakeValue);
            int wreck = 0;

            if (outcome == StreetPolice.Outcome.Caught)
            {
                Suspend();
                wreck = Wreck();
            }

            int charged = Charge(fine, CanLeaveDebt(outcome));
            Store.SetInt(ChargeKey, charged);
            Store.SetInt(WreckKey, wreck);
            Store.SetInt(ChargeNightKey, SimulationClock.Day);
            Store.Save();
            return charged;
        }

        /// <summary>
        /// Pays something off what is owed. Takes the smaller of what was asked, what is owed
        /// and what is in the pocket, so a part payment is a real move for a player working
        /// their way back rather than an all-or-nothing wall. Returns what was handed over.
        ///
        /// <para>Refuses a negative amount and writes nothing when it refuses, following the
        /// market's verbs. Pass <see cref="int.MaxValue"/> to clear as much as the balance
        /// covers.</para>
        /// </summary>
        public static int PayOff(int amount)
        {
            if (amount <= 0) return 0;

            int owed = Owed;
            int pay = Math.Min(Math.Min(amount, owed), ClassifiedsMarket.Credits);
            if (pay <= 0) return 0;
            if (!ClassifiedsMarket.TrySpend(pay)) return 0;

            Store.SetInt(OwedKey, owed - pay);
            Add(PaidKey, pay);
            Store.Save();
            return pay;
        }

        /// <summary>Clears as much of the debt as the balance covers.</summary>
        public static int PayOff() => PayOff(int.MaxValue);

        /// <summary>
        /// Whether the whole debt can be cleared right now. For a screen deciding whether to
        /// offer the button at all.
        /// </summary>
        public static bool CanClearDebt => InDebt && ClassifiedsMarket.Credits >= Owed;

        // ----------------------------------------------------------------- housekeeping

        /// <summary>Forgets every fine and ban on this save. For a test wanting a clean licence.</summary>
        public static void ClearRecord()
        {
            foreach (string key in Keys()) Store.DeleteKey(key);
            Store.Save();
        }

        /// <summary>
        /// Every key a penalty writes, listed here rather than in the suites - the lesson the
        /// clock taught, where four suites each named one key as a literal and would each have
        /// left the second behind.
        /// </summary>
        public static string[] Keys() =>
            new[]
            {
                OwedKey, SuspendedUntilKey, PaidKey, SuspensionsKey,
                ChargeKey, WreckKey, ChargeNightKey
            };

        // ------------------------------------------------------------------- the innards

        private static int PermilleFor(StreetPolice.Outcome outcome)
        {
            switch (outcome)
            {
                case StreetPolice.Outcome.PulledOver: return StoppedFinePermille;
                case StreetPolice.Outcome.Caught: return CaughtFinePermille;
                default: return 0;
            }
        }

        private static int DaysCapFor(StreetPolice.Outcome outcome)
        {
            switch (outcome)
            {
                case StreetPolice.Outcome.PulledOver: return StoppedFineDaysCap;
                case StreetPolice.Outcome.Caught: return CaughtFineDaysCap;
                default: return 0;
            }
        }

        /// <summary>
        /// Takes the fine. What the pocket will not cover becomes debt when the outcome allows
        /// one, and is simply forgiven when it does not - which is what makes a roadside fine
        /// "what is on you" rather than a ban in disguise.
        /// </summary>
        private static int Charge(int fine, bool mayOwe)
        {
            if (fine <= 0) return 0;

            int paid = Math.Min(fine, ClassifiedsMarket.Credits);
            if (paid > 0 && !ClassifiedsMarket.TrySpend(paid)) return 0;
            if (paid > 0) Add(PaidKey, paid);

            int shortfall = fine - paid;
            if (mayOwe && shortfall > 0) Add(OwedKey, shortfall);
            return paid;
        }

        /// <summary>
        /// Takes the licence for <see cref="SuspensionNights"/> nights from tonight. A ban laid
        /// over a ban that is still running extends it from tonight rather than stacking, so
        /// two bad nights in a row cannot compound into a save nobody waits out.
        /// </summary>
        private static void Suspend()
        {
            long until = (long)SimulationClock.Day + SuspensionNights;
            Store.SetInt(SuspendedUntilKey,
                until > int.MaxValue ? int.MaxValue : (int)until);
            Add(SuspensionsKey, 1);
            Store.Save();
        }

        /// <summary>
        /// Bends the vehicle being driven. Returns how much condition came off, which is nought
        /// for a car already at the bottom. Writes no rebuild record: nobody rebuilt anything,
        /// and a wreck that quietly aged the car's history would price the next repair twice.
        ///
        /// <para>The vehicle the player is in, which since the tenure seam may be a hire: a
        /// night that ends badly in a hired car bends the hired car. Reading
        /// <see cref="CarOwnership.ActiveCarId"/> would have put the damage on whatever sat in
        /// the garage and left the car actually in the chase untouched — and
        /// <see cref="CarRepair.IsRepairable"/>, already asked one line down, refuses a player
        /// on foot, so a fare that meets the police costs a fine and no panel work.</para>
        /// </summary>
        private static int Wreck()
        {
            string id = CarOwnership.DrivenVehicleId;
            if (!CarRepair.IsRepairable(id)) return 0;

            int current = CarOwnership.ConditionOf(id);
            int next = Math.Max(0, current - WreckDamage);
            if (next == current) return 0;

            return CarOwnership.SetConditionOf(id, next) ? current - next : 0;
        }

        private static void Add(string key, int amount)
        {
            if (amount <= 0) return;
            int had = Math.Max(0, Store.GetInt(key, 0));
            if (had > int.MaxValue - amount) return;
            Store.SetInt(key, had + amount);
        }
    }
}
