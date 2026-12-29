using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// Which half of the day the clock stands in has an analogue here: which side of a lease a
    /// player is on. A business is either nobody's business of theirs, rented from the
    /// landlord who owns it, or theirs and let to somebody else.
    /// </summary>
    public enum PropertyTenure
    {
        /// <summary>No lease either way. The deed, or the absence of one, is the whole story.</summary>
        None = 0,

        /// <summary>Rented from the landlord: the player runs it and pays for the privilege.</summary>
        LeasedIn = 1,

        /// <summary>Let to a tenant: the player owns it, collects rent, and does not run it.</summary>
        LeasedOut = 2
    }

    /// <summary>
    /// Why the last lease stopped. Recorded rather than inferred, because three of these four
    /// are things a player did and one is something that happened to them while they were
    /// somewhere else - see <see cref="PropertyLeases.EndedNotice"/>.
    /// </summary>
    public enum LeaseEnding
    {
        /// <summary>Nothing has ended yet in this save.</summary>
        None = 0,

        /// <summary>The player handed the keys back.</summary>
        HandedBack = 1,

        /// <summary>The rent went unpaid on a day that passed, and the landlord took it back.</summary>
        RentUnpaid = 2,

        /// <summary>The player bought the place they were renting.</summary>
        BoughtOut = 3,

        /// <summary>The player took their own business back off its tenant.</summary>
        TenantReleased = 4
    }

    /// <summary>
    /// Leases on the three ownable businesses: taking one instead of buying it, letting out one
    /// you own, and the rent that moves either way once a day.
    ///
    /// <para><b>What the queue asked for, and the number it told this run to watch.</b> "Lease
    /// one instead of buying, and lease out one you own. Watch the balance: lease income must
    /// stay well under what running the place earns, or nobody runs anything." Both halves are
    /// here and the balance is the whole argument below.</para>
    ///
    /// <para><b>The finding this item ran into, stated before the arithmetic that answers it.
    /// Only one of the three businesses earns anything per in-game day.</b> The forecourt
    /// trades - <see cref="GasStation.SettleDueDays"/> is called by the hub every time the
    /// clock moves, and it is the one verb in the game that turns time into credits. The booth
    /// bills resprays through <see cref="PaintShop.TryUpsell"/>, which has no caller outside
    /// its own suite, and the garage's shelf serves customers through
    /// <see cref="ShopDemand.TryServeToday"/>, whose only caller is the offline sweep. So in a
    /// shipped build the booth and the garage return a <i>discount on the player's own
    /// spending</i> - wholesale parts and free labour, paint at cost - and nothing per day at
    /// all. Which means the queue's balance rule cannot be read off daily income for two of the
    /// three: a share of nothing is nothing, and rent priced that way would make letting out a
    /// garage strictly better than running one for any player who is not buying parts. That is
    /// precisely the "nobody runs anything" failure the queue names, arriving from the opposite
    /// direction to the one it expected.</para>
    ///
    /// <para><b>So rent is priced off the asset rather than off its takings, and the agent's
    /// cut is what keeps the two sides from being the same number.</b> A day's rent is the
    /// purchase price over <see cref="LeaseTermDays"/>, rounded up, so a term of rent pays the
    /// asset off and a landlord is never letting at a loss - one rule, true of a business that
    /// trades and of a business that only discounts. Letting your own place out pays
    /// <see cref="LandlordSharePercent"/> of that, so taking a lease always costs more than
    /// granting one earns. Without that wedge the two verbs would be a wash and the pair would
    /// be a field dressed as a factor, which is the mistake this queue has now named four
    /// times. With it, letting a forecourt out pays 6 CR a day against the roughly 31 CR a day
    /// the <c>STATION</c> sweep measured running it, which is the "well under" the item asked
    /// for, and letting a garage out pays 3 CR a day against a discount worth more than that
    /// the first time a player fits a part.</para>
    ///
    /// <para><b>What a lease actually changes is who runs the place, and that is a seam rather
    /// than a flag.</b> A lease nobody can feel is a row on a screen. So each of the three
    /// businesses now answers two different questions: <i>whose is it</i> - the deed, which
    /// <see cref="ClassifiedsMarket.OwnsShop"/>, <see cref="GasStation.OwnsStation"/> and
    /// <see cref="PaintShop.OwnsPaintShop"/> still answer exactly as they did - and <i>who runs
    /// it</i>, which is new and which every operational read now goes through. The deed decides
    /// whether a business is on the for-sale board and whether it can be let; running it
    /// decides the wholesale price, the free labour, the pump dial, the paint at cost and the
    /// day's trade. <see cref="Runs"/> is the one place that arithmetic lives, and it reads
    /// nothing about any business, which is what keeps this class out of a cycle with the three
    /// of them: each business hands its own deed in.</para>
    ///
    /// <para><b>Rent moves on the clock, and the order it moves in is load-bearing.</b>
    /// <see cref="SettleDueDays"/> is called by the hub immediately <i>after</i>
    /// <see cref="GasStation.SettleDueDays"/>, not before, and that is the difference between a
    /// leased forecourt that pays its own rent out of the day's takings and one that evicts its
    /// tenant at dawn for want of credits that arrive at noon. Settling is idempotent per day
    /// either way, so the only thing the order can change is whether a thin balance survives,
    /// and it does.</para>
    ///
    /// <para><b>And the thing that can happen to a player who is not looking: the rent going
    /// unpaid.</b> The clock moves only when a player presses for it, so a leaseholder who
    /// goes racing for twenty days comes back to twenty days of rent due at once. The lease
    /// ends on the first day the balance will not cover it - the market refuses to spend below
    /// nought, so there is no debt to carry - and the day and the reason are written down so a
    /// screen can say which business went and why. A lease that vanished with no sentence
    /// attached would be the dead end this project has now removed from seven directions.</para>
    ///
    /// Writes go through <see cref="SimulationStore"/>, which is the player's PlayerPrefs save
    /// in the game and a run's own in-memory store inside a tuning run.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PropertyLeases
    {
        /// <summary>Where every key this class writes begins.</summary>
        public const string Prefix = "DripKings.Leases.";

        /// <summary>Lifetime rent this save has handed over for leases it took.</summary>
        public const string RentPaidKey = Prefix + "RentPaidV1";

        /// <summary>Lifetime rent this save has collected for places it let out.</summary>
        public const string RentEarnedKey = Prefix + "RentEarnedV1";

        /// <summary>Which business's lease ended last, by id.</summary>
        public const string EndedIdKey = Prefix + "EndedIdV1";

        /// <summary>The day it ended on.</summary>
        public const string EndedDayKey = Prefix + "EndedDayV1";

        /// <summary>Why it ended: a <see cref="LeaseEnding"/>.</summary>
        public const string EndedWhyKey = Prefix + "EndedWhyV1";

        /// <summary>
        /// The term a rent is priced over, in days. A hundred, which is the figure the whole
        /// balance hangs off, so it is one constant rather than three rents written down.
        ///
        /// <para>Set from what a term has to be worth to both sides. A landlord letting a 500
        /// CR garage wants it paid off inside a run a player would actually sit through, and
        /// the hub's clock moves a half-day a press, so a hundred days is two hundred presses -
        /// long enough that rent is a trickle rather than a second purchase price, short enough
        /// that <see cref="RentFor"/> is never nought. A term that rounded a rent to nought
        /// would be a free business with a schedule on it.</para>
        /// </summary>
        public const int LeaseTermDays = 100;

        /// <summary>
        /// What a landlord keeps of the rent on a place they have let out, as a percentage of
        /// what the same place costs to rent. The agent's cut is the other forty.
        ///
        /// <para>This is the number the queue's warning is actually about. At a hundred the two
        /// verbs would be the same number in opposite directions and a player could lease a
        /// business in, let it straight back out and stand still - two controls that cancel,
        /// which is a factor with one value wearing two names. Below a hundred, taking a lease
        /// costs more than granting one earns, every time, which is both what an agent is for
        /// and the reason nobody lets out a business they are making money on.</para>
        /// </summary>
        public const int LandlordSharePercent = 60;

        /// <summary>
        /// The most days one settle will charge or pay for. The forecourt's own cap, for the
        /// same reason: a save carried forward over a very long idle stretch settles a year and
        /// stops, rather than walking every day since the first one on the frame a player
        /// pressed a button.
        /// </summary>
        public const int MaxCatchUpDays = 365;

        /// <summary>
        /// The store in force. Read through a property rather than held in a field, so a run
        /// that isolates the simulation takes effect on the next call instead of on the next
        /// domain reload.
        /// </summary>
        private static ISimulationStore Store => SimulationStore.Current;

        private static string StateKey(string id) => Prefix + id + ".StateV1";

        private static string PaidToKey(string id) => Prefix + id + ".PaidToDayV1";

        // --------------------------------------------------------------------- the tenure

        /// <summary>
        /// Which side of a lease this business is on, by its board id. An id this class has
        /// never heard of reads as <see cref="PropertyTenure.None"/> rather than throwing,
        /// following the market's habit of answering a bad key with nothing: the one way this
        /// feature fails quietly is an id renamed on one side, and the <c>LEASES</c> suite
        /// spells the three of them out against the board for that reason.
        /// </summary>
        public static PropertyTenure TenureOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return PropertyTenure.None;
            int saved = Store.GetInt(StateKey(id), (int)PropertyTenure.None);
            return saved == (int)PropertyTenure.LeasedIn ||
                   saved == (int)PropertyTenure.LeasedOut
                ? (PropertyTenure)saved
                : PropertyTenure.None;
        }

        /// <summary>Whether the player is renting this business from its owner.</summary>
        public static bool IsLeasedIn(string id) => TenureOf(id) == PropertyTenure.LeasedIn;

        /// <summary>Whether the player has let this business of theirs out to a tenant.</summary>
        public static bool IsLeasedOut(string id) => TenureOf(id) == PropertyTenure.LeasedOut;

        /// <summary>Whether a lease of either kind is running on this business.</summary>
        public static bool IsLeased(string id) => TenureOf(id) != PropertyTenure.None;

        /// <summary>
        /// Whether the player runs this business: the one piece of arithmetic every
        /// operational read in the three business classes now goes through.
        ///
        /// <para>The deed is passed in rather than looked up, and that is the whole reason this
        /// class can be read by all three of them. A lease table that asked
        /// <see cref="GasStation"/> whether the forecourt was owned, while
        /// <see cref="GasStation.RunsStation"/> asked this table whether it was let, would be a
        /// cycle between two static classes resolved by whichever one a player's first press
        /// happened to touch. Here it is a function of two arguments and reads nothing.</para>
        ///
        /// <para>A leased-in business is run by the player and not owned; an owned one that has
        /// been let out is owned and not run. Both halves matter: the first is what makes a
        /// lease worth taking, and the second is what stops letting a garage out being free
        /// money - a landlord who kept the wholesale counter while collecting rent on it would
        /// be running the place twice.</para>
        /// </summary>
        public static bool Runs(string id, bool owned)
        {
            PropertyTenure tenure = TenureOf(id);
            if (tenure == PropertyTenure.LeasedIn) return true;
            return owned && tenure != PropertyTenure.LeasedOut;
        }

        // ----------------------------------------------------------------------- the rent

        /// <summary>
        /// What a day of this lease costs, worked out from a price rather than from a listing,
        /// so a suite can ask the question of a number and the answer cannot depend on which
        /// business happens to be on the board. Rounded up, and never below one credit: a rent
        /// of nought is a business given away on a schedule.
        /// </summary>
        public static int RentFor(int price)
        {
            if (price <= 0) return 0;
            return Mathf.Max(1, (price + LeaseTermDays - 1) / LeaseTermDays);
        }

        /// <summary>
        /// What a day of letting this place out pays its owner: the rent less the agent's cut.
        /// Derived from <see cref="RentFor"/> rather than from the price again, so the wedge
        /// between the two sides is one constant and cannot be widened on one side only.
        /// </summary>
        public static int LetIncomeFor(int price) =>
            RentFor(price) * LandlordSharePercent / 100;

        /// <summary>What a day of this listing's lease costs, by board position.</summary>
        public static int RentOf(int index) => RentFor(PropertyListings.PriceOf(index));

        /// <summary>What a day of letting this listing out pays, by board position.</summary>
        public static int LetIncomeOf(int index) =>
            LetIncomeFor(PropertyListings.PriceOf(index));

        /// <summary>
        /// The last day rent on this business has been settled to. Nought when no lease is
        /// running, which is what makes <see cref="DaysDueOn"/> answer nothing for a business
        /// nobody has a lease on rather than every day since the first one.
        /// </summary>
        public static int PaidToDay(string id)
        {
            if (!IsLeased(id)) return 0;
            return Mathf.Max(0, Store.GetInt(PaidToKey(id), 0));
        }

        /// <summary>
        /// How many days of rent are outstanding on that date. Nought for a business with no
        /// lease on it, and nought on the day a lease is taken: rent starts the day after the
        /// keys change hands, so taking a lease and immediately letting the day roll costs one
        /// day rather than two.
        /// </summary>
        public static int DaysDueOn(string id, int day)
        {
            if (!IsLeased(id)) return 0;
            int paidTo = PaidToDay(id);
            return day <= paidTo ? 0 : Mathf.Min(MaxCatchUpDays, day - paidTo);
        }

        /// <summary>How many days of rent are outstanding today.</summary>
        public static int DaysDue(string id) => DaysDueOn(id, SimulationClock.Day);

        /// <summary>Lifetime rent this save has paid out on leases it took.</summary>
        public static int RentPaid => Mathf.Max(0, Store.GetInt(RentPaidKey, 0));

        /// <summary>Lifetime rent this save has collected on places it let out.</summary>
        public static int RentEarned => Mathf.Max(0, Store.GetInt(RentEarnedKey, 0));

        // ------------------------------------------------------------------- the two verbs

        /// <summary>
        /// Why this listing cannot be leased in right now, in the model's own words, or null
        /// when it can. One place rather than a condition on each screen, so a button a player
        /// sees and the refusal they would get cannot disagree - the arrangement
        /// <see cref="PropertyListings.WhyUnavailable"/> already has for the sale.
        /// </summary>
        public static string WhyNotLeasable(int index)
        {
            PropertyListings.Listing listing = PropertyListings.At(index);
            if (listing == null) return "That is not a listing.";
            if (listing.Owned) return listing.Title + " is already yours to run or to let.";
            if (IsLeasedIn(listing.Id)) return listing.Title + " is already on your lease.";
            if (!PropertyListings.IsListedToday(index))
                return listing.Title + " is not on the board today. Next listed on day " +
                       PropertyListings.NextListedDayFrom(index, SimulationClock.Day) + ".";
            if (ClassifiedsMarket.Credits < RentOf(index))
                return listing.Title + " wants " + RentOf(index) + " CR a day and the balance " +
                       "will not cover the first one.";
            return null;
        }

        /// <summary>Whether a press on LEASE would do something.</summary>
        public static bool CanLeaseIn(int index) => WhyNotLeasable(index) == null;

        /// <summary>
        /// Takes a lease on a listed business: the player runs it from today and owes rent from
        /// tomorrow.
        ///
        /// <para>Nothing is spent here, and that is the point of a lease rather than an
        /// oversight - a business with no deposit is what makes it the route for a player who
        /// cannot reach a purchase price. What is checked is that they could pay a day of it,
        /// because a lease taken on an empty balance would end on the next press and the one
        /// thing worse than a control that refuses is a control that works once.</para>
        ///
        /// <para>Refuses a business already owned, one already on the lease, and one that is
        /// not on the board today - the same window the sale goes through, because it is the
        /// same landlord and the same listing. What changes between the two verbs is which one
        /// a player presses, not when either is offered.</para>
        /// </summary>
        public static bool TryLeaseIn(int index)
        {
            if (!CanLeaseIn(index)) return false;
            PropertyListings.Listing listing = PropertyListings.At(index);

            Store.SetInt(StateKey(listing.Id), (int)PropertyTenure.LeasedIn);
            Store.SetInt(PaidToKey(listing.Id), SimulationClock.Day);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Why this business cannot be let out right now, or null when it can.
        /// </summary>
        public static string WhyNotLettable(int index)
        {
            PropertyListings.Listing listing = PropertyListings.At(index);
            if (listing == null) return "That is not a listing.";
            if (!listing.Owned)
                return listing.Title + " is not yours to let. A place on your lease stays the " +
                       "landlord's.";
            if (IsLeasedOut(listing.Id)) return listing.Title + " is already let.";
            return null;
        }

        /// <summary>Whether a press on LET would do something.</summary>
        public static bool CanLeaseOut(int index) => WhyNotLettable(index) == null;

        /// <summary>
        /// Lets out a business the player owns: a tenant runs it from today and pays from
        /// tomorrow.
        ///
        /// <para>Not gated by the board's window, deliberately, and this is the one asymmetry
        /// between the two verbs. The window is the landlord's - it says when <i>this</i>
        /// listing is on offer - and a player letting out their own forecourt is the landlord.
        /// Gating it would have meant a player could buy a business on a Tuesday and be unable
        /// to do anything with it until the following Tuesday, which is a dead end reached by
        /// spending money.</para>
        /// </summary>
        public static bool TryLeaseOut(int index)
        {
            if (!CanLeaseOut(index)) return false;
            PropertyListings.Listing listing = PropertyListings.At(index);

            Store.SetInt(StateKey(listing.Id), (int)PropertyTenure.LeasedOut);
            Store.SetInt(PaidToKey(listing.Id), SimulationClock.Day);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Ends whatever lease is running on this business, settling what is owed on the way
        /// out, and records why.
        ///
        /// <para>Settles first rather than tearing the lease up and walking away from the rent,
        /// because a lease a player can end on the day before rent falls due is a free
        /// business with a timing trick in front of it. If the balance will not cover what is
        /// owed, the settle ends the lease itself and this verb finds nothing left to end -
        /// which is the same outcome by a different route, and both write the reason down.</para>
        /// </summary>
        public static bool TryEndLease(int index, LeaseEnding why)
        {
            PropertyListings.Listing listing = PropertyListings.At(index);
            if (listing == null) return false;
            if (!IsLeased(listing.Id)) return false;

            Settle(listing.Id, PropertyListings.PriceOf(index), SimulationClock.Day);
            if (!IsLeased(listing.Id)) return true;

            End(listing.Id, why);
            return true;
        }

        /// <summary>The player hands the keys back on a place they were renting.</summary>
        public static bool TryHandBack(int index) =>
            IsLeasedIn(PropertyListings.IdOf(index)) &&
            TryEndLease(index, LeaseEnding.HandedBack);

        /// <summary>The player takes their own business back off its tenant.</summary>
        public static bool TryTakeBack(int index) =>
            IsLeasedOut(PropertyListings.IdOf(index)) &&
            TryEndLease(index, LeaseEnding.TenantReleased);

        /// <summary>
        /// Ends a lease because the player has bought the place they were renting. Called by
        /// <see cref="PropertyListings.TryBuy"/> on the way out of a successful purchase, which
        /// is the only route into it: a buy-out that left the lease running would charge a
        /// player rent on a business whose deed is in their own name.
        /// </summary>
        internal static void EndOnPurchase(string id)
        {
            if (IsLeasedIn(id)) End(id, LeaseEnding.BoughtOut);
        }

        // -------------------------------------------------------------------- the settling

        /// <summary>
        /// Settles every day of rent that has passed on every lease, up to and including today,
        /// and returns how many days of rent it moved in total.
        ///
        /// <para>This is what the hub calls when a player lets the clock run on, and it is
        /// deliberately the only route into rent - the arrangement
        /// <see cref="GasStation.SettleDueDays"/> settled on, and for the sharper reason here: a
        /// screen that charged a day's rent as a side effect of being drawn would make a
        /// player's eviction depend on which page they opened. It runs immediately after the
        /// forecourt's own settle, so a leased forecourt pays its rent out of the day's
        /// takings rather than being evicted before they land.</para>
        ///
        /// <para>Idempotent per day, so calling it twice costs nothing either way.</para>
        /// </summary>
        public static int SettleDueDays()
        {
            int today = SimulationClock.Day;
            int days = 0;
            for (int i = 0; i < PropertyListings.Count; i++)
            {
                PropertyListings.Listing listing = PropertyListings.At(i);
                if (listing == null) continue;
                days += Settle(listing.Id, listing.Price, today);
            }
            return days;
        }

        /// <summary>
        /// Settles one business's rent up to a date, a day at a time, and returns how many days
        /// it settled.
        ///
        /// <para>A day at a time rather than one multiplied charge, because the day the money
        /// runs out is the day the lease ends and a single charge could not name it. The loop
        /// stops at <see cref="MaxCatchUpDays"/>, so the longest idle stretch a save can carry
        /// forward costs a bounded walk rather than one proportional to how long the game has
        /// been installed.</para>
        /// </summary>
        private static int Settle(string id, int price, int day)
        {
            PropertyTenure tenure = TenureOf(id);
            if (tenure == PropertyTenure.None) return 0;
            if (day < SimulationClock.FirstDay) return 0;

            int due = DaysDueOn(id, day);
            if (due <= 0) return 0;

            int rent = tenure == PropertyTenure.LeasedIn ? RentFor(price) : LetIncomeFor(price);
            int paidTo = PaidToDay(id);
            int settled = 0;

            for (int i = 0; i < due; i++)
            {
                if (tenure == PropertyTenure.LeasedIn)
                {
                    if (rent > 0 && !ClassifiedsMarket.TrySpend(rent))
                    {
                        // The day the money ran out. The lease stops here rather than carrying
                        // a debt: the market refuses to spend below nought, so a debt would be
                        // a number nothing in this economy knows how to collect.
                        Store.SetInt(PaidToKey(id), paidTo + settled);
                        Store.Save();
                        End(id, LeaseEnding.RentUnpaid, paidTo + settled + 1);
                        return settled;
                    }

                    Store.SetInt(RentPaidKey, RentPaid + rent);
                }
                else
                {
                    if (rent > 0 && !ClassifiedsMarket.Receive(rent))
                    {
                        // A balance that cannot hold another credit. The let stands - nothing
                        // has gone wrong with it - and the day is left unsettled so the money
                        // is owed rather than quietly forgiven.
                        break;
                    }

                    Store.SetInt(RentEarnedKey, RentEarned + rent);
                }

                settled++;
            }

            if (settled > 0)
            {
                Store.SetInt(PaidToKey(id), paidTo + settled);
                Store.Save();
            }
            return settled;
        }

        private static void End(string id, LeaseEnding why) => End(id, why, SimulationClock.Day);

        private static void End(string id, LeaseEnding why, int day)
        {
            Store.SetInt(StateKey(id), (int)PropertyTenure.None);
            Store.SetInt(PaidToKey(id), 0);
            Store.SetString(EndedIdKey, id);
            Store.SetInt(EndedDayKey, day);
            Store.SetInt(EndedWhyKey, (int)why);
            Store.Save();
        }

        // --------------------------------------------------------------------- the screens

        /// <summary>Which business's lease ended last in this save, or an empty string.</summary>
        public static string EndedId => Store.GetString(EndedIdKey, string.Empty);

        /// <summary>The day it ended on, or nought.</summary>
        public static int EndedDay => Mathf.Max(0, Store.GetInt(EndedDayKey, 0));

        /// <summary>Why it ended.</summary>
        public static LeaseEnding EndedWhy
        {
            get
            {
                int saved = Store.GetInt(EndedWhyKey, (int)LeaseEnding.None);
                return saved >= (int)LeaseEnding.None && saved <= (int)LeaseEnding.TenantReleased
                    ? (LeaseEnding)saved
                    : LeaseEnding.None;
            }
        }

        /// <summary>
        /// What happened to the last lease that ended, as a line for a screen, or an empty
        /// string when none has.
        ///
        /// <para>The <see cref="LeaseEnding.RentUnpaid"/> line is the reason this property
        /// exists. The other three endings are things a player pressed a button for and already
        /// know about; that one happened while the clock was moving for some other reason, and
        /// a business that silently stopped being theirs is the dead end this project keeps
        /// finding at the end of a sentence nobody wrote.</para>
        /// </summary>
        public static string EndedNotice
        {
            get
            {
                string id = EndedId;
                if (string.IsNullOrEmpty(id)) return string.Empty;

                int index = PropertyListings.IndexOf(id);
                string title = index < 0 ? id : PropertyListings.TitleOf(index);
                switch (EndedWhy)
                {
                    case LeaseEnding.RentUnpaid:
                        return "The lease on the " + title + " ended on day " + EndedDay +
                               ": the rent went unpaid and the landlord took it back.";
                    case LeaseEnding.HandedBack:
                        return "You handed the " + title + " keys back on day " + EndedDay + ".";
                    case LeaseEnding.BoughtOut:
                        return "You bought the " + title + " on day " + EndedDay +
                               ", so the lease on it ended.";
                    case LeaseEnding.TenantReleased:
                        return "You took the " + title + " back off its tenant on day " +
                               EndedDay + ".";
                    default:
                        return string.Empty;
                }
            }
        }

        /// <summary>
        /// What a listing's row says on the lease board: the rent, and what a term of it comes
        /// to against the price of buying the place outright. The second half is the one number
        /// a player needs to tell a lease from a purchase, and it is arithmetic rather than
        /// advice.
        /// </summary>
        public static string LeaseLineOf(int index)
        {
            PropertyListings.Listing listing = PropertyListings.At(index);
            if (listing == null) return string.Empty;
            return RentOf(index) + " CR a day, nothing down. " + LeaseTermDays + " days of " +
                   "that is " + RentOf(index) * LeaseTermDays + " CR against " + listing.Price +
                   " CR to buy it.";
        }

        /// <summary>
        /// What a business the player owns says on the lease board: what letting it out pays,
        /// and - said plainly rather than left to be discovered - that they stop running it.
        /// </summary>
        public static string LetLineOf(int index)
        {
            PropertyListings.Listing listing = PropertyListings.At(index);
            if (listing == null) return string.Empty;
            return LetIncomeOf(index) + " CR a day while a tenant has it, and you stop running " +
                   "it until you take it back.";
        }

        /// <summary>
        /// What a lease a player is on says about itself: what it costs, and what is owed this
        /// minute. The second half is what the clock has done to them since they last looked.
        /// </summary>
        public static string RunningNotice(int index)
        {
            PropertyListings.Listing listing = PropertyListings.At(index);
            if (listing == null) return string.Empty;

            int due = DaysDue(listing.Id);
            if (IsLeasedIn(listing.Id))
                return "On your lease at " + RentOf(index) + " CR a day" +
                       (due > 0
                           ? ", with " + due + (due == 1 ? " day" : " days") + " of rent due."
                           : ", rent settled to day " + PaidToDay(listing.Id) + ".");

            if (IsLeasedOut(listing.Id))
                return "Let out at " + LetIncomeOf(index) + " CR a day" +
                       (due > 0
                           ? ", with " + due + (due == 1 ? " day" : " days") + " to collect."
                           : ", collected to day " + PaidToDay(listing.Id) + ".");

            return string.Empty;
        }

        /// <summary>
        /// What the lease board says under its rows: what is on it, and what the rent is doing
        /// to the balance either way. The one line on the page that is about the board rather
        /// than about a business.
        /// </summary>
        public static string BoardNotice
        {
            get
            {
                int taken = 0;
                int let = 0;
                int perDay = 0;
                for (int i = 0; i < PropertyListings.Count; i++)
                {
                    PropertyListings.Listing listing = PropertyListings.At(i);
                    if (listing == null) continue;
                    if (IsLeasedIn(listing.Id))
                    {
                        taken++;
                        perDay -= RentOf(i);
                    }
                    else if (IsLeasedOut(listing.Id))
                    {
                        let++;
                        perDay += LetIncomeOf(i);
                    }
                }

                if (taken == 0 && let == 0)
                    return "Rent a business instead of buying one, or let out one of yours. " +
                           "Rent moves once an in-game day, and the hub's clock moves a " +
                           "half-day a press.";

                string head = taken > 0 && let > 0
                    ? taken + " on your lease, " + let + " let out."
                    : taken > 0
                        ? taken + (taken == 1 ? " business" : " businesses") + " on your lease."
                        : let + (let == 1 ? " business" : " businesses") + " let out.";

                return head + (perDay < 0
                    ? " " + -perDay + " CR a day out."
                    : perDay > 0
                        ? " " + perDay + " CR a day in."
                        : " Nothing moving either way.");
            }
        }

        /// <summary>
        /// How many rows the lease board draws today: everything on the sale board that could
        /// be taken, plus everything the player owns that could be let or is already let.
        /// Counted rather than listed, because the pager asks this before the page is drawn -
        /// see <c>DripKingsTabletView.ListCount</c>.
        /// </summary>
        public static int RowCount
        {
            get
            {
                int rows = 0;
                for (int i = 0; i < PropertyListings.Count; i++)
                    if (HasRow(i)) rows++;
                return rows;
            }
        }

        /// <summary>
        /// Whether this business has a row on the lease board today. Three ways to earn one:
        /// it is on the board and leasable, it is on the player's lease, or it is theirs.
        /// Nothing else draws, because a row a player cannot press is the thing the board of
        /// listings above this one exists to have removed.
        /// </summary>
        public static bool HasRow(int index)
        {
            PropertyListings.Listing listing = PropertyListings.At(index);
            if (listing == null) return false;
            if (listing.Owned) return true;
            if (IsLeasedIn(listing.Id)) return true;
            return PropertyListings.IsListedToday(index);
        }

        /// <summary>The board positions with a row on the lease board today, in table order.</summary>
        public static int[] Rows()
        {
            int rows = RowCount;
            if (rows <= 0) return new int[0];

            var live = new int[rows];
            int next = 0;
            for (int i = 0; i < PropertyListings.Count && next < rows; i++)
                if (HasRow(i)) live[next++] = i;
            return live;
        }

        // ------------------------------------------------------------------------ the save

        /// <summary>
        /// Every key this class writes. Spelled as a list the suites read rather than as names
        /// they repeat, which is the lesson the clock's second key taught: four suites named
        /// the day key as a literal and every one of them would have left the phase key behind
        /// in a player's save.
        /// </summary>
        public static string[] Keys()
        {
            var keys = new string[PropertyListings.Count * 2 + 5];
            int next = 0;
            for (int i = 0; i < PropertyListings.Count; i++)
            {
                string id = PropertyListings.At(i).Id;
                keys[next++] = StateKey(id);
                keys[next++] = PaidToKey(id);
            }

            keys[next++] = RentPaidKey;
            keys[next++] = RentEarnedKey;
            keys[next++] = EndedIdKey;
            keys[next++] = EndedDayKey;
            keys[next] = EndedWhyKey;
            return keys;
        }

        /// <summary>
        /// Clears every lease and the ledger behind them. For a fresh run or a test. Does not
        /// touch the three deeds: a reset that handed back a business a player bought would be
        /// a reset of something else.
        /// </summary>
        public static void Reset()
        {
            string[] keys = Keys();
            for (int i = 0; i < keys.Length; i++) Store.DeleteKey(keys[i]);
            Store.Save();
        }
    }
}
