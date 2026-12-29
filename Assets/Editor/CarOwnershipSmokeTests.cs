#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers buying a car: the record of what the player owns, which car they are in, and
    /// the three ways this item could have put money in the game that was not there.
    ///
    /// <para><b>A car cannot be bought here and sold to a dealer at a profit.</b> The listing
    /// suite holds that property against the catalogue's own prices; this one holds it
    /// against the record that gets written, for every listing, after real credits have
    /// changed hands.</para>
    ///
    /// <para><b>Fitted parts belong to one car.</b> Part fitting is a flag on the save and not
    /// on a car, which cost nothing while there was one car. With two, counting the parts
    /// against both would value one brake kit twice and pay for it twice over on the way out,
    /// so the fleet is priced here and held to the sum of its bodies plus one set of
    /// parts.</para>
    ///
    /// <para><b>What was bought is written down, not looked up.</b> An owned car carries its
    /// own body value and condition, copied from the listing when it was paid for, so the
    /// catalogue cannot re-price or re-order a car somebody already owns — the exposure three
    /// runs have flagged on parts, which are still keyed off the catalogue index.</para>
    ///
    /// Every assertion runs inside an isolated store, so the player's own save is never read
    /// or written and there is nothing to snapshot or put back.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarOwnershipSmokeTests
    {
        [MenuItem("Drip Kings/MVP/Run Car Ownership Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                KeysAndIds(ref assertions);
                NobodyIsStranded(ref assertions);
                Buying(ref assertions);
                RefusalsWriteNothing(ref assertions);
                WrittenDownNotLookedUp(ref assertions);
                NoProfitOnEveryListing(ref assertions);
                PartsBelongToOneCar(ref assertions);
                TakingTheWheel(ref assertions);
                ConditionTravelsWithTheCar(ref assertions);
                WhatTheCuesSee(ref assertions);
                TenureAndTheDrivenVehicle(ref assertions);
                NothingAtAll(ref assertions);
                AHireIsNotProperty(ref assertions);

                Debug.Log("DRIP_KINGS_OWNERSHIP_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_OWNERSHIP_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>
        /// What a car is called in a save. The block that exists because part ownership was
        /// keyed off a position, and because the roster is one string.
        /// </summary>
        private static void KeysAndIds(ref int count)
        {
            Assert(CarOwnership.StarterCar == string.Empty,
                "the car nobody bought has no id, so a save that never bought one and a save " +
                "hand-edited to nothing read the same way", ref count);

            var prefixes = new HashSet<string>
            {
                CarOwnership.OwnedKeyPrefix,
                CarOwnership.BodyKeyPrefix,
                CarOwnership.ConditionKeyPrefix,
                // Added by the wrong-part item, which gave a car a shape and had to write it
                // down for the same reason the body value is written down.
                CarOwnership.BodyClassKeyPrefix
            };
            Assert(prefixes.Count == 4,
                "the four per-car keys have four different prefixes, or two facts about a " +
                "car are being written over each other", ref count);
            Assert(!prefixes.Contains(CarOwnership.RosterKey) &&
                   CarOwnership.RosterKey != CarOwnership.ActiveKey,
                "the roster and the active car have keys of their own", ref count);

            foreach (string prefix in prefixes)
                Assert(prefix.EndsWith(".") && prefix != CarValuation.ConditionKey,
                    "key prefix '" + prefix + "' is a prefix a car's id is appended to, and " +
                    "is not the starter car's own condition key", ref count);

            for (int i = 0; i < CarCatalog.Count; i++)
            {
                string id = CarCatalog.Get(i).Id;
                Assert(id.IndexOf(CarOwnership.RosterSeparator) < 0,
                    "id '" + id + "' carries no '" + CarOwnership.RosterSeparator + "': an id " +
                    "holding the roster's separator would come back out of the save as two " +
                    "cars, neither of which the player owns", ref count);
                Assert(CarOwnership.NameOf(id) == CarCatalog.Get(i).Name,
                    "an owned car is named by the paper while the paper still carries it",
                    ref count);
            }

            Assert(CarOwnership.NameOf("no-such-car") == "no-such-car",
                "a car whose advertisement is gone is named by its id rather than by nothing: " +
                "it is still the player's car", ref count);
            Assert(CarOwnership.NameOf(CarOwnership.StarterCar) == CarOwnership.StarterCarName,
                "the starter car has a name a screen can print", ref count);
        }

        /// <summary>
        /// That this item took nobody's car away. A save that has bought nothing still has a
        /// car to drive, worth what it has always been worth, which is the whole reason the
        /// starter car stayed outside the ownership record.
        /// </summary>
        private static void NobodyIsStranded(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(CarOwnership.Count == 0 && !CarOwnership.OwnsAnyCar,
                    "a fresh save owns no car", ref count);
                Assert(CarOwnership.DrivingStarterCar &&
                       CarOwnership.ActiveCarId == CarOwnership.StarterCar,
                    "and is in the starter car", ref count);
                Assert(CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "which is worth exactly what the one car in this build has always been " +
                    "worth, so owning nothing is not the same as having nothing to drive",
                    ref count);
                Assert(!CarOwnership.Owns(CarOwnership.StarterCar) &&
                       !CarOwnership.Owns(null),
                    "the starter car is not property: it is not in the record, so the selling " +
                    "item cannot pay a fresh save for it on top of the allowance", ref count);
                Assert(CarOwnership.ValueOf("no-such-car") == 0 &&
                       CarOwnership.SellBackPriceOf("no-such-car") == 0,
                    "a car the player does not own prices to nothing rather than to whatever " +
                    "a listing of that name happens to say", ref count);
                Assert(CarOwnership.FleetValue == 0,
                    "an empty fleet is worth nothing", ref count);
            }
        }

        /// <summary>
        /// Paying for a car: the boundary at the asking price, what the purchase writes, and
        /// the fact that a listing is one car rather than a shelf of them.
        /// </summary>
        private static void Buying(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                int cheapest = CarCatalog.CheapestIndex;
                Assert(cheapest >= 0, "the paper is carrying a cheapest car to buy", ref count);
                string id = CarCatalog.Get(cheapest).Id;
                int price = CarCatalog.AskingPrice(cheapest);

                Assert(!CarOwnership.TryBuy(cheapest) && !CarOwnership.Owns(id),
                    "a car cannot be bought on an empty balance", ref count);

                ClassifiedsMarket.Receive(price - 1);
                Assert(!CarOwnership.TryBuy(cheapest) && !CarOwnership.Owns(id) &&
                       ClassifiedsMarket.Credits == price - 1,
                    "a credit short is short: the purchase is refused and the balance is " +
                    "untouched, rather than the car going out at a discount", ref count);

                ClassifiedsMarket.Receive(1);
                Assert(CarOwnership.TryBuy(cheapest),
                    "the exact asking price buys the car, which is what the opening allowance " +
                    "is defined to be enough for", ref count);
                Assert(ClassifiedsMarket.Credits == 0,
                    "and leaves nothing behind: the price charged is the price asked, " +
                    "no more and no less", ref count);
                Assert(CarOwnership.Owns(id) && CarOwnership.Count == 1 &&
                       CarOwnership.IdAt(0) == id,
                    "the car is on the roster, by its id", ref count);
                Assert(store.HasKey(CarOwnership.OwnedKeyPrefix + id) &&
                       store.HasKey(CarOwnership.BodyKeyPrefix + id) &&
                       store.HasKey(CarOwnership.ConditionKeyPrefix + id) &&
                       store.HasKey(CarOwnership.BodyClassKeyPrefix + id),
                    "and is written down under keys carrying that id, not its position in " +
                    "the paper: this is the bug part ownership still has", ref count);
                Assert(!store.HasKey(CarOwnership.OwnedKeyPrefix + cheapest),
                    "nothing was written under the position, which is what a later listing " +
                    "inserted above this one would silently rewrite", ref count);
                Assert(CarOwnership.ActiveCarId == id && !CarOwnership.DrivingStarterCar,
                    "a first purchase is the car the player is then in: buying something and " +
                    "having nothing happen is the dead control two runs have removed from " +
                    "this project", ref count);

                ClassifiedsMarket.Receive(price);
                Assert(!CarOwnership.TryBuy(cheapest) && CarOwnership.Count == 1 &&
                       ClassifiedsMarket.Credits == price,
                    "the same listing cannot be bought twice: a pre-built car is one car, and " +
                    "a second purchase takes no credits either", ref count);

                Assert(!CarOwnership.TryBuy(-1) && !CarOwnership.TryBuy(CarCatalog.Count) &&
                       ClassifiedsMarket.Credits == price,
                    "a position that is not a listing buys nothing and charges nothing",
                    ref count);

                int second = -1;
                for (int i = 0; i < CarCatalog.Count; i++)
                    if (i != cheapest && second < 0) second = i;
                if (second >= 0)
                {
                    int secondPrice = CarCatalog.AskingPrice(second);
                    ClassifiedsMarket.Receive(secondPrice);
                    Assert(CarOwnership.TryBuy(second) && CarOwnership.Count == 2,
                        "a second car joins the fleet", ref count);
                    Assert(CarOwnership.ActiveCarId == id,
                        "and does not take the wheel by itself: a verb that moved a player " +
                        "into whichever car they bought last would have moved them into a " +
                        "cheaper one without being asked", ref count);
                    Assert(CarOwnership.IdAt(1) == CarCatalog.Get(second).Id,
                        "the roster is in the order the cars were bought", ref count);
                }
            }
        }

        /// <summary>
        /// That a refused purchase writes nothing at all. Counted rather than inspected key
        /// by key: a refusal that leaves one key behind is a car half-owned, and the next
        /// item prices cars for selling.
        /// </summary>
        private static void RefusalsWriteNothing(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                ClassifiedsMarket.Receive(1);
                int keys = store.KeyCount;

                for (int i = 0; i < CarCatalog.Count; i++)
                    Assert(!CarOwnership.TryBuy(i),
                        "listing " + i + " is out of reach on one credit", ref count);
                Assert(!CarOwnership.TryBuy(int.MinValue) &&
                       !CarOwnership.TryBuy(int.MaxValue),
                    "and a position that could not be one is refused too", ref count);

                Assert(store.KeyCount == keys && ClassifiedsMarket.Credits == 1,
                    "not one key and not one credit moved: a refusal is a refusal rather " +
                    "than a partly written purchase", ref count);
                Assert(CarOwnership.Count == 0 && CarOwnership.DrivingStarterCar,
                    "and the player is where they were", ref count);
            }
        }

        /// <summary>
        /// That an owned car stands on its own. The listing is an advertisement from the
        /// moment it is paid for: the body value and the condition are in the save, so a
        /// catalogue that is re-priced, re-ordered or shortened cannot reach back into what
        /// somebody already owns.
        /// </summary>
        private static void WrittenDownNotLookedUp(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                for (int i = 0; i < CarCatalog.Count; i++)
                {
                    CarCatalog.Listing listing = CarCatalog.Get(i);
                    ClassifiedsMarket.Receive(CarCatalog.AskingPrice(i));
                    Assert(CarOwnership.TryBuy(i), "listing " + i + " is bought", ref count);

                    Assert(CarOwnership.BodyValueOf(listing.Id) == listing.BodyValue,
                        "car '" + listing.Id + "' kept the body value it was advertised with",
                        ref count);
                    Assert(CarOwnership.ConditionOf(listing.Id) == listing.Condition,
                        "and the condition it was advertised in, rather than reading as mint " +
                        "because nothing had damaged it yet", ref count);
                }

                Assert(CarOwnership.Count == CarCatalog.Count,
                    "every listing in the paper can be owned at once", ref count);

                for (int i = 0; i < CarCatalog.Count; i++)
                {
                    string id = CarCatalog.Get(i).Id;
                    int asOwned = CarOwnership.ValueOf(id);
                    int asListed = CarCatalog.Value(i);
                    Assert(asOwned == asListed,
                        "car '" + id + "' is worth as property exactly what it was worth as a " +
                        "listing, parts aside: a car that changed value on the way into the " +
                        "save would make the asking price a different question from the " +
                        "dealer's offer", ref count);
                }
            }
        }

        /// <summary>
        /// The property the whole item turns on, now held against real purchases: nobody can
        /// buy a car from the paper and sell it to the dealer for more than they paid. The
        /// listing suite holds this against the catalogue's prices; this holds it against the
        /// record that was written after credits changed hands.
        /// </summary>
        private static void NoProfitOnEveryListing(ref int count)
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
                    Assert(offer < paid,
                        "car '" + id + "' cost " + paid + " and the dealer offers " + offer +
                        ": an offer at or above the price paid is a loop a player can run " +
                        "until the counter overflows", ref count);
                    Assert(offer <= CarOwnership.ValueOf(id),
                        "and the dealer never pays above the car's worth", ref count);
                    Assert(ClassifiedsMarket.Credits + offer < paid,
                        "selling straight back leaves a player worse off than not buying, " +
                        "which is what makes the escape hatch a hatch rather than an income",
                        ref count);
                }
            }
        }

        /// <summary>
        /// The duplication this item would otherwise have created. Parts are fitted to the
        /// save rather than to a car, so counting them against every car owned values one
        /// brake kit once per car — and pays for it again on every sale.
        /// </summary>
        private static void PartsBelongToOneCar(ref int count)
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
                Assert(CarOwnership.TryBuy(first) && CarOwnership.TryBuy(second),
                    "the run owns two cars", ref count);
                Assert(CarOwnership.ActiveCarId == firstId,
                    "and is driving the first of them", ref count);

                int bareFirst = CarOwnership.ValueOf(firstId);
                int bareSecond = CarOwnership.ValueOf(secondId);
                Assert(ClassifiedsMarket.BuyPart(0) && ClassifiedsMarket.PayToInstall(0),
                    "a part is fitted", ref count);

                int fitted = CarValuation.PartResalePrice(0, true);
                Assert(fitted > 0, "the fitted part is worth something second-hand", ref count);
                Assert(CarOwnership.ValueOf(firstId) == bareFirst + fitted,
                    "the car being driven is worth the part bolted to it", ref count);
                Assert(CarOwnership.ValueOf(secondId) == bareSecond,
                    "the car in the other bay is not: one brake kit is on one car, and " +
                    "valuing it against both would let a player sell it twice", ref count);
                Assert(CarOwnership.FleetValue == bareFirst + bareSecond + fitted,
                    "so the fleet is worth its two bodies plus one set of parts", ref count);

                Assert(CarOwnership.TryDrive(secondId), "the player swaps cars", ref count);
                Assert(CarOwnership.ValueOf(secondId) == bareSecond + fitted &&
                       CarOwnership.ValueOf(firstId) == bareFirst,
                    "and the parts follow the car being driven, which is the only assignment " +
                    "that invents no data while fitting is a flag on the save rather than on " +
                    "a car", ref count);
                Assert(CarOwnership.FleetValue == bareFirst + bareSecond + fitted,
                    "the fleet is worth the same after the swap as before it: swapping cars " +
                    "is not a way to mint the price of a brake kit", ref count);
            }
        }

        /// <summary>
        /// Which car the player is in, and what a save that has been hand-edited or written
        /// by a build with a different catalogue reads as.
        /// </summary>
        private static void TakingTheWheel(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                int index = CarCatalog.CheapestIndex;
                string id = CarCatalog.Get(index).Id;

                Assert(!CarOwnership.TryDrive(id) && CarOwnership.DrivingStarterCar,
                    "a car the player does not own cannot be driven", ref count);
                Assert(!CarOwnership.TryDrive("no-such-car") &&
                       CarOwnership.DrivingStarterCar,
                    "and neither can a car that does not exist", ref count);

                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(index));
                Assert(CarOwnership.TryBuy(index) && CarOwnership.ActiveCarId == id,
                    "a bought car is driven", ref count);

                Assert(CarOwnership.TryDrive(CarOwnership.StarterCar) &&
                       CarOwnership.DrivingStarterCar,
                    "and a player can go back to the starter car, which is what keeps the " +
                    "starter car from being a thing they lose by shopping", ref count);
                Assert(CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "the starter car is worth what it always was while they are in it",
                    ref count);

                Assert(CarOwnership.TryDrive(id) &&
                       CarValuation.CurrentCarValue == CarOwnership.ValueOf(id),
                    "and back again: the valuation prices whichever car they are in",
                    ref count);

                SimulationStore.Current.SetString(CarOwnership.ActiveKey, "ghost-car");
                Assert(CarOwnership.DrivingStarterCar &&
                       CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "a save pointed at a car it does not own reads as the starter car and " +
                    "recovers forward, rather than pricing a car that is not there", ref count);
                Assert(CarOwnership.Owns(id) && CarOwnership.Count == 1,
                    "and the car they do own is still theirs", ref count);
            }
        }

        /// <summary>
        /// That condition is a fact about one car. With one car it was one key; with several,
        /// a shared key would have damage to the cheap car coming off the price of the good
        /// one, and the damage item is the next thing that writes here.
        /// </summary>
        private static void ConditionTravelsWithTheCar(ref int count)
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

                int secondBefore = CarOwnership.ConditionOf(secondId);
                Assert(CarValuation.SetCondition(500),
                    "damage is recorded against the car being driven, through the verb the " +
                    "damage item will call", ref count);
                Assert(CarOwnership.ConditionOf(firstId) == 500,
                    "and lands on that car", ref count);
                Assert(CarOwnership.ConditionOf(secondId) == secondBefore,
                    "and not on the other one, which is the whole of this block: a shared " +
                    "condition key would price every car the player owns off the state of " +
                    "whichever one they last crashed", ref count);
                Assert(CarValuation.RecordedCondition == 500,
                    "the valuation reads the driven car's condition", ref count);

                Assert(!CarOwnership.SetConditionOf(firstId, -1) &&
                       !CarOwnership.SetConditionOf(firstId, CarValuation.Permille + 1) &&
                       CarOwnership.ConditionOf(firstId) == 500,
                    "a condition that cannot exist is refused and nothing is written, the " +
                    "market's habit rather than a silent clamp", ref count);
                Assert(!CarOwnership.SetConditionOf("no-such-car", 400),
                    "and a car the player does not own cannot be damaged", ref count);

                Assert(CarOwnership.TryDrive(secondId) &&
                       CarValuation.RecordedCondition == secondBefore,
                    "swapping cars swaps whose condition is being read", ref count);

                CarOwnership.ResetConditionOf(firstId);
                Assert(CarOwnership.ConditionOf(firstId) == CarValuation.MintCondition,
                    "a repaired car reads as mint again", ref count);

                CarOwnership.Forget();
                Assert(CarOwnership.Count == 0 && CarOwnership.DrivingStarterCar &&
                       CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "forgetting the fleet puts the player back in the starter car with " +
                    "nothing owned, so a run can start from a known state", ref count);
            }
        }

        /// <summary>
        /// That the nudges noticed. A player who has just spent their allowance on a car is
        /// not a player who needs telling where the shops are.
        /// </summary>
        private static void WhatTheCuesSee(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(PlayerCues.OwnsNothing,
                    "a save with nothing bought owns nothing", ref count);
                Assert(CarValuation.CurrentCarValue > 0,
                    "while still having a car to drive, which is why the starter car is not " +
                    "what the cue counts", ref count);

                int index = CarCatalog.CheapestIndex;
                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(index));
                Assert(CarOwnership.TryBuy(index), "a car is bought", ref count);
                Assert(!PlayerCues.OwnsNothing,
                    "and the first-launch line stops applying: the player has plainly found " +
                    "the paper", ref count);
                Assert(PlayerCues.For(PlayerCues.Place.Hub) == null ||
                       PlayerCues.For(PlayerCues.Place.Hub).Id != "first-steps",
                    "so the hub is not still greeting them as new", ref count);
            }
        }

        /// <summary>
        /// <b>The driven vehicle against the car in the player's name.</b> Every read in this
        /// block used to go through <c>ActiveCarId</c> and would therefore have answered about
        /// the starter coupe while the player sat in something else. Each one is asked twice:
        /// once of the hire, which must answer, and once of the coupe, which must be untouched.
        /// A comment claiming the seam holds would be true today and silently false the first
        /// time one of the eight reading files was tidied back.
        /// </summary>
        private static void TenureAndTheDrivenVehicle(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                const string hireId = "hire-sedan";
                const int hireBody = 900;

                Assert(!SimulationStore.Current.HasKey(CarOwnership.TenureKey),
                    "a fresh save writes no tenure key: absent reads as Owned, which is why " +
                    "no save written before this item existed had to be migrated", ref count);
                Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.Owned &&
                       CarOwnership.DrivenVehicleId == CarOwnership.StarterCar &&
                       CarOwnership.HasVehicle && !CarOwnership.HasHire,
                    "and reads as a player in the starter car, owning nothing and hiring " +
                    "nothing", ref count);

                Assert(CarOwnership.TryHire(hireId, hireBody, CarCatalog.BodyClass.Sedan,
                           CarValuation.MintCondition),
                    "a vehicle that is not theirs can be taken out, which is the one thing " +
                    "this item exists to make possible", ref count);

                Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.Hired &&
                       CarOwnership.DrivingHiredVehicle &&
                       CarOwnership.DrivenVehicleId == hireId,
                    "and it is what the driven-vehicle read answers", ref count);
                Assert(CarOwnership.ActiveCarId == CarOwnership.StarterCar &&
                       !CarOwnership.DrivingStarterCar,
                    "while ActiveCarId stays the owned-car accessor it was - naming no owned " +
                    "car - and the player is plainly not in the starter car either", ref count);
                Assert(CarOwnership.Knows(hireId) && !CarOwnership.Owns(hireId),
                    "the record can answer about the hire without the hire being property: " +
                    "the whole of the seam in one line", ref count);

                // 1. Fitment.
                Assert(CarOwnership.DrivenCarBodyClass == CarCatalog.BodyClass.Sedan &&
                       CarOwnership.BodyClassOf(CarOwnership.StarterCar) ==
                           CarCatalog.BodyClass.Coupe,
                    "fitment reads the hire's shape, not the coupe's: a sedan part goes on " +
                    "a hired sedan", ref count);
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                    Assert(PartFitting.FitsDrivenCar(i) ==
                           PartFitting.Fits(ClassifiedsMarket.FitmentOf(i),
                               CarCatalog.BodyClass.Sedan),
                        "part " + i + " is judged against the hire for every listing in the " +
                        "paper, not only the one a case happened to pick", ref count);

                // 2. The valuation.
                Assert(CarValuation.CurrentCar().BodyValue == hireBody,
                    "the valuation prices the hire's own body", ref count);
                Assert(CarValuation.CurrentCarValue == CarOwnership.ValueOf(hireId) &&
                       CarOwnership.ValueOf(hireId) > 0,
                    "and what the player is in is worth what that vehicle is worth", ref count);

                // 3. Condition, written through the verb the damage model calls.
                Assert(CarValuation.SetCondition(500),
                    "damage is recorded against the vehicle being driven", ref count);
                Assert(CarOwnership.ConditionOf(hireId) == 500 &&
                       CarValuation.RecordedCondition == 500,
                    "and lands on the hire", ref count);
                Assert(CarOwnership.ConditionOf(CarOwnership.StarterCar) ==
                       CarValuation.MintCondition,
                    "and not on the starter car, which is what reading ActiveCarId would " +
                    "have done: a hired car bent in a race, with the coupe in the garage " +
                    "taking the damage", ref count);
                Assert(SimulationStore.Current.GetInt(CarOwnership.HiredConditionKey, -1) == 500,
                    "written under the hire's own key rather than a per-car key under the " +
                    "ownership prefix, so nothing is orphaned when the hire goes", ref count);

                // 4. The repair bill.
                Assert(CarRepair.IsRepairable(hireId) && CarRepair.NeedsRepair(hireId) &&
                       CarRepair.TotalBill(hireId) > 0,
                    "a shop will look at a hire and quote for it", ref count);
                Assert(!CarRepair.NeedsRepair(CarOwnership.StarterCar),
                    "and has nothing to say about the coupe nobody bent", ref count);
                Assert(CarRepair.DrivenCarLooksRough,
                    "the cue notices the hire rather than the car in their name", ref count);

                // 5. The bodywork counter, which is the notice and the page reading one model.
                Assert(DripKingsTabletView.BodyworkNotice.Contains(
                           CarOwnership.NameOf(hireId)) &&
                       !DripKingsTabletView.BodyworkNotice.Contains(
                           CarOwnership.StarterCarName),
                    "the counter names the vehicle in front of it and not the one in the " +
                    "garage", ref count);

                // 6. The repair itself, and the history it leaves on that vehicle.
                ClassifiedsMarket.Receive(CarRepair.TotalBill(hireId));
                Assert(CarRepair.TryRepairDrivenCar(),
                    "the hire is put right through the driven-vehicle verb", ref count);
                Assert(CarOwnership.RepairsOf(hireId) == 1 &&
                       CarValuation.RecordedRepairs == 1,
                    "and the rebuild is written against the hire", ref count);
                Assert(CarOwnership.RepairsOf(CarOwnership.StarterCar) == 0,
                    "and not against the starter car", ref count);

                // 7. The fine, through the one verb every stop goes through. Nothing has to be
                // cleared first: the block runs inside an isolated store and nothing above
                // this line has written a police key.
                Assert(CarOwnership.SetConditionOf(hireId, CarValuation.MintCondition),
                    "the hire is straight again before the police block", ref count);
                ClassifiedsMarket.Receive(5000);
                PolicePenalty.Settle(StreetPolice.Outcome.Caught, 1000);
                Assert(CarOwnership.ConditionOf(hireId) < CarValuation.MintCondition,
                    "a night that ends in a catch bends the hire", ref count);
                Assert(CarOwnership.ConditionOf(CarOwnership.StarterCar) ==
                       CarValuation.MintCondition,
                    "and leaves the coupe in the garage alone, which is the same mistake as " +
                    "the damage one and would have been just as invisible", ref count);

                // 8. And back out again: the hire stays out, the tenure does not.
                Assert(CarOwnership.TryDrive(CarOwnership.StarterCar) &&
                       CarOwnership.DrivingStarterCar &&
                       CarOwnership.DrivenVehicleId == CarOwnership.StarterCar,
                    "taking the coupe back out returns the tenure to Owned", ref count);
                Assert(CarOwnership.HasHire && CarOwnership.IsHired(hireId),
                    "while the hire is still out: parking a hire is not handing it back, " +
                    "and the fee the rental item will charge has to keep running", ref count);
                Assert(CarOwnership.ConditionOf(hireId) < CarValuation.MintCondition,
                    "and a parked hire still answers about its own state, which is what the " +
                    "bill for handing one back bent will be read off", ref count);
                Assert(CarValuation.RecordedCondition == CarValuation.MintCondition,
                    "even though the player is reading the coupe's condition again", ref count);

                Assert(CarOwnership.EndHire() && !CarOwnership.HasHire &&
                       CarOwnership.DrivenTenure == CarOwnership.Tenure.Owned,
                    "handing it back ends the hire and puts them in their own car", ref count);
                Assert(!CarOwnership.Knows(hireId) && CarOwnership.ConditionOf(hireId) == 0 &&
                       !SimulationStore.Current.HasKey(CarOwnership.HiredConditionKey) &&
                       !SimulationStore.Current.HasKey(CarOwnership.HiredIdKey) &&
                       !SimulationStore.Current.HasKey(CarOwnership.HiredBodyKey) &&
                       !SimulationStore.Current.HasKey(CarOwnership.HiredBodyClassKey) &&
                       !SimulationStore.Current.HasKey(CarOwnership.HiredRepairsKey) &&
                       !SimulationStore.Current.HasKey(CarOwnership.HiredNameKey),
                    "and leaves no key behind: a hire that is back is a vehicle the save has " +
                    "no business remembering the condition of", ref count);
                Assert(!CarOwnership.EndHire(),
                    "handing back a hire that is not out is refused rather than waved through",
                    ref count);

                // What a hand-edited save reads as, the habit ActiveCarId set.
                SimulationStore.Current.SetInt(CarOwnership.TenureKey, 99);
                Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.Owned,
                    "a tenure outside the three recovers forward to Owned", ref count);
                SimulationStore.Current.SetInt(CarOwnership.TenureKey,
                    (int)CarOwnership.Tenure.Hired);
                Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.Owned &&
                       CarOwnership.DrivenVehicleId == CarOwnership.StarterCar,
                    "and so does a save claiming to be in a hired vehicle it does not name: " +
                    "there would be nothing to price", ref count);
            }
        }

        /// <summary>
        /// The third tenure, which is the one with no vehicle in it at all. It exists so that
        /// "on foot" and "in the starter car" are not the same state - without it the taxi
        /// item would have had every read answering about a coupe the player is not in.
        /// </summary>
        private static void NothingAtAll(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(CarOwnership.NoVehicle.IndexOf(CarOwnership.RosterSeparator) >= 0,
                    "the no-vehicle id carries the roster separator, so no car in any save " +
                    "can ever wear it: that is what lets Owns and IsHired answer 'not yours' " +
                    "without a single call site learning a fourth case", ref count);
                Assert(CarOwnership.NoVehicle != CarOwnership.StarterCar,
                    "and it is not empty, because empty already means the starter car",
                    ref count);
                Assert(CarOwnership.NameOf(CarOwnership.NoVehicle) ==
                       CarOwnership.NoVehicleName,
                    "a screen printing the driven vehicle's name gets words rather than the " +
                    "sentinel", ref count);

                CarOwnership.DriveNothing();
                Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.None &&
                       !CarOwnership.HasVehicle &&
                       CarOwnership.DrivenVehicleId == CarOwnership.NoVehicle,
                    "a player on foot is in nothing", ref count);
                Assert(!CarOwnership.DrivingStarterCar && !CarOwnership.DrivingHiredVehicle,
                    "and is neither in the loaner nor in a hire", ref count);

                Assert(CarValuation.CurrentCarValue == 0 &&
                       CarValuation.CurrentCar().BodyValue == 0 &&
                       CarValuation.CurrentCar().FittedPartsValue == 0,
                    "nothing is worth nothing, parts included: a fare priced as the starter " +
                    "coupe would have put " + CarValuation.PrototypeCarValue +
                    " CR of car under a player standing on the pavement", ref count);
                Assert(CarOwnership.DrivenCarBodyClass == CarCatalog.BodyClass.Unknown,
                    "and has no shape for a part to go on", ref count);

                Assert(!CarRepair.IsRepairable(CarOwnership.NoVehicle) &&
                       !CarRepair.NeedsRepair(CarOwnership.NoVehicle) &&
                       !CarRepair.DrivenCarLooksRough,
                    "no shop will quote and no cue fires - the trap here is that an unknown " +
                    "vehicle's condition reads as nought, which is below every threshold, so " +
                    "an unguarded cue would have told a pedestrian their car looks rough",
                    ref count);
                Assert(!CarValuation.SetCondition(500) &&
                       !CarOwnership.SetConditionOf(CarOwnership.NoVehicle, 500) &&
                       !CarOwnership.RecordRepairOf(CarOwnership.NoVehicle),
                    "and nothing can be written against it, so a knock taken on foot marks " +
                    "no car anywhere", ref count);
                Assert(CarOwnership.ConditionOf(CarOwnership.StarterCar) ==
                       CarValuation.MintCondition,
                    "least of all the starter car", ref count);
                Assert(!DripKingsTabletView.BodyworkNotice.Contains(
                           CarOwnership.StarterCarName),
                    "and the bodywork counter does not quote for a car nobody is in",
                    ref count);

                Assert(CarOwnership.TryDrive(CarOwnership.StarterCar) &&
                       CarOwnership.HasVehicle && CarOwnership.DrivingStarterCar &&
                       CarValuation.CurrentCarValue == CarValuation.PrototypeCarValue,
                    "and getting back in the loaner is all it takes to undo: nobody is " +
                    "stranded by walking", ref count);
            }
        }

        /// <summary>
        /// <b>The sweep no screen can show, and the half of this item that matters most.</b> A
        /// hire is a liability, not an asset. It must stay out of the roster, the count, the
        /// fleet value, a sale and a pink slip, and a suite has to hold that rather than a
        /// comment claim it - every one of those five is a route by which a vehicle nobody owns
        /// could have been turned into credits.
        /// </summary>
        private static void AHireIsNotProperty(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                const string hireId = "hire-coupe";

                Assert(CarOwnership.TryHire(hireId, 900, CarCatalog.BodyClass.Coupe,
                           CarValuation.MintCondition),
                    "a vehicle is out on hire", ref count);
                Assert(CarOwnership.ValueOf(hireId) > 0,
                    "and it is worth something, so every assertion below is about a vehicle " +
                    "with a price rather than about nothing", ref count);

                Assert(CarOwnership.Count == 0 && !CarOwnership.OwnsAnyCar &&
                       CarOwnership.FleetValue == 0,
                    "the player owns nothing and their fleet is worth nothing: a hire that " +
                    "reached FleetValue would be an asset nobody paid for", ref count);
                Assert(CarOwnership.IdAt(0) == CarOwnership.StarterCar &&
                       !SimulationStore.Current.HasKey(CarOwnership.RosterKey),
                    "it is not on the roster, and the roster key is not even written",
                    ref count);
                Assert(!CarOwnership.CanSell(hireId) && !CarOwnership.TrySell(hireId),
                    "no dealer will take it: selling a hired car is selling something that " +
                    "is not yours", ref count);
                Assert(!PinkSlip.CanStakeCar(hireId),
                    "and nobody can put it on the line", ref count);

                int index = CarCatalog.CheapestIndex;
                string ownedId = CarCatalog.Get(index).Id;
                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(index));
                Assert(CarOwnership.TryBuy(index) && CarOwnership.Count == 1,
                    "a car is bought while the hire is still out", ref count);
                Assert(CarOwnership.ActiveCarId == ownedId &&
                       CarOwnership.DrivenVehicleId == hireId,
                    "the owned slot names the car they paid for and the driven read names " +
                    "the hire they are sitting in: the two answers this item exists to keep " +
                    "apart, diverging in one save", ref count);
                Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.Hired,
                    "and buying a car did not yank them out of the hire mid-journey",
                    ref count);
                Assert(CarOwnership.FleetValue == CarOwnership.ValueOf(ownedId),
                    "the fleet is worth the one car they own and not a credit more, with a " +
                    "900-credit hire parked beside it", ref count);

                int universal = UniversalPart();
                if (universal >= 0)
                {
                    ClassifiedsMarket.Receive(ClassifiedsMarket.PartPrice(universal) +
                                              ClassifiedsMarket.LaborPrice(universal));
                    int bareOwned = CarOwnership.ValueOf(ownedId);
                    int bareHire = CarOwnership.ValueOf(hireId);
                    Assert(ClassifiedsMarket.BuyPart(universal) &&
                           ClassifiedsMarket.PayToInstall(universal),
                        "a part that fits anything is bolted on while they are in the hire",
                        ref count);

                    int fitted = CarValuation.PartResalePrice(universal, true);
                    Assert(fitted > 0, "and is worth something second-hand", ref count);
                    Assert(CarOwnership.ValueOf(hireId) == bareHire + fitted,
                        "it is on the hire, because the hire is what they are driving",
                        ref count);
                    Assert(CarOwnership.ValueOf(ownedId) == bareOwned,
                        "and not on the car in the garage. <b>This is the money printer this " +
                        "item had to close.</b> Describe used to credit the parts to " +
                        "ActiveCarId, so a part bolted to a hire would have been priced into " +
                        "a car sitting in the garage - and paid for by a sale that handed " +
                        "over neither the parts nor the vehicle carrying them", ref count);

                    int before = ClassifiedsMarket.Credits;
                    int offer = CarOwnership.SellBackPriceOf(ownedId);
                    Assert(CarOwnership.TrySell(ownedId) &&
                           ClassifiedsMarket.Credits == before + offer,
                        "the owned car is sold for what it is worth without the parts",
                        ref count);
                    Assert(ClassifiedsMarket.InstalledPart(universal),
                        "and the part stays fitted, because nobody was paid for it: a sale " +
                        "releases parts only when it was paid for them, and handing a hire " +
                        "back releases nothing at all, which is what stops either direction " +
                        "from quietly destroying a part the player bought", ref count);
                }

                // The refusals, every one of which writes nothing.
                Assert(!CarOwnership.TryHire("second-hire", 500, CarCatalog.BodyClass.Coupe,
                           CarValuation.MintCondition) &&
                       CarOwnership.HiredVehicleId == hireId,
                    "a second hire is refused while one is out: silently replacing it would " +
                    "lose a vehicle somebody still has to bring back, along with its damage",
                    ref count);
                Assert(!CarOwnership.TryHire(CarOwnership.StarterCar, 500,
                           CarCatalog.BodyClass.Coupe, CarValuation.MintCondition),
                    "and so is a hire with no id", ref count);

                Assert(CarOwnership.EndHire(), "the hire goes back", ref count);
                Assert(!CarOwnership.TryHire("a,b", 500, CarCatalog.BodyClass.Coupe,
                           CarValuation.MintCondition) &&
                       !CarOwnership.TryHire(CarOwnership.NoVehicle, 500,
                           CarCatalog.BodyClass.Coupe, CarValuation.MintCondition),
                    "an id carrying the roster separator is refused, which is also what " +
                    "keeps the no-vehicle sentinel out of the save", ref count);
                Assert(!CarOwnership.TryHire("bad", -1, CarCatalog.BodyClass.Coupe,
                           CarValuation.MintCondition) &&
                       !CarOwnership.TryHire("bad", 500, CarCatalog.BodyClass.Coupe, -1) &&
                       !CarOwnership.TryHire("bad", 500, CarCatalog.BodyClass.Coupe,
                           CarValuation.Permille + 1) &&
                       !CarOwnership.TryHire("bad", 500, (CarCatalog.BodyClass)99,
                           CarValuation.MintCondition),
                    "and so are a body value below nought, a condition outside nought to " +
                    "mint, and a shape that is not one", ref count);
                Assert(!CarOwnership.HasHire &&
                       !SimulationStore.Current.HasKey(CarOwnership.HiredIdKey),
                    "none of which wrote anything", ref count);

                int ownedIndex = CarCatalog.CheapestIndex;
                string boughtId = CarCatalog.Get(ownedIndex).Id;
                if (!CarOwnership.Owns(boughtId))
                {
                    ClassifiedsMarket.Receive(CarCatalog.AskingPrice(ownedIndex));
                    Assert(CarOwnership.TryBuy(ownedIndex), "a car is owned again", ref count);
                }
                Assert(!CarOwnership.TryHire(boughtId, 500, CarCatalog.BodyClass.Coupe,
                           CarValuation.MintCondition),
                    "a car the player owns cannot also be hired: one vehicle counted once as " +
                    "property and once as a liability is the double count this block is for",
                    ref count);

                CarOwnership.Forget();
                Assert(CarOwnership.DrivenTenure == CarOwnership.Tenure.Owned &&
                       !CarOwnership.HasHire &&
                       !SimulationStore.Current.HasKey(CarOwnership.TenureKey),
                    "forgetting the fleet forgets the hire and the tenure with it, so a run " +
                    "cannot start in a vehicle the run before it took out", ref count);
            }
        }

        /// <summary>
        /// A listing that goes on any body, or -1. The fitted-parts assertions need one that
        /// cannot be refused for fitment, since the point there is where the value lands and
        /// not whether the part suits the shape.
        /// </summary>
        private static int UniversalPart()
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (ClassifiedsMarket.FitmentOf(i) == ClassifiedsMarket.PartFitment.Anything)
                    return i;
            return -1;
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
