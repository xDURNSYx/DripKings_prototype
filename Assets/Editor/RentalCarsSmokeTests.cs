#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// The rental counter: the fleet, the daily fee, the settle and the hand-back. FREE ROAM
    /// piece 3's first half, the seam the queue item named when it told the run to size itself
    /// before starting.
    ///
    /// <para><b>The assertion this suite exists for is the item's own: a hire is a liability
    /// and never an asset.</b> The ownership suite swept that for a hire made by hand; this one
    /// sweeps it for a hire taken through the counter a player can actually press, which is a
    /// different claim - the catalogue is new, the ids are new, and an id that collided with a
    /// car the paper sells would read back as no hire at all, because
    /// <see cref="CarOwnership.HiredVehicleId"/> refuses an id on the roster. So the sweep is
    /// driven rather than trusted: a car is hired, and then the roster, the count, the fleet
    /// value, a sale and a stake are each asked about it.</para>
    ///
    /// <para><b>And one that is not in the item, and is the reason a fee can be charged at
    /// all: a player can always work their way out of arrears.</b> The dearest day on this
    /// counter is measured against the cheapest round on the day-work board, so one round of
    /// work clears one day of hire whatever else is true. Without that, a fee that outran
    /// earning would be a slow dead end that no gate could see - the balance would simply never
    /// recover, and nothing would fail.</para>
    ///
    /// <para>Runs inside <see cref="SimulationStore.Isolate(ISimulationStore)"/> against a
    /// <see cref="MemoryStore"/> of its own, like the booth's suite: it spends credits, takes
    /// cars out, lets days roll and tears up records, and none of that may touch the owner's
    /// save even if it throws halfway. The store is handed in rather than minted so the key
    /// count can be read off it, which is how the per-record shape is held out.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class RentalCarsSmokeTests
    {
        /// <summary>
        /// The longest a notice or a row line may be, measured rather than eyeballed. These
        /// rects are a single <c>NoWrap</c> line, so a line longer than its rect spills past it
        /// silently and the layout walk measures the rect and never the glyphs - the gap this
        /// project has written down and not closed. Same figure the FREE ROAM suite uses.
        /// </summary>
        private const int LineLimit = 108;

        [MenuItem("Drip Kings/MVP/Run Rental Car Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);

            int count = 0;
            GameObject host = null;
            try
            {
                host = new GameObject("Drip Kings Rental Smoke");
                var tablet = host.AddComponent<DripKingsTabletView>();

                TheFleet(ref count);

                var store = new MemoryStore();
                using (SimulationStore.Isolate(store))
                {
                    TheWords(ref count);
                    TheHire(ref count);
                    TheLiability(ref count);
                    TheFee(ref count);
                    TheSettle(ref count);
                    TheReturn(ref count);
                    TheUnknownHire(ref count);
                    TheRecord(store, ref count);
                    ThePage(tablet, ref count);
                }

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance is exactly where it was: every verb this suite " +
                    "calls writes through the store, so the save was never in its blast radius",
                    ref count);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref count);

                Debug.Log("DRIP_KINGS_RENTAL_PASS: " + count + " assertions passed. " +
                    RentalCars.Count + " cars on the counter at " + CheapestFee() + "-" +
                    RentalCars.DearestDailyFee + " CR a day, against a cheapest day-work round " +
                    "of " + CheapestRound() + " CR. Fee starts the day after the keys change " +
                    "hands; damage is not charged in this piece.");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_RENTAL_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                if (host != null)
                    UnityEngine.Object.DestroyImmediate(host);
            }
        }

        /// <summary>
        /// The catalogue itself: the ids a save is keyed off, the prices, and the one thing
        /// about this fleet that nothing on a screen would ever reveal.
        ///
        /// <para><b>The id checks are not pedantry.</b> A rental id is written straight into
        /// the save as the hired vehicle, and three separate values are poison there: an id
        /// the player can come to own, because <see cref="CarOwnership.HiredVehicleId"/>
        /// refuses one on the roster and the hire would read back as no hire; an id carrying
        /// <see cref="CarOwnership.RosterSeparator"/>, because the roster is a joined string;
        /// and the <see cref="CarOwnership.NoVehicle"/> sentinel, which a player on foot reads
        /// as. Each of those would fail silently - a hire that is not out, or a roster that
        /// cannot be parsed - so each is asked here rather than left to a page.</para>
        /// </summary>
        private static void TheFleet(ref int count)
        {
            Assert(RentalCars.Count > 0, "the counter carries at least one car", ref count);
            Assert(!RentalCars.IsValid(-1) && !RentalCars.IsValid(RentalCars.Count),
                "a position outside the fleet names no car", ref count);

            int dearest = 0;
            for (int i = 0; i < RentalCars.Count; i++)
            {
                RentalCars.Vehicle car = RentalCars.Get(i);
                string where = "counter car " + i + " (" + car.Id + ")";

                Assert(!string.IsNullOrEmpty(car.Id), where + ": has a spelled id", ref count);
                Assert(car.Id != CarOwnership.NoVehicle,
                    where + ": is not the on-foot sentinel, which a player in nothing reads as",
                    ref count);
                Assert(car.Id.IndexOf(CarOwnership.RosterSeparator) < 0,
                    where + ": carries no roster separator, which would split the roster " +
                    "string if this id ever reached it", ref count);
                Assert(CarCatalog.IndexOf(car.Id) < 0,
                    where + ": is not a car the paper sells - an id the player could come to " +
                    "own would make HiredVehicleId read this hire as no hire at all", ref count);
                Assert(RentalCars.IndexOf(car.Id) == i,
                    where + ": is found at its own position, so no two cars share an id",
                    ref count);
                Assert(RentalCars.IdOf(i) == car.Id && RentalCars.NameOf(i) == car.Name,
                    where + ": the id and name reads agree with the entry", ref count);

                Assert(!string.IsNullOrEmpty(car.Name) && !string.IsNullOrEmpty(car.Description),
                    where + ": is named and described", ref count);
                Assert(car.BodyValue > 0, where + ": has a body worth something, or the " +
                    "valuation and the repair bill would both price it at nothing", ref count);
                Assert(Enum.IsDefined(typeof(CarCatalog.BodyClass), car.Body) &&
                       car.Body != CarCatalog.BodyClass.Unknown,
                    where + ": states a body the fitment counter can answer about", ref count);
                Assert(car.Condition > CarValuation.ConditionFloor &&
                       car.Condition <= CarValuation.MintCondition,
                    where + ": leaves the counter in a condition inside the valuation's range",
                    ref count);
                Assert(car.DailyFee > 0,
                    where + ": costs something a day, or the fee is not a fee", ref count);
                Assert(RentalCars.DailyFeeOf(i) == car.DailyFee,
                    where + ": the fee read agrees with the entry", ref count);

                Assert(car.DailyFee >= dearest,
                    where + ": is no cheaper than the one above it, so the counter reads as a " +
                    "ladder rather than three prices in no order", ref count);
                dearest = car.DailyFee;
            }

            Assert(RentalCars.DearestDailyFee == dearest,
                "the dearest day is the last one on the counter", ref count);
            Assert(RentalCars.DailyFeeOf(-1) == 0 && RentalCars.DailyFeeOf(RentalCars.Count) == 0,
                "a position outside the fleet costs nothing a day", ref count);

            // The assertion this suite was written for. A fee that outran what a day of work
            // pays would be a dead end nothing could see: no suite would fail, no page would
            // look wrong, and a player's balance would simply never recover.
            Assert(RentalCars.DearestDailyFee < CheapestRound(),
                "one round of day work clears one day of the dearest hire: " +
                RentalCars.DearestDailyFee + " CR a day against a cheapest round of " +
                CheapestRound() + " CR, so arrears can always be worked off", ref count);
            Assert(RentalCars.DearestDailyFee < CarCatalog.CheapestAskingPrice,
                "a day out costs less than the cheapest car the paper sells, or hiring would " +
                "never be the cheaper way to be in a car", ref count);
        }

        /// <summary>
        /// Every line this counter puts on a screen, measured against the rect it lands in.
        ///
        /// <para>Inside the isolation even though it only reads, because what the notice says
        /// depends on what is out - and the one save this suite must not let decide an
        /// assertion is the owner's. The lines with a car out are measured where they belong,
        /// in the sections that put one there.</para>
        /// </summary>
        private static void TheWords(ref int count)
        {
            Fresh();

            for (int i = 0; i < RentalCars.Count; i++)
            {
                Assert(RentalCars.HireLineOf(i).Length <= LineLimit,
                    "counter car " + i + ": its row line fits the rect - " +
                    RentalCars.HireLineOf(i).Length + " characters against " + LineLimit,
                    ref count);
                Assert(RentalCars.HireLineOf(i).Contains("CR a day"),
                    "counter car " + i + ": its row says what a day costs", ref count);
                // The statement this piece is required to make, on every row rather than once
                // in a notice a player may never read, and checked as words rather than
                // trusted - the rule MY CARS set for the car art.
                Assert(RentalCars.HireLineOf(i).ToLowerInvariant().Contains("damage"),
                    "counter car " + i + ": its row says damage is not charged yet, which is " +
                    "the next queue piece and must not be implied by this one", ref count);
            }

            Assert(RentalCars.HireLineOf(-1) == string.Empty,
                "a position outside the fleet draws no line", ref count);
            Assert(RentalCars.CounterNotice.Length <= LineLimit,
                "the counter's notice fits its rect with nothing out - " +
                RentalCars.CounterNotice.Length + " characters", ref count);
            Assert(RentalCars.NameOf(-1) == string.Empty &&
                   RentalCars.IdOf(RentalCars.Count) == string.Empty,
                "a position outside the fleet has no name and no id", ref count);
        }

        /// <summary>
        /// Taking a car out: what it costs at the counter, what it refuses, and what the save
        /// says afterwards.
        /// </summary>
        private static void TheHire(ref int count)
        {
            Fresh();

            Assert(!RentalCars.HasHire && !RentalCars.HasUnknownHire &&
                   RentalCars.OnHireIndex < 0,
                "a fresh save has nothing out on hire", ref count);
            Assert(RentalCars.DaysDue == 0 && RentalCars.FeeDue == 0 && RentalCars.DailyFee == 0,
                "and owes nothing, because nothing is out", ref count);
            Assert(RentalCars.PaidToDay == 0,
                "and is settled to no day at all, rather than to day one - the read asks " +
                "whether a car is out before it reads the key", ref count);

            // A balance that will not cover a day refuses, which is the lease's rule: a hire
            // taken on an empty balance is a control that works once.
            Assert(ClassifiedsMarket.Credits == 0, "the balance starts empty", ref count);
            for (int i = 0; i < RentalCars.Count; i++)
            {
                Assert(!RentalCars.CanHire(i),
                    "counter car " + i + " refuses an empty balance", ref count);
                Assert(RentalCars.WhyNotHirable(i) != null &&
                       RentalCars.WhyNotHirable(i).Contains("will not cover"),
                    "counter car " + i + ": and says the balance is why", ref count);
                Assert(!RentalCars.TryHire(i),
                    "counter car " + i + ": the verb refuses too, so the button and the model " +
                    "agree", ref count);
            }

            Assert(RentalCars.WhyNotHirable(-1) != null && !RentalCars.CanHire(-1),
                "a position outside the fleet cannot be hired", ref count);

            Assert(ClassifiedsMarket.Receive(RentalCars.DearestDailyFee),
                "the balance is topped up to exactly one day of the dearest car", ref count);
            Assert(ClassifiedsMarket.Credits == RentalCars.DearestDailyFee,
                "and it is exactly that", ref count);

            int dear = RentalCars.Count - 1;
            RentalCars.Vehicle car = RentalCars.Get(dear);
            Assert(RentalCars.CanHire(dear) && RentalCars.WhyNotHirable(dear) == null,
                "a balance of exactly one day is enough to take a car out", ref count);

            int before = ClassifiedsMarket.Credits;
            Assert(RentalCars.TryHire(dear), "and the car goes out", ref count);
            Assert(ClassifiedsMarket.Credits == before,
                "nothing was spent at the counter: a hire takes no deposit, which is what " +
                "makes it the route for a player who cannot reach a purchase price", ref count);
            Assert(RentalCars.Hires == 1, "and the counter has let one car", ref count);

            Assert(RentalCars.OnHireIndex == dear && RentalCars.HasHire,
                "the counter knows which of its cars is out", ref count);
            Assert(!RentalCars.HasUnknownHire,
                "and does not mistake its own paperwork for somebody else's", ref count);
            Assert(CarOwnership.HiredVehicleId == car.Id && CarOwnership.IsHired(car.Id),
                "the ownership record names the same car", ref count);

            // The whole point of piece 1, asked of a hire a player could actually take out.
            Assert(CarOwnership.DrivenVehicleId == car.Id &&
                   CarOwnership.DrivingHiredVehicle &&
                   CarOwnership.DrivenTenure == CarOwnership.Tenure.Hired,
                "the player is driving the hire rather than the car in their name", ref count);
            Assert(CarOwnership.BodyClassOf(car.Id) == car.Body &&
                   CarOwnership.DrivenCarBodyClass == car.Body,
                "the fitment counter asks about the hire's shape, not the starter coupe's",
                ref count);
            Assert(CarOwnership.ConditionOf(car.Id) == car.Condition,
                "and the bodywork counter about the hire's condition", ref count);
            Assert(CarOwnership.BodyValueOf(car.Id) == car.BodyValue,
                "and the valuation about the hire's body", ref count);
            // The bug this run found by writing the test. CarOwnership.NameOf reads CarCatalog,
            // which is the cars for sale, so a hire fell through to the id fallback and every
            // screen that names the driven vehicle read "Driving rental-sport" at the player -
            // MY CARS, the bodywork counter and the valuation line among them. Fixed by giving
            // the hire a name of its own, which is the fourth fact it states about itself.
            Assert(CarOwnership.NameOf(car.Id) == car.Name,
                "every screen calls the hire by the counter's name for it rather than by its " +
                "id: NameOf gave \"" + CarOwnership.NameOf(car.Id) + "\" where the counter " +
                "says \"" + car.Name + "\"", ref count);
            Assert(DripKingsTabletView.DrivenVehicleLine.IndexOf(car.Id,
                       StringComparison.Ordinal) < 0,
                "and the line on MY CARS carries no raw id either, which is where that fault " +
                "would have been seen first", ref count);
            Assert(CarOwnership.Knows(car.Id) && !CarOwnership.Owns(car.Id),
                "the hire is known to the save and owned by nobody in it", ref count);

            // One at a time, which CarOwnership.TryHire enforces and this counter has to tell
            // a player about rather than silently losing a car somebody has to bring back.
            for (int i = 0; i < RentalCars.Count; i++)
            {
                Assert(!RentalCars.CanHire(i) && !RentalCars.TryHire(i),
                    "counter car " + i + ": no second car goes out while one is", ref count);
                Assert(RentalCars.WhyNotHirable(i).Contains("already out") ||
                       RentalCars.WhyNotHirable(i).Contains("already a hire") ||
                       RentalCars.WhyNotHirable(i).Contains("Bring it back"),
                    "counter car " + i + ": and the refusal says which car is holding the slot",
                    ref count);
            }

            Assert(RentalCars.CounterNotice.Length <= LineLimit,
                "the notice with a car out fits its rect - " +
                RentalCars.CounterNotice.Length + " characters", ref count);
        }

        /// <summary>
        /// The item's own decision, driven rather than trusted: a hire must never reach
        /// <c>Roster()</c>, the count, the fleet value, a sale or a slip.
        ///
        /// <para>Carries on from <see cref="TheHire"/> with the same car out, because that is
        /// the state the claim is about.</para>
        /// </summary>
        private static void TheLiability(ref int count)
        {
            string id = CarOwnership.HiredVehicleId;
            Assert(!string.IsNullOrEmpty(id), "a car is out to ask these questions about",
                ref count);

            Assert(CarOwnership.Count == 0,
                "the hire is not counted among the cars the player owns", ref count);
            Assert(!CarOwnership.OwnsAnyCar,
                "and a player holding only a hire owns no car at all", ref count);
            for (int i = 0; i < CarOwnership.Count; i++)
                Assert(CarOwnership.IdAt(i) != id,
                    "roster position " + i + " is not the hire", ref count);
            Assert(CarOwnership.FleetValue == 0,
                "the fleet is worth nothing: a hire is a liability, so it adds no value to " +
                "what the player could sell", ref count);
            Assert(!CarOwnership.CanSell(id) && !CarOwnership.TrySell(id),
                "the hire cannot be sold, and the verb refuses as well as the flag", ref count);
            Assert(!PinkSlip.CanStakeCar(id),
                "and it cannot be put up as a pink slip, which is the other way a car leaves " +
                "a save", ref count);
            Assert(!PinkSlip.IsLastOwnedCar(id),
                "nor does it read as the last car a player owns, which is the check that " +
                "protects a fleet from emptying", ref count);

            // And the same questions about the counter's own ids, whether or not one is out:
            // the fleet must be sellable by nobody at any time.
            for (int i = 0; i < RentalCars.Count; i++)
            {
                string fleetId = RentalCars.IdOf(i);
                Assert(!CarOwnership.Owns(fleetId) && !CarOwnership.CanSell(fleetId),
                    "counter car " + i + " is owned by nobody and sellable by nobody",
                    ref count);
            }
        }

        /// <summary>
        /// The fee: when it starts, how it grows, and where it stops. Arithmetic over the day
        /// counter rather than a key per day, which is the shape
        /// <see cref="PropertyLeases"/> set and the one this project paid 866 seconds a sweep
        /// to learn.
        /// </summary>
        private static void TheFee(ref int count)
        {
            Fresh();
            int dear = RentalCars.Count - 1;
            int fee = RentalCars.DailyFeeOf(dear);
            Assert(ClassifiedsMarket.Receive(fee * 600), "a balance to charge against",
                ref count);
            Assert(RentalCars.TryHire(dear), "a car goes out", ref count);

            Assert(RentalCars.PaidToDay == SimulationClock.Day,
                "the hire is settled to the day it went out", ref count);
            Assert(RentalCars.DaysDue == 0 && RentalCars.FeeDue == 0,
                "and owes nothing on that day: the fee runs from the day after the keys " +
                "change hands, which is the lease's rule kept so the two read the same way",
                ref count);
            Assert(RentalCars.DaysDueOn(SimulationClock.Day - 5) == 0,
                "and a date before the hire owes nothing rather than a negative number",
                ref count);

            Assert(SimulationClock.AdvanceDay(), "a day passes", ref count);
            Assert(RentalCars.DaysDue == 1 && RentalCars.FeeDue == fee,
                "one roll costs one day, not two", ref count);

            for (int i = 0; i < 6; i++) SimulationClock.AdvanceDay();
            Assert(RentalCars.DaysDue == 7 && RentalCars.FeeDue == fee * 7,
                "seven rolls cost seven days, and the bill is the days times the rate",
                ref count);

            // Nothing accrues while nobody is looking, which is what makes this arithmetic
            // rather than a running total somebody has to remember to add to.
            int asked = RentalCars.FeeDue;
            Assert(RentalCars.FeeDue == asked && RentalCars.DaysDue == 7,
                "asking twice gives the same answer: the fee is derived, not accumulated",
                ref count);

            // The cap, and the thing writing this test found. The cap is on what one settle
            // charges, not on what is owed - because a capped debt would leave a save that sat
            // out longer than a year holding a car it could never hand back, however much
            // money it had.
            int absence = RentalCars.MaxCatchUpDays + 50;
            int already = RentalCars.DaysDue;
            for (int i = 0; i < absence; i++) SimulationClock.AdvanceDay();
            Assert(RentalCars.DaysDue == already + absence,
                "a very long absence owes every day of itself: " + RentalCars.DaysDue +
                " days, uncapped, because this is the debt and not the charge", ref count);
            Assert(RentalCars.FeeDue == RentalCars.DaysDue * fee,
                "and the bill is all of it", ref count);

            int owed = RentalCars.FeeDue;
            int purse = ClassifiedsMarket.Credits;
            Assert(purse >= owed, "the balance can cover the lot: " + purse + " CR against " +
                owed + " CR", ref count);
            Assert(RentalCars.SettleDueDays() == RentalCars.MaxCatchUpDays,
                "but one settle charges at most " + RentalCars.MaxCatchUpDays + " days of it, " +
                "so no single roll of the clock can empty a balance without limit", ref count);
            Assert(RentalCars.DaysDue > 0,
                "leaving the rest owed rather than forgiven", ref count);

            Assert(RentalCars.TryReturn(),
                "and the keys still go back in one press: the hand-back settles until it is " +
                "clear rather than once, which is the dead end the cap would otherwise have " +
                "built", ref count);
            Assert(ClassifiedsMarket.Credits == purse - owed,
                "having paid every day of the absence", ref count);
            Assert(!CarOwnership.HasHire, "and nothing is out", ref count);
        }

        /// <summary>
        /// The settle: idempotent per day, exact to the credit, and honest about a balance it
        /// cannot meet.
        /// </summary>
        private static void TheSettle(ref int count)
        {
            Fresh();
            int dear = RentalCars.Count - 1;
            int fee = RentalCars.DailyFeeOf(dear);

            Assert(RentalCars.SettleDueDays() == 0,
                "a settle with nothing out charges nothing", ref count);

            Assert(ClassifiedsMarket.Receive(fee * 10), "a balance of ten days", ref count);
            Assert(RentalCars.TryHire(dear), "a car goes out", ref count);
            Assert(RentalCars.SettleDueDays() == 0,
                "a settle on the day it went out charges nothing", ref count);

            int before = ClassifiedsMarket.Credits;
            Assert(SimulationClock.AdvanceDay(), "a day passes", ref count);
            Assert(RentalCars.SettleDueDays() == 1, "the settle moves one day", ref count);
            Assert(ClassifiedsMarket.Credits == before - fee,
                "and takes exactly one day's fee", ref count);
            Assert(RentalCars.FeesPaid == fee, "and records it against the counter", ref count);
            Assert(RentalCars.SettleDueDays() == 0 &&
                   ClassifiedsMarket.Credits == before - fee,
                "a second settle on the same day charges nothing: it is idempotent per day, " +
                "which is what makes it safe for the hub to call on every roll", ref count);

            for (int i = 0; i < 4; i++) SimulationClock.AdvanceDay();
            Assert(RentalCars.SettleDueDays() == 4, "four days catch up in one settle",
                ref count);
            Assert(ClassifiedsMarket.Credits == before - fee * 5,
                "and cost four days' fee", ref count);
            Assert(RentalCars.DaysDue == 0 && RentalCars.FeeDue == 0,
                "and leave nothing owed", ref count);

            // The thin balance. A lease evicts, because there is a business to take back; a
            // hire has nothing to repossess in this piece, so what cannot be paid stands owed
            // and the page says what it is.
            int left = ClassifiedsMarket.Credits;
            int days = left / fee;
            for (int i = 0; i < days + 3; i++) SimulationClock.AdvanceDay();
            int settled = RentalCars.SettleDueDays();
            Assert(settled == days,
                "the settle pays for every day the balance covers and stops: " + settled +
                " of " + (days + 3) + " days against a balance of " + left + " CR", ref count);
            Assert(ClassifiedsMarket.Credits < fee,
                "and leaves a balance that cannot meet another day", ref count);
            Assert(RentalCars.DaysDue == 3 && RentalCars.FeeDue == fee * 3,
                "with the three it could not pay still owed rather than forgiven or taken " +
                "by force", ref count);
            Assert(CarOwnership.DrivingHiredVehicle,
                "and the car still out: a hire in arrears is not repossessed, because there " +
                "is nothing in this piece to repossess it with", ref count);
            Assert(RentalCars.SettleDueDays() == 0,
                "a settle against a balance that cannot meet a day charges nothing at all, " +
                "rather than part of one", ref count);
        }

        /// <summary>
        /// The hand-back: what it refuses, what it settles on the way, and what it leaves
        /// behind.
        ///
        /// <para>Carries on from <see cref="TheSettle"/> with a car out in arrears, which is
        /// the state worth asking about - and the one a player has to be able to get out of.
        /// </para>
        /// </summary>
        private static void TheReturn(ref int count)
        {
            int owed = RentalCars.FeeDue;
            Assert(owed > 0 && CarOwnership.HasHire,
                "a car is out with something owed on it", ref count);
            Assert(!RentalCars.CanReturn && !RentalCars.TryReturn(),
                "the keys will not go back while the fee is owed and the balance is short",
                ref count);
            Assert(RentalCars.WhyNotReturnable != null &&
                   RentalCars.WhyNotReturnable.Contains("owes"),
                "and the counter says what is owed rather than refusing silently", ref count);
            Assert(RentalCars.WhyNotReturnable.Length <= LineLimit,
                "and says it inside the rect - " + RentalCars.WhyNotReturnable.Length +
                " characters", ref count);

            // The way out, and the reason the fee can be charged at all. The loaner is always
            // in the yard - FREE ROAM piece 2 made it a row for exactly this - so a player can
            // get back in a car, work a round, and clear the arrears.
            Assert(CarOwnership.TryDrive(CarOwnership.StarterCar),
                "the player takes the loaner, which is always in the yard", ref count);
            Assert(!CarOwnership.DrivingHiredVehicle && CarOwnership.HasHire,
                "and the hire stays out rather than being handed back by walking away from it",
                ref count);
            int days = RentalCars.DaysDue;
            Assert(CheapestRound() * days >= owed,
                "a round a day clears a day: " + days + " rounds at " + CheapestRound() +
                " CR against " + owed + " CR owed over " + days + " days. This is the " +
                "arithmetic the fleet's figures are chosen for, and the reason arrears are " +
                "never a corner - a player who falls behind can work out of it at the rate " +
                "they fell in", ref count);
            Assert(ClassifiedsMarket.Receive(CheapestRound() * days),
                "so that many rounds of day work are paid", ref count);
            Assert(ClassifiedsMarket.Credits >= owed,
                "which covers what the hire owes", ref count);

            Assert(RentalCars.CanReturn && RentalCars.WhyNotReturnable == null,
                "so the keys can go back", ref count);
            int before = ClassifiedsMarket.Credits;
            Assert(RentalCars.TryReturn(), "and they do", ref count);
            Assert(ClassifiedsMarket.Credits == before - owed,
                "settling what was owed on the way out", ref count);

            Assert(!CarOwnership.HasHire && !RentalCars.HasHire &&
                   RentalCars.OnHireIndex < 0,
                "nothing is out afterwards", ref count);
            Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.Owned,
                "and the player is back in a car of their own", ref count);
            Assert(RentalCars.DaysDue == 0 && RentalCars.FeeDue == 0 &&
                   RentalCars.PaidToDay == 0,
                "and the counter is owed nothing by a save with nothing out", ref count);
            Assert(!RentalCars.CanReturn && !RentalCars.TryReturn(),
                "a second hand-back refuses, and the refusal says nothing is out", ref count);
            Assert(RentalCars.WhyNotReturnable != null &&
                   RentalCars.WhyNotReturnable.Contains("Nothing is out"),
                "in those words", ref count);

            // And the day the keys change hands costs nothing, which is the other end of the
            // lease's rule: out and back the same day is free.
            Fresh();
            int cheap = 0;
            Assert(ClassifiedsMarket.Receive(RentalCars.DailyFeeOf(cheap) * 4),
                "a balance for a short hire", ref count);
            int opening = ClassifiedsMarket.Credits;
            Assert(RentalCars.TryHire(cheap) && RentalCars.TryReturn(),
                "a car goes out and comes back the same day", ref count);
            Assert(ClassifiedsMarket.Credits == opening,
                "and costs nothing at all: the fee runs from the day after", ref count);
        }

        /// <summary>
        /// A vehicle on hire that this counter did not let - a hand-edited save, or one minted
        /// straight through <see cref="CarOwnership.TryHire"/>.
        ///
        /// <para><b>This is a dead-end guard rather than a curiosity.</b>
        /// <see cref="CarOwnership.TryHire"/> refuses a second hire while one is out, so a save
        /// holding a vehicle this counter cannot price could neither hire nor - if the
        /// hand-back were gated on a fee the counter knows - return anything, for good. So the
        /// return takes back whatever is out and charges only for what the counter let.</para>
        /// </summary>
        private static void TheUnknownHire(ref int count)
        {
            Fresh();
            Assert(CarOwnership.TryHire("borrowed-from-a-mate", 300, CarCatalog.BodyClass.Sedan,
                       CarCatalog.CleanCondition),
                "a vehicle is on hire that this counter never let", ref count);

            Assert(CarOwnership.HasHire && !RentalCars.HasHire && RentalCars.HasUnknownHire,
                "the counter can tell it is not one of its own", ref count);
            Assert(RentalCars.DailyFee == 0 && RentalCars.FeeDue == 0 &&
                   RentalCars.DaysDue == 0,
                "and charges nothing a day for a car it cannot price", ref count);
            Assert(RentalCars.SettleDueDays() == 0,
                "and settles nothing against it", ref count);
            Assert(SimulationClock.AdvanceDay() && RentalCars.FeeDue == 0,
                "whatever the date does", ref count);
            Assert(RentalCars.CounterNotice.Contains("did not let") &&
                   RentalCars.CounterNotice.Length <= LineLimit,
                "the page says which case it is looking at, inside its rect", ref count);

            for (int i = 0; i < RentalCars.Count; i++)
                Assert(!RentalCars.CanHire(i),
                    "counter car " + i + ": nothing new goes out while it is", ref count);

            Assert(RentalCars.CanReturn && RentalCars.WhyNotReturnable == null,
                "but the keys can still go back, which is the dead end this avoids: " +
                "CarOwnership.TryHire refuses a second hire, so a car that could not be " +
                "returned could never be replaced either", ref count);
            int before = ClassifiedsMarket.Credits;
            Assert(RentalCars.TryReturn(), "and they do", ref count);
            Assert(ClassifiedsMarket.Credits == before,
                "free of charge, because this counter did not let it", ref count);
            Assert(!CarOwnership.HasHire && !RentalCars.HasUnknownHire,
                "and nothing is out afterwards", ref count);
        }

        /// <summary>
        /// The record: that <see cref="RentalCars.Keys"/> names everything this counter writes,
        /// that clearing it clears, and - the one that matters - that a save does not grow a
        /// key per hire.
        ///
        /// <para><b>The key count is the assertion worth the store being handed in.</b> The
        /// player's save is <c>PlayerPrefsStore</c>, which on Windows is the registry, and a
        /// churning per-record shape cost this project 866 seconds a sweep once. A hire is
        /// exactly the kind of thing that invites one key per hire, so fifty of them are taken
        /// and handed back and the count is asserted unmoved.</para>
        /// </summary>
        private static void TheRecord(MemoryStore store, ref int count)
        {
            Fresh();
            Assert(RentalCars.Keys().Length > 0, "the counter names its keys", ref count);
            foreach (string key in RentalCars.Keys())
                Assert(!string.IsNullOrEmpty(key) && key.StartsWith(RentalCars.Prefix),
                    "key " + key + " is this counter's own", ref count);

            int cheap = 0;
            int fee = RentalCars.DailyFeeOf(cheap);
            Assert(ClassifiedsMarket.Receive(fee * 200), "a balance for fifty hires", ref count);

            Assert(RentalCars.TryHire(cheap) && SimulationClock.AdvanceDay() &&
                   RentalCars.TryReturn(),
                "one hire, one day, one hand-back", ref count);
            int settled = store.KeyCount;

            for (int i = 0; i < 50; i++)
            {
                Assert(RentalCars.TryHire(cheap), "hire " + i + " goes out", ref count);
                SimulationClock.AdvanceDay();
                Assert(RentalCars.TryReturn(), "hire " + i + " comes back", ref count);
            }

            Assert(store.KeyCount == settled,
                "fifty hires and fifty hand-backs leave the save exactly as many keys as one " +
                "did - " + store.KeyCount + " - because the fee is arithmetic over the day " +
                "counter and not a key per hire", ref count);
            Assert(RentalCars.Hires == 51, "while the counter still counted every one of them",
                ref count);

            RentalCars.ClearRecord();
            foreach (string key in RentalCars.Keys())
                Assert(!SimulationStore.Current.HasKey(key),
                    "clearing the record tore up " + key, ref count);
            Assert(RentalCars.Hires == 0 && RentalCars.FeesPaid == 0,
                "and the figures read as a counter nobody has used", ref count);
        }

        /// <summary>
        /// The page: that every control it draws would do something, that it draws them where
        /// nothing else is, and that the tab row it now fills is the row it says it is.
        ///
        /// <para><b>The tab-row measurement is this run's own, and it is the reason SETTLE and
        /// RETURN are not buttons in the action column.</b> That column is where the pager
        /// strip goes, and this list pages - three cars against a capacity of three today, and
        /// a fourth is meant to be a data change rather than a screen change. So the page's own
        /// controls are rendered for real and the tab widgets counted and compared, which fails
        /// a fourth of them here rather than leaving it to be found in a screenshot.</para>
        /// </summary>
        private static void ThePage(DripKingsTabletView tablet, ref int count)
        {
            Fresh();
            var host = new GameObject("Rental Page", typeof(RectTransform));
            try
            {
                var root = (RectTransform)host.transform;
                root.sizeDelta = new Vector2(1280f, 720f);

                tablet.OpenApp(DripKingsTabletView.App.FreeRoam);
                tablet.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.Rental);
                Assert(tablet.CurrentFreeRoamSection ==
                       DripKingsTabletView.FreeRoamSection.Rental,
                    "the counter is a page a player can stand on", ref count);

                // Nothing out, empty balance: one tab, no HIRE buttons, because not one of
                // them would do anything.
                Tabs(tablet, root, 1, "nothing out and an empty balance", ref count);
                Assert(!Drawn(root, "Rental Hire 0"),
                    "no HIRE is offered on a balance that cannot cover a day: a control that " +
                    "refuses is the thing this project keeps taking off screens", ref count);
                Assert(Drawn(root, "Rental Row 0"), "but the counter's rows are drawn anyway, " +
                    "so a player can see what a day would cost", ref count);

                ClassifiedsMarket.Receive(RentalCars.DearestDailyFee * 3);
                Tabs(tablet, root, 1, "nothing out and a balance that can hire", ref count);
                for (int i = 0; i < RentalCars.Count; i++)
                    Assert(Drawn(root, "Rental Hire " + i) == RentalCars.CanHire(i),
                        "counter car " + i + ": a HIRE is drawn exactly when one would work",
                        ref count);

                int dear = RentalCars.Count - 1;
                Assert(RentalCars.TryHire(dear), "a car goes out", ref count);
                Tabs(tablet, root, 2, "a car out and nothing owed", ref count);
                Assert(Drawn(root, "Rental State " + dear) &&
                       !Drawn(root, "Rental Hire " + dear),
                    "the car that is out carries a badge where its button was", ref count);

                SimulationClock.AdvanceDay();
                Assert(RentalCars.FeeDue > 0, "and a day is owed on it", ref count);
                Tabs(tablet, root, 3, "a car out, a day owed and a balance that covers it",
                    ref count);
                Assert(3 <= DripKingsTabletView.TabCapacity,
                    "which is inside the tab row: " + DripKingsTabletView.TabCapacity +
                    " slots against the 3 this page can draw at once", ref count);

                Assert(RentalCars.TryReturn(), "the keys go back", ref count);
                Tabs(tablet, root, 1, "nothing out again", ref count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                tablet.GoHome();
            }
        }

        /// <summary>
        /// Draws the page and checks how many tab widgets it put in the tab row, and that no
        /// two of them share a place. The count is handed in rather than derived, so a control
        /// added or removed changes a number a reader can see.
        /// </summary>
        private static void Tabs(DripKingsTabletView tablet, RectTransform root, int expected,
            string state, ref int count)
        {
            Clear(root);
            tablet.Render(root, null, null);

            Transform page = root.Find(DripKingsTabletView.PageNodeName);
            Assert(page != null, state + ": the page is drawn", ref count);

            int tabs = 0;
            var seen = new System.Collections.Generic.List<float>();
            RectTransform[] drawn = ((RectTransform)page)
                .GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < drawn.Length; i++)
            {
                if (!drawn[i].name.EndsWith(" Tab")) continue;
                tabs++;
                float x = drawn[i].anchoredPosition.x;
                for (int j = 0; j < seen.Count; j++)
                    Assert(Mathf.Abs(seen[j] - x) > 1f,
                        state + ": " + drawn[i].name + " is not drawn on top of another tab - " +
                        "the overlap nothing else in this project checks for", ref count);
                seen.Add(x);
            }

            Assert(tabs == expected,
                state + ": the page draws " + expected + " tab" + (expected == 1 ? "" : "s") +
                ", and drew " + tabs, ref count);
            Assert(tabs <= DripKingsTabletView.TabCapacity,
                state + ": and no more than the tab row holds", ref count);
        }

        /// <summary>Whether a widget of that name is on the page as it stands.</summary>
        private static bool Drawn(RectTransform root, string name)
        {
            Transform page = root.Find(DripKingsTabletView.PageNodeName);
            if (page == null) return false;
            RectTransform[] drawn = ((RectTransform)page)
                .GetComponentsInChildren<RectTransform>(true);
            for (int i = 0; i < drawn.Length; i++)
                if (drawn[i].name == name) return true;
            return false;
        }

        /// <summary>Empties the render root between draws.</summary>
        private static void Clear(RectTransform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);
        }

        /// <summary>
        /// Puts the isolated store back to a save with no cars, no hire, no credits and the
        /// clock at day one. Every section starts from here, so one section's leftovers cannot
        /// be the reason the next one passes.
        /// </summary>
        private static void Fresh()
        {
            if (CarOwnership.HasHire) CarOwnership.EndHire();
            CarOwnership.Forget();
            RentalCars.ClearRecord();
            SimulationClock.Reset();
            SimulationStore.Current.DeleteKey(ClassifiedsMarket.CreditsKey);
            SimulationStore.Current.Save();
        }

        /// <summary>
        /// What the cheapest round on the day-work board pays. Walked rather than written down,
        /// so the fee ceiling this suite holds moves with the board instead of drifting from
        /// it - the habit the day-work suite's own measurements have.
        /// </summary>
        private static int CheapestRound()
        {
            int cheapest = int.MaxValue;
            for (int i = 0; i < DayWork.Count; i++)
            {
                DayWork.Job job = DayWork.At(i);
                if (job != null && job.Pay < cheapest) cheapest = job.Pay;
            }

            return cheapest == int.MaxValue ? 0 : cheapest;
        }

        /// <summary>The cheapest day on the counter, for the figures line.</summary>
        private static int CheapestFee()
        {
            int cheapest = int.MaxValue;
            for (int i = 0; i < RentalCars.Count; i++)
                if (RentalCars.DailyFeeOf(i) < cheapest) cheapest = RentalCars.DailyFeeOf(i);
            return cheapest == int.MaxValue ? 0 : cheapest;
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new Exception("Rental car assertion failed: " + message);
            count++;
        }
    }
}
#endif
