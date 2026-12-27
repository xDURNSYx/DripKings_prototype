#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the cars the paper carries: what is listed, what each one is asking, and the
    /// two properties that have to hold before the next item lets anybody pay.
    ///
    /// <para><b>The first is that a listing cannot be bought from here and sold to a dealer
    /// at a profit.</b> The paper and <see cref="CarValuation"/> are two prices for one car,
    /// and if the asking price can fall below the dealer's offer the paper is a money
    /// printer. The asking price is derived rather than declared so that cannot be written,
    /// and this suite sweeps the property across values and conditions no listing uses yet,
    /// because the listings the later items add are the ones nobody will think to check.</para>
    ///
    /// <para><b>The second is that a listing has an identity the index is not.</b> Part
    /// ownership is saved under the catalogue index, so a part inserted or reordered
    /// rewrites what existing players own; cars become property next, which is the same
    /// exposure with a price on it. The assertions here are what stop an id turning back
    /// into a number: non-empty, unique, and not something anybody could mistake for a
    /// position.</para>
    ///
    /// Nothing in this item writes a key, and the last block proves that rather than
    /// assuming it: every price is asked for inside and outside an isolated store and with
    /// the shop owned and not, and the answers have to agree.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarCatalogSmokeTests
    {
        /// <summary>How far the no-profit sweep runs. Well past any car this game lists.</summary>
        private const int SweepCeiling = 4000;

        [MenuItem("Drip Kings/MVP/Run Car Listing Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                Figures(ref assertions);
                Identity(ref assertions);
                Lookup(ref assertions);
                Pricing(ref assertions);
                NoProfitOnResale(ref assertions);
                NoProfitAcrossTheRange(ref assertions);
                TheOpening(ref assertions);
                ConditionWords(ref assertions);
                FitsTheScreen(ref assertions);
                SectionRouting(ref assertions);
                ReadsNothing(ref assertions);

                Debug.Log("DRIP_KINGS_CARS_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_CARS_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>The constants, checked as relationships rather than as numbers.</summary>
        private static void Figures(ref int count)
        {
            Assert(CarCatalog.Count > 0,
                "the paper is carrying cars at all, which is the whole of this item", ref count);
            Assert(CarCatalog.MinAskingPermille == CarValuation.Permille,
                "the least a seller may ask is exactly what the car is worth: any less and " +
                "the dealer's offer could sit above the asking price", ref count);
            Assert(CarCatalog.ShowroomCondition > CarCatalog.CleanCondition &&
                   CarCatalog.CleanCondition > CarCatalog.UsedCondition &&
                   CarCatalog.UsedCondition > CarCatalog.RoughCondition,
                "the condition bands descend, or two of them name the same car", ref count);
            Assert(CarCatalog.ShowroomCondition <= CarValuation.MintCondition,
                "showroom is reachable: a band above mint would never be read", ref count);
            Assert(CarCatalog.RoughCondition >= CarValuation.ConditionFloor,
                "the lowest band a listing can show sits at or above the valuation's floor, " +
                "so the words and the price agree about how bad a car is allowed to be",
                ref count);
        }

        /// <summary>
        /// What makes a listing the same listing tomorrow. This is the block that exists
        /// because part ownership was keyed off a position.
        /// </summary>
        private static void Identity(ref int count)
        {
            var seenIds = new HashSet<string>();
            var seenNames = new HashSet<string>();
            for (int i = 0; i < CarCatalog.Count; i++)
            {
                CarCatalog.Listing listing = CarCatalog.Get(i);

                Assert(!string.IsNullOrEmpty(listing.Id),
                    "listing " + i + " has an id: a car with none can only be saved by its " +
                    "position, which is the bug this field exists to prevent", ref count);
                Assert(seenIds.Add(listing.Id),
                    "listing " + i + " has an id of its own: two cars sharing one id are one " +
                    "car as far as any save is concerned", ref count);

                int ignored;
                Assert(!int.TryParse(listing.Id, out ignored),
                    "id '" + listing.Id + "' is not a number, so no later code can read it as " +
                    "an index and no save can blur the two", ref count);
                Assert(listing.Id == listing.Id.ToLowerInvariant() &&
                       listing.Id.IndexOf(' ') < 0,
                    "id '" + listing.Id + "' is lower case and unspaced: an id typed two ways " +
                    "is two ids, and a save cannot tell which one it holds", ref count);
                Assert(listing.Id.IndexOf('-') > 0,
                    "id '" + listing.Id + "' reads as an id rather than as a word that might " +
                    "be anything", ref count);

                Assert(!string.IsNullOrEmpty(listing.Name) && seenNames.Add(listing.Name),
                    "listing " + i + " has a name, and its own: a paper listing two cars by " +
                    "one name is a paper a player cannot shop from", ref count);
                Assert(!string.IsNullOrEmpty(listing.Description),
                    "listing " + i + " carries the seller's line", ref count);

                Assert(listing.BodyValue > 0,
                    "listing " + i + " is worth something before wear", ref count);
                Assert(listing.Condition >= 0 && listing.Condition <= CarValuation.Permille,
                    "listing " + i + " declares a condition that can exist", ref count);
                Assert(listing.AskingPermille >= CarCatalog.MinAskingPermille,
                    "listing " + i + " is not asking less than the car is worth", ref count);
            }
        }

        /// <summary>The one bridge from an id back to a position, and what it does with rubbish.</summary>
        private static void Lookup(ref int count)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
            {
                string id = CarCatalog.Get(i).Id;
                Assert(CarCatalog.IndexOf(id) == i,
                    "id '" + id + "' round-trips to its own position, which is the only " +
                    "promise an id has to keep", ref count);
            }

            Assert(CarCatalog.IndexOf("no-such-car") == -1,
                "an id that is not listed answers -1 rather than a position that happens to " +
                "hold somebody else's car", ref count);
            Assert(CarCatalog.IndexOf(string.Empty) == -1, "an empty id is not a car", ref count);
            Assert(CarCatalog.IndexOf(null) == -1,
                "a null id answers -1 rather than throwing on the way into a screen", ref count);

            Assert(!CarCatalog.IsValid(-1) && !CarCatalog.IsValid(CarCatalog.Count),
                "the ends of the catalogue are where they are said to be", ref count);
            Assert(string.IsNullOrEmpty(CarCatalog.Get(-1).Id) &&
                   string.IsNullOrEmpty(CarCatalog.Get(CarCatalog.Count).Id),
                "a position that is not a listing answers with nothing rather than throwing, " +
                "the same way the part catalogue does", ref count);
            Assert(CarCatalog.AskingPrice(-1) == 0 && CarCatalog.AskingPrice(9999) == 0,
                "nothing that is not a car has a price", ref count);
            Assert(CarCatalog.Value(-1) == 0, "nor a value", ref count);
        }

        /// <summary>The asking price as arithmetic over the valuation, not as a column.</summary>
        private static void Pricing(ref int count)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
            {
                CarCatalog.Listing listing = CarCatalog.Get(i);
                int value = CarCatalog.Value(i);
                int asking = CarCatalog.AskingPrice(i);

                Assert(value > 0, "listing " + i + " is worth something", ref count);
                Assert(value == CarValuation.Value(CarCatalog.CarFor(i)),
                    "listing " + i + " is valued by the one valuation every system shares, " +
                    "rather than by a second opinion kept in the catalogue", ref count);
                Assert(asking >= value,
                    "listing " + i + " is not on sale below what it is worth", ref count);

                long expected = (long)value * listing.AskingPermille / CarValuation.Permille;
                Assert(asking == (int)Math.Max(expected, value),
                    "listing " + i + "'s price is the markup worked out and rounded down, so " +
                    "a price can never round up into credits the seller did not ask for",
                    ref count);

                Assert(CarCatalog.CarFor(i).FittedPartsValue == 0,
                    "a car on the forecourt carries no fitted parts: parts are bought and " +
                    "fitted afterwards, and a listing that claimed some would be charging " +
                    "for them twice", ref count);
                Assert(CarCatalog.CarFor(i).Condition ==
                       CarValuation.ClampCondition(listing.Condition),
                    "listing " + i + " is priced through the valuation's own condition floor, " +
                    "not around it", ref count);
            }
        }

        /// <summary>
        /// The property the whole item turns on: buy here, sell to the dealer, lose money.
        /// Checked against the listings as they stand.
        /// </summary>
        private static void NoProfitOnResale(ref int count)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
            {
                int asking = CarCatalog.AskingPrice(i);
                int offer = CarCatalog.SellBackPrice(i);

                Assert(offer == CarValuation.SellBackPrice(CarCatalog.Value(i)),
                    "the dealer's offer on listing " + i + " is the valuation's own offer, " +
                    "not a figure the catalogue worked out for itself", ref count);
                Assert(offer < asking,
                    "listing " + i + " loses money the moment it is sold back, which is what " +
                    "keeps the paper from being a loop a player can run for credits",
                    ref count);
                Assert(CarCatalog.Value(i) > 1,
                    "listing " + i + " is worth more than a single credit: at a value of one " +
                    "the dealer's offer and the asking price meet, and the loss above is only " +
                    "strict because no listing sits there", ref count);
            }
        }

        /// <summary>
        /// The same property over cars nobody has listed yet. A listing added by a later item
        /// cannot be checked by a suite written today, so what gets checked is the arithmetic
        /// every future listing will go through.
        /// </summary>
        private static void NoProfitAcrossTheRange(ref int count)
        {
            int[] conditions =
            {
                0, CarValuation.ConditionFloor, CarCatalog.RoughCondition,
                CarCatalog.UsedCondition, CarCatalog.CleanCondition,
                CarCatalog.ShowroomCondition, CarValuation.MintCondition
            };

            // Swept as one assertion each, the way the valuation suite sweeps: a loop that
            // counted every step would report thousands and bury the figure that says what
            // this suite covers.
            bool neverPaysAboveWorth = true;
            bool neverResellsAtProfit = true;
            bool strictAboveOneCredit = true;

            for (int body = 2; body <= SweepCeiling; body += 7)
            {
                foreach (int condition in conditions)
                {
                    int value = CarValuation.Value(new CarValuation.Car(body, condition, 0));
                    int offer = CarValuation.SellBackPrice(value);

                    if (offer > value) neverPaysAboveWorth = false;

                    // The worst case a listing can be: asking the bare minimum the
                    // catalogue allows, which is the car's own worth.
                    long asking = (long)value * CarCatalog.MinAskingPermille /
                                  CarValuation.Permille;
                    if (offer > asking) neverResellsAtProfit = false;
                    if (value > 1 && offer >= asking) strictAboveOneCredit = false;
                }
            }

            Assert(neverPaysAboveWorth,
                "a dealer never pays above a car's worth, at any body value and condition " +
                "swept to " + SweepCeiling, ref count);
            Assert(neverResellsAtProfit,
                "even the cheapest listing the catalogue would accept cannot be sold back " +
                "for more than it cost, anywhere in that range: that is the money printer " +
                "this item had to not open", ref count);
            Assert(strictAboveOneCredit,
                "and above a single credit the loss is strict rather than a break-even, so " +
                "a listing added later cannot be looped for nothing either", ref count);
        }

        /// <summary>
        /// Whether a new player is in the game or looking at it. The opening allowance was
        /// defined as enough to get into a cheap car and no further, and this is the block
        /// that holds the paper to that sentence.
        /// </summary>
        private static void TheOpening(ref int count)
        {
            int cheapest = CarCatalog.CheapestIndex;
            Assert(cheapest >= 0 && CarCatalog.IsValid(cheapest),
                "there is a cheapest car", ref count);
            Assert(CarCatalog.CheapestAskingPrice == CarCatalog.AskingPrice(cheapest),
                "the cheapest price belongs to the cheapest car", ref count);

            for (int i = 0; i < CarCatalog.Count; i++)
                Assert(CarCatalog.AskingPrice(i) >= CarCatalog.CheapestAskingPrice,
                    "nothing in the paper is cheaper than the cheapest car in it", ref count);

            Assert(CarCatalog.CheapestAskingPrice == LocalGarage.StartingAllowance,
                "the cheapest car costs exactly the opening allowance: a credit more and a " +
                "new player cannot get into a car at all, a credit less and the allowance was " +
                "never the thing it is documented to be", ref count);
            Assert(CarCatalog.AffordableCount(LocalGarage.StartingAllowance) == 1,
                "the opening allowance buys one car and not a choice of them, which is the " +
                "'and no further' half of the same sentence", ref count);

            Assert(CarCatalog.AffordableCount(0) == 0 &&
                   CarCatalog.AffordableCount(-50) == 0,
                "a player with nothing can afford nothing, and a negative balance does not " +
                "wrap into a shopping list", ref count);
            Assert(CarCatalog.AffordableCount(LocalGarage.StartingAllowance - 1) == 0,
                "a credit short of the allowance buys nothing, so the cheap car is the floor " +
                "rather than a rounding", ref count);
            Assert(CarCatalog.AffordableCount(int.MaxValue) == CarCatalog.Count,
                "enough credits buy the whole paper", ref count);

            bool risesWithCredits = true;
            int previous = 0;
            for (int credits = 0; credits <= 2000; credits += 25)
            {
                int affordable = CarCatalog.AffordableCount(credits);
                if (affordable < previous) risesWithCredits = false;
                previous = affordable;
            }
            Assert(risesWithCredits, "more credits never afford fewer cars", ref count);

            Assert(CarCatalog.CheapestAskingPrice < ClassifiedsMarket.MechanicShopPrice,
                "getting into a car costs less than the shop, so a broke player's first move " +
                "is the one the game can actually support", ref count);

            // The ladder, asserted as shape rather than as figures: pinning 150, 378 and 983
            // would fail the gate every time the owner tunes a price, which teaches a run to
            // edit the test. What must not drift is that the rungs are distinct and that the
            // shop sits among them rather than above or below the lot.
            bool ladderRises = true;
            int above = 0;
            int belowShopBeyondTheCheapest = 0;
            int previousPrice = -1;
            for (int i = 0; i < CarCatalog.Count; i++)
            {
                int price = CarCatalog.AskingPrice(i);
                if (price <= previousPrice) ladderRises = false;
                previousPrice = price;
                if (price > ClassifiedsMarket.MechanicShopPrice) above++;
                else if (i != cheapest) belowShopBeyondTheCheapest++;
            }

            Assert(ladderRises,
                "the paper is listed cheapest first and no two cars ask the same, so a row " +
                "is a rung rather than a duplicate", ref count);
            Assert(above > 0 && belowShopBeyondTheCheapest > 0,
                "the shop's 500 sits inside the ladder: a car a player can reach before the " +
                "shop and one they cannot, which is what makes the next purchase a choice " +
                "rather than an order of operations", ref count);
        }

        /// <summary>The words, which live in one place so two screens cannot disagree.</summary>
        private static void ConditionWords(ref int count)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
                Assert(!string.IsNullOrEmpty(CarCatalog.ConditionLabel(i)),
                    "listing " + i + " reads as something: a blank condition is a row with a " +
                    "gap in it", ref count);

            Assert(CarCatalog.ConditionLabel(-1) == string.Empty &&
                   CarCatalog.ConditionLabel(CarCatalog.Count) == string.Empty,
                "nothing that is not a car has a condition to read", ref count);

            var words = new HashSet<string>();
            for (int i = 0; i < CarCatalog.Count; i++)
                words.Add(CarCatalog.ConditionLabel(i));
            Assert(words.Count > 1,
                "the listings do not all read the same: a paper where every car is in the " +
                "same state is a paper where condition says nothing", ref count);
        }

        /// <summary>
        /// Whether the paper can draw what the paper carries.
        ///
        /// <para><b>This asked the opposite question until paging landed, and that is worth
        /// naming.</b> It asserted the catalogue was no longer than one screen, which a
        /// fourth car would have failed - and the same assertion was written here, in the
        /// day-work suite and in the layout suite, so the item that was meant to let the
        /// catalogues grow had three separate tripwires to clear, not one. Replacing the
        /// paging and leaving these would have meant a fourth car still failing the gate for
        /// a reason that no longer existed.</para>
        ///
        /// <para>What it asks now is that every listing is reachable: it lands on some page,
        /// and that page is one a player can turn to. A catalogue longer than a screen is no
        /// longer a failure - a catalogue with a listing on no page still is.</para>
        /// </summary>
        private static void FitsTheScreen(ref int count)
        {
            Reachable(CarCatalog.Count, DripKingsTabletView.CatalogRowCapacity,
                "every listed car", ref count);
            Reachable(ClassifiedsMarket.PartCount, DripKingsTabletView.CatalogRowCapacity,
                "every listed part on the catalogue screens", ref count);
            Reachable(ClassifiedsMarket.PartCount, DripKingsTabletView.FittingRowCapacity,
                "every listed part on the fitting counter", ref count);
        }

        /// <summary>
        /// Whether paging reaches the last item of a list: the pages cover it, and the last
        /// page is not empty. Arithmetic over <see cref="ListPaging"/>, which is the one place
        /// the window is worked out, so this cannot disagree with what a screen draws.
        /// </summary>
        private static void Reachable(int items, int capacity, string what, ref int count)
        {
            int pages = ListPaging.PageCount(items, capacity);
            int last = pages - 1;
            int reached = ListPaging.FirstRow(last, items, capacity) +
                ListPaging.RowsOnPage(last, items, capacity);

            Assert(capacity >= 1, what + ": the screen draws at least one row", ref count);
            Assert(reached == items,
                what + " has a page to be drawn on: " + items + " listings run to page " +
                pages + " at " + capacity + " a page, and the pages reach " + reached +
                " of them", ref count);
            Assert(items == 0 || ListPaging.RowsOnPage(last, items, capacity) > 0,
                what + ": the last page is not an empty one", ref count);
        }

        /// <summary>
        /// The page the paper is turned to. A private field on a MonoBehaviour is what three
        /// earlier runs found where a player's choice should have been, so this one answers
        /// to the gate.
        /// </summary>
        private static void SectionRouting(ref int count)
        {
            GameObject host = null;
            try
            {
                host = new GameObject("Drip Kings Car Listing Smoke");
                var tablet = host.AddComponent<DripKingsTabletView>();

                Assert(tablet.CurrentSection == DripKingsTabletView.DBaySection.Parts,
                    "D-BAY opens on the parts it has always opened on, rather than on a list " +
                    "of cars nothing can buy yet", ref count);

                foreach (DripKingsTabletView.DBaySection section in
                         Enum.GetValues(typeof(DripKingsTabletView.DBaySection)))
                {
                    tablet.OpenDBaySection(section);
                    Assert(tablet.CurrentSection == section,
                        "D-BAY turns to " + section, ref count);
                }

                tablet.OpenDBaySection(DripKingsTabletView.DBaySection.Cars);
                tablet.OpenDBaySection((DripKingsTabletView.DBaySection)99);
                Assert(tablet.CurrentSection == DripKingsTabletView.DBaySection.Cars,
                    "a section that is not one is refused and the page does not move, the " +
                    "same way an app that is not one is refused", ref count);

                tablet.GoHome();
                Assert(tablet.AtHome && tablet.CurrentSection ==
                       DripKingsTabletView.DBaySection.Cars,
                    "going home leaves D-BAY where the player left it rather than resetting " +
                    "a page they chose a moment ago", ref count);
            }
            finally
            {
                if (host != null) UnityEngine.Object.DestroyImmediate(host);
            }
        }

        /// <summary>
        /// That this item reads state and writes none. Prices must be the same number for
        /// everybody: a car worth more because the player owns a mechanic shop is the retail
        /// trap the valuation run closed on parts, and a pink slip cannot survive it either.
        /// </summary>
        private static void ReadsNothing(ref int count)
        {
            var outside = new int[CarCatalog.Count];
            for (int i = 0; i < CarCatalog.Count; i++)
                outside[i] = CarCatalog.AskingPrice(i);

            using (SimulationStore.Isolate())
            {
                for (int i = 0; i < CarCatalog.Count; i++)
                    Assert(CarCatalog.AskingPrice(i) == outside[i],
                        "listing " + i + " costs the same inside an isolated store as out: a " +
                        "price that moved with the save would be reading something it should " +
                        "not", ref count);

                Assert(ClassifiedsMarket.Credits == 0 && !ClassifiedsMarket.OwnsShop,
                    "the isolated run starts with nothing, which is what makes the next " +
                    "comparison worth making", ref count);

                Assert(ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice) &&
                       ClassifiedsMarket.BuyMechanicShop() && ClassifiedsMarket.OwnsShop,
                    "the shop can be bought inside the run", ref count);

                for (int i = 0; i < CarCatalog.Count; i++)
                    Assert(CarCatalog.AskingPrice(i) == outside[i] &&
                           CarCatalog.SellBackPrice(i) ==
                           CarValuation.SellBackPrice(CarCatalog.Value(i)),
                        "listing " + i + " costs a shop owner exactly what it costs everybody " +
                        "else: a wholesale discount on a car would let an owner buy here and " +
                        "sell to the dealer at a profit", ref count);

                CarValuation.SetCondition(0);
                for (int i = 0; i < CarCatalog.Count; i++)
                    Assert(CarCatalog.AskingPrice(i) == outside[i],
                        "listing " + i + " is unaffected by the state of the player's own car",
                        ref count);
                CarValuation.ResetCondition();
            }

            for (int i = 0; i < CarCatalog.Count; i++)
                Assert(CarCatalog.AskingPrice(i) == outside[i],
                    "listing " + i + " is where it was before any of that", ref count);
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
