#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the wrong-part item: which parts go on which cars, the order the paper lists
    /// them in, the purchase that is deliberately still allowed to be a mistake, and the
    /// resale that makes it recoverable.
    ///
    /// <para><b>Two properties carry most of the weight, and both are about money.</b> A part
    /// must never sell back for as much as it can be bought for, in any discount state, or the
    /// resale counter is a money printer that needs no car and no mistake. And the listings
    /// must never be filtered down to what fits, or the mistake this item exists to allow
    /// cannot be made at all - which would leave every other assertion here passing against a
    /// game that had quietly lost the feature.</para>
    ///
    /// <para>Runs entirely inside <see cref="SimulationStore.Isolate()"/>, like the cue and
    /// selling suites, so it buys cars and parts and sells them back without the player's save
    /// ever being in its blast radius. Two assertions at the end check the owner's balance is
    /// exactly where it was.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PartFitmentSmokeTests
    {
        [MenuItem("Drip Kings/MVP/Run Part Fitment Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);

            int assertions = 0;
            try
            {
                CheckTheMapping(ref assertions);
                CheckTheCatalogues(ref assertions);
                CheckThePrices(ref assertions);
                CheckTheOrdering(ref assertions);
                CheckTheMistake(ref assertions);
                CheckTheResale(ref assertions);
                CheckTheLoop(ref assertions);
                CheckTheCues(ref assertions);

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance is exactly where it was: this suite buys and " +
                    "sells inside a store of its own", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_FITMENT_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_FITMENT_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the mapping

        /// <summary>
        /// The one function that decides whether a part goes on a car, swept over every pair
        /// of values the two enums can hold rather than sampled at the three the catalogue
        /// happens to use. A member added to either side later is covered by this the day it
        /// is added, which is the only way a mapping like this stays honest.
        /// </summary>
        private static void CheckTheMapping(ref int assertions)
        {
            Assert((int)ClassifiedsMarket.PartFitment.Unknown == 0 &&
                   (int)CarCatalog.BodyClass.Unknown == 0,
                "both sides put Unknown at nought, which is where a defaulted value lands",
                ref assertions);

            foreach (CarCatalog.BodyClass body in
                     Enum.GetValues(typeof(CarCatalog.BodyClass)))
            {
                Assert(PartFitting.Fits(ClassifiedsMarket.PartFitment.Anything, body),
                    "a universal part goes on " + body + ", including a body nobody stated",
                    ref assertions);
                Assert(!PartFitting.Fits(ClassifiedsMarket.PartFitment.Unknown, body),
                    "an unknown fitment goes on nothing, not even " + body + "; that is the " +
                    "value an index which is not a listing lands on", ref assertions);
                Assert(Enum.IsDefined(typeof(CarCatalog.BodyClass), body),
                    body + " is a defined body, so a save holding it reads back as itself",
                    ref assertions);
            }

            // Every fitment above Unknown must go on something. A member added to the enum and
            // forgotten in the mapping fits nothing at all, which is the safe direction to
            // fail in but a silent one, so it is made loud here.
            foreach (ClassifiedsMarket.PartFitment fitment in
                     Enum.GetValues(typeof(ClassifiedsMarket.PartFitment)))
            {
                if (fitment == ClassifiedsMarket.PartFitment.Unknown) continue;

                int bodiesTaking = 0;
                foreach (CarCatalog.BodyClass body in
                         Enum.GetValues(typeof(CarCatalog.BodyClass)))
                    if (PartFitting.Fits(fitment, body)) bodiesTaking++;
                Assert(bodiesTaking > 0,
                    fitment + " goes on at least one body; a fitment the mapping has no case " +
                    "for fits nothing and no screen says why", ref assertions);

                Assert(!string.IsNullOrEmpty(ClassifiedsMarket.FitmentLabel(
                           FirstListingWith(fitment)) ) || FirstListingWith(fitment) < 0,
                    fitment + " has words for a player wherever the catalogue uses it",
                    ref assertions);

                // A specific fitment that took every body would be Anything under another
                // name, and nothing would ever read as wrong.
                if (fitment != ClassifiedsMarket.PartFitment.Anything)
                    Assert(bodiesTaking < CountOf(typeof(CarCatalog.BodyClass)),
                        fitment + " does not take every body, or it is Anything spelled " +
                        "differently", ref assertions);
            }

            Assert(!PartFitting.Fits(ClassifiedsMarket.PartFitment.Coupe,
                       CarCatalog.BodyClass.Sedan) &&
                   !PartFitting.Fits(ClassifiedsMarket.PartFitment.Sedan,
                       CarCatalog.BodyClass.Coupe),
                "the two specific fitments do not cross over, which is the whole mistake the " +
                "item is about", ref assertions);
            Assert(PartFitting.Fits(ClassifiedsMarket.PartFitment.Coupe,
                       CarCatalog.BodyClass.Coupe) &&
                   PartFitting.Fits(ClassifiedsMarket.PartFitment.Sedan,
                       CarCatalog.BodyClass.Sedan),
                "and each goes on its own body", ref assertions);
            Assert(!PartFitting.Fits(ClassifiedsMarket.PartFitment.Coupe,
                       CarCatalog.BodyClass.Unknown),
                "a car whose body nobody stated takes nothing specific, rather than being " +
                "guessed in the player's favour", ref assertions);
        }

        // ---------------------------------------------------------------- the catalogues

        /// <summary>
        /// What the two catalogues say about each other: that every car states a body, every
        /// part states a fitment, and that between them a wrong purchase is actually reachable
        /// and a new player's first purchase is not forced to be one.
        /// </summary>
        private static void CheckTheCatalogues(ref int assertions)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
            {
                CarCatalog.Listing listing = CarCatalog.Get(i);
                Assert(listing.Body != CarCatalog.BodyClass.Unknown,
                    "car " + i + " states a body; a listing that said nothing would take " +
                    "nothing but universal parts", ref assertions);
                Assert(CarCatalog.BodyClassOf(i) == listing.Body,
                    "car " + i + " reports one body through both reads", ref assertions);
                Assert(!string.IsNullOrEmpty(CarCatalog.BodyLabel(listing.Body)),
                    "car " + i + " has words for its body, which is what a player matches a " +
                    "part against", ref assertions);
            }

            Assert(CarCatalog.BodyClassOf(-1) == CarCatalog.BodyClass.Unknown &&
                   CarCatalog.BodyClassOf(CarCatalog.Count) == CarCatalog.BodyClass.Unknown,
                "a position that is not a listing has no body", ref assertions);
            Assert(CarCatalog.BodyLabel(CarCatalog.BodyClass.Unknown) == string.Empty,
                "and reads as nothing rather than as a shape", ref assertions);

            Assert(CarOwnership.StarterCarBody != CarCatalog.BodyClass.Unknown,
                "the starter car has a body, or a new player can fit nothing but universal " +
                "parts and never learns why", ref assertions);

            // What a brand-new player can and cannot get wrong. Both halves matter: something
            // must fit the loaner, or the parts catalogue is unusable before a car is bought,
            // and the loaner is a coupe on purpose so the first purchase on a 150-credit
            // balance cannot be the mistake.
            int fitsStarter = 0;
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (PartFitting.FitsCar(i, CarOwnership.StarterCar)) fitsStarter++;
            Assert(fitsStarter > 0,
                "at least one listing goes on the starter car", ref assertions);
            Assert(fitsStarter < ClassifiedsMarket.PartCount,
                "and at least one does not, or the wrong purchase is unreachable until a " +
                "player buys a second kind of car", ref assertions);

            // A body no car in the paper has would make a listing for it dead stock.
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
            {
                ClassifiedsMarket.PartFitment fitment = ClassifiedsMarket.FitmentOf(i);
                if (fitment == ClassifiedsMarket.PartFitment.Anything) continue;

                bool someCarTakesIt = PartFitting.Fits(fitment, CarOwnership.StarterCarBody);
                for (int c = 0; c < CarCatalog.Count && !someCarTakesIt; c++)
                    if (PartFitting.Fits(fitment, CarCatalog.Get(c).Body)) someCarTakesIt = true;
                Assert(someCarTakesIt,
                    "listing " + i + " goes on some car a player can actually be in; a part " +
                    "for a body that does not exist is a purchase that is always wrong",
                    ref assertions);
            }
        }

        // -------------------------------------------------------------------- the prices

        /// <summary>
        /// The money-printer sweep, and the reason this suite exists at all. Every listing,
        /// against both discount states and both fitted states: a resale must come in under
        /// the cheapest the game will sell that part for, so buying and selling cannot be a
        /// loop that earns.
        /// </summary>
        private static void CheckThePrices(ref int assertions)
        {
            using (SimulationStore.Isolate())
            {
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int wholesale = ClassifiedsMarket.WholesalePartPrice(i);
                    int retail = ClassifiedsMarket.RetailPartPrice(i);
                    int loose = CarValuation.PartResalePrice(i, false);
                    int fitted = CarValuation.PartResalePrice(i, true);

                    Assert(wholesale > 0 && wholesale <= retail,
                        "listing " + i + " has a wholesale price at or under retail",
                        ref assertions);
                    Assert(loose < wholesale,
                        "listing " + i + " sells back for less than the cheapest the game " +
                        "will ever sell it for: " + loose + " against " + wholesale,
                        ref assertions);
                    Assert(loose < retail,
                        "listing " + i + " sells back for less than retail too", ref assertions);
                    Assert(fitted <= loose,
                        "listing " + i + " fetches no more once it has been driven on",
                        ref assertions);
                    Assert(fitted > 0,
                        "listing " + i + " is still worth something second-hand; a resale of " +
                        "nought is not a recovery", ref assertions);
                }

                Assert(ClassifiedsMarket.PartSellBackPrice(0) == 0,
                    "a part nobody owns fetches nothing, so a screen can ask before there is " +
                    "anything to ask about", ref assertions);
                Assert(ClassifiedsMarket.PartSellBackPrice(-1) == 0 &&
                       ClassifiedsMarket.PartSellBackPrice(ClassifiedsMarket.PartCount) == 0,
                    "and an index that is not a listing fetches nothing", ref assertions);
            }
        }

        // ------------------------------------------------------------------ the ordering

        /// <summary>
        /// The listing order, held as a property rather than checked against one expected
        /// array: every index present exactly once, the fitting ones first, catalogue order
        /// inside each group. The first of those is the item's own wording - weighted toward
        /// what fits, not filtered to it - and a filter would fail it by shortening the list.
        /// </summary>
        private static void CheckTheOrdering(ref int assertions)
        {
            using (SimulationStore.Isolate())
            {
                CheckOneOrder(CarOwnership.StarterCar, "the starter car", ref assertions);

                int sedan = ListingWithBody(CarCatalog.BodyClass.Sedan);
                int coupe = ListingWithBody(CarCatalog.BodyClass.Coupe);
                Assert(sedan >= 0 && coupe >= 0,
                    "the paper carries a car of each body, or the ordering cannot be exercised " +
                    "from inside the game", ref assertions);

                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(sedan) +
                                          CarCatalog.AskingPrice(coupe));
                Assert(CarOwnership.TryBuy(sedan) && CarOwnership.TryBuy(coupe),
                    "both cars bought", ref assertions);

                string sedanId = CarCatalog.Get(sedan).Id;
                string coupeId = CarCatalog.Get(coupe).Id;
                CheckOneOrder(sedanId, "a sedan", ref assertions);
                CheckOneOrder(coupeId, "a coupe", ref assertions);

                // The orders differ, which is the whole visible effect of the weighting. Two
                // bodies that produced the same list would mean the lean was never applied.
                int[] forSedan = PartFitting.OrderFor(sedanId);
                int[] forCoupe = PartFitting.OrderFor(coupeId);
                bool differs = false;
                for (int i = 0; i < forSedan.Length; i++)
                    if (forSedan[i] != forCoupe[i]) differs = true;
                Assert(differs,
                    "two cars of different bodies are shown different orders; one order for " +
                    "every car is a lean that was never applied", ref assertions);

                Assert(CarOwnership.TryDrive(sedanId),
                    "the sedan is the car being driven", ref assertions);
                int[] driven = PartFitting.OrderForDrivenCar();
                for (int i = 0; i < driven.Length; i++)
                    Assert(driven[i] == forSedan[i],
                        "the driven-car order is the order for the car being driven, row " + i,
                        ref assertions);
            }
        }

        /// <summary>Every property one listing order has to have, for one car.</summary>
        private static void CheckOneOrder(string carId, string what, ref int assertions)
        {
            int[] order = PartFitting.OrderFor(carId);
            Assert(order.Length == ClassifiedsMarket.PartCount,
                what + " is shown every listing: " + order.Length + " rows against " +
                ClassifiedsMarket.PartCount + " listings. A short list is a filtered list, " +
                "which is the one thing this item rules out", ref assertions);

            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
            {
                int seen = 0;
                for (int j = 0; j < order.Length; j++)
                    if (order[j] == i) seen++;
                Assert(seen == 1,
                    what + " is shown listing " + i + " exactly once, not " + seen,
                    ref assertions);
            }

            bool misfitSeen = false;
            for (int j = 0; j < order.Length; j++)
            {
                bool fits = PartFitting.FitsCar(order[j], carId);
                if (!fits) misfitSeen = true;
                else
                    Assert(!misfitSeen,
                        what + " has nothing that fits below something that does not, at row " +
                        j, ref assertions);
            }

            int lastFitting = -1;
            int lastMisfit = -1;
            for (int j = 0; j < order.Length; j++)
            {
                if (PartFitting.FitsCar(order[j], carId))
                {
                    Assert(order[j] > lastFitting,
                        what + " keeps catalogue order among the parts that fit", ref assertions);
                    lastFitting = order[j];
                }
                else
                {
                    Assert(order[j] > lastMisfit,
                        what + " keeps catalogue order among the parts that do not",
                        ref assertions);
                    lastMisfit = order[j];
                }
            }
        }

        // -------------------------------------------------------------------- the mistake

        /// <summary>
        /// The purchase that is allowed to be wrong, the fitting that is not, and the fact
        /// that neither is written down anywhere: a part is wrong for the car the player is in
        /// and becomes right again when they change cars.
        /// </summary>
        private static void CheckTheMistake(ref int assertions)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                int sedan = ListingWithBody(CarCatalog.BodyClass.Sedan);
                string sedanId = CarCatalog.Get(sedan).Id;
                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(sedan) + 500);
                Assert(CarOwnership.TryBuy(sedan) && CarOwnership.ActiveCarId == sedanId,
                    "a first purchase takes the wheel, so the sedan is the car in play",
                    ref assertions);

                // The body is written down at purchase, like the body value, so the paper
                // cannot re-class a car somebody already owns and make their parts right or
                // wrong behind them.
                Assert(store.HasKey(CarOwnership.BodyClassKeyPrefix + sedanId),
                    "the car's body is in the save, not looked up in the catalogue each time",
                    ref assertions);
                Assert(CarOwnership.BodyClassOf(sedanId) == CarCatalog.BodyClass.Sedan &&
                       CarOwnership.DrivenCarBodyClass == CarCatalog.BodyClass.Sedan,
                    "and reads back as what was bought", ref assertions);
                Assert(CarOwnership.BodyClassOf("no-such-car") ==
                       CarCatalog.BodyClass.Unknown,
                    "a car the player does not own has no body, so nothing specific fits it",
                    ref assertions);

                int wrong = PartNotFitting(CarCatalog.BodyClass.Sedan);
                Assert(wrong >= 0, "there is a listing a sedan cannot take", ref assertions);
                Assert(!PartFitting.FitsDrivenCar(wrong),
                    "and the fitting check says so", ref assertions);
                Assert(PartFitting.LabelForDrivenCar(wrong) == PartFitting.MisfitLabel,
                    "the row says so before any money moves, which is the only warning the " +
                    "player gets", ref assertions);

                int before = ClassifiedsMarket.Credits;
                int price = ClassifiedsMarket.PartPrice(wrong);
                Assert(ClassifiedsMarket.BuyPart(wrong),
                    "the wrong part can still be bought; a purchase that was refused would " +
                    "make the mistake impossible and the resale counter pointless",
                    ref assertions);
                Assert(ClassifiedsMarket.Credits == before - price &&
                       ClassifiedsMarket.OwnsPart(wrong),
                    "and it costs full price and is owned", ref assertions);

                int afterBuying = ClassifiedsMarket.Credits;
                Assert(!ClassifiedsMarket.PayToInstall(wrong),
                    "fitting it is refused, which is where fitment stops being a label",
                    ref assertions);
                Assert(ClassifiedsMarket.Credits == afterBuying &&
                       !ClassifiedsMarket.InstalledPart(wrong),
                    "and the refusal charges no labour and writes nothing", ref assertions);
                Assert(ClassifiedsMarket.OwnsPart(wrong),
                    "the part is still theirs; a refusal to fit is not a confiscation",
                    ref assertions);

                Assert(PartFitting.HasWrongPart && PartFitting.WrongPartCount == 1 &&
                       PartFitting.FirstWrongPart == wrong,
                    "the save reports exactly one wrong part, and which one", ref assertions);
                Assert(CarValuation.FittedPartsValue() == 0,
                    "a part that could not be fitted adds nothing to the car's value",
                    ref assertions);

                // Nothing was written down about being wrong, which is why the mistake is
                // recoverable by changing cars as well as by selling.
                Assert(CarOwnership.TryDrive(CarOwnership.StarterCar),
                    "the player takes the loaner", ref assertions);
                Assert(PartFitting.FitsDrivenCar(wrong) && !PartFitting.HasWrongPart,
                    "the same part is right for this car; wrongness is a comparison, not a " +
                    "flag somebody set", ref assertions);
                Assert(ClassifiedsMarket.PayToInstall(wrong) &&
                       ClassifiedsMarket.InstalledPart(wrong),
                    "and it fits now, for the same labour charge as any other part",
                    ref assertions);

                Assert(CarOwnership.TryDrive(sedanId),
                    "back into the sedan", ref assertions);
                Assert(ClassifiedsMarket.InstalledPart(wrong) && PartFitting.HasWrongPart,
                    "a fitted part stranded by a change of car stays fitted and reads as " +
                    "wrong; taking it off would be a charge the player never asked for",
                    ref assertions);
                Assert(CarValuation.FittedPartsValue() > 0,
                    "and stays counted, because it is still bolted to something", ref assertions);
            }
        }

        // --------------------------------------------------------------------- the resale

        /// <summary>
        /// Selling one part back: what it pays, what it clears, and what it does to the car it
        /// came off.
        /// </summary>
        private static void CheckTheResale(ref int assertions)
        {
            using (SimulationStore.Isolate())
            {
                int part = PartFittingBody(CarOwnership.StarterCarBody);
                Assert(part >= 0, "something fits the loaner", ref assertions);

                ClassifiedsMarket.Receive(1000);
                Assert(!ClassifiedsMarket.SellPart(part),
                    "a part nobody owns cannot be sold", ref assertions);
                Assert(!ClassifiedsMarket.SellPart(-1) &&
                       !ClassifiedsMarket.SellPart(ClassifiedsMarket.PartCount),
                    "nor can an index that is not a listing", ref assertions);

                int paid = ClassifiedsMarket.PartPrice(part);
                Assert(ClassifiedsMarket.BuyPart(part), "a part is bought", ref assertions);
                int held = ClassifiedsMarket.Credits;
                int loose = ClassifiedsMarket.PartSellBackPrice(part);
                Assert(loose == CarValuation.PartResalePrice(part, false),
                    "an unfitted part is quoted at the unfitted rate", ref assertions);
                Assert(loose < paid,
                    "and at less than it was bought for: " + loose + " back against " + paid +
                    " out", ref assertions);

                Assert(ClassifiedsMarket.SellPart(part), "it sells", ref assertions);
                Assert(ClassifiedsMarket.Credits == held + loose,
                    "the balance rises by exactly the quoted offer", ref assertions);
                Assert(!ClassifiedsMarket.OwnsPart(part) &&
                       !ClassifiedsMarket.InstalledPart(part),
                    "ownership goes with it, exactly as it does when a car takes its parts " +
                    "away; a part still owned could be sold again", ref assertions);
                Assert(!ClassifiedsMarket.SellPart(part),
                    "and it cannot be sold twice", ref assertions);

                // A fitted part comes off the car, which is the case a screen would otherwise
                // discover by noticing the car is worth less.
                Assert(ClassifiedsMarket.BuyPart(part) && ClassifiedsMarket.PayToInstall(part),
                    "the part is bought again and fitted", ref assertions);
                int fittedOffer = ClassifiedsMarket.PartSellBackPrice(part);
                Assert(fittedOffer == CarValuation.PartResalePrice(part, true) &&
                       fittedOffer <= loose,
                    "a fitted part is quoted at the fitted rate, which is never the better one",
                    ref assertions);

                int carBefore = CarValuation.CurrentCarValue;
                int heldBefore = ClassifiedsMarket.Credits;
                Assert(ClassifiedsMarket.SellPart(part), "the fitted part sells", ref assertions);
                Assert(ClassifiedsMarket.Credits == heldBefore + fittedOffer,
                    "paid at the fitted rate", ref assertions);
                Assert(CarValuation.CurrentCarValue == carBefore - fittedOffer,
                    "and the car it came off is worth exactly that much less, because the " +
                    "valuation reads the same flag the sale cleared", ref assertions);
                Assert(!ClassifiedsMarket.OwnsPart(part) &&
                       !ClassifiedsMarket.InstalledPart(part) &&
                       CarValuation.FittedPartsValue() == 0,
                    "nothing of it is left in the save", ref assertions);
            }
        }

        // ----------------------------------------------------------------------- the loop

        /// <summary>
        /// The printer check run as a loop rather than reasoned about once: buy a part, sell
        /// it back, repeat, until the balance will not fund another purchase. Every round has
        /// to leave the player with strictly less than they started with, in both discount
        /// states, or the resale counter is an income.
        /// </summary>
        private static void CheckTheLoop(ref int assertions)
        {
            CheckOneLoop(false, ref assertions);
            CheckOneLoop(true, ref assertions);
        }

        private static void CheckOneLoop(bool ownShop, ref int assertions)
        {
            using (SimulationStore.Isolate())
            {
                ClassifiedsMarket.Receive(ownShop
                    ? ClassifiedsMarket.MechanicShopPrice + 400
                    : 400);
                if (ownShop)
                    Assert(ClassifiedsMarket.BuyMechanicShop() && ClassifiedsMarket.OwnsShop,
                        "the shop is owned, so parts are bought at wholesale", ref assertions);

                int part = PartFittingBody(CarOwnership.StarterCarBody);
                int rounds = 0;
                int previous = ClassifiedsMarket.Credits;

                // Bounded by the balance, and by a round count that cannot be reached unless
                // a round has stopped costing anything.
                while (ClassifiedsMarket.BuyPart(part) && rounds < 500)
                {
                    Assert(ClassifiedsMarket.SellPart(part),
                        "a part bought can always be sold back; the hatch never jams",
                        ref assertions);
                    int now = ClassifiedsMarket.Credits;
                    Assert(now < previous,
                        "round " + rounds + (ownShop ? " at wholesale" : " at retail") +
                        " left the player with " + now + " against " + previous +
                        "; a round that does not cost is a money printer", ref assertions);
                    previous = now;
                    rounds++;
                }

                Assert(rounds > 0,
                    "the loop ran at least once, or it proves nothing", ref assertions);
                Assert(rounds < 500,
                    "and the loop ended because the balance ran out rather than because the " +
                    "counter did", ref assertions);
                Assert(!ClassifiedsMarket.OwnsPart(part),
                    "and nothing is left owned at the end of it", ref assertions);
            }
        }

        // ------------------------------------------------------------------------ the cues

        /// <summary>
        /// What a player holding a wrong part is told. The point is as much what they are
        /// <i>not</i> told: the unfitted-part line sends them to the counter that fits parts,
        /// and sending them there with a part that cannot be fitted is the dead end this
        /// project has now met from three directions.
        /// </summary>
        private static void CheckTheCues(ref int assertions)
        {
            using (SimulationStore.Isolate())
            {
                int sedan = ListingWithBody(CarCatalog.BodyClass.Sedan);
                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(sedan) + 500);
                Assert(CarOwnership.TryBuy(sedan), "a sedan is bought and driven", ref assertions);

                int wrong = PartNotFitting(CarCatalog.BodyClass.Sedan);
                Assert(ClassifiedsMarket.BuyPart(wrong),
                    "and the wrong part with it", ref assertions);
                Assert(ClassifiedsMarket.Credits >= PlayerCues.CheapestListing,
                    "the save is not broke, so the broke and sell-a-car lines are not what is " +
                    "being read here", ref assertions);

                AssertCue("wrong-part", PlayerCues.Place.Hub, ref assertions);
                AssertCue("wrong-part", PlayerCues.Place.Tablet, ref assertions);
                Assert(!PlayerCues.HasUnfittedPart,
                    "a part that cannot be fitted is not an unfitted part; counting it would " +
                    "answer this player with the line that points at the fitting counter",
                    ref assertions);

                Assert(CarOwnership.TryDrive(CarOwnership.StarterCar),
                    "the player takes the loaner, where the part does fit", ref assertions);
                Assert(PlayerCues.HasUnfittedPart,
                    "and now it is simply a part waiting to be fitted", ref assertions);
                AssertCue("unfitted-part", PlayerCues.Place.Hub, ref assertions);

                Assert(ClassifiedsMarket.SellPart(wrong) &&
                       PlayerCues.For(PlayerCues.Place.Hub) == null,
                    "selling it ends both lines, with nothing marked as seen", ref assertions);
            }
        }

        private static void AssertCue(string expected, PlayerCues.Place place, ref int total)
        {
            PlayerCues.Cue cue = PlayerCues.For(place);
            Assert(cue != null && cue.Id == expected,
                place + " shows '" + expected + "', not '" + (cue == null ? "nothing" : cue.Id) +
                "'", ref total);
        }

        /// <summary>A car in the paper with that body, or -1.</summary>
        private static int ListingWithBody(CarCatalog.BodyClass body)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
                if (CarCatalog.Get(i).Body == body) return i;
            return -1;
        }

        /// <summary>A listing that will not go on that body, or -1.</summary>
        private static int PartNotFitting(CarCatalog.BodyClass body)
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (!PartFitting.Fits(ClassifiedsMarket.FitmentOf(i), body)) return i;
            return -1;
        }

        /// <summary>A listing that will go on that body, or -1.</summary>
        private static int PartFittingBody(CarCatalog.BodyClass body)
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (PartFitting.Fits(ClassifiedsMarket.FitmentOf(i), body)) return i;
            return -1;
        }

        private static int FirstListingWith(ClassifiedsMarket.PartFitment fitment)
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (ClassifiedsMarket.FitmentOf(i) == fitment) return i;
            return -1;
        }

        private static int CountOf(Type enumType) => Enum.GetValues(enumType).Length;

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
