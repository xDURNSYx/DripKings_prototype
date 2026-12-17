#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers what a repair leaves behind: the rebuild on a car's record, what it costs the
    /// car for good, and the floor it stops at.
    ///
    /// <para><b>The load-bearing assertion is that the floor is reachable and absolute.</b>
    /// Value loss on repair compounds, so the whole risk in this item is a well-driven car -
    /// the one a player has actually used the game with - quietly becoming worth nothing. The
    /// suite grinds a car through far more repairs than the floor needs and holds that its
    /// book value stops falling, that a dealer still pays for it, and that it can still be
    /// sold, raced and driven.</para>
    ///
    /// <para><b>The second is that the bill is still honest.</b> A repair raises what a car is
    /// worth and lowers it in the same movement, so the materials have to be priced against
    /// what is actually left over. Get that wrong and the no-profit proof the repair item
    /// built reads backwards: a player charged for value they never receive. Checked at every
    /// history a car can have rather than at a fresh one.</para>
    ///
    /// <para><b>And the third is that a history cannot be laundered.</b> A car id names a car
    /// and not a car for all time - selling one puts its listing back in the paper - so the
    /// same id can arrive twice. The record is cleared both ways, and the round trip that
    /// clears it is held to be a worse deal than keeping the rebuilt car, or washing a history
    /// would be the money printer this item introduced.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: nothing to snapshot,
    /// nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarHistorySmokeTests
    {
        /// <summary>A balance big enough to buy anything in the paper and rebuild it for weeks.</summary>
        private const int DeepPockets = 1000000;

        [MenuItem("Drip Kings/MVP/Run Car History Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    TheArithmetic(ref assertions);
                    TheFloorIsReachableAndAbsolute(ref assertions);
                    TheBreakEvenBand(ref assertions);
                    ARebuiltCarBooksLower(ref assertions);
                    TheBillIsQuotedAgainstWhatIsLeft(ref assertions);
                    MendingStillCannotPay(ref assertions);
                    AHistoryCannotBeLaundered(ref assertions);
                    TheRecordIsPerCar(ref assertions);
                    OnlyARepairWritesIt(ref assertions);
                    TheLoanerCarriesOneToo(ref assertions);
                    ARebuiltCarIsNeverADeadEnd(ref assertions);
                    CorruptSaves(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_HISTORY_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_HISTORY_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the world

        /// <summary>
        /// A clean save: no cars, no parts, no shop, no credits, the loaner straight and with
        /// nothing on its record. Called at the head of each section, so a section cannot pass
        /// on a history a section above it ran up.
        /// </summary>
        private static void ResetWorld()
        {
            CarOwnership.Forget();
            CarValuation.ResetCondition();
            CarValuation.ResetRepairHistory();
            ClassifiedsMarket.ReleaseFittedParts();
            ClassifiedsMarket.ClearShopStock();
            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            SimulationClock.Reset();
            SimulationClock.SetPhase(DayPhase.Daytime);
        }

        /// <summary>Buys the listing at that position outright and answers its id.</summary>
        private static string Buy(int listingIndex)
        {
            ClassifiedsMarket.Receive(DeepPockets);
            if (!CarOwnership.TryBuy(listingIndex))
                throw new InvalidOperationException(
                    "could not buy listing " + listingIndex + " with a deep balance");
            return CarCatalog.Get(listingIndex).Id;
        }

        /// <summary>
        /// Wrecks a car and pays to have it put right, which is the only way a rebuild reaches
        /// the record. Answers what the repair cost.
        /// </summary>
        private static int WreckAndMend(string id)
        {
            ClassifiedsMarket.Receive(DeepPockets);
            if (!CarOwnership.SetConditionOf(id, 0))
                throw new InvalidOperationException("could not wreck " + id);

            int bill = CarRepair.TotalBill(id);
            if (!CarRepair.TryRepair(id))
                throw new InvalidOperationException("could not mend " + id);
            return bill;
        }

        // --------------------------------------------------------------- the arithmetic

        /// <summary>
        /// What a count of repairs leaves of a car, as a pure function: the whole of it at
        /// nought, never rising, never below the floor, and safe to ask about a count no verb
        /// could produce.
        /// </summary>
        private static void TheArithmetic(ref int count)
        {
            Assert(CarValuation.HistoryPermille(0) == CarValuation.UntouchedHistory,
                "a car nobody has mended books at the whole of its value", ref count);
            Assert(CarValuation.HistoryPermille(-5) == CarValuation.UntouchedHistory,
                "and so does one whose count reads as nonsense", ref count);
            Assert(CarValuation.UntouchedHistory == CarValuation.Permille,
                "untouched is the whole scale rather than a figure of its own", ref count);
            Assert(CarValuation.HistoryFloor > 0 &&
                   CarValuation.HistoryFloor < CarValuation.UntouchedHistory,
                "the floor sits inside the scale", ref count);
            Assert(CarValuation.RepairLossPermille > 0 &&
                   CarValuation.RepairLossPermille < CarValuation.Permille,
                "and one rebuild takes a share rather than all or nothing", ref count);

            // Swept rather than sampled: a history has to be sorted and floored at every count
            // between a fresh car and far past the floor, not only at the ends.
            int previous = CarValuation.UntouchedHistory;
            for (int repairs = 0; repairs <= CarValuation.RepairsToFloor * 4; repairs++)
            {
                int history = CarValuation.HistoryPermille(repairs);
                Assert(history >= CarValuation.HistoryFloor &&
                       history <= CarValuation.UntouchedHistory,
                    "a history of " + repairs + " repairs stays inside the scale", ref count);
                Assert(history <= previous,
                    "and never reads better than a history of one repair fewer", ref count);
                previous = history;
            }
        }

        /// <summary>
        /// <b>The floor the item asks for.</b> Depreciation bottoms out: at a reachable number
        /// of repairs, not at infinity, and nothing past it moves the figure again.
        /// </summary>
        private static void TheFloorIsReachableAndAbsolute(ref int count)
        {
            int toFloor = CarValuation.RepairsToFloor;

            Assert(toFloor > 1,
                "the floor is not reached by a single repair", ref count);
            Assert(toFloor < 1000,
                "and is reached by a number of repairs a player could actually reach",
                ref count);
            Assert(CarValuation.HistoryPermille(toFloor) == CarValuation.HistoryFloor,
                "that many repairs put a car exactly on the floor", ref count);
            Assert(CarValuation.HistoryPermille(toFloor - 1) > CarValuation.HistoryFloor,
                "and one fewer leaves it above", ref count);
            Assert(CarValuation.HistoryPermille(toFloor + 1) == CarValuation.HistoryFloor &&
                   CarValuation.HistoryPermille(int.MaxValue) == CarValuation.HistoryFloor,
                "nothing past the floor takes a car any lower, however long the record",
                ref count);

            // The floor is on the history alone. Condition keeps its own, and the two multiply
            // rather than replacing each other, which is what makes the worst case worth
            // stating out loud: a quarter of three-fifths, and still never nothing.
            var worst = new CarValuation.Car(1000, 0, 0, CarValuation.HistoryFloor);
            Assert(CarValuation.Value(worst) ==
                   1000 * CarValuation.ConditionFloor / CarValuation.Permille *
                   CarValuation.HistoryFloor / CarValuation.Permille,
                "the two floors multiply, which is the worst a body can ever book", ref count);
            Assert(CarValuation.Value(worst) > 0,
                "and the worst is still worth something", ref count);
            Assert(CarValuation.SellBackPrice(worst) >= 1,
                "so a dealer still opens the escape hatch on it", ref count);
        }

        // -------------------------------------------------------------- the break-even

        /// <summary>
        /// Where a shop takes the job on and where it turns it away, which this item had to
        /// introduce: a rebuild costs standing value whatever it mends, so mending a scratch
        /// would destroy more than it restores.
        ///
        /// <para>The band is not a figure written beside the rule. It falls out of the loss
        /// rate, and the identity is pinned here so that turning one turns both: a car the
        /// paper still grades showroom-fresh is a car a panel beater waves off.</para>
        /// </summary>
        private static void TheBreakEvenBand(ref int count)
        {
            ResetWorld();

            Assert(CarValuation.RepairLossPermille ==
                   CarValuation.Permille - CarCatalog.ShowroomCondition,
                "the loss rate is the showroom grade's own complement, not a second figure",
                ref count);

            for (int listing = 0; listing < CarCatalog.Count; listing++)
            {
                ResetWorld();
                string id = Buy(listing);
                ClassifiedsMarket.Receive(DeepPockets);

                CarOwnership.SetConditionOf(id, CarValuation.MintCondition);
                Assert(!CarRepair.NeedsRepair(id) && !CarRepair.WorthMending(id),
                    "listing " + listing + ": a straight car is no job at all", ref count);

                CarOwnership.SetConditionOf(id, CarCatalog.ShowroomCondition);
                Assert(CarRepair.NeedsRepair(id) && !CarRepair.WorthMending(id),
                    "listing " + listing + ": a showroom-fresh car is damaged and refused",
                    ref count);
                Assert(CarRepair.WhyNoRepair(id).Length > 0 && !CarRepair.TryRepair(id),
                    "listing " + listing + ": and the counter says so rather than charging",
                    ref count);
                Assert(CarOwnership.RepairsOf(id) == 0,
                    "listing " + listing + ": a refused job leaves nothing on the record",
                    ref count);

                CarOwnership.SetConditionOf(id, CarCatalog.CleanCondition);
                Assert(CarRepair.WorthMending(id),
                    "listing " + listing + ": a car below the showroom grade is worth mending",
                    ref count);

                // Monotone, which is the property rather than the boundary: a car worth
                // mending at one condition is worth mending at every worse one. Rounding at a
                // small body value can shift the exact credit the boundary falls on; nothing
                // can make a worse car a worse job.
                bool mendable = false;
                for (int condition = CarValuation.MintCondition; condition >= 0; condition -= 5)
                {
                    CarOwnership.SetConditionOf(id, condition);
                    bool now = CarRepair.WorthMending(id);
                    Assert(!mendable || now,
                        "listing " + listing + " at " + condition +
                        ": a worse car is never a worse job", ref count);
                    mendable |= now;
                }

                Assert(mendable,
                    "listing " + listing + ": a wrecked car is always worth mending",
                    ref count);
            }
        }

        /// <summary>
        /// <b>What the item is for.</b> A repaired car is worth less than one that never
        /// needed the work, every time, until the floor - and the save says why, rather than
        /// the price moving for no reason a player can read.
        /// </summary>
        private static void ARebuiltCarBooksLower(ref int count)
        {
            ResetWorld();
            string id = Buy(CarCatalog.CheapestIndex);
            CarOwnership.SetConditionOf(id, CarValuation.MintCondition);

            int original = CarOwnership.ValueOf(id);
            Assert(CarOwnership.RepairsOf(id) == 0 &&
                   CarOwnership.HistoryOf(id) == CarValuation.UntouchedHistory,
                "a car arrives from the paper with nothing on its record", ref count);

            int previous = original;
            for (int rebuild = 1; rebuild <= CarValuation.RepairsToFloor + 3; rebuild++)
            {
                WreckAndMend(id);

                Assert(CarOwnership.RepairsOf(id) == rebuild,
                    "rebuild " + rebuild + " is on the record", ref count);
                Assert(CarRepair.ConditionOf(id) == CarValuation.MintCondition,
                    "and the panels are straight again", ref count);

                int now = CarOwnership.ValueOf(id);
                Assert(now <= previous,
                    "rebuild " + rebuild + ": a straight car never books better than it did "
                    + "before the work", ref count);
                Assert(now < original || CarOwnership.HistoryOf(id) ==
                       CarValuation.UntouchedHistory,
                    "rebuild " + rebuild + ": a rebuilt car books below an original",
                    ref count);
                previous = now;
            }

            Assert(CarOwnership.HistoryOf(id) == CarValuation.HistoryFloor,
                "a car mended past the floor is sitting on it", ref count);
            Assert(CarOwnership.ValueOf(id) > 0 && CarOwnership.SellBackPriceOf(id) >= 1,
                "and is still worth something to a dealer", ref count);

            // Past the floor the loss stops, which is what bottoming out means: the same
            // straight car books the same figure however many more times it is mended.
            int settled = CarOwnership.ValueOf(id);
            WreckAndMend(id);
            Assert(CarOwnership.ValueOf(id) == settled,
                "a rebuild past the floor costs the car no further value", ref count);
            Assert(CarRepair.ValueLostToHistoryBy(id) == 0,
                "and the page says so before the player pays", ref count);
        }

        // ---------------------------------------------------------------- the bill

        /// <summary>
        /// <b>The bill is quoted against what is actually left over.</b> A repair gives
        /// condition back and takes standing value away, so the materials are priced on the
        /// difference - the car as it will stand afterwards against the car as it stands now.
        /// Priced against a history the car will not have, the bill would charge for value the
        /// player never receives.
        /// </summary>
        private static void TheBillIsQuotedAgainstWhatIsLeft(ref int count)
        {
            ResetWorld();
            string id = Buy(CarCatalog.Count - 1);
            ClassifiedsMarket.Receive(DeepPockets);

            for (int rebuild = 0; rebuild <= CarValuation.RepairsToFloor + 1; rebuild++)
            {
                for (int condition = 0; condition < CarValuation.MintCondition; condition += 50)
                {
                    CarOwnership.SetConditionOf(id, condition);
                    if (!CarRepair.WorthMending(id)) continue;

                    CarValuation.Car car = CarOwnership.Describe(id);
                    var mended = new CarValuation.Car(car.BodyValue,
                        CarValuation.MintCondition, car.FittedPartsValue,
                        CarRepair.HistoryAfterRepair(id));

                    Assert(CarRepair.ValueRestoredBy(id) ==
                           CarValuation.Value(mended) - CarValuation.Value(car),
                        "rebuild " + rebuild + " at " + condition +
                        ": the quote is the value the work actually leaves behind", ref count);
                    Assert(CarRepair.PartsBill(id) == CarRepair.ValueRestoredBy(id),
                        "rebuild " + rebuild + " at " + condition +
                        ": the materials cost what they put back", ref count);
                    Assert(CarRepair.TotalBill(id) >= CarRepair.ValueRestoredBy(id),
                        "rebuild " + rebuild + " at " + condition +
                        ": and the whole bill is never less than that", ref count);
                }

                CarOwnership.SetConditionOf(id, 0);
                if (CarRepair.WorthMending(id)) WreckAndMend(id);
            }
        }

        /// <summary>
        /// The repair item's load-bearing proof, re-run with a history behind the car. Buying
        /// a damaged car, mending it and selling it on loses money at every rebuild, so the
        /// value loss cannot have opened the flip the no-profit guard closed.
        /// </summary>
        private static void MendingStillCannotPay(ref int count)
        {
            for (int listing = 0; listing < CarCatalog.Count; listing++)
            {
                for (int rebuild = 0; rebuild <= 2; rebuild++)
                {
                    ResetWorld();
                    string id = Buy(listing);
                    ClassifiedsMarket.Receive(DeepPockets);

                    for (int i = 0; i < rebuild; i++) WreckAndMend(id);

                    int asking = CarCatalog.AskingPrice(listing);
                    CarOwnership.SetConditionOf(id, CarCatalog.RoughCondition);

                    // What the dealer would give for it as it stands, against what he gives
                    // once it is straight. The difference is everything the repair can
                    // possibly return, and it has to come to less than the repair cost.
                    int offerDamaged = CarOwnership.SellBackPriceOf(id);
                    int bill = CarRepair.TotalBill(id);
                    Assert(CarRepair.WorthMending(id) && CarRepair.TryRepair(id),
                        "listing " + listing + " at rebuild " + rebuild +
                        ": a rough car is mended", ref count);

                    int offerMended = CarOwnership.SellBackPriceOf(id);
                    Assert(offerMended - offerDamaged < bill,
                        "listing " + listing + " at rebuild " + rebuild +
                        ": mending adds less to the offer than it cost", ref count);
                    Assert((long)asking + bill > offerMended,
                        "listing " + listing + " at rebuild " + rebuild +
                        ": and the whole buy-mend-sell round trip loses money", ref count);

                    Assert(CarOwnership.TrySell(id),
                        "listing " + listing + ": and the car sold", ref count);
                    Assert(CarOwnership.SellBackPriceOf(id) == 0,
                        "listing " + listing + ": and is gone from the record", ref count);
                }
            }
        }

        /// <summary>
        /// <b>A history cannot be washed off.</b> A car id is not unique over time: selling a
        /// car puts its listing back in the paper, so the same id can be bought again. The
        /// record is cleared both ways - or a brand-new car would inherit somebody else's
        /// rebuilds and be quietly sold at a price the paper no longer justifies - and the
        /// wash itself has to cost more than the history it removes.
        /// </summary>
        private static void AHistoryCannotBeLaundered(ref int count)
        {
            ResetWorld();
            int listing = CarCatalog.CheapestIndex;
            string id = Buy(listing);
            ClassifiedsMarket.Receive(DeepPockets);

            for (int i = 0; i < CarValuation.RepairsToFloor; i++) WreckAndMend(id);
            Assert(CarOwnership.RepairsOf(id) == CarValuation.RepairsToFloor,
                "the car carries a long record", ref count);

            int rebuiltWorth = CarOwnership.ValueOf(id);
            int offer = CarOwnership.SellBackPriceOf(id);
            int asking = CarCatalog.AskingPrice(listing);

            int before = ClassifiedsMarket.Credits;
            Assert(CarOwnership.TrySell(id), "it sells back", ref count);
            // Read straight out of the store rather than through RepairsOf, which answers
            // nought for any car the player does not own and so would pass whether or not the
            // key was ever torn up. The key is the thing the next car of this name inherits.
            Assert(!SimulationStore.Current.HasKey(CarOwnership.RepairsKeyPrefix + id),
                "and the sale takes its record with it, rather than leaving it for the next "
                + "car of the same name", ref count);

            Assert(CarOwnership.TryBuy(listing), "the same listing is bought again", ref count);
            Assert(CarOwnership.RepairsOf(id) == 0 &&
                   CarOwnership.HistoryOf(id) == CarValuation.UntouchedHistory,
                "and arrives as a car nobody has mended", ref count);
            Assert(CarOwnership.ValueOf(id) > rebuiltWorth,
                "which is worth more than the one that was sold", ref count);

            int spent = before - ClassifiedsMarket.Credits;
            Assert(spent > 0 && asking > offer,
                "washing a history costs the dealer's spread and then the asking price again",
                ref count);
            Assert(spent > CarOwnership.ValueOf(id) - rebuiltWorth,
                "which is more than the history was costing the car, so the wash never pays",
                ref count);
        }

        // ----------------------------------------------------------------- the record

        /// <summary>
        /// A record belongs to one car. Mending the car in front of the counter leaves every
        /// other car in the fleet exactly where it was, which is the same per-car discipline
        /// the body value and the body class already keep - and the thing part ownership still
        /// does not.
        /// </summary>
        private static void TheRecordIsPerCar(ref int count)
        {
            ResetWorld();
            if (CarCatalog.Count < 2) return;

            string first = Buy(0);
            string second = Buy(1);
            ClassifiedsMarket.Receive(DeepPockets);
            Assert(CarOwnership.TryDrive(first), "the first car is taken out", ref count);

            int secondWorth = CarOwnership.ValueOf(second);
            for (int i = 0; i < 3; i++) WreckAndMend(first);

            Assert(CarOwnership.RepairsOf(first) == 3,
                "the mended car carries all three rebuilds", ref count);
            Assert(CarOwnership.RepairsOf(second) == 0,
                "and the other car carries none of them", ref count);
            Assert(CarOwnership.ValueOf(second) == secondWorth,
                "so its value has not moved", ref count);
            Assert(CarOwnership.HistoryOf(second) == CarValuation.UntouchedHistory,
                "and it still books as an original", ref count);
        }

        /// <summary>
        /// Only a repair writes a rebuild down. Damage does not, driving does not, and a shop
        /// cannot be asked to record one for a car the player does not own: a history is what
        /// a repair leaves behind, so anything that mended nothing leaves nothing.
        /// </summary>
        private static void OnlyARepairWritesIt(ref int count)
        {
            ResetWorld();
            string id = Buy(CarCatalog.CheapestIndex);
            ClassifiedsMarket.Receive(DeepPockets);

            float wall = 0f;
            CarRepair.RecordImpact(CarRepair.WreckingImpactSpeed, wall);
            Assert(CarOwnership.RepairsOf(id) == 0,
                "a crash marks the panels and not the record", ref count);

            CarOwnership.TryDrive(CarOwnership.StarterCar);
            CarOwnership.TryDrive(id);
            Assert(CarOwnership.RepairsOf(id) == 0,
                "and swapping cars writes nothing either", ref count);

            Assert(!CarOwnership.RecordRepairOf("no-such-car"),
                "a car the player does not own cannot be given a rebuild", ref count);
            Assert(!CarRepair.TryRepair("no-such-car"),
                "and cannot be mended", ref count);

            int before = CarOwnership.RepairsOf(id);
            WreckAndMend(id);
            Assert(CarOwnership.RepairsOf(id) == before + 1,
                "one repair writes exactly one rebuild", ref count);
        }

        /// <summary>
        /// The loaner carries a record too, which is deliberate: a car that shrugged off its
        /// own history would make the first hour the one place in the game where rebuilding is
        /// free. What it must not do is price the beginner out, so the kindness rule the
        /// repair item pinned is re-checked at every history the loaner can reach.
        /// </summary>
        private static void TheLoanerCarriesOneToo(ref int count)
        {
            ResetWorld();
            ClassifiedsMarket.Receive(DeepPockets);

            Assert(CarOwnership.DrivingStarterCar,
                "a fresh save is in the loaner", ref count);
            Assert(CarOwnership.RepairsOf(CarOwnership.StarterCar) == 0,
                "with nothing on its record", ref count);

            for (int rebuild = 1; rebuild <= CarValuation.RepairsToFloor + 2; rebuild++)
            {
                CarOwnership.SetConditionOf(CarOwnership.StarterCar, 0);
                int bill = CarRepair.TotalBill(CarOwnership.StarterCar);

                Assert(bill <= LocalGarage.StartingAllowance,
                    "rebuild " + rebuild + ": the worst bill on the loaner is still payable "
                    + "on the opening allowance", ref count);
                Assert(CarRepair.TryRepairDrivenCar(),
                    "rebuild " + rebuild + ": and the loaner is put right", ref count);
                Assert(CarValuation.RecordedRepairs == rebuild,
                    "rebuild " + rebuild + ": which is on its record", ref count);
            }

            Assert(CarValuation.RecordedHistory == CarValuation.HistoryFloor,
                "a much-mended loaner sits on the floor", ref count);
            Assert(!CarOwnership.CanSell(CarOwnership.StarterCar),
                "and is still not something a dealer will take", ref count);
            Assert(CarValuation.CurrentCarValue > 0,
                "but is still worth something, which pink slips read", ref count);

            CarValuation.ResetRepairHistory();
            Assert(CarValuation.RecordedRepairs == 0 &&
                   CarValuation.RecordedHistory == CarValuation.UntouchedHistory,
                "and a run putting a save back can clear it", ref count);
        }

        /// <summary>
        /// <b>A rebuilt car is never a dead end</b>, which is the repair item's guarantee read
        /// one item on: a car mended to its floor still drives, still sells, and a player
        /// holding nothing but one still has a car nobody can take.
        /// </summary>
        private static void ARebuiltCarIsNeverADeadEnd(ref int count)
        {
            ResetWorld();
            string id = Buy(CarCatalog.CheapestIndex);
            for (int i = 0; i < CarValuation.RepairsToFloor + 1; i++) WreckAndMend(id);

            Assert(CarOwnership.ActiveCarId == id, "the rebuilt car is the one being driven",
                ref count);
            Assert(CarOwnership.ValueOf(id) >= 1 && CarOwnership.SellBackPriceOf(id) >= 1,
                "and a dealer still pays for it", ref count);

            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            Assert(ClassifiedsMarket.Credits == 0, "with the balance emptied", ref count);
            Assert(CarOwnership.TrySell(id), "the escape hatch still opens", ref count);
            Assert(ClassifiedsMarket.Credits >= 1,
                "and pays something for a car with a long record", ref count);
            Assert(CarOwnership.DrivingStarterCar,
                "leaving the player in the loaner rather than nowhere", ref count);
        }

        // ----------------------------------------------------------------- bad saves

        /// <summary>
        /// A count no verb could write is read as the nearest thing that makes sense, rather
        /// than throwing on the way into a quote or spinning on the way through the
        /// arithmetic.
        /// </summary>
        private static void CorruptSaves(ref int count)
        {
            ResetWorld();
            string id = Buy(CarCatalog.CheapestIndex);
            ClassifiedsMarket.Receive(DeepPockets);

            SimulationStore.Current.SetInt(CarOwnership.RepairsKeyPrefix + id, -9999);
            Assert(CarOwnership.RepairsOf(id) == 0,
                "a record edited below nought reads as a car nobody has mended", ref count);
            Assert(CarOwnership.HistoryOf(id) == CarValuation.UntouchedHistory,
                "and books as one", ref count);

            SimulationStore.Current.SetInt(CarOwnership.RepairsKeyPrefix + id, int.MaxValue);
            Assert(CarOwnership.HistoryOf(id) == CarValuation.HistoryFloor,
                "a record edited past anything reachable reads as the floor", ref count);
            Assert(CarOwnership.ValueOf(id) > 0,
                "and is quoted without throwing", ref count);

            CarOwnership.SetConditionOf(id, 0);
            Assert(CarRepair.TotalBill(id) >= 0 && CarRepair.HistoryLine(id).Length > 0,
                "and the counter still reads it out", ref count);
            Assert(CarRepair.TryRepair(id),
                "and the car can still be put right", ref count);
            Assert(CarOwnership.HistoryOf(id) == CarValuation.HistoryFloor,
                "which leaves it on the floor rather than overflowing off it", ref count);
        }

        // ------------------------------------------------------------------- wording

        /// <summary>
        /// What the counter says matches what the record holds: an original says so, a rebuild
        /// is counted in words a player can read, and the floor is named at the point it
        /// changes the rule rather than left to be inferred.
        /// </summary>
        private static void Wording(ref int count)
        {
            ResetWorld();
            string id = Buy(CarCatalog.CheapestIndex);
            ClassifiedsMarket.Receive(DeepPockets);
            CarOwnership.SetConditionOf(id, CarValuation.MintCondition);

            Assert(CarRepair.HistoryLine(id).Contains("ORIGINAL"),
                "a car nobody has mended reads as an original", ref count);
            Assert(!CarRepair.HistoryLine(id).Contains("BOOKS AT"),
                "rather than as rebuilt nought times and booking at the whole of itself",
                ref count);
            Assert(CarRepair.HistoryLine("no-such-car").Length == 0,
                "and a car that is not the player's has no record to read out", ref count);

            WreckAndMend(id);
            Assert(CarRepair.HistoryLine(id).Contains("REBUILT 1 TIME") &&
                   !CarRepair.HistoryLine(id).Contains("TIMES"),
                "one rebuild is one time rather than one times", ref count);
            Assert(CarRepair.HistoryLine(id).Contains("%"),
                "and the line says what the record leaves of the car", ref count);

            WreckAndMend(id);
            Assert(CarRepair.HistoryLine(id).Contains("REBUILT 2 TIMES"),
                "two rebuilds are counted", ref count);
            Assert(!CarRepair.HistoryLine(id).Contains("AS LOW AS IT GOES"),
                "and a car above the floor is not told it has reached it", ref count);

            for (int i = 0; i < CarValuation.RepairsToFloor; i++) WreckAndMend(id);
            Assert(CarRepair.HistoryLine(id).Contains("AS LOW AS IT GOES"),
                "a car on the floor is told so, because the rule changes there", ref count);

            // The refusal a scratch earns is worded for the car rather than the balance, and
            // the page carries it rather than drawing a button it would have to refuse.
            ResetWorld();
            string fresh = Buy(CarCatalog.CheapestIndex);
            CarOwnership.SetConditionOf(fresh, CarCatalog.ShowroomCondition);
            string why = CarRepair.WhyNoRepair(fresh);
            Assert(why.Length > 0 && why.ToLowerInvariant().Contains("scratch"),
                "a showroom-fresh car is turned away in the car's own terms", ref count);
            Assert(DripKingsTabletView.BodyworkNotice.Contains(
                       CarOwnership.NameOf(fresh)) &&
                   DripKingsTabletView.BodyworkNotice.Contains("scratch"),
                "and the counter notice says the same thing", ref count);
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
