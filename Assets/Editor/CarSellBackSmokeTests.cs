#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers selling a car back to a dealer: the escape hatch for a player who is broke and
    /// stuck, and the four ways an escape hatch turns into a money printer.
    ///
    /// <para><b>The hatch has to open, and it has to cost something.</b> A spread that let a
    /// car be bought and sold back at a profit would be an income rather than a hatch, so the
    /// round trip is swept across every listing rather than sampled at one, and run in a loop
    /// until the balance refuses the next purchase.</para>
    ///
    /// <para><b>Fitted parts are the hazard.</b> Part fitting is a flag on the save and not on
    /// a car, so a sale of the car being driven is paid for the parts bolted to it. Leaving
    /// those flags alone would pay for the same brake kit on the next car and the car after
    /// that. The release is held here: paid once, gone once, and no cheaper by any order of
    /// selling and swapping.</para>
    ///
    /// <para><b>Nobody is stranded by using it.</b> Selling the last car is the case the item
    /// exists for. The starter car catches the player, which is what the buying item's
    /// decision to leave it outside the ownership record was for.</para>
    ///
    /// Every assertion runs inside an isolated store, so the player's own save is never read
    /// or written and there is nothing to snapshot or put back.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarSellBackSmokeTests
    {
        [MenuItem("Drip Kings/MVP/Run Car Sell-Back Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                TheHatchOpens(ref assertions);
                RefusalsWriteNothing(ref assertions);
                NoProfitOnAnyListing(ref assertions);
                NoProfitInALoop(ref assertions);
                PartsGoWithTheCar(ref assertions);
                PartsStayWithTheCarBeingDriven(ref assertions);
                TheRosterSurvivesASale(ref assertions);
                WhereThePlayerLands(ref assertions);
                TheCueFindsTheHatch(ref assertions);

                Debug.Log("DRIP_KINGS_SELLING_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_SELLING_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>
        /// The item in one block: a player with a car and no credits sells it, is paid, and is
        /// still driving something afterwards.
        /// </summary>
        private static void TheHatchOpens(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                int index = CarCatalog.CheapestIndex;
                string id = CarCatalog.Get(index).Id;
                int paid = CarCatalog.AskingPrice(index);

                ClassifiedsMarket.Receive(paid);
                Assert(CarOwnership.TryBuy(index) && ClassifiedsMarket.Credits == 0,
                    "a player has spent everything they had on a car, which is the save this " +
                    "item exists for", ref count);
                Assert(PlayerCues.CheapestListing > ClassifiedsMarket.Credits,
                    "and cannot afford the cheapest thing in any shop: broke and stuck",
                    ref count);

                int offer = CarOwnership.SellBackPriceOf(id);
                Assert(offer > 0, "the dealer is offering something for it", ref count);
                Assert(CarOwnership.CanSell(id), "and the car is one a dealer will take",
                    ref count);
                Assert(CarOwnership.TrySell(id), "the sale goes through", ref count);

                Assert(ClassifiedsMarket.Credits == offer,
                    "the balance is exactly the offer: credits arrive through Receive, the " +
                    "one verb money comes in by, and nothing rounds on the way", ref count);
                Assert(!CarOwnership.Owns(id) && CarOwnership.Count == 0,
                    "and the car is no longer the player's", ref count);
                Assert(!store.HasKey(CarOwnership.OwnedKeyPrefix + id) &&
                       !store.HasKey(CarOwnership.BodyKeyPrefix + id) &&
                       !store.HasKey(CarOwnership.ConditionKeyPrefix + id) &&
                       !store.HasKey(CarOwnership.BodyClassKeyPrefix + id),
                    "with none of its four keys left behind: a car half-removed is a car " +
                    "the next valuation would price off whatever survived", ref count);
                Assert(!store.HasKey(CarOwnership.RosterKey),
                    "a fleet sold down to nothing leaves no roster at all, so the save reads " +
                    "exactly like one that never bought a car", ref count);

                Assert(CarOwnership.DrivingStarterCar &&
                       CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "and the player is in the starter car, which is what keeps selling the " +
                    "last car from being a way to end up with nothing to drive", ref count);
                Assert(ClassifiedsMarket.Credits >= PlayerCues.CheapestListing,
                    "the hatch did its job: what the car fetched covers something in a shop, " +
                    "or the escape hatch escapes nothing", ref count);
            }
        }

        /// <summary>
        /// Every way of asking for a sale that must not happen, and the proof that a refusal
        /// writes nothing. The starter car is the one that matters: it prices to something a
        /// screen could have drawn a button over, and it cannot be taken away.
        /// </summary>
        private static void RefusalsWriteNothing(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                ClassifiedsMarket.Receive(7);
                int keys = store.KeyCount;

                Assert(CarOwnership.SellBackPriceOf(CarOwnership.StarterCar) > 0,
                    "the starter car is worth something, which is why CanSell exists and a " +
                    "price alone could not have decided whether to offer a sale", ref count);
                Assert(!CarOwnership.CanSell(CarOwnership.StarterCar) &&
                       !CarOwnership.CanSell(null) && !CarOwnership.CanSell(string.Empty),
                    "but it is not property and no dealer will take it", ref count);
                Assert(!CarOwnership.TrySell(CarOwnership.StarterCar) &&
                       !CarOwnership.TrySell(null) && !CarOwnership.TrySell(string.Empty),
                    "so selling it is refused: a fresh save cannot be paid for the car every " +
                    "save has, over and over, on top of the opening allowance", ref count);

                Assert(!CarOwnership.TrySell("no-such-car"),
                    "a car that does not exist cannot be sold", ref count);
                for (int i = 0; i < CarCatalog.Count; i++)
                    Assert(!CarOwnership.TrySell(CarCatalog.Get(i).Id),
                        "listing " + i + " is in the paper but not in the save, and a listing " +
                        "is not a car somebody owns", ref count);

                Assert(store.KeyCount == keys && ClassifiedsMarket.Credits == 7,
                    "not one key and not one credit moved across every refusal above",
                    ref count);
                Assert(CarOwnership.DrivingStarterCar && CarOwnership.Count == 0,
                    "and the player is where they were", ref count);
            }
        }

        /// <summary>
        /// The property the whole item turns on, for every car in the paper: buying one and
        /// selling it straight back leaves a player worse off. An offer at or above the asking
        /// price is a loop that ends with an overflowed counter.
        /// </summary>
        private static void NoProfitOnAnyListing(ref int count)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
            {
                using (SimulationStore.Isolate())
                {
                    int paid = CarCatalog.AskingPrice(i);
                    string id = CarCatalog.Get(i).Id;

                    ClassifiedsMarket.Receive(paid);
                    Assert(CarOwnership.TryBuy(i), "listing " + i + " is bought", ref count);
                    int offer = CarOwnership.SellBackPriceOf(id);
                    Assert(CarOwnership.TrySell(id), "and sold straight back", ref count);

                    Assert(ClassifiedsMarket.Credits == offer && offer < paid,
                        "car '" + id + "' cost " + paid + " and returned " + offer +
                        ": the round trip has to cost something or the hatch is an income",
                        ref count);
                    Assert(ClassifiedsMarket.Credits < CarCatalog.AskingPrice(i),
                        "and what came back will not buy the same car again, which is what " +
                        "stops the loop on the first turn rather than on the thousandth",
                        ref count);
                }
            }
        }

        /// <summary>
        /// The same property run rather than reasoned about. A spread that leaked a credit per
        /// trip would pass a single round trip and fail here.
        /// </summary>
        private static void NoProfitInALoop(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                int index = CarCatalog.CheapestIndex;
                string id = CarCatalog.Get(index).Id;
                int opening = CarCatalog.AskingPrice(index) * 4;
                ClassifiedsMarket.Receive(opening);

                int previous = ClassifiedsMarket.Credits;
                int trips = 0;
                while (CarOwnership.TryBuy(index))
                {
                    Assert(CarOwnership.TrySell(id),
                        "a bought car can always be sold again", ref count);
                    Assert(ClassifiedsMarket.Credits < previous,
                        "trip " + trips + " ended poorer than it began: " +
                        ClassifiedsMarket.Credits + " against " + previous, ref count);
                    previous = ClassifiedsMarket.Credits;
                    trips++;
                    Assert(trips < 50, "the loop drains rather than running for ever", ref count);
                }

                Assert(trips > 0, "the loop ran at all, so the assertions in it mean something",
                    ref count);
                Assert(ClassifiedsMarket.Credits < opening,
                    "and every round trip taken together left the player poorer than doing " +
                    "nothing: " + ClassifiedsMarket.Credits + " of an opening " + opening,
                    ref count);
                Assert(CarOwnership.Count == 0 && CarOwnership.DrivingStarterCar,
                    "with nothing owned at the end of it", ref count);
            }
        }

        /// <summary>
        /// The release. A sale that was paid for fitted parts takes them, ownership and all:
        /// a part still owned after being paid for is a part that can be bolted to the next
        /// car for the labour charge and sold again.
        /// </summary>
        private static void PartsGoWithTheCar(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                int index = CarCatalog.CheapestIndex;
                string id = CarCatalog.Get(index).Id;
                int partCost = ClassifiedsMarket.PartPrice(0) + ClassifiedsMarket.LaborPrice(0);

                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(index) + partCost);
                Assert(CarOwnership.TryBuy(index) && CarOwnership.ActiveCarId == id,
                    "a car is bought and driven", ref count);

                int bare = CarOwnership.SellBackPriceOf(id);
                Assert(ClassifiedsMarket.BuyPart(0) && ClassifiedsMarket.PayToInstall(0),
                    "and a part is fitted to it", ref count);
                Assert(ClassifiedsMarket.FittedPartCount == 1,
                    "which the market counts as fitted", ref count);

                int withPart = CarOwnership.SellBackPriceOf(id);
                Assert(withPart > bare,
                    "the dealer pays more for the car with the part on it, so the sale is " +
                    "plainly paying for the part", ref count);

                Assert(CarOwnership.TrySell(id), "the car is sold", ref count);
                Assert(ClassifiedsMarket.Credits == withPart,
                    "at the price that included the part", ref count);
                Assert(!ClassifiedsMarket.InstalledPart(0) && !ClassifiedsMarket.OwnsPart(0),
                    "and the part went with it, ownership included: clearing the fitting " +
                    "alone would leave it refittable to the next car for the labour charge " +
                    "and sellable again, which is a money printer with an extra click in it",
                    ref count);
                Assert(ClassifiedsMarket.FittedPartCount == 0 &&
                       CarValuation.FittedPartsValue() == 0,
                    "nothing is fitted to anything any more", ref count);
                Assert(!PlayerCues.HasUnfittedPart,
                    "and the player is not left being nudged to fit a part they no longer own",
                    ref count);

                Assert(withPart - bare < partCost,
                    "what the part added to the offer (" + (withPart - bare) + ") is less than " +
                    "what it cost to buy and fit (" + partCost + "): fitting a part and " +
                    "selling the car it is on has to lose money too, or the part is the loop " +
                    "the car was not", ref count);

                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(index));
                Assert(CarOwnership.TryBuy(index) &&
                       CarOwnership.SellBackPriceOf(id) == bare,
                    "and the same listing bought again is worth its bare body: the sold part " +
                    "does not follow the player onto the next car", ref count);
            }
        }

        /// <summary>
        /// The other half of the parts rule. Selling a car the player is not in is priced
        /// without the parts and takes none, so swapping out first is a way to keep a part by
        /// being paid less for the car - a choice, and not a loophole, because it is strictly
        /// less money.
        /// </summary>
        private static void PartsStayWithTheCarBeingDriven(ref int count)
        {
            if (CarCatalog.Count < 2) return;

            using (SimulationStore.Isolate())
            {
                int first = CarCatalog.CheapestIndex;
                int second = first == 0 ? 1 : 0;
                string firstId = CarCatalog.Get(first).Id;
                string secondId = CarCatalog.Get(second).Id;

                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(first) +
                                          CarCatalog.AskingPrice(second) +
                                          ClassifiedsMarket.PartPrice(0) +
                                          ClassifiedsMarket.LaborPrice(0));
                Assert(CarOwnership.TryBuy(first) && CarOwnership.TryBuy(second) &&
                       CarOwnership.ActiveCarId == firstId,
                    "two cars are bought and the first is the one being driven", ref count);
                Assert(ClassifiedsMarket.BuyPart(0) && ClassifiedsMarket.PayToInstall(0),
                    "and a part is fitted", ref count);

                int bareSecond = CarOwnership.SellBackPriceOf(secondId);
                int balance = ClassifiedsMarket.Credits;
                Assert(CarOwnership.TrySell(secondId),
                    "the car in the other bay is sold", ref count);
                Assert(ClassifiedsMarket.Credits == balance + bareSecond,
                    "for its body alone", ref count);
                Assert(ClassifiedsMarket.InstalledPart(0) && ClassifiedsMarket.OwnsPart(0),
                    "and the part is untouched: it was never part of what was sold, so a " +
                    "sale must not take it", ref count);
                Assert(CarOwnership.ActiveCarId == firstId,
                    "the player did not move, because they were not in the car that left",
                    ref count);

                Assert(CarOwnership.TryDrive(CarOwnership.StarterCar),
                    "the player steps into the starter car", ref count);
                int withoutParts = CarOwnership.SellBackPriceOf(firstId);
                Assert(CarOwnership.TryDrive(firstId),
                    "and back into their own", ref count);
                int withParts = CarOwnership.SellBackPriceOf(firstId);
                Assert(withoutParts < withParts,
                    "a car sold while its owner is sitting in something else fetches less: " +
                    "keeping a part costs " + (withParts - withoutParts) + " credits, which " +
                    "is what makes that a choice rather than a free way out of the release",
                    ref count);
            }
        }

        /// <summary>
        /// That a sale takes one car out of the record and leaves everything else exactly as
        /// it was. The roster is one string, so removing the middle of it is the operation
        /// most likely to take a neighbour with it.
        /// </summary>
        private static void TheRosterSurvivesASale(ref int count)
        {
            if (CarCatalog.Count < 3) return;

            using (SimulationStore.Isolate())
            {
                for (int i = 0; i < CarCatalog.Count; i++)
                {
                    ClassifiedsMarket.Receive(CarCatalog.AskingPrice(i));
                    Assert(CarOwnership.TryBuy(i), "listing " + i + " is bought", ref count);
                }
                Assert(CarOwnership.Count == CarCatalog.Count,
                    "the player owns the whole paper", ref count);

                string middle = CarOwnership.IdAt(1);
                string firstId = CarOwnership.IdAt(0);
                string lastId = CarOwnership.IdAt(2);
                int firstValue = CarOwnership.ValueOf(firstId);
                int lastValue = CarOwnership.ValueOf(lastId);

                Assert(CarOwnership.TrySell(middle),
                    "and sells the middle of the three", ref count);
                Assert(CarOwnership.Count == CarCatalog.Count - 1 &&
                       !CarOwnership.Owns(middle),
                    "which leaves one fewer car", ref count);
                Assert(CarOwnership.IdAt(0) == firstId && CarOwnership.IdAt(1) == lastId,
                    "and closes the gap without reordering what is left: a roster is still " +
                    "in the order the cars were bought", ref count);
                Assert(CarOwnership.IdAt(2) == CarOwnership.StarterCar,
                    "with nothing beyond the end of it", ref count);
                Assert(CarOwnership.ValueOf(firstId) == firstValue &&
                       CarOwnership.ValueOf(lastId) == lastValue,
                    "and the surviving cars are worth exactly what they were worth before " +
                    "their neighbour was sold", ref count);
                Assert(CarOwnership.FleetValue == firstValue + lastValue,
                    "so the fleet is worth its two remaining cars and nothing else", ref count);
            }
        }

        /// <summary>
        /// Which car the player is in once the one they were driving has gone. A sale leaves
        /// them nowhere to stay, unlike a purchase, so something has to choose - and the
        /// loaner is the wrong answer for somebody who still owns a car.
        /// </summary>
        private static void WhereThePlayerLands(ref int count)
        {
            if (CarCatalog.Count < 2) return;

            using (SimulationStore.Isolate())
            {
                int first = CarCatalog.CheapestIndex;
                int second = first == 0 ? 1 : 0;
                string firstId = CarCatalog.Get(first).Id;
                string secondId = CarCatalog.Get(second).Id;

                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(first) +
                                          CarCatalog.AskingPrice(second));
                Assert(CarOwnership.TryBuy(first) && CarOwnership.TryBuy(second),
                    "two cars are bought", ref count);
                Assert(CarOwnership.ActiveCarId == firstId,
                    "and the first is the one being driven", ref count);

                Assert(CarOwnership.TrySell(firstId),
                    "the player sells the car they are sitting in", ref count);
                Assert(CarOwnership.ActiveCarId == secondId,
                    "and lands in the one they still own rather than in the loaner", ref count);
                Assert(SimulationStore.Current.GetString(CarOwnership.ActiveKey, "unset") ==
                       secondId,
                    "written into the save, not merely read as a fallback: a save should say " +
                    "which car the player is in rather than fail to name one that is gone",
                    ref count);
                Assert(CarValuation.CurrentCarValue == CarOwnership.ValueOf(secondId),
                    "and the valuation prices the car they are now in", ref count);

                Assert(CarOwnership.TrySell(secondId),
                    "they sell that one too", ref count);
                Assert(CarOwnership.DrivingStarterCar &&
                       SimulationStore.Current.GetString(CarOwnership.ActiveKey, "unset") ==
                       CarOwnership.StarterCar,
                    "and the starter car catches them, which is the whole reason it was left " +
                    "outside the ownership record", ref count);
                Assert(CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "with something to drive and something it is worth", ref count);
            }
        }

        /// <summary>
        /// That the hatch can be found. An escape hatch nobody is told about is not an escape
        /// hatch, and the cue table is where this project puts the telling.
        /// </summary>
        private static void TheCueFindsTheHatch(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(PlayerCues.For(PlayerCues.Place.Hub) != null &&
                       PlayerCues.For(PlayerCues.Place.Hub).Id == "broke",
                    "a broke player with no car is told a race pays, because selling is not " +
                    "a thing they can do", ref count);

                int index = CarCatalog.CheapestIndex;
                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(index));
                Assert(CarOwnership.TryBuy(index) && ClassifiedsMarket.Credits == 0,
                    "they spend everything on a car", ref count);

                PlayerCues.Cue cue = PlayerCues.For(PlayerCues.Place.Hub);
                Assert(cue != null && cue.Id == "sell-a-car",
                    "and are now pointed at the hatch instead: the rule that fires is the one " +
                    "naming something they can actually do", ref count);
                Assert(cue.Text.IndexOf("D-BAY", StringComparison.Ordinal) >= 0,
                    "by name of the screen that does it, so the line says where to look",
                    ref count);
                foreach (PlayerCues.Place place in Enum.GetValues(typeof(PlayerCues.Place)))
                    Assert(PlayerCues.For(place) == null || PlayerCues.For(place).Id ==
                           "sell-a-car",
                        "and every screen that says anything says that: being broke with an " +
                        "asset is the most blocking thing true of this save", ref count);

                Assert(CarOwnership.TrySell(CarCatalog.Get(index).Id),
                    "the player takes the hatch", ref count);
                Assert(PlayerCues.For(PlayerCues.Place.Hub) == null ||
                       PlayerCues.For(PlayerCues.Place.Hub).Id != "sell-a-car",
                    "and stops being told to sell a car they no longer have", ref count);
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
