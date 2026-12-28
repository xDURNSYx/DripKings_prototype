#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers what a knock does to a car and what a shop charges to put it right.
    ///
    /// <para><b>The load-bearing assertion is that mending a car can never pay.</b> A repair
    /// raises what a car is worth, so a bill cheaper than the value it restores turns a
    /// damaged car into something to buy, mend and sell. It is checked as a property over
    /// every car in the paper and every condition in range rather than at one example,
    /// because the listing that would break it is the one somebody adds later: the whole
    /// point of pricing the materials at what they restore is that the proof holds whatever
    /// the catalogue says.</para>
    ///
    /// <para><b>And the kinder property underneath it.</b> The worst bill the loaner can
    /// present is payable on the opening allowance, which is what stops a beginner's first
    /// crash from ending their first hour. Because the loaner's body value <i>is</i> that
    /// allowance, the two move together, so this is a statement about
    /// <see cref="CarRepair.LabourPermille"/> rather than about the number 150.</para>
    ///
    /// <para><b>A wreck never ends a car</b> - the scope doc's own words - so a car at the
    /// worst condition the save can record still drives, still races, still sells and is
    /// still worth something, and a player holding nothing can still earn. Checked here
    /// rather than trusted, because every item from here on gets to assume it.</para>
    ///
    /// <para><b>The impact rule is tested and the component that calls it is not.</b> Nothing
    /// in a batch run can drive a car into a wall, so the rule lives in
    /// <see cref="CarRepair"/> as a pure function and <see cref="RaceCollisionDamage"/> is
    /// three lines over the top of it. What a gate can hold is the ground case: a car resting
    /// on a road re-contacts it over every bump, so a rule that read speed alone would bill a
    /// player for driving.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: nothing to snapshot,
    /// nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarRepairSmokeTests
    {
        /// <summary>A balance big enough to buy anything in the paper and mend it afterwards.</summary>
        private const int DeepPockets = 100000;

        [MenuItem("Drip Kings/MVP/Run Car Repair Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    TheImpactRule(ref assertions);
                    TheGroundIsNotAWall(ref assertions);
                    DamageAccumulates(ref assertions);
                    TheBillIsItemised(ref assertions);
                    OwningTheShopRemovesTheLabour(ref assertions);
                    MendingCannotPay(ref assertions);
                    TheLoanerFitsTheAllowance(ref assertions);
                    RepairMovesTheRightCredits(ref assertions);
                    RepairIsRefusedPlainly(ref assertions);
                    AWreckNeverEndsACar(ref assertions);
                    DamageNeverRaisesAPrice(ref assertions);
                    TheCue(ref assertions);
                    Pages(ref assertions);
                    CorruptSaves(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_REPAIR_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_REPAIR_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the world

        /// <summary>
        /// A clean save: no cars, no parts, no shop, no credits, the loaner straight and the
        /// clock back at its first day. Called at the head of each section rather than once
        /// at the top, so a section cannot pass on state a section above it left behind.
        /// </summary>
        private static void ResetWorld()
        {
            CarOwnership.Forget();
            CarValuation.ResetCondition();
            // The loaner's rebuild count outlives Forget, which only knows about owned cars,
            // and a section that opened on a car with a history behind it would be reading
            // prices a section above it had moved. The HISTORY suite owns that behaviour.
            CarValuation.ResetRepairHistory();
            ClassifiedsMarket.ReleaseFittedParts();
            ClassifiedsMarket.ClearShopStock();
            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            DayWork.ClearRecord();
            CircuitRacing.ClearRecord();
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

        // -------------------------------------------------------------- the impact rule

        /// <summary>
        /// What one hit takes off, as a pure function: nothing below the harmless speed,
        /// everything at the wrecking speed, and a straight line between the two that never
        /// steps backwards.
        /// </summary>
        private static void TheImpactRule(ref int count)
        {
            const float wall = 0f;

            Assert(CarRepair.DamageFromImpact(0f, wall) == 0,
                "a stationary touch marks nothing", ref count);
            Assert(CarRepair.DamageFromImpact(CarRepair.HarmlessImpactSpeed, wall) == 0,
                "a knock at exactly the harmless speed marks nothing", ref count);
            Assert(CarRepair.DamageFromImpact(CarRepair.WreckingImpactSpeed, wall) ==
                   CarRepair.WorstImpactDamage,
                "the wrecking speed does the worst one hit can do", ref count);
            Assert(CarRepair.DamageFromImpact(CarRepair.WreckingImpactSpeed * 4f, wall) ==
                   CarRepair.WorstImpactDamage,
                "nothing above the wrecking speed does more than the worst", ref count);

            // Swept rather than sampled: the ramp has to be sorted and capped at every speed
            // the game can hand it, not only at the two ends somebody thought to check.
            int previous = 0;
            for (float speed = 0f; speed <= CarRepair.WreckingImpactSpeed * 2f; speed += 0.25f)
            {
                int damage = CarRepair.DamageFromImpact(speed, wall);
                Assert(damage >= 0 && damage <= CarRepair.WorstImpactDamage,
                    "impact damage at " + speed + " stays inside its range", ref count);
                Assert(damage >= previous,
                    "a harder hit at " + speed + " never marks a car less", ref count);
                previous = damage;
            }

            // A beginner's first bad corner has to cost a bill rather than the car: it takes
            // several flat-out hits to drag a car from mint to the valuation floor.
            int toTheFloor = CarValuation.MintCondition - CarValuation.ConditionFloor;
            Assert(CarRepair.WorstImpactDamage * 3 < toTheFloor,
                "one hit, and three, leave a car above the valuation floor", ref count);
        }

        /// <summary>
        /// The ground is not a wall, and this is the assertion that keeps a player from being
        /// billed for driving. A car rests on the road and re-contacts it over every bump and
        /// landing, so the rule asks which way the surface faces before it asks how hard.
        /// </summary>
        private static void TheGroundIsNotAWall(ref int count)
        {
            float hard = CarRepair.WreckingImpactSpeed * 2f;

            Assert(CarRepair.DamageFromImpact(hard, 1f) == 0,
                "landing flat on the road marks nothing, however hard", ref count);
            Assert(CarRepair.DamageFromImpact(hard, -1f) == 0,
                "a ceiling contact marks nothing either", ref count);
            Assert(CarRepair.DamageFromImpact(hard, 0f) > 0,
                "a square wall at speed marks the car", ref count);
            Assert(!CarRepair.IsBodyworkImpact(hard, 1f),
                "a surface facing straight up is never bodywork", ref count);
            Assert(CarRepair.IsBodyworkImpact(hard, CarRepair.MaxBodyworkNormal),
                "a surface at the limit still counts", ref count);
            Assert(!CarRepair.IsBodyworkImpact(hard, CarRepair.MaxBodyworkNormal + 0.01f),
                "a surface past the limit does not", ref count);

            // Both halves are required, which is the pair of mistakes this rule exists to
            // avoid: a gentle scrape along a wall, and a hard landing on the wheels.
            for (float up = -1f; up <= 1f; up += 0.1f)
            {
                bool square = Mathf.Abs(up) <= CarRepair.MaxBodyworkNormal;
                Assert(CarRepair.IsBodyworkImpact(hard, up) == square,
                    "a hard hit at normal " + up + " counts only if the surface is square",
                    ref count);
                Assert(!CarRepair.IsBodyworkImpact(CarRepair.HarmlessImpactSpeed, up),
                    "a harmless-speed touch at normal " + up + " never counts", ref count);
            }
        }

        // ------------------------------------------------------------------ the damage

        /// <summary>
        /// Damage is written down, accumulates, and stops at nought rather than wrapping.
        /// The loaner takes it like anything else, which is deliberate: a car that shrugged
        /// off every wall would make the first hour the one place where crashing is free.
        /// </summary>
        private static void DamageAccumulates(ref int count)
        {
            ResetWorld();
            const float wall = 0f;
            float hard = CarRepair.WreckingImpactSpeed;

            Assert(CarOwnership.DrivingStarterCar,
                "a save with no cars is in the loaner", ref count);
            Assert(CarRepair.ConditionOf(CarOwnership.StarterCar) ==
                   CarValuation.MintCondition,
                "an undamaged loaner reads as mint", ref count);

            int took = CarRepair.RecordImpact(hard, wall);
            Assert(took == CarRepair.WorstImpactDamage,
                "a flat-out hit takes the worst one hit can take", ref count);
            Assert(CarRepair.ConditionOf(CarOwnership.StarterCar) ==
                   CarValuation.MintCondition - CarRepair.WorstImpactDamage,
                "the loaner's condition fell by exactly that", ref count);

            Assert(CarRepair.RecordImpact(CarRepair.HarmlessImpactSpeed, wall) == 0,
                "a harmless knock writes nothing", ref count);
            Assert(CarRepair.RecordImpact(hard, 1f) == 0,
                "the road writes nothing", ref count);
            Assert(CarRepair.ConditionOf(CarOwnership.StarterCar) ==
                   CarValuation.MintCondition - CarRepair.WorstImpactDamage,
                "and neither of those moved the save", ref count);

            // Driven into the ground, hit by hit, and it stops at nought instead of going
            // negative or wrapping. The save records what happened; the valuation is what
            // refuses to price it below a quarter.
            for (int hit = 0; hit < 40; hit++)
            {
                int before = CarRepair.ConditionOf(CarOwnership.StarterCar);
                CarRepair.RecordImpact(hard, wall);
                int after = CarRepair.ConditionOf(CarOwnership.StarterCar);
                Assert(after >= 0 && after <= before,
                    "hit " + hit + " left the condition inside its range and no higher",
                    ref count);
            }

            Assert(CarRepair.ConditionOf(CarOwnership.StarterCar) == 0,
                "enough hits take a car to nought in the save", ref count);
            Assert(CarRepair.RecordImpact(hard, wall) == 0,
                "a car already at nought cannot be damaged further", ref count);
            Assert(CarValuation.CurrentCarValue >= 1,
                "and it is still worth something, because the valuation floors the price",
                ref count);

            // A bought car takes damage on its own key, and the loaner's stays where it was.
            ResetWorld();
            string id = Buy(0);
            CarRepair.RecordImpact(hard, wall);
            Assert(CarRepair.ConditionOf(id) < CarValuation.MintCondition,
                "the car being driven took the hit", ref count);
            Assert(CarRepair.ConditionOf(CarOwnership.StarterCar) ==
                   CarValuation.MintCondition,
                "and the loaner, parked up, did not", ref count);

            // A car nobody owns is not damageable, and asking does not create a key for it.
            Assert(!CarRepair.IsRepairable("no-such-car"),
                "a car the player does not own is not a car this shop will look at",
                ref count);
            Assert(!CarRepair.NeedsRepair("no-such-car"),
                "and it never needs repair", ref count);
            Assert(CarRepair.TotalBill("no-such-car") == 0,
                "and it is quoted nothing", ref count);
        }

        // -------------------------------------------------------------------- the bill

        /// <summary>
        /// The bill is materials plus labour, each read off the value the repair puts back,
        /// and it is never nought for a car with anything wrong with it.
        /// </summary>
        private static void TheBillIsItemised(ref int count)
        {
            ResetWorld();
            string id = Buy(1);

            Assert(!CarRepair.NeedsRepair(id) == (CarRepair.ConditionOf(id) ==
                   CarValuation.MintCondition),
                "a car needs repair exactly when it is off mint", ref count);

            CarOwnership.SetConditionOf(id, CarValuation.MintCondition);
            Assert(!CarRepair.NeedsRepair(id), "a straight car needs nothing", ref count);
            Assert(CarRepair.PartsBill(id) == 0 && CarRepair.LabourBill(id) == 0 &&
                   CarRepair.TotalBill(id) == 0,
                "and is quoted nothing at all", ref count);
            Assert(CarRepair.WhyNoRepair(id).Length > 0,
                "and the counter says why there is no quote", ref count);

            for (int condition = 0; condition <= CarValuation.MintCondition; condition += 25)
            {
                CarOwnership.SetConditionOf(id, condition);
                int restored = CarRepair.ValueRestoredBy(id);
                int parts = CarRepair.PartsBill(id);
                int labour = CarRepair.LabourBill(id);
                int total = CarRepair.TotalBill(id);

                Assert(parts == restored,
                    "at " + condition + " the materials cost what they put back", ref count);
                Assert(labour == (int)((long)parts * CarRepair.LabourPermille /
                                        CarValuation.Permille),
                    "at " + condition + " the labour is its share of the materials", ref count);

                if (condition == CarValuation.MintCondition)
                {
                    Assert(total == 0, "a mint car is quoted nothing", ref count);
                    continue;
                }

                Assert(total == Mathf.Max(1, parts + labour),
                    "at " + condition + " the total is the two halves, floored at a credit",
                    ref count);
                Assert(total >= 1,
                    "at " + condition + " a damaged car is never mended for nothing",
                    ref count);
            }

            // Past the valuation's floor the price has stopped falling, so there is no value
            // left to restore - and the panels are still bent, so there is still a bill.
            CarOwnership.SetConditionOf(id, CarValuation.ConditionFloor);
            int atFloor = CarRepair.ValueRestoredBy(id);
            CarOwnership.SetConditionOf(id, 0);
            Assert(CarRepair.ValueRestoredBy(id) == atFloor,
                "damage past the floor restores no more value than the floor does", ref count);
            Assert(CarRepair.TotalBill(id) >= 1,
                "but it is still a bill", ref count);
        }

        /// <summary>
        /// Owning the shop removes the labour and nothing else - the payoff the code already
        /// gives for fitting a part, which is the garage economy this item feeds.
        /// </summary>
        private static void OwningTheShopRemovesTheLabour(ref int count)
        {
            ResetWorld();
            string id = Buy(2);
            CarOwnership.SetConditionOf(id, CarCatalog.UsedCondition);

            int partsAsCustomer = CarRepair.PartsBill(id);
            int labourAsCustomer = CarRepair.LabourBill(id);
            int totalAsCustomer = CarRepair.TotalBill(id);
            Assert(labourAsCustomer > 0,
                "a customer is charged labour on a car worth this much", ref count);

            ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
            Assert(ClassifiedsMarket.BuyMechanicShop(), "the shop was bought", ref count);

            Assert(CarRepair.PartsBill(id) == partsAsCustomer,
                "owning the shop does not change what the materials cost", ref count);
            Assert(CarRepair.LabourBill(id) == 0,
                "and removes the labour entirely", ref count);
            Assert(CarRepair.TotalBill(id) == partsAsCustomer,
                "so the bill is the materials alone", ref count);
            Assert(CarRepair.TotalBill(id) < totalAsCustomer,
                "which is strictly cheaper than a customer pays", ref count);

            // Even free labour leaves a repair unable to pay for itself, which is the point:
            // the no-profit guard is in the materials, not in the labour an owner skips.
            Assert(CarRepair.TotalBill(id) >= CarRepair.ValueRestoredBy(id),
                "an owner's bill still costs at least what it puts back", ref count);
        }

        // --------------------------------------------------------------- the no-profit

        /// <summary>
        /// The load-bearing section. Mending a car can never pay, for anybody, on any car in
        /// the paper, at any condition.
        ///
        /// <para>Three properties, and the third is the one the item could most easily have
        /// got wrong. The materials cost at least what they restore, so no repair adds net
        /// worth. A whole buy-damage-mend-sell round trip loses money, which is the flip a
        /// cheap bill would have paid for. And both hold with the shop owned, because an
        /// owner's free labour must not be the hole the guard is pushed through.</para>
        ///
        /// <para>Swept over every listing rather than argued once: the listing that breaks
        /// this is the one somebody adds later, and a wreck in the paper is exactly the case
        /// nobody will think to check.</para>
        /// </summary>
        private static void MendingCannotPay(ref int count)
        {
            int[] conditions = { 0, 50, 125, CarValuation.ConditionFloor, 375, 500, 625, 750,
                875, 950, 999 };

            for (int owner = 0; owner < 2; owner++)
            {
                for (int listing = 0; listing < CarCatalog.Count; listing++)
                {
                    ResetWorld();
                    string id = Buy(listing);
                    if (owner == 1)
                    {
                        ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
                        ClassifiedsMarket.BuyMechanicShop();
                    }

                    string who = owner == 1 ? "an owner" : "a customer";
                    int asking = CarCatalog.AskingPrice(listing);

                    for (int i = 0; i < conditions.Length; i++)
                    {
                        CarOwnership.SetConditionOf(id, conditions[i]);
                        string where = who + " on listing " + listing + " at " + conditions[i];

                        int restored = CarRepair.ValueRestoredBy(id);
                        int bill = CarRepair.TotalBill(id);
                        Assert(bill >= restored,
                            where + ": the bill is never less than the value it puts back",
                            ref count);

                        // Net worth is credits plus everything owned. A repair can hold it
                        // still - an owner mending a car past the valuation floor pays the
                        // one-credit floor and gets a credit back - and can never raise it.
                        ClassifiedsMarket.Receive(DeepPockets);
                        long before = (long)ClassifiedsMarket.Credits + CarOwnership.FleetValue;
                        Assert(CarRepair.TryRepair(id), where + ": the repair went through",
                            ref count);
                        long after = (long)ClassifiedsMarket.Credits + CarOwnership.FleetValue;
                        Assert(after <= before,
                            where + ": mending the car did not make the player richer",
                            ref count);
                        Assert(CarRepair.ConditionOf(id) == CarValuation.MintCondition,
                            where + ": and it came back straight", ref count);

                        // The flip, end to end: what the car cost plus what it cost to mend,
                        // against what a dealer will pay for it mended.
                        CarOwnership.SetConditionOf(id, conditions[i]);
                        long spent = (long)asking + CarRepair.TotalBill(id);
                        CarOwnership.SetConditionOf(id, CarValuation.MintCondition);
                        Assert(CarOwnership.SellBackPriceOf(id) < spent,
                            where + ": buying it, mending it and selling it loses money",
                            ref count);
                    }
                }
            }
        }

        /// <summary>
        /// The kindness rule, held as a property. A loaner wrecked as far as the save can
        /// record is still mendable on the opening allowance, so a beginner's first bad
        /// crash costs them a bill rather than their first hour.
        ///
        /// <para>This is a statement about <see cref="CarRepair.LabourPermille"/> and not
        /// about the number 150: the loaner's body value <i>is</i> the allowance by
        /// reference, so the whole bill works out at a fixed share of whatever that allowance
        /// is. Turn the labour share far enough and this fails, which is the warning the
        /// constant's own note carries.</para>
        /// </summary>
        private static void TheLoanerFitsTheAllowance(ref int count)
        {
            ResetWorld();

            Assert(CarValuation.PrototypeCarValue == LocalGarage.StartingAllowance,
                "the loaner is worth the opening allowance, by reference", ref count);

            CarOwnership.SetConditionOf(CarOwnership.StarterCar, 0);
            int worst = CarRepair.TotalBill(CarOwnership.StarterCar);
            Assert(worst > 0, "a wrecked loaner is quoted something", ref count);
            Assert(worst <= LocalGarage.StartingAllowance,
                "and the worst it can ever be quoted fits inside the opening allowance: "
                + worst + " against " + LocalGarage.StartingAllowance, ref count);

            // And a brand-new player can actually pay it, which is the same statement from
            // the save's side rather than from arithmetic.
            ClassifiedsMarket.Receive(LocalGarage.StartingAllowance);
            Assert(CarRepair.CanAfford(CarOwnership.StarterCar),
                "a player holding only the allowance can cover it", ref count);
            Assert(CarRepair.TryRepair(CarOwnership.StarterCar),
                "and the repair goes through", ref count);
            Assert(CarRepair.ConditionOf(CarOwnership.StarterCar) ==
                   CarValuation.MintCondition,
                "leaving the loaner straight again", ref count);

            // Every condition in between, so the worst case is the worst case.
            for (int condition = 0; condition < CarValuation.MintCondition; condition += 10)
            {
                CarOwnership.SetConditionOf(CarOwnership.StarterCar, condition);
                Assert(CarRepair.TotalBill(CarOwnership.StarterCar) <= worst,
                    "the loaner's bill at " + condition + " is no worse than the worst",
                    ref count);
            }
        }

        // ------------------------------------------------------------------- the money

        /// <summary>
        /// A repair moves exactly the quoted figure, through the one debit verb, and leaves
        /// nothing else in the save touched.
        /// </summary>
        private static void RepairMovesTheRightCredits(ref int count)
        {
            ResetWorld();
            string id = Buy(1);
            CarOwnership.SetConditionOf(id, CarCatalog.RoughCondition);

            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            int bill = CarRepair.TotalBill(id);
            ClassifiedsMarket.Receive(bill + 7);

            int body = CarOwnership.BodyValueOf(id);
            int fleet = CarOwnership.Count;

            Assert(CarRepair.TryRepair(id), "the repair went through", ref count);
            Assert(ClassifiedsMarket.Credits == 7,
                "exactly the quoted bill left the balance", ref count);
            Assert(CarRepair.ConditionOf(id) == CarValuation.MintCondition,
                "and the car came back straight", ref count);
            Assert(CarOwnership.BodyValueOf(id) == body,
                "the car's body value was not touched", ref count);
            Assert(CarOwnership.Count == fleet,
                "and no car joined or left the fleet", ref count);
            Assert(!CarRepair.NeedsRepair(id),
                "a mended car needs nothing further", ref count);
            Assert(!CarRepair.TryRepair(id),
                "and cannot be charged twice", ref count);
            Assert(ClassifiedsMarket.Credits == 7,
                "a refused second repair took nothing", ref count);
        }

        /// <summary>
        /// Every refusal is plain, writes nothing, and is worded by the model rather than by
        /// the screen - so a page cannot offer a button the shop would turn down.
        /// </summary>
        private static void RepairIsRefusedPlainly(ref int count)
        {
            ResetWorld();
            string id = Buy(2);
            CarOwnership.SetConditionOf(id, 0);

            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            int bill = CarRepair.TotalBill(id);
            ClassifiedsMarket.Receive(bill - 1);

            Assert(!CarRepair.CanAfford(id),
                "a credit short is short", ref count);
            Assert(CarRepair.WhyNoRepair(id).Length > 0,
                "and the counter says so", ref count);
            Assert(!CarRepair.TryRepair(id), "the repair is refused", ref count);
            Assert(ClassifiedsMarket.Credits == bill - 1,
                "and the refusal took nothing", ref count);
            Assert(CarRepair.ConditionOf(id) == 0,
                "and mended nothing", ref count);

            ClassifiedsMarket.Receive(1);
            Assert(CarRepair.CanAfford(id), "one more credit covers it", ref count);
            Assert(CarRepair.WhyNoRepair(id).Length == 0,
                "and the counter has no reason left to refuse", ref count);
            Assert(CarRepair.TryRepair(id), "and it goes through", ref count);
            Assert(ClassifiedsMarket.Credits == 0,
                "spending the lot", ref count);

            // A car nobody owns, and a straight car, are separable refusals rather than one
            // blank no: a screen has to be able to tell a player which it is.
            Assert(CarRepair.WhyNoRepair("no-such-car") !=
                   CarRepair.WhyNoRepair(id),
                "not-your-car and nothing-to-do read differently", ref count);
            Assert(!CarRepair.TryRepair("no-such-car"),
                "a car nobody owns cannot be mended", ref count);
        }

        // ---------------------------------------------------------------- the dead end

        /// <summary>
        /// "A wreck never ends a car" - the scope doc's own words - held as a property rather
        /// than trusted. A car at the worst condition the save can record still drives, still
        /// races, still sells and is still worth something, and a player who cannot pay the
        /// bill is not stuck with it: they carry on in a worse car.
        ///
        /// Checked here because every item from here on gets to assume it, and because the
        /// cheapest way to build a dead end is to make damage block something.
        /// </summary>
        private static void AWreckNeverEndsACar(ref int count)
        {
            ResetWorld();
            string id = Buy(1);
            CarOwnership.SetConditionOf(id, 0);
            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);

            Assert(CarRepair.ConditionOf(id) == 0,
                "the car is as bad as the save can record", ref count);
            Assert(!CarRepair.CanAfford(id),
                "and the player cannot pay for it", ref count);

            Assert(CarOwnership.ValueOf(id) >= 1,
                "a wreck is still worth something", ref count);
            Assert(CarOwnership.CanSell(id) && CarOwnership.SellBackPriceOf(id) >= 1,
                "a dealer still takes it", ref count);
            Assert(CarOwnership.TryDrive(id),
                "and the player can still take the wheel of it", ref count);

            // The two lanes that pay are still open to it. A damaged car is not a licence
            // suspension, which is the next item along and a different thing entirely.
            ClassifiedsMarket.Receive(CircuitRacing.CheapestEntryFee);
            bool anyCircuit = false;
            for (int i = 0; i < CircuitRacing.Count; i++)
                if (CarRepair.ConditionOf(id) == 0 && CircuitRacing.CanEnter(i))
                    anyCircuit = true;
            Assert(anyCircuit, "a wrecked car can still be entered in a circuit race",
                ref count);

            bool anyWork = false;
            for (int i = 0; i < DayWork.Count; i++)
                if (DayWork.CanTake(i)) anyWork = true;
            Assert(anyWork, "and the day-work board still pays its driver", ref count);

            // And a player with nothing at all, in a wrecked loaner, is still not stranded:
            // the loaner cannot be taken off them and relief work pays in the morning.
            CarOwnership.Forget();
            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            CarOwnership.SetConditionOf(CarOwnership.StarterCar, 0);
            Assert(CarOwnership.DrivingStarterCar && CarValuation.CurrentCarValue >= 1,
                "a player holding nothing still has a car worth something", ref count);
            Assert(!CarOwnership.CanSell(CarOwnership.StarterCar),
                "which nobody can buy off them", ref count);
            Assert(DayWork.CanTake(0) && ClassifiedsMarket.Credits == 0,
                "and a board that pays a player with no credits at all", ref count);
            Assert(DayWork.Take(0) && ClassifiedsMarket.Credits > 0,
                "and it paid", ref count);
        }

        /// <summary>
        /// Damage never raises a price. Swept downwards across the whole range, because the
        /// one thing a condition must never do is make a car worth more - which would turn
        /// crashing into a way to get a better offer.
        /// </summary>
        private static void DamageNeverRaisesAPrice(ref int count)
        {
            ResetWorld();
            string id = Buy(2);

            int previousValue = int.MaxValue;
            int previousOffer = int.MaxValue;
            for (int condition = CarValuation.MintCondition; condition >= 0; condition -= 20)
            {
                CarOwnership.SetConditionOf(id, condition);
                int value = CarOwnership.ValueOf(id);
                int offer = CarOwnership.SellBackPriceOf(id);

                Assert(value <= previousValue,
                    "at " + condition + " a worse car is worth no more", ref count);
                Assert(offer <= previousOffer,
                    "at " + condition + " a worse car fetches no more", ref count);
                Assert(offer <= value,
                    "at " + condition + " a dealer never pays over the odds", ref count);
                Assert(value >= 1, "at " + condition + " it is still worth something",
                    ref count);

                previousValue = value;
                previousOffer = offer;
            }

            // And mending it is the only thing that puts the value back.
            ClassifiedsMarket.Receive(DeepPockets);
            int wrecked = CarOwnership.ValueOf(id);
            Assert(CarRepair.TryRepair(id), "the repair went through", ref count);
            Assert(CarOwnership.ValueOf(id) > wrecked,
                "and the car is worth more mended than wrecked", ref count);
        }

        // --------------------------------------------------------------------- the cue

        /// <summary>
        /// The nudge: it appears on a banged-up car, it sits below the cues for a player who
        /// cannot afford anything, and it names a page that is in this build.
        /// </summary>
        private static void TheCue(ref int count)
        {
            ResetWorld();
            ClassifiedsMarket.Receive(200);

            PlayerCues.Cue onStraight = PlayerCues.For(PlayerCues.Place.Hub);
            Assert(onStraight == null || onStraight.Id != "banged-up",
                "a straight car earns no bodywork cue", ref count);

            CarOwnership.SetConditionOf(CarOwnership.StarterCar,
                CarCatalog.CleanCondition - 1);
            Assert(CarRepair.DrivenCarLooksRough,
                "a car below the Clean grade reads as banged up", ref count);

            PlayerCues.Cue cue = PlayerCues.For(PlayerCues.Place.Hub);
            Assert(cue != null && cue.Id == "banged-up",
                "and the hub says so", ref count);
            Assert(cue.Text.Contains("BODYWORK") && cue.Text.Contains("DEP BOYS"),
                "naming a page that is in this build", ref count);
            Assert(cue.ShowsOn(PlayerCues.Place.Garage) &&
                   cue.ShowsOn(PlayerCues.Place.Tablet),
                "and it is allowed on the garage and the tablet too", ref count);

            // A scratch earns nothing, or the cue would be permanent furniture.
            CarOwnership.SetConditionOf(CarOwnership.StarterCar, CarCatalog.CleanCondition);
            Assert(!CarRepair.DrivenCarLooksRough,
                "a car on the Clean grade is not banged up", ref count);
            Assert(CarRepair.NeedsRepair(CarOwnership.StarterCar),
                "even though there is still work owing on it", ref count);

            // Being broke outranks being banged up: a player who cannot cover the bill is
            // better told where the day's work is than told where the bill is.
            CarOwnership.SetConditionOf(CarOwnership.StarterCar, 0);
            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            PlayerCues.Cue broke = PlayerCues.For(PlayerCues.Place.Hub);
            Assert(broke != null && broke.Id == "broke",
                "a broke player is pointed at the work first", ref count);

            // And the cue clears the moment the car is put right.
            ClassifiedsMarket.Receive(DeepPockets);
            Assert(CarRepair.TryRepairDrivenCar(), "the repair went through", ref count);
            PlayerCues.Cue after = PlayerCues.For(PlayerCues.Place.Hub);
            Assert(after == null || after.Id != "banged-up",
                "a mended car earns no bodywork cue", ref count);

            // The row is in the table exactly once.
            int rows = 0;
            for (int i = 0; i < PlayerCues.Count; i++)
                if (PlayerCues.At(i).Id == "banged-up") rows++;
            Assert(rows == 1, "the bodywork cue is one row, not two", ref count);
        }

        // ------------------------------------------------------------------- the pages

        /// <summary>
        /// DEP BOYS opens on the fitting counter and refuses a section that is not one - the
        /// habit the other two apps already keep. Three pages since the spray booth became a
        /// business; what the third one draws belongs to the booth's own suite, and the two
        /// this suite cares about are the two below.
        /// </summary>
        private static void Pages(ref int count)
        {
            ResetWorld();
            var host = new GameObject("Drip Kings Bodywork Page Smoke");
            try
            {
                var tablet = host.AddComponent<DripKingsTabletView>();
                Assert(tablet.CurrentServiceSection ==
                       DripKingsTabletView.ServiceSection.Fitting,
                    "DEP BOYS opens on the fitting counter", ref count);

                tablet.OpenServiceSection(DripKingsTabletView.ServiceSection.Bodywork);
                Assert(tablet.CurrentServiceSection ==
                       DripKingsTabletView.ServiceSection.Bodywork,
                    "and turns to the bodywork counter", ref count);

                tablet.OpenServiceSection((DripKingsTabletView.ServiceSection)999);
                Assert(tablet.CurrentServiceSection ==
                       DripKingsTabletView.ServiceSection.Bodywork,
                    "a section that is not one changes nothing", ref count);

                tablet.OpenServiceSection(DripKingsTabletView.ServiceSection.Fitting);
                Assert(tablet.CurrentServiceSection ==
                       DripKingsTabletView.ServiceSection.Fitting,
                    "and it turns back", ref count);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        // ----------------------------------------------------------------- bad saves

        /// <summary>
        /// A condition that cannot exist is refused on the way in and read as the nearest
        /// legal one on the way out, so a hand-edited save recovers forward rather than
        /// throwing on the way into a quote.
        /// </summary>
        private static void CorruptSaves(ref int count)
        {
            ResetWorld();
            string id = Buy(0);

            Assert(!CarOwnership.SetConditionOf(id, -1),
                "a negative condition is refused", ref count);
            Assert(!CarOwnership.SetConditionOf(id, CarValuation.Permille + 1),
                "and so is one above mint", ref count);
            Assert(CarRepair.ConditionOf(id) == CarValuation.MintCondition,
                "and neither wrote anything", ref count);

            // Hand-edited past the end of the range, which no verb can produce.
            SimulationStore.Current.SetInt(CarOwnership.ConditionKeyPrefix + id, 9999);
            Assert(CarRepair.ConditionOf(id) <= CarValuation.MintCondition,
                "a save edited above mint reads as mint", ref count);
            Assert(CarRepair.TotalBill(id) >= 0,
                "and is quoted without throwing", ref count);

            SimulationStore.Current.SetInt(CarOwnership.ConditionKeyPrefix + id, -9999);
            Assert(CarRepair.ConditionOf(id) >= 0,
                "a save edited below nought reads as nought", ref count);
            ClassifiedsMarket.Receive(DeepPockets);
            Assert(CarRepair.TryRepair(id),
                "and the car can still be put right", ref count);
            Assert(CarRepair.ConditionOf(id) == CarValuation.MintCondition,
                "which leaves it straight", ref count);
        }

        // ------------------------------------------------------------------- wording

        /// <summary>
        /// What the counter says matches what the model does. The quote is itemised, a shop
        /// owner's labour line says so in words rather than as a nought, and the grade comes
        /// from the paper's own scale rather than a second one written for this screen.
        /// </summary>
        private static void Wording(ref int count)
        {
            ResetWorld();
            string id = Buy(1);
            // The paper sells this one used, so it is straightened first: the no-bill line is
            // a statement about a mint car, not about whatever the listing happened to be.
            CarOwnership.SetConditionOf(id, CarValuation.MintCondition);

            Assert(CarRepair.BillLine(id).Length == 0,
                "a straight car has no bill to read out", ref count);
            Assert(DripKingsTabletView.BodyworkNotice.Length > 0,
                "but the counter still says something", ref count);

            CarOwnership.SetConditionOf(id, CarCatalog.RoughCondition);
            string bill = CarRepair.BillLine(id);
            Assert(bill.Contains("PARTS") && bill.Contains("LABOUR") &&
                   bill.Contains("TOTAL"),
                "a quote is itemised rather than given as one figure", ref count);
            Assert(bill.Contains(CarRepair.TotalBill(id).ToString()),
                "and carries the figure it claims to carry", ref count);
            Assert(DripKingsTabletView.BodyworkNotice.Contains(CarOwnership.NameOf(id)),
                "and the counter names the car it is quoting for", ref count);

            string condition = CarRepair.ConditionLine(id);
            Assert(condition.Contains("%"),
                "the condition line carries a percentage", ref count);
            Assert(condition.Contains(
                       CarCatalog.ConditionLabelFor(CarRepair.ConditionOf(id))
                           .ToUpperInvariant()),
                "and the paper's own grade for it, not a second scale", ref count);

            // Every grade the paper can give, so the two scales cannot drift apart.
            for (int permille = 0; permille <= CarValuation.Permille; permille += 50)
            {
                CarOwnership.SetConditionOf(id, permille);
                Assert(CarRepair.ConditionLine(id).Contains(
                        CarCatalog.ConditionLabelFor(permille).ToUpperInvariant()),
                    "the counter grades " + permille + " the way the paper would", ref count);
            }

            CarOwnership.SetConditionOf(id, CarCatalog.RoughCondition);
            ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
            ClassifiedsMarket.BuyMechanicShop();
            Assert(CarRepair.BillLine(id).Contains("YOUR SHOP"),
                "an owner's labour line says why there is no charge", ref count);
            Assert(!CarRepair.BillLine(id).Contains("LABOUR 0 CR"),
                "rather than printing a nought", ref count);
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
