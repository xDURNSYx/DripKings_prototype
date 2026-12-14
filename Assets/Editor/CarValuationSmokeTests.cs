#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the one number three later systems depend on, and the two prices derived from
    /// it: what a car is worth, what a dealer pays for it, and what a part fetches
    /// second-hand.
    ///
    /// Most of this suite is about money that must not exist. A valuation used for both
    /// buying and selling is a money printer, and the spreads are the only thing standing
    /// between the escape hatch and an infinite balance, so the two no-profit properties are
    /// asserted across a sweep of values rather than at one convenient example. The other
    /// theme is purity: a pink slip compares two cars, so a car must be worth the same number
    /// whoever is looking at it — in particular it must not be worth more because the player
    /// owns a mechanic shop, which is exactly what a resale priced off retail would have done.
    ///
    /// Everything that writes state runs inside <see cref="SimulationStore.Isolate"/>, so
    /// unlike the older suites here there is nothing to snapshot and nothing to put back: a
    /// run of the gate cannot reach the player's save at all. The last assertions check that
    /// rather than assume it.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarValuationSmokeTests
    {
        /// <summary>How far the no-profit sweeps run. Well past any price this game lists.</summary>
        private const int SweepCeiling = 3000;

        [MenuItem("Drip Kings/MVP/Run Car Valuation Tests")]
        public static void Run()
        {
            bool hadCondition = PlayerPrefs.HasKey(CarValuation.ConditionKey);
            int savedCondition = PlayerPrefs.GetInt(CarValuation.ConditionKey, -1);

            int assertions = 0;
            try
            {
                Figures(ref assertions);
                ConditionClamp(ref assertions);
                PureValue(ref assertions);
                SellBack(ref assertions);
                PartResale(ref assertions);
                PriceSplit(ref assertions);
                CarAndParts(ref assertions);
                PinkSlipPurity(ref assertions);
                RecordedState(ref assertions);
                EscapeHatch(ref assertions);

                Assert(PlayerPrefs.HasKey(CarValuation.ConditionKey) == hadCondition &&
                       PlayerPrefs.GetInt(CarValuation.ConditionKey, -1) == savedCondition,
                    "the whole suite ran without touching the player's own car condition: " +
                    "every write went through an isolated store, so there is nothing to " +
                    "restore and nothing a crash halfway through could have left behind",
                    ref assertions);

                Debug.Log("DRIP_KINGS_VALUATION_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_VALUATION_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>The constants, checked as relationships rather than as numbers.</summary>
        private static void Figures(ref int count)
        {
            Assert(CarValuation.Permille > 0 && CarValuation.MintCondition == CarValuation.Permille,
                "mint is the whole of the scale", ref count);
            Assert(CarValuation.SellBackPermille > 0 &&
                   CarValuation.SellBackPermille < CarValuation.Permille,
                "a dealer pays something, and pays less than the car is worth: at the whole " +
                "amount selling back is a refund and the hatch becomes a loop", ref count);
            Assert(CarValuation.PartResalePermille > 0 &&
                   CarValuation.PartResalePermille < CarValuation.Permille,
                "a part fetches something second-hand, and less than it cost", ref count);
            Assert(CarValuation.FittedPartPermille > 0 &&
                   CarValuation.FittedPartPermille < CarValuation.Permille,
                "a part that has been driven on is worth less than one still in its box",
                ref count);
            Assert(CarValuation.ConditionFloor > 0,
                "value loss bottoms out: a car that can be worth nothing is a dead end " +
                "reached slowly instead of suddenly", ref count);
            Assert(CarValuation.ConditionFloor < CarValuation.MintCondition,
                "condition can still move the price, or the floor has eaten the mechanic",
                ref count);
            Assert(CarValuation.PrototypeCarValue > 0,
                "the car this build has is worth something", ref count);
            Assert(CarValuation.PrototypeCarValue == LocalGarage.StartingAllowance,
                "the cheap car costs exactly what the opening allowance was defined to buy; " +
                "two figures for one decision would drift", ref count);
            Assert(CarValuation.ConditionKey != ClassifiedsMarket.CreditsKey &&
                   CarValuation.ConditionKey.Contains("V1"),
                "condition has its own versioned key and is not written over the balance",
                ref count);
        }

        /// <summary>The floor under the price, which is where the depreciation guard lives.</summary>
        private static void ConditionClamp(ref int count)
        {
            Assert(CarValuation.ClampCondition(CarValuation.MintCondition) ==
                   CarValuation.MintCondition, "mint is priced as mint", ref count);
            Assert(CarValuation.ClampCondition(CarValuation.ConditionFloor) ==
                   CarValuation.ConditionFloor, "the floor itself is priced as the floor",
                ref count);
            Assert(CarValuation.ClampCondition(0) == CarValuation.ConditionFloor,
                "a wreck is priced at the floor, not at nothing", ref count);
            Assert(CarValuation.ClampCondition(-5000) == CarValuation.ConditionFloor,
                "a condition below nought cannot price a car below the floor either",
                ref count);
            Assert(CarValuation.ClampCondition(int.MinValue) == CarValuation.ConditionFloor,
                "nor can the worst number there is", ref count);
            Assert(CarValuation.ClampCondition(CarValuation.Permille * 2) ==
                   CarValuation.MintCondition &&
                   CarValuation.ClampCondition(int.MaxValue) == CarValuation.MintCondition,
                "no car is better than mint, however the condition was arrived at", ref count);

            int midpoint = CarValuation.ConditionFloor +
                           (CarValuation.MintCondition - CarValuation.ConditionFloor) / 2;
            Assert(CarValuation.ClampCondition(midpoint) == midpoint,
                "a condition inside the range is left exactly as it is", ref count);

            bool clamped = true;
            for (int c = -50; c <= CarValuation.Permille + 50; c += 7)
            {
                int inRange = CarValuation.ClampCondition(c);
                if (inRange < CarValuation.ConditionFloor || inRange > CarValuation.MintCondition)
                    clamped = false;
            }
            Assert(clamped, "every condition a caller can hand over, legal or not, comes " +
                "back inside the range the valuation will price", ref count);
        }

        /// <summary>The one number, over descriptions built by hand and reading nothing.</summary>
        private static void PureValue(ref int count)
        {
            int body = CarValuation.PrototypeCarValue;
            var mint = new CarValuation.Car(body, CarValuation.MintCondition, 0);
            var wrecked = new CarValuation.Car(body, 0, 0);
            var floored = new CarValuation.Car(body, CarValuation.ConditionFloor, 0);

            Assert(CarValuation.Value(mint) == body,
                "a mint car with no parts on it is worth its body value, exactly", ref count);
            Assert(CarValuation.Value(wrecked) == CarValuation.Value(floored),
                "a wreck is priced at the floor: the save holds the real damage and the " +
                "valuation refuses to go below the floor, which is what makes the guard " +
                "impossible to get around from the damage system", ref count);
            Assert(CarValuation.Value(wrecked) > 0,
                "the worst car in the game is still worth something, so the escape hatch " +
                "exists at the exact moment a player needs it", ref count);
            Assert(CarValuation.Value(wrecked) < CarValuation.Value(mint),
                "condition moves the price", ref count);

            Assert(CarValuation.Value(new CarValuation.Car(0, CarValuation.MintCondition, 0)) == 0,
                "nothing is worth nothing", ref count);
            Assert(CarValuation.Value(new CarValuation.Car(1, 0, 0)) >= 1,
                "a car with any body value at all prices at a credit or more, even when the " +
                "arithmetic would round it away", ref count);
            Assert(CarValuation.Value(new CarValuation.Car(-500, CarValuation.MintCondition, 0)) == 0 &&
                   CarValuation.Value(new CarValuation.Car(body, CarValuation.MintCondition, -50)) == body,
                "a negative body value or a negative parts total reads as nothing rather " +
                "than as money owed", ref count);

            var withParts = new CarValuation.Car(body, CarValuation.MintCondition, 50);
            var wreckWithParts = new CarValuation.Car(body, 0, 50);
            Assert(CarValuation.Value(withParts) == CarValuation.Value(mint) + 50,
                "fitted parts add their own worth on top of the body", ref count);
            Assert(CarValuation.Value(wreckWithParts) - CarValuation.Value(wrecked) == 50,
                "condition does not touch what the parts are worth: a wrecked car's new " +
                "brake kit is still a brake kit", ref count);

            bool risesWithCondition = true;
            int previous = -1;
            for (int c = 0; c <= CarValuation.Permille; c += 25)
            {
                int now = CarValuation.Value(new CarValuation.Car(1000, c, 0));
                if (now < previous) risesWithCondition = false;
                previous = now;
            }
            Assert(risesWithCondition,
                "a car in better condition is never worth less than the same car in worse " +
                "condition", ref count);

            bool risesWithBody = true;
            previous = -1;
            for (int b = 0; b <= SweepCeiling; b += 13)
            {
                int now = CarValuation.Value(new CarValuation.Car(b, 600, 0));
                if (now < previous) risesWithBody = false;
                previous = now;
            }
            Assert(risesWithBody, "a better car is never worth less than a worse one",
                ref count);

            Assert(CarValuation.Value(new CarValuation.Car(
                       int.MaxValue, CarValuation.MintCondition, int.MaxValue)) == int.MaxValue,
                "the largest car describable prices at the ceiling rather than wrapping " +
                "round into a negative valuation", ref count);
        }

        /// <summary>
        /// The escape hatch, and the money printer it would be without the spread. Swept
        /// rather than sampled: one example proves the arithmetic, a sweep proves there is no
        /// value at which the hatch starts paying.
        /// </summary>
        private static void SellBack(ref int count)
        {
            Assert(CarValuation.SellBackPrice(0) == 0 &&
                   CarValuation.SellBackPrice(-250) == 0 &&
                   CarValuation.SellBackPrice(int.MinValue) == 0,
                "nobody is paid for a car that is worth nothing", ref count);

            bool neverOverValue = true;
            bool alwaysUnderValue = true;
            bool alwaysOpens = true;
            bool neverFalls = true;
            int previous = 0;
            for (int value = 1; value <= SweepCeiling; value++)
            {
                int offer = CarValuation.SellBackPrice(value);
                if (offer > value) neverOverValue = false;
                if (value >= 2 && offer >= value) alwaysUnderValue = false;
                if (offer < 1) alwaysOpens = false;
                if (offer < previous) neverFalls = false;
                previous = offer;
            }

            Assert(neverOverValue,
                "no car value in the range pays more to sell than the car is worth: this is " +
                "the invariant the whole escape hatch rests on, and breaking it turns " +
                "selling a car back into an income", ref count);
            Assert(alwaysUnderValue,
                "above a single credit the dealer's spread actually costs something, so a " +
                "player cannot buy and sell in a loop at no cost", ref count);
            Assert(alwaysOpens,
                "every car worth anything can be sold for at least one credit: a hatch that " +
                "pays nought is not a hatch", ref count);
            Assert(neverFalls,
                "a better car never fetches less at the dealer", ref count);

            int priced = CarValuation.Value(CarValuation.CurrentCar());
            Assert(CarValuation.SellBackPrice(CarValuation.CurrentCar()) ==
                   CarValuation.SellBackPrice(priced),
                "pricing a car and offering on it are the same answer reached two ways",
                ref count);

            Assert(CarValuation.SellBackPrice(int.MaxValue) > 0 &&
                   CarValuation.SellBackPrice(int.MaxValue) < int.MaxValue,
                "the largest valuation there is still produces a real offer below it, rather " +
                "than overflowing into one above it", ref count);
        }

        /// <summary>
        /// Part resale, and the loophole that made the basis worth arguing about. A shop
        /// owner buys at the wholesale discount, so a resale worked out from the retail price
        /// would have paid them more than they paid — the same money printer as a sell-back
        /// at full value, arriving through the parts counter instead.
        /// </summary>
        private static void PartResale(ref int count)
        {
            Assert(CarValuation.PartResalePrice(-1, false) == 0 &&
                   CarValuation.PartResalePrice(ClassifiedsMarket.PartCount, true) == 0,
                "an index that is not a listing fetches nothing, rather than a price for a " +
                "part that does not exist", ref count);

            bool underEveryPrice = true;
            bool fittedWorthLess = true;
            bool positive = true;
            bool underWholesale = true;
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
            {
                int loose = CarValuation.PartResalePrice(i, false);
                int fitted = CarValuation.PartResalePrice(i, true);
                int wholesale = ClassifiedsMarket.WholesalePartPrice(i);
                int retail = ClassifiedsMarket.RetailPartPrice(i);

                if (loose >= wholesale || loose >= retail) underEveryPrice = false;
                if (fitted >= loose) fittedWorthLess = false;
                if (loose < 1 || fitted < 1) positive = false;
                if (wholesale > retail) underWholesale = false;
            }

            Assert(underEveryPrice,
                "every listing resells for less than either price the game sells it at, so " +
                "no buyer in the game - discounted or not - can sell one back at a profit",
                ref count);
            Assert(fittedWorthLess,
                "a part that has been fitted and driven on fetches less than one that has not",
                ref count);
            Assert(positive,
                "every listing is worth at least a credit second-hand, so a wrong part is " +
                "recoverable rather than simply lost", ref count);
            Assert(underWholesale,
                "wholesale is the lower of the two prices, which is what makes it the right " +
                "basis for a resale floor", ref count);

            // The pink-slip property, stated where it would actually have broken. Resale must
            // not consult the save: a challenger's fitted parts cannot be worth more because
            // the player happens to own a mechanic shop.
            using (SimulationStore.Isolate())
            {
                int[] withoutShop = new int[ClassifiedsMarket.PartCount];
                for (int i = 0; i < withoutShop.Length; i++)
                    withoutShop[i] = CarValuation.PartResalePrice(i, false);

                ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
                Assert(ClassifiedsMarket.BuyMechanicShop() && ClassifiedsMarket.OwnsShop,
                    "the run owns a shop for the next check", ref count);

                bool unchanged = true;
                for (int i = 0; i < withoutShop.Length; i++)
                    if (CarValuation.PartResalePrice(i, false) != withoutShop[i])
                        unchanged = false;
                Assert(unchanged,
                    "owning a mechanic shop changes what a part costs and not what it is " +
                    "worth; a valuation that moved with the viewer could not price a wager",
                    ref count);

                bool stillUnderBuyPrice = true;
                for (int i = 0; i < withoutShop.Length; i++)
                    if (CarValuation.PartResalePrice(i, false) >= ClassifiedsMarket.PartPrice(i))
                        stillUnderBuyPrice = false;
                Assert(stillUnderBuyPrice,
                    "a shop owner, buying at the cheapest price in the game, still cannot " +
                    "sell a part back for more than they paid for it", ref count);
            }
        }

        /// <summary>
        /// The price split this item needed. <c>PartPrice</c> used to work the discount out
        /// inline; it now picks between a retail and a wholesale figure, so the valuation can
        /// ask for the lowest price without asking who is standing at the counter. A refactor
        /// meant to change no behaviour, checked as such.
        /// </summary>
        private static void PriceSplit(ref int count)
        {
            Assert(ClassifiedsMarket.RetailPartPrice(0) == 60 &&
                   ClassifiedsMarket.RetailPartPrice(1) == 85 &&
                   ClassifiedsMarket.RetailPartPrice(2) == 110,
                "retail prices are the catalogue's own, unchanged by the split", ref count);
            Assert(ClassifiedsMarket.WholesalePartPrice(0) == 45 &&
                   ClassifiedsMarket.WholesalePartPrice(1) == 64 &&
                   ClassifiedsMarket.WholesalePartPrice(2) == 83,
                "the 25% discount rounds up exactly as it did when it was worked out inline",
                ref count);
            Assert(ClassifiedsMarket.RetailPartPrice(-1) == 0 &&
                   ClassifiedsMarket.WholesalePartPrice(ClassifiedsMarket.PartCount) == 0,
                "both prices answer an index that is not a listing with nothing, following " +
                "the market's habit rather than throwing", ref count);

            using (SimulationStore.Isolate())
            {
                bool retailWithoutShop = true;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                    if (ClassifiedsMarket.PartPrice(i) != ClassifiedsMarket.RetailPartPrice(i))
                        retailWithoutShop = false;
                Assert(retailWithoutShop,
                    "a player with no shop pays retail", ref count);

                ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
                ClassifiedsMarket.BuyMechanicShop();

                bool wholesaleWithShop = true;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                    if (ClassifiedsMarket.PartPrice(i) != ClassifiedsMarket.WholesalePartPrice(i))
                        wholesaleWithShop = false;
                Assert(wholesaleWithShop,
                    "a shop owner pays wholesale, which is what the discount always did",
                    ref count);
            }
        }

        /// <summary>
        /// Where the car's value and part resale meet. Pricing fitted parts at resale is what
        /// makes the two agree: pulling a part off and selling it returns the same as leaving
        /// it on and selling the car, so neither side of that choice is the one to grind.
        /// </summary>
        private static void CarAndParts(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(CarValuation.FittedPartsValue() == 0,
                    "a car with nothing fitted carries no parts value", ref count);

                int bare = CarValuation.CurrentCarValue;
                Assert(bare == CarValuation.PrototypeCarValue,
                    "a mint car with nothing fitted is worth its body value", ref count);

                int buyPrice = ClassifiedsMarket.PartPrice(0);
                int labour = ClassifiedsMarket.LaborPrice(0);
                ClassifiedsMarket.Receive(buyPrice + labour);
                Assert(ClassifiedsMarket.BuyPart(0) && ClassifiedsMarket.PayToInstall(0) &&
                       ClassifiedsMarket.InstalledPart(0),
                    "the run fits a part for the next checks", ref count);

                int fittedWorth = CarValuation.PartResalePrice(0, true);
                Assert(CarValuation.FittedPartsValue() == fittedWorth,
                    "the car carries exactly what the part on it is worth second-hand",
                    ref count);
                Assert(CarValuation.CurrentCarValue == bare + fittedWorth,
                    "fitting a part raises the car's value by the part's resale price and " +
                    "not by what the part cost: the two routes out of owning a part - sell " +
                    "the part, or sell the car with it on - pay the same", ref count);
                Assert(CarValuation.CurrentCarValue > bare,
                    "fitting a part is visible in the car's value at all", ref count);
                Assert(buyPrice + labour > fittedWorth,
                    "fitting a part costs more than it adds to the car, which is what stops " +
                    "buying parts from being a way to mint value out of a balance", ref count);

                int offerWithPart = CarValuation.CurrentCarSellBackPrice;
                Assert(offerWithPart == CarValuation.SellBackPrice(CarValuation.CurrentCarValue),
                    "the dealer's offer on the player's car is the spread applied to the " +
                    "player's car", ref count);
                Assert(offerWithPart < CarValuation.CurrentCarValue,
                    "selling the whole car still costs the spread, parts and all", ref count);

                CarValuation.SetCondition(0);
                Assert(CarValuation.CurrentCarValue >= fittedWorth,
                    "a wrecked car is still worth at least the parts bolted to it: damage " +
                    "takes the body, not the brake kit", ref count);
            }
        }

        /// <summary>
        /// What a pink slip needs and nothing more: the same description is the same number,
        /// whoever asks and whatever store is in force. The wager mechanics are their own
        /// queue item; this is the property they will be built on.
        /// </summary>
        private static void PinkSlipPurity(ref int count)
        {
            var description = new CarValuation.Car(900, 640, 75);
            int outside = CarValuation.Value(description);

            int inside;
            int withShop;
            using (SimulationStore.Isolate())
            {
                inside = CarValuation.Value(description);
                ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
                ClassifiedsMarket.BuyMechanicShop();
                withShop = CarValuation.Value(description);
            }

            Assert(outside == inside && inside == withShop,
                "one description prices to one number: inside a run, outside it, and with a " +
                "mechanic shop owned. A car worth more in its owner's hands than in a " +
                "challenger's cannot be staked against anything", ref count);

            var twin = new CarValuation.Car(900, 640, 75);
            Assert(CarValuation.Value(twin) == outside,
                "two cars built to the same description are worth the same, so an even " +
                "stake is possible at all", ref count);

            var better = new CarValuation.Car(900, 900, 75);
            var worse = new CarValuation.Car(900, 400, 75);
            Assert(CarValuation.Value(better) > CarValuation.Value(twin) &&
                   CarValuation.Value(worse) < CarValuation.Value(twin),
                "a tidier car is worth more and a rougher one less, so an uneven stake is " +
                "readable as uneven", ref count);
            Assert(CarValuation.SellBackPrice(better) > CarValuation.SellBackPrice(worse),
                "the dealer agrees with the valuation about which car is the better one",
                ref count);
        }

        /// <summary>
        /// The condition the save holds, which nothing writes yet. Covered now so the damage
        /// item inherits a contract rather than writing one, and so today's prices are
        /// provably unchanged: a save that has never been damaged reads as mint.
        /// </summary>
        private static void RecordedState(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(CarValuation.RecordedCondition == CarValuation.MintCondition,
                    "a save with no condition in it reads as mint, so nothing about today's " +
                    "car changes until something damages it", ref count);

                Assert(CarValuation.SetCondition(0) && CarValuation.RecordedCondition == 0,
                    "a total wreck is recordable: the save holds the damage honestly even " +
                    "though the price stops at the floor", ref count);
                Assert(CarValuation.SetCondition(CarValuation.Permille) &&
                       CarValuation.RecordedCondition == CarValuation.MintCondition,
                    "a fully restored car is recordable", ref count);

                CarValuation.SetCondition(500);
                Assert(!CarValuation.SetCondition(-1) &&
                       !CarValuation.SetCondition(CarValuation.Permille + 1) &&
                       !CarValuation.SetCondition(int.MaxValue) &&
                       CarValuation.RecordedCondition == 500,
                    "a condition that cannot exist is refused and writes nothing, rather " +
                    "than being quietly recorded as a different one", ref count);

                Assert(CarValuation.CurrentCar().Condition == 500,
                    "the recorded condition is the one the car is described with", ref count);

                CarValuation.ResetCondition();
                Assert(CarValuation.RecordedCondition == CarValuation.MintCondition &&
                       CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "forgetting the condition puts the car back to mint", ref count);

                CarValuation.SetCondition(100);
                Assert(CarValuation.CurrentCar().Condition == CarValuation.ConditionFloor,
                    "a condition under the floor is recorded as itself and described at the " +
                    "floor, which is the whole division of labour between the two", ref count);
            }

            using (SimulationStore.Isolate())
            {
                Assert(CarValuation.RecordedCondition == CarValuation.MintCondition,
                    "one run's damage is not another's: an isolated store starts clean",
                    ref count);
            }
        }

        /// <summary>
        /// The thing the item is for, end to end: a player who is broke and stuck can always
        /// raise credits by selling the car, and cannot do it twice at no cost.
        /// </summary>
        private static void EscapeHatch(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(ClassifiedsMarket.Credits == 0,
                    "the run opens broke, which is the state the hatch exists for", ref count);

                CarValuation.SetCondition(0);
                int offer = CarValuation.CurrentCarSellBackPrice;
                Assert(offer > 0,
                    "a broke player with a wrecked car can still raise something: the floor " +
                    "under the valuation is what keeps the hatch open at the worst moment",
                    ref count);

                Assert(ClassifiedsMarket.Receive(offer) &&
                       ClassifiedsMarket.Credits == offer,
                    "the proceeds arrive through the one credit verb rather than by writing " +
                    "the balance key", ref count);

                CarValuation.ResetCondition();
                int mintOffer = CarValuation.CurrentCarSellBackPrice;
                Assert(mintOffer > offer,
                    "a car kept in better condition is worth more at the dealer, so looking " +
                    "after it is worth something", ref count);
                Assert(mintOffer < CarValuation.CurrentCarValue,
                    "even a mint car sells back below its value, so the hatch is a cost " +
                    "rather than a trade a player would make for its own sake", ref count);
                Assert(mintOffer < CarValuation.PrototypeCarValue,
                    "a player who buys the cheap car with the whole opening allowance and " +
                    "sells it straight back is out of pocket, which is the difference " +
                    "between an escape hatch and an income", ref count);
            }
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
