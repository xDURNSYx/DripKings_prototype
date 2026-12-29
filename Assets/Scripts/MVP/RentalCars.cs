using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The rental counter: a fleet a player can take a car from, a fee for every day it stays
    /// out, and the hand-back. The third FREE ROAM piece, and the half of it this run took -
    /// the queue item told the run to size itself before starting, and the hire plus the fee
    /// is the seam the item named.
    ///
    /// <para><b>A hire is a liability and never an asset, and that is enforced one level down
    /// rather than here.</b> <see cref="CarOwnership.TryHire"/> writes the hire onto its own
    /// keys and never onto the roster, so a hire cannot reach <c>Roster()</c>,
    /// <see cref="CarOwnership.Count"/>, <see cref="CarOwnership.FleetValue"/>,
    /// <see cref="CarOwnership.TrySell"/> or <see cref="PinkSlip"/> - it is not property, so
    /// there is nothing to sell or stake. This class adds a catalogue and a price to that
    /// arrangement and is careful not to widen it: nothing here writes an owned key.</para>
    ///
    /// <para><b>The fee is arithmetic over the day counter, not a key per day.</b> It follows
    /// <see cref="PropertyLeases"/> exactly - one key saying which day the hire is settled to,
    /// and what is owed is the days since - because the per-record shape is the one that cost
    /// this project 866 seconds a sweep once, and because a fee held as a running total would
    /// have to be written by somebody on every roll or be silently wrong. Nothing accrues
    /// while no one is looking; the arithmetic is the same whoever asks and whenever.</para>
    ///
    /// <para><b>Rent starts the day after the keys change hands</b>, which is the lease's rule
    /// and is kept here so the two read the same way: taking a car out and letting one day roll
    /// costs one day, not two. Nothing is spent at the counter, so a hire needs no deposit -
    /// what is checked is that the balance could cover a day of it, because a hire taken on an
    /// empty balance is a control that works once.</para>
    ///
    /// <para><b>What this piece does not do, and says so on its page.</b> A car handed back
    /// bent costs nothing. <see cref="CarRepair"/> already prices a knock and
    /// <see cref="CarValuation"/> already holds the repaired-value floor, so the bill has
    /// somewhere to come from - but settling it is the next queue piece, and a page implying a
    /// damage charge that no verb takes would be the dead-end control <c>CUES</c> exists to
    /// stop.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class RentalCars
    {
        /// <summary>Key prefix. Public so a suite can put the player's save back.</summary>
        public const string Prefix = "DripKings.Rental.";

        /// <summary>
        /// The day the hire out right now is settled to. One key, not one per day and not one
        /// per vehicle: only one car is ever out, because
        /// <see cref="CarOwnership.TryHire"/> refuses a second.
        /// </summary>
        public const string PaidToKey = Prefix + "PaidToV1";

        /// <summary>Lifetime fees this save has paid the counter, for the figures line.</summary>
        public const string FeesPaidKey = Prefix + "FeesPaidV1";

        /// <summary>How many cars this save has taken out, for the same reason.</summary>
        public const string HiresKey = Prefix + "HiresV1";

        /// <summary>
        /// The most days one <see cref="SettleDueDays"/> will charge for. Takes its figure
        /// from <see cref="PropertyLeases.MaxCatchUpDays"/>, and deliberately does not take
        /// its position: the lease caps what is <i>owed</i>, and this caps only what one
        /// settle <i>charges</i>.
        ///
        /// <para><b>The difference is a dead end, and it was found by writing the test rather
        /// than by reading the code.</b> A lease that goes unpaid ends in eviction, so a bill
        /// capped below the debt simply forgives the rest. A hire has nothing to repossess and
        /// cannot go back until it is cleared - so a capped <i>bill</i> would have left a save
        /// that sat out more than a year holding a car it could never return, however much
        /// money it had: every settle would clear the cap, the page would say the cap was all
        /// that was owed, and the hand-back would refuse for the days the cap hid. So the debt
        /// is the truth and the cap is on the charge, which bounds what one roll of the clock
        /// can take without bounding what a player is able to pay off.</para>
        /// </summary>
        public const int MaxCatchUpDays = 365;

        /// <summary>One car on the counter: what it is, and what a day of it costs.</summary>
        public struct Vehicle
        {
            /// <summary>
            /// Spelled here and never derived from the name or the position, the habit
            /// <c>DayWork</c> and <c>StreetHangout</c> both have: this id is written into the
            /// save as the hired vehicle, and a fleet that got reordered would otherwise hand
            /// a player back a different car.
            /// </summary>
            public readonly string Id;

            /// <summary>How the row is headed, and what the hire is called everywhere after.</summary>
            public readonly string Name;

            /// <summary>The line under it.</summary>
            public readonly string Description;

            /// <summary>
            /// What the body is worth. Handed to <see cref="CarOwnership.TryHire"/>, which is
            /// what makes the valuation, the repair bill and the fitment counter answer about
            /// this car rather than about the one in the player's name.
            /// </summary>
            public readonly int BodyValue;

            /// <summary>What shape it is in when it leaves the counter.</summary>
            public readonly int Condition;

            /// <summary>Which body it is, which is what decides what fits it.</summary>
            public readonly CarCatalog.BodyClass Body;

            /// <summary>What one day out costs, in whole credits.</summary>
            public readonly int DailyFee;

            public Vehicle(string id, string name, string description, int bodyValue,
                int condition, CarCatalog.BodyClass body, int dailyFee)
            {
                Id = id;
                Name = name;
                Description = description;
                BodyValue = bodyValue;
                Condition = condition;
                Body = body;
                DailyFee = dailyFee;
            }
        }

        // Three cars, cheapest first, so the counter reads as a ladder rather than as three
        // prices in no order - the habit the day-work board and the paper's cars both have.
        // Two things about these figures are measured in the suite rather than asserted here,
        // because an assertion that moves with the catalogue is worth more than a comment that
        // does not. The dearest day out comes in under the cheapest round on the day-work
        // board, so one round of work always clears one day of hire and a player can never be
        // billed into a corner. And no id here is a car the paper sells, because a hire whose
        // id the player can come to own would read back as no hire at all -
        // CarOwnership.HiredVehicleId refuses an id on the roster.
        private static readonly Vehicle[] Fleet =
        {
            new Vehicle("rental-runabout", "COUNTER RUNABOUT",
                "Base of the fleet. Dented bumper, full tank, nobody asks questions.",
                180, CarCatalog.UsedCondition, CarCatalog.BodyClass.Coupe, 6),
            new Vehicle("rental-saloon", "COUNTER SALOON",
                "Four doors and a boot. The one they give you when the runabout is out.",
                450, CarCatalog.CleanCondition, CarCatalog.BodyClass.Sedan, 10),
            new Vehicle("rental-sport", "COUNTER SPORT COUPE",
                "Weekend rate, weekend car. Back by closing on Monday.",
                1000, CarCatalog.ShowroomCondition, CarCatalog.BodyClass.Coupe, 16)
        };

        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>How many cars the counter carries.</summary>
        public static int Count => Fleet.Length;

        /// <summary>Whether a position names a car on the counter.</summary>
        public static bool IsValid(int index) => index >= 0 && index < Fleet.Length;

        /// <summary>The car at that position, or a default one.</summary>
        public static Vehicle Get(int index) => IsValid(index) ? Fleet[index] : default;

        /// <summary>Position of the car with that id, or -1. The only bridge back to an index.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < Fleet.Length; i++)
                if (Fleet[i].Id == id) return i;
            return -1;
        }

        /// <summary>The id of the car at that position, or the empty string.</summary>
        public static string IdOf(int index) => IsValid(index) ? Fleet[index].Id : string.Empty;

        /// <summary>What that car is called.</summary>
        public static string NameOf(int index) => IsValid(index) ? Fleet[index].Name : string.Empty;

        /// <summary>What a day of that car costs.</summary>
        public static int DailyFeeOf(int index) =>
            IsValid(index) ? Mathf.Max(0, Fleet[index].DailyFee) : 0;

        /// <summary>The dearest day on the counter, which is what the suite measures the board against.</summary>
        public static int DearestDailyFee
        {
            get
            {
                int dearest = 0;
                for (int i = 0; i < Fleet.Length; i++)
                    if (Fleet[i].DailyFee > dearest) dearest = Fleet[i].DailyFee;
                return dearest;
            }
        }

        // ------------------------------------------------------------------ what is out

        /// <summary>
        /// Which car of this counter's is out, or -1. Derived from
        /// <see cref="CarOwnership.HiredVehicleId"/> rather than held in a key of its own,
        /// because a second answer to "what is on hire" is a second answer that can disagree
        /// with the first - and the one that decides what the player is driving is that one.
        /// </summary>
        public static int OnHireIndex => IndexOf(CarOwnership.HiredVehicleId);

        /// <summary>Whether a car from this counter is out.</summary>
        public static bool HasHire => OnHireIndex >= 0;

        /// <summary>
        /// Whether a vehicle is on hire that this counter did not let: a hand-edited save, or a
        /// hire minted straight through <see cref="CarOwnership.TryHire"/> by a test.
        ///
        /// <para><b>It is read rather than ignored because ignoring it is a dead end.</b>
        /// <see cref="CarOwnership.TryHire"/> refuses a second hire while one is out, so a
        /// player holding a vehicle this counter cannot price could neither hire nor - if the
        /// return were gated on a fee this counter knows - hand anything back. So
        /// <see cref="TryReturn"/> takes back whatever is out and charges only for what it
        /// let, and the page says which case it is looking at.</para>
        /// </summary>
        public static bool HasUnknownHire => CarOwnership.HasHire && !HasHire;

        /// <summary>What a day of the car that is out costs, or nought when none is.</summary>
        public static int DailyFee => HasHire ? DailyFeeOf(OnHireIndex) : 0;

        /// <summary>
        /// The last day the hire out right now is settled to. Reads as today when the key is
        /// absent rather than as nought, which is the difference between a save that recovers
        /// forward and one that presents a bill for every day since day zero. The same
        /// forward-recovery <see cref="SimulationClock.Day"/> and
        /// <see cref="CarOwnership.DrivenTenure"/> both have.
        /// </summary>
        public static int PaidToDay =>
            HasHire ? Mathf.Max(0, Store.GetInt(PaidToKey, SimulationClock.Day)) : 0;

        /// <summary>
        /// How many days of fee are outstanding on that date, uncapped - this is the debt, not
        /// what one settle will charge for it. Nought when nothing of this counter's is out,
        /// and nought on the day a car is taken: the fee starts the day after the keys change
        /// hands, so a hire taken and returned the same day is free and one that sees a single
        /// roll costs one day. See <see cref="MaxCatchUpDays"/> for why the cap is on the
        /// charge rather than here.
        /// </summary>
        public static int DaysDueOn(int day)
        {
            if (!HasHire) return 0;
            int paidTo = PaidToDay;
            return day <= paidTo ? 0 : day - paidTo;
        }

        /// <summary>How many days of fee are outstanding today.</summary>
        public static int DaysDue => DaysDueOn(SimulationClock.Day);

        /// <summary>
        /// What is owed on the counter right now, in whole credits. Saturates rather than
        /// wrapping: a hand-edited date far enough out would otherwise multiply into a
        /// negative bill, which is the one arithmetic result a refusal cannot be written
        /// against.
        /// </summary>
        public static int FeeDue
        {
            get
            {
                int days = DaysDue;
                int fee = DailyFee;
                if (days <= 0 || fee <= 0) return 0;
                return days > int.MaxValue / fee ? int.MaxValue : days * fee;
            }
        }

        /// <summary>Lifetime fees this save has paid the counter.</summary>
        public static int FeesPaid => Mathf.Max(0, Store.GetInt(FeesPaidKey, 0));

        /// <summary>How many cars this save has taken out.</summary>
        public static int Hires => Mathf.Max(0, Store.GetInt(HiresKey, 0));

        // -------------------------------------------------------------------- the verbs

        /// <summary>
        /// Why that car cannot be taken out right now, in the counter's own words, or null
        /// when it can. One place rather than a condition on each screen, so the button a
        /// player sees and the refusal they would get cannot disagree - the arrangement
        /// <see cref="PropertyLeases.WhyNotLeasable"/> and
        /// <see cref="PropertyListings.WhyUnavailable"/> both already have.
        /// </summary>
        public static string WhyNotHirable(int index)
        {
            if (!IsValid(index)) return "That is not a car on the counter.";
            if (CarOwnership.HasHire)
                return HasHire
                    ? NameOf(OnHireIndex) + " is already out. One car at a time."
                    : "A hire is already out. Bring it back first.";
            if (CarOwnership.Owns(Fleet[index].Id))
                return Fleet[index].Name + " is already on your roster.";
            if (ClassifiedsMarket.Credits < DailyFeeOf(index))
                return Fleet[index].Name + " wants " + DailyFeeOf(index) + " CR a day and the " +
                       "balance will not cover the first one.";
            return null;
        }

        /// <summary>Whether a press on HIRE would do something.</summary>
        public static bool CanHire(int index) => WhyNotHirable(index) == null;

        /// <summary>
        /// Takes a car off the counter and puts the player in it. The fee runs from tomorrow.
        ///
        /// <para><b>Nothing is spent here, and that is the lease's rule rather than an
        /// oversight</b> - a hire with no deposit is what makes it the route for a player who
        /// cannot reach a purchase price. What is checked is that they could pay a day of
        /// it.</para>
        ///
        /// <para>The settle-to day is written before the tenure, so a
        /// <see cref="CarOwnership.TryHire"/> that refused would leave a stale day behind and
        /// no hire to bill it against - which <see cref="PaidToDay"/> answers nought for,
        /// because it asks whether a car is out before it reads the key at all. The other
        /// order would leave a hire out with no settle day, reading as today, which is the
        /// same answer by luck rather than by construction.</para>
        /// </summary>
        public static bool TryHire(int index)
        {
            if (!CanHire(index)) return false;

            Vehicle car = Fleet[index];
            Store.SetInt(PaidToKey, SimulationClock.Day);
            // The name goes with the other three facts. Without it NameOf falls through to the
            // catalogue of cars for sale, misses, and hands every screen the raw id - so a
            // player in a hire read "Driving rental-sport" on MY CARS and at the bodywork
            // counter. See CarOwnership.HiredNameKey.
            if (!CarOwnership.TryHire(car.Id, car.BodyValue, car.Body, car.Condition,
                    car.Name))
            {
                Store.DeleteKey(PaidToKey);
                return false;
            }

            Store.SetInt(HiresKey, SafeAdd(Hires, 1));
            Store.Save();
            return true;
        }

        /// <summary>
        /// Charges for every whole day the hire has been out since it was last settled, and
        /// moves the settled-to day with each one it pays for. Returns how many days it
        /// settled, which is nought when nothing is out, nothing is owed, or the balance will
        /// not cover the next day.
        ///
        /// <para><b>Called by the hub when a player lets the clock run on</b>, after the
        /// forecourt's takings and after the rent, because this is the third thing time costs
        /// and the thinnest balance should meet them in that order: a business lost to rent is
        /// worth more than a day of a car. Idempotent per day, like the other two, so the only
        /// thing that can go wrong in calling it is nothing.</para>
        ///
        /// <para><b>A day it cannot pay for is left owed rather than taken by force or
        /// forgiven.</b> A lease ends in eviction because there is a business to take back; a
        /// hire has nothing to repossess in this piece, so arrears stand, the page says what
        /// they are, and <see cref="TryReturn"/> will not take the keys until they are cleared.
        /// That is not a corner: the loaner is always in the yard and the day-work board always
        /// pays more for a round than the dearest day on this counter costs, so a player with
        /// nothing can always work their way out of it.</para>
        /// </summary>
        public static int SettleDueDays()
        {
            if (!HasHire) return 0;

            int fee = DailyFee;
            int settled = 0;
            // The cap sits here and not on the debt - see MaxCatchUpDays. One roll of the
            // clock can take at most a year of fees out of a balance; what the cap leaves
            // behind is still owed and still shown.
            int due = Mathf.Min(MaxCatchUpDays, DaysDue);
            for (int i = 0; i < due; i++)
            {
                if (fee > 0 && !ClassifiedsMarket.TrySpend(fee)) break;
                Store.SetInt(PaidToKey, PaidToDay + 1);
                Store.SetInt(FeesPaidKey, SafeAdd(FeesPaid, fee));
                settled++;
            }

            if (settled > 0) Store.Save();
            return settled;
        }

        /// <summary>
        /// Why the keys cannot go back right now, or null when they can. Separate from
        /// <see cref="WhyNotHirable"/> because they refuse for opposite reasons, and spelled
        /// once for the same reason that one is.
        /// </summary>
        public static string WhyNotReturnable
        {
            get
            {
                if (!CarOwnership.HasHire) return "Nothing is out on hire.";
                if (!HasHire) return null;
                if (FeeDue > 0 && ClassifiedsMarket.Credits < FeeDue)
                    return NameOf(OnHireIndex) + " owes " + FeeDue + " CR for " + DaysDue +
                           " day" + (DaysDue == 1 ? "" : "s") + " and the balance will not " +
                           "cover it.";
                return null;
            }
        }

        /// <summary>Whether a press on RETURN would do something.</summary>
        public static bool CanReturn => CarOwnership.HasHire && WhyNotReturnable == null;

        /// <summary>
        /// Hands the car back: settles what is owed, then ends the hire and tears up the day.
        ///
        /// <para><b>It takes back a vehicle this counter did not let, without charging for
        /// it.</b> See <see cref="HasUnknownHire"/>: refusing one would leave a save holding a
        /// car it could neither price nor return, and a counter that can only take back its own
        /// paperwork is a dead end wearing a tidy rule.</para>
        ///
        /// <para><b>Damage is not settled here, and the page says so.</b> A car brought back
        /// bent costs nothing in this piece. That is the next queue piece and deliberately not
        /// quietly half-done: the condition is on the hire's own key and
        /// <see cref="CarRepair.TotalBill"/> would price it today, so what the next run adds is
        /// the charge and the refusal, not the arithmetic.</para>
        /// </summary>
        public static bool TryReturn()
        {
            if (!CarOwnership.HasHire) return false;
            if (HasHire)
            {
                // Settled until it is clear or until it stops moving, rather than once. One
                // settle charges at most MaxCatchUpDays, so a single pass would refuse the
                // keys to a save that sat out longer than that however much money it had -
                // the dead end that constant's own note describes. SettleDueDays returns
                // nought the moment the balance cannot meet another day, so this terminates
                // on a thin balance as surely as on a clear one.
                while (FeeDue > 0 && SettleDueDays() > 0) { }
                if (FeeDue > 0) return false;
            }

            if (!CarOwnership.EndHire()) return false;
            Store.DeleteKey(PaidToKey);
            Store.Save();
            return true;
        }

        // ------------------------------------------------------------------- the words

        /// <summary>What the counter's page says about the state of play, in one line.</summary>
        public static string CounterNotice
        {
            get
            {
                if (HasUnknownHire)
                    return "A vehicle is out that this counter did not let. RETURN takes it " +
                           "back and charges nothing.";
                if (!HasHire)
                    return "Nothing is spent at the counter. The fee runs from the day after " +
                           "you take a car.";
                if (FeeDue > 0)
                    return NameOf(OnHireIndex) + " owes " + FeeDue + " CR for " + DaysDue +
                           " day" + (DaysDue == 1 ? "" : "s") + " out.";
                return NameOf(OnHireIndex) + " is out and settled to day " + PaidToDay + ".";
            }
        }

        /// <summary>
        /// The line under a row: what a day costs, and what a car brought back bent does not
        /// cost yet. Said on the page rather than left to the queue, the rule FREE ROAM's
        /// pick-a-car list set for the car art.
        /// </summary>
        public static string HireLineOf(int index)
        {
            if (!IsValid(index)) return string.Empty;
            return CarCatalog.BodyLabel(Fleet[index].Body) + " - " +
                   CarCatalog.ConditionLabelFor(Fleet[index].Condition) + " - " +
                   DailyFeeOf(index) + " CR a day. Damage is not charged yet.";
        }

        /// <summary>What a row's badge says when it carries no button.</summary>
        public static string StatusLabel(int index) =>
            IsValid(index) && OnHireIndex == index ? "OUT" : "HIRE";

        /// <summary>The figures line, for a log or a report.</summary>
        public static string FiguresNotice =>
            Hires + " hire" + (Hires == 1 ? "" : "s") + " taken, " + FeesPaid +
            " CR of fees paid. Dearest day on the counter is " + DearestDailyFee + " CR.";

        // ------------------------------------------------------------------- the record

        /// <summary>
        /// Every key this counter writes. Asked for rather than spelled by the suites that run
        /// against the player's own save, which is the arrangement
        /// <see cref="SimulationClock.Keys"/> was introduced for: the next key added here is
        /// covered without any suite being edited again.
        /// </summary>
        public static string[] Keys() => new[] { PaidToKey, FeesPaidKey, HiresKey };

        /// <summary>
        /// Tears up this counter's record. The hire itself belongs to
        /// <see cref="CarOwnership.Forget"/> and is deliberately not ended here: a record that
        /// cleared somebody else's keys would be a second verb for ending a hire, and the one
        /// that does it has the tenure to put back.
        /// </summary>
        public static void ClearRecord()
        {
            foreach (string key in Keys()) Store.DeleteKey(key);
            Store.Save();
        }

        /// <summary>
        /// Adds without wrapping. Mirrors the market's refusal style rather than saturating
        /// silently: a counter that rolled past the top of the range would read as a save that
        /// had never hired anything.
        /// </summary>
        private static int SafeAdd(int current, int addition)
        {
            if (addition <= 0) return current;
            return addition > int.MaxValue - current ? current : current + addition;
        }
    }
}
