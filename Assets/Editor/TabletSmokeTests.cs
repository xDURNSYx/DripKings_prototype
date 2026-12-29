#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>Validate tablet app routing and run the existing commerce/race regressions.</summary>
    public static class TabletSmokeTests
    {
        /// <summary>
        /// The suites this runner invokes, each paired with the marker name it logs.
        /// Single source of truth for the verification gate: the roster is logged as
        /// <c>DRIP_KINGS_SUITES_EXPECTED</c> before any suite runs, and
        /// <c>Tools/agent-verify.ps1</c> requires a matching
        /// <c>DRIP_KINGS_&lt;name&gt;_PASS</c> from every entry. A suite added here is
        /// gated without the script being edited, which is what keeps the two from
        /// drifting apart; the script also keeps its own floor list, so a roster that
        /// never reaches the log cannot shrink what the gate demands.
        /// </summary>
        private static readonly (string Marker, Action Run)[] Suites =
        {
            // The store seam runs first: every suite below it reads and writes through the
            // store, so a seam that is wired up wrongly should name itself here rather than
            // surface as seven suites disagreeing about the save.
            ("STORE",       SimulationStoreSmokeTests.Run),
            ("CLOCK",       SimulationClockSmokeTests.Run),
            // Straight after the clock, and before anything that steps days. The cycle suite's
            // load-bearing assertion is that a day step leaves the phase alone, which is what
            // keeps the demand sweep's table identical; a clock that broke should name itself
            // here rather than surface four suites later as a sweep that quietly moved.
            ("CYCLE",       DayNightCycleSmokeTests.Run),
            ("CUSTOMERS",   CustomerFlowSmokeTests.Run),
            ("DEMAND",      ShopDemandSmokeTests.Run),
            ("METRICS",     DemandMetricsSmokeTests.Run),
            ("TUNING",      DemandTuningSmokeTests.Run),
            ("CLASSIFIEDS", ClassifiedsSmokeTests.Run),
            // Straight after the classifieds, because valuation prices a part off the
            // market's own wholesale figure: a catalogue or discount that moved should
            // name itself there before it surfaces here as a resale above a buy price.
            ("VALUATION",   CarValuationSmokeTests.Run),
            // Then the cars the paper lists, because every asking price is derived from the
            // valuation above: a markup or a spread that moved should name itself as a
            // valuation failure before it surfaces here as a car that can be bought from
            // the paper and sold to a dealer at a profit.
            ("CARS",        CarCatalogSmokeTests.Run),
            // Then the cars the player owns, because a purchase is priced by the paper and
            // valued by the valuation: a price or a markup that moved should name itself in
            // one of the two suites above before it surfaces here as a car that can be
            // bought and sold back at a profit.
            ("OWNERSHIP",   CarOwnershipSmokeTests.Run),
            // Then selling one back, which is the ownership record read backwards: a car
            // leaving the save, the parts bolted to it, and the balance. It runs after
            // OWNERSHIP because a purchase that broke should name itself there rather than
            // surface here as a sale of a car that was never properly bought.
            ("SELLING",     CarSellBackSmokeTests.Run),
            ("ALLOWANCE",   StartingAllowanceSmokeTests.Run),
            ("CUES",        PlayerCueSmokeTests.Run),
            // Then fitment, which is the two catalogues read against each other: a part that
            // goes on one body and not another, the order the paper lists them in, the
            // purchase that is allowed to be a mistake and the resale that undoes it. It runs
            // after CUES because a wrong part earns a cue, so a cue table that broke should
            // name itself above rather than surface here as a nudge pointing the wrong way.
            ("FITMENT",     PartFitmentSmokeTests.Run),
            // Then the skill, which grades the same catalogue a third way: what a part costs
            // is CLASSIFIEDS, what it goes on is FITMENT, and who is allowed to fit it is
            // this. It runs after both because the simple/heavy line is derived from the
            // catalogue's own labour charges, so a labour figure that moved should name
            // itself there rather than surface here as a book with no shop jobs left in it.
            // It runs before DAYWORK and CIRCUIT for the sharper reason: those two are where
            // miles now come from, and a board or a card that stopped granting them should
            // fail as a board or a card after this suite has proved the ladder itself.
            ("SKILL",       MechanicSkillSmokeTests.Run),
            // Then the day-work board, which is priced off the parts catalogue and the
            // cheapest car and gated by the cycle table: a price, a discount or a lane that
            // moved should name itself in one of the suites above before it surfaces here as
            // a floor that funds a shop or a board that is shut all day.
            ("DAYWORK",     DayWorkSmokeTests.Run),
            // Then the forecourt, which is the demand model asked of a second business. It
            // runs after DEMAND because it shares that model's weights, threshold, reputation
            // deltas and loyalty floor out of the one settings object, so a scoring rule that
            // moved should name itself there rather than surface here as motorists who will
            // not stop. It runs after CLASSIFIEDS because the station is priced as the garage
            // plus its fuel, and after DAYWORK because the one thing this suite asserts about
            // the board - that relief work can never buy a business - belongs to that board:
            // a ceiling that moved should fail as a board before it surfaces here as a
            // forecourt a grinder can afford.
            ("STATION",     GasStationSmokeTests.Run),
            // Then the booth, which is the third business and the only one that is an upsell
            // rather than a trade of its own. It runs after DEMAND because it bills the
            // customers that model produced and reads the reputation that model holds, so a
            // scoring rule or a reputation delta that moved should name itself there rather
            // than surface here as customers who will not take a respray. It runs after
            // CLASSIFIEDS because the booth is priced as the garage and charges the paint
            // price that catalogue spells, and after STATION because the two are read side by
            // side: a price pegged to the garage that moved should fail as the forecourt's
            // peg first.
            ("PAINTSHOP",   PaintShopSmokeTests.Run),
            // Then the board the three of them are listed on. It runs after all three because
            // it owns none of them: a price, a for-sale line or a purchase verb that moved
            // should name itself as that business's own failure before it surfaces here as a
            // listing asking the wrong number. It runs after CLOCK for the sharper reason -
            // the whole of this class is arithmetic over the day counter, so a clock that
            // stopped advancing should fail as a clock rather than as a forecourt that is
            // never for sale.
            ("PROPERTY",    PropertyListingsSmokeTests.Run),
            // Then the leases, which are the same three businesses and the same board read a
            // second way: the sale is the suite above, the rent is this one. It runs after
            // PROPERTY because a lease is keyed off a listing's id and gated by that board's
            // own window, so an id renamed or a window that moved should name itself there
            // rather than surface here as a lease that will not take. It runs after STATION
            // because the one figure the queue told this item to watch - what running the place
            // earns against what letting it out pays - is measured off the forecourt's own
            // takings, so a margin that moved should fail as a forecourt first.
            ("LEASES",      PropertyLeaseSmokeTests.Run),
            // Then the circuit, which is priced against the day-work board above it and gated
            // by the same cycle table: a board that moved should name itself as a day-work
            // failure before it surfaces here as relief work out-earning a race. It also runs
            // before MVP_SMOKE, because a finish now settles through the circuit, and a
            // settlement that broke should say so here rather than as a race that pays.
            ("CIRCUIT",     CircuitRacingSmokeTests.Run),
            // Then the yard, which is the night side of the same cycle table the two above are
            // the day side of, and the first lane that opens after dark. A lane or an hour that
            // moved should name itself as a cycle failure before it surfaces here as a yard
            // that is open at noon, and the yard's own sweeps come last of the three because it
            // is the only one of them that moves no credits.
            ("HANGOUT",     StreetHangoutSmokeTests.Run),
            // Then the haggle, which is the yard read one level down: who is out there is the
            // suite above, and what he will take is this one. It runs after HANGOUT because a
            // band belongs to somebody the player has met on a night he was out, so a cadence
            // or a met-record that broke should name itself there rather than surface here as
            // a racer who will not talk. It is also priced off the paper's cars, so CARS
            // sits above it for the same reason the day-work board does.
            ("WAGER",       StreetWagerSmokeTests.Run),
            // Then slips, which are the same yard and the same cast read a third way: cash is
            // the suite above, cars are this one. It runs after WAGER because the two refuse
            // while the other stands - one stake a night across both kinds - so a handshake
            // that broke should name itself there rather than surface here as a man who will
            // not look at a car. It runs after SELLING and OWNERSHIP for the stronger reason:
            // a slip is priced by the one valuation and a last-car stake is only safe because
            // the starter car catches a player whose fleet empties, which is a fact those two
            // suites own.
            ("SLIPS",       PinkSlipSmokeTests.Run),
            // Then damage and the repair bill, which lean on more of the suites above than
            // anything else on this queue has. The bill is priced by the one valuation and
            // the catalogue's asking prices, so a spread or a markup that moved should name
            // itself in VALUATION, CARS or OWNERSHIP before it surfaces here as a car that
            // can be bought wrecked, mended and sold at a profit. And the dead-end guarantee
            // this suite holds - a wreck never ends a car - is made of the day-work board,
            // the circuit card and the loaner that SELLING and SLIPS own, so all five run
            // ahead of it rather than being asserted here from scratch.
            ("REPAIR",      CarRepairSmokeTests.Run),
            // Then what the repair leaves behind, which is the same bill read one step on: the
            // rebuild on the car's record, what it costs the car for good, and the floor it
            // stops at. It runs after REPAIR because every rebuild in it is bought through the
            // repair verb, so a bill or an impact rule that moved should name itself there
            // rather than surface here as a history that will not accumulate. It runs after
            // SELLING for the sharper reason: a history is cleared when a car is sold and again
            // when one is bought, because a car id is not unique over time, and a sale that
            // stopped tearing its keys up should fail as a sale before it surfaces here as a
            // brand-new car wearing somebody else's rebuilds.
            ("HISTORY",     CarHistorySmokeTests.Run),
            // Then the law at the yard, which is the night read one level further down again:
            // who is out there is HANGOUT, what he will take is WAGER, what he will race for is
            // SLIPS, and whether anybody turns up to stop it is this. It runs after all three
            // because a stop is drawn by a stake those suites own - a cadence or a band that
            // moved should name itself there rather than surface here as police who never come.
            // It runs after REPAIR and HISTORY for the sharper reason: this suite reads a car's
            // condition and its rebuild record to prove that a season of stops takes no car and
            // writes no rebuild, and both of those belong to those two.
            ("POLICE",      StreetPoliceSmokeTests.Run),
            // Then what a stop costs, which is the other half of the same night. POLICE runs
            // first because a price can only be proved on a stop that happened, and every
            // catch in this suite is got through the real verbs. It runs after CIRCUIT because
            // the one thing a suspension blocks is that card, after DAYWORK because every fine
            // ceiling is measured in days of that board and the way out of a ban is walked on
            // it, and after REPAIR because the wreck is read as a bill through the repair item
            // rather than as a cost of its own - a purse, a board or an impact rule that moved
            // should name itself in those three rather than surface here as a fine nobody can
            // work off.
            ("PENALTY",     PolicePenaltySmokeTests.Run),
            ("TESTER",      TesterCreditsSmokeTests.Run),
            ("FEEDBACK",    FeedbackReportSmokeTests.Run),
            ("MVP_SMOKE",   MvpSmokeTests.Run),
            // FREE ROAM's tile, tree and pick-a-car list. It runs after OWNERSHIP and SELLING
            // because every row it draws is a car bought by one and can leave by the other,
            // and after CUES because the page it measures is the one the art decision made
            // honest rather than silent - a cue table that broke should name itself there.
            // It runs before LAYOUT for the reason every content suite does: a row that names
            // the wrong vehicle should fail as a wrong vehicle, not as a widget.
            ("ROAM",        FreeRoamSmokeTests.Run),
            // Then the rental counter, which is FREE ROAM's next page and the first economic
            // object in this project that is not property. It runs after ROAM because it
            // reads that section's tree and its driven-vehicle line, so a tile or a section
            // that broke should name itself there. It runs after OWNERSHIP for the sharper
            // reason: the one thing this item was told to hold - that a hire never reaches
            // the roster, the fleet value, a sale or a slip - is made of that suite's verbs,
            // and a hire that started being counted as property should fail as ownership
            // before it surfaces here as a counter. And after DAYWORK, because the ceiling
            // that keeps a fee payable is measured in rounds of that board: a round's pay
            // that fell should fail as a board rather than as a hire nobody can afford.
            ("RENTAL",      RentalCarsSmokeTests.Run),
            // Then the slate itself, measured rather than reasoned about: every page drawn
            // for real and every rect it produced walked, so a row that falls through the
            // footer rule fails here. It runs last of the tablet suites on purpose - it
            // renders what the suites above it have each proved the content of, so a price,
            // a badge or a notice that moved should name itself as its own suite's failure
            // before it surfaces here as a widget in the wrong place.
            ("LAYOUT",      TabletLayoutSmokeTests.Run),
            ("TRACK",       TrackSelectionSmokeTests.Run),
            ("BUILD_FLAVOUR", BuildFlavourSmokeTests.Run),
        };

        /// <summary>This runner's own marker, logged after every suite above has passed.</summary>
        private const string OwnMarker = "TABLET";

        [MenuItem("Drip Kings/MVP/Run Tablet and Economy Smoke Tests")]
        public static void Run()
        {
            GameObject objectForTest = null;
            try
            {
                // Declared before anything can fail, so the gate knows what was owed
                // even when the run dies partway through.
                Debug.Log("DRIP_KINGS_SUITES_EXPECTED: " + DeclaredRoster());

                objectForTest = new GameObject("Drip Kings Tablet Route Smoke");
                var tablet = objectForTest.AddComponent<DripKingsTabletView>();
                int count = 0;
                Assert(tablet.AtHome, "initial page is app launcher", ref count);
                foreach (DripKingsTabletView.App app in Enum.GetValues(typeof(DripKingsTabletView.App)))
                {
                    tablet.OpenApp(app);
                    Assert(tablet.CurrentApp == app, "app route " + app, ref count);
                    tablet.GoHome();
                    Assert(tablet.AtHome, "home return for " + app, ref count);
                }
                tablet.OpenApp((DripKingsTabletView.App)999);
                Assert(tablet.AtHome, "unknown app rejected", ref count);

                ClassifiedsNavTree(tablet, ref count);
                LauncherAndHolders(tablet, ref count);
                ListPagers(tablet, ref count);

                // Existing save-state tests snapshot and restore game credits, colors and ownership.
                // Driven off the roster rather than listed again here: two lists would be
                // one list too many, and the gate enforces the roster.
                var invoked = new string[Suites.Length];
                for (int i = 0; i < Suites.Length; i++)
                {
                    Suites[i].Run();
                    invoked[i] = Suites[i].Marker;
                }

                Debug.Log("DRIP_KINGS_" + OwnMarker + "_PASS: " + count +
                    " navigation assertions; " + string.Join(", ", invoked) +
                    " regression suites invoked.");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_" + OwnMarker + "_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                if (objectForTest != null)
                    UnityEngine.Object.DestroyImmediate(objectForTest);
            }
        }

        /// <summary>
        /// The launcher's tiles, the apps a CLASSIFIEDS leaf hands a player on to, and the
        /// relationship between the two after the third piece of the CLASSIFIEDS item took
        /// D-BAY, DAUTO ZONE and DK JOBS off the launcher.
        ///
        /// <para><b>What this asserts that the layout suite cannot.</b> The layout walk
        /// renders every page and measures every widget, so it will keep passing for a page
        /// nothing opens - a retired app is still drawable. The question here is whether a
        /// player can get there, which is a statement about the lists the screens draw from
        /// rather than about the rects they produce.</para>
        ///
        /// <para><c>DayNightCycleSmokeTests.EveryAppIsReachable</c> asks the same question of
        /// the tables; this asks it of the verbs, by walking each leaf's holders the way the
        /// buttons do and checking where the tablet ends up.</para>
        /// </summary>
        private static void LauncherAndHolders(DripKingsTabletView tablet, ref int count)
        {
            DripKingsTabletView.App[] tiles = DripKingsTabletView.LauncherApps();
            Assert(tiles.Length > 0 && tiles.Length <= DripKingsTabletView.TileCapacity,
                "the launcher draws between one tile and its capacity of " +
                DripKingsTabletView.TileCapacity, ref count);
            Assert(Array.IndexOf(tiles, DripKingsTabletView.App.Home) < 0,
                "HOME has no tile on its own launcher", ref count);

            // The three the item retires are off the launcher, and the gate says so by name:
            // a tile quietly put back is a change to what the owner decided, not a fix.
            foreach (DripKingsTabletView.App retired in new[]
                     {
                         DripKingsTabletView.App.DBay,
                         DripKingsTabletView.App.DAutoZone,
                         DripKingsTabletView.App.Jobs
                     })
                Assert(Array.IndexOf(tiles, retired) < 0,
                    DripKingsTabletView.AppTitle(retired) +
                    " is off the launcher and reached through CLASSIFIEDS", ref count);

            Assert(Array.IndexOf(tiles, DripKingsTabletView.App.Classifieds) >= 0,
                "CLASSIFIEDS has a tile, or the tree it carries is unreachable", ref count);

            // The tiles fit the grid they are laid on, which is what keeps a seventh app from
            // being discovered as a row drawn through the footer rule.
            Assert(DripKingsTabletView.TilesBottom <= DripKingsTabletView.FooterRuleY,
                "the last tile slot sits above the footer rule: it runs to " +
                DripKingsTabletView.TilesBottom.ToString("0.#") + ", the rule is at " +
                DripKingsTabletView.FooterRuleY.ToString("0.#"), ref count);
            // The slot's own right edge is checked in the LAYOUT suite instead, which is where
            // the slate's edges are written down; this one keeps to the rule it can see.
            for (int slot = 0; slot < DripKingsTabletView.TileCapacity; slot++)
                Assert(DripKingsTabletView.TileY(slot) + DripKingsTabletView.TileHeight
                       <= DripKingsTabletView.FooterRuleY,
                    "tile slot " + slot + " sits above the footer rule", ref count);

            // Every leaf, walked the way its buttons walk it. A holder has to be an app the
            // tablet will actually open, and the page it opens on has to be the one the
            // listings are on - a route that lands a player on whichever page the app was
            // left on is half a route.
            var sections = (DripKingsTabletView.ClassifiedsSection[])
                Enum.GetValues(typeof(DripKingsTabletView.ClassifiedsSection));
            var categories = (DripKingsTabletView.ForSaleCategory[])
                Enum.GetValues(typeof(DripKingsTabletView.ForSaleCategory));
            int leavesWithHolders = 0;
            int holderButtons = 0;

            foreach (DripKingsTabletView.ClassifiedsSection section in sections)
                foreach (DripKingsTabletView.ForSaleCategory category in categories)
                {
                    // Only the pages a player can actually stand on. FOR SALE is the one
                    // section with categories under it, so every other section pairs with the
                    // category index alone - counting the whole cross product would count
                    // HELP WANTED four times and make the totals below meaningless.
                    if (section == DripKingsTabletView.ClassifiedsSection.Index) continue;
                    bool inForSale =
                        section == DripKingsTabletView.ClassifiedsSection.ForSale;
                    bool atIndex = category == DripKingsTabletView.ForSaleCategory.Index;
                    if (inForSale == atIndex) continue;

                    DripKingsTabletView.App[] holders =
                        DripKingsTabletView.HoldersOf(section, category);
                    Assert(holders != null, "holders of " + section + "/" + category +
                        " is a list, empty or otherwise", ref count);
                    Assert(holders.Length <= DripKingsTabletView.HolderButtonCapacity,
                        section + "/" + category + " names no more apps than its row can " +
                        "carry (" + DripKingsTabletView.HolderButtonCapacity + ")", ref count);
                    if (holders.Length == 0) continue;

                    leavesWithHolders++;
                    holderButtons += holders.Length;
                    for (int i = 0; i < holders.Length; i++)
                    {
                        Assert(holders[i] != DripKingsTabletView.App.Classifieds &&
                               holders[i] != DripKingsTabletView.App.Home,
                            section + "/" + category + " hands a player on to another app",
                            ref count);
                        for (int j = i + 1; j < holders.Length; j++)
                            Assert(holders[i] != holders[j],
                                section + "/" + category + " names each holder once",
                                ref count);

                        tablet.GoHome();
                        tablet.OpenApp(DripKingsTabletView.App.Classifieds);
                        tablet.OpenClassifiedsSection(section);
                        if (section == DripKingsTabletView.ClassifiedsSection.ForSale)
                            tablet.OpenForSaleCategory(category);
                        tablet.OpenHolder(holders[i], section, category);
                        Assert(tablet.CurrentApp == holders[i],
                            "the " + section + "/" + category + " route opens " +
                            DripKingsTabletView.AppTitle(holders[i]), ref count);

                        // And on the page the listings are on, not on whichever page that app
                        // was left on. A car is on D-BAY's cars page, a part on its parts
                        // page, a position on the day-work board, a business on careers.
                        if (holders[i] == DripKingsTabletView.App.DBay)
                            Assert(tablet.CurrentSection ==
                                   (category == DripKingsTabletView.ForSaleCategory.Auto
                                       ? DripKingsTabletView.DBaySection.Cars
                                       : DripKingsTabletView.DBaySection.Parts),
                                category + " lands on the D-BAY page its listings are on",
                                ref count);
                        else if (holders[i] == DripKingsTabletView.App.Jobs)
                            Assert(tablet.CurrentJobsSection ==
                                   (section == DripKingsTabletView.ClassifiedsSection.HelpWanted
                                       ? DripKingsTabletView.JobsSection.DayWork
                                       : DripKingsTabletView.JobsSection.Careers),
                                section + " lands on the DK JOBS page its listings are on",
                                ref count);

                        // The holder note's rect stops short of the leftmost button, so the
                        // line naming the apps is never drawn underneath one of them.
                        Assert(DripKingsTabletView.HolderNoteX +
                               DripKingsTabletView.HolderNoteWidth(holders.Length) +
                               DripKingsTabletView.HolderNoteGap
                               <= DripKingsTabletView.HolderButtonX(holders.Length - 1),
                            section + "/" + category + "'s line stops short of its buttons",
                            ref count);
                    }
                }

            Assert(leavesWithHolders == 4,
                "four leaves open a real app: HELP WANTED, AUTO, AUTO PARTS and BUSINESS",
                ref count);
            Assert(holderButtons == 5,
                "five holder buttons across them, AUTO PARTS carrying two", ref count);

            // AUTO PARTS is the leaf the item turned on: with DAUTO ZONE off the launcher, a
            // leaf naming only D-BAY would have left the other parts shop reachable from
            // nowhere at all.
            DripKingsTabletView.App[] parts = DripKingsTabletView.HoldersOf(
                DripKingsTabletView.ClassifiedsSection.ForSale,
                DripKingsTabletView.ForSaleCategory.AutoParts);
            Assert(Array.IndexOf(parts, DripKingsTabletView.App.DAutoZone) >= 0,
                "AUTO PARTS opens DAUTO ZONE, which has no other way in", ref count);
            Assert(Array.IndexOf(parts, DripKingsTabletView.App.DBay) >= 0,
                "AUTO PARTS opens D-BAY, where a part can also be sold back", ref count);

            // The rightmost button is where the single button stood before a leaf could name
            // two apps, so one-holder leaves did not move.
            Assert(Math.Abs(DripKingsTabletView.HolderButtonX(0) - 900f) < 0.01f,
                "a single holder's button is where it has always been", ref count);

            // A holder that is not that leaf's is refused and changes nothing, the way the
            // section verbs refuse a section that is not one. CLUBS holds no listings, so
            // nothing may be opened from it.
            tablet.GoHome();
            tablet.OpenApp(DripKingsTabletView.App.Classifieds);
            tablet.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.Clubs);
            tablet.OpenHolder(DripKingsTabletView.App.DBay,
                DripKingsTabletView.ClassifiedsSection.Clubs,
                DripKingsTabletView.ForSaleCategory.Index);
            Assert(tablet.CurrentApp == DripKingsTabletView.App.Classifieds &&
                   tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Clubs,
                "a leaf with no holders opens nothing and stays where it is", ref count);

            tablet.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.ForSale);
            tablet.OpenForSaleCategory(DripKingsTabletView.ForSaleCategory.Auto);
            tablet.OpenHolder(DripKingsTabletView.App.DAutoZone,
                DripKingsTabletView.ClassifiedsSection.ForSale,
                DripKingsTabletView.ForSaleCategory.Auto);
            Assert(tablet.CurrentApp == DripKingsTabletView.App.Classifieds,
                "an app that is not that leaf's holder is refused: AUTO has no cars in " +
                "DAUTO ZONE", ref count);

            tablet.GoHome();
            Assert(tablet.AtHome, "the launcher is still reachable after the walk", ref count);
        }

        /// <summary>
        /// The CLASSIFIEDS nav tree, walked the way a player walks it.
        ///
        /// <para>Here rather than in a suite of its own because this is routing, which is what
        /// this runner's own assertions are for, and a thirty-fourth suite would have to be
        /// added to the roster above and to the gate's floor list for nav state that belongs
        /// beside the app routes it is reached through.</para>
        ///
        /// <para>The walk covers what the tree can get wrong: that entering the app lands on
        /// the menu rather than wherever the last visit ended, that a section and a category
        /// are refused when they are not one, that a category is refused from outside FOR
        /// SALE, that going up is one level and not a jump home, and that every section and
        /// category names itself. The last of those is the spelled-once check: the index draws
        /// a row from <c>SectionTitle</c> and the page a player lands on draws its heading
        /// from the same call, so a blank or a duplicate would be two rows a player cannot
        /// tell apart.</para>
        /// </summary>
        private static void ClassifiedsNavTree(DripKingsTabletView tablet, ref int count)
        {
            var sections = (DripKingsTabletView.ClassifiedsSection[])
                Enum.GetValues(typeof(DripKingsTabletView.ClassifiedsSection));
            var categories = (DripKingsTabletView.ForSaleCategory[])
                Enum.GetValues(typeof(DripKingsTabletView.ForSaleCategory));

            tablet.OpenApp(DripKingsTabletView.App.Classifieds);
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Index,
                "CLASSIFIEDS opens on its index", ref count);

            foreach (DripKingsTabletView.ClassifiedsSection section in sections)
            {
                tablet.OpenClassifiedsSection(section);
                Assert(tablet.CurrentClassifiedsSection == section,
                    "classifieds section route " + section, ref count);
                Assert(tablet.CurrentForSaleCategory ==
                       DripKingsTabletView.ForSaleCategory.Index,
                    "a section change stands FOR SALE at its own index: " + section, ref count);
                Assert(!string.IsNullOrWhiteSpace(DripKingsTabletView.SectionTitle(section)),
                    "section " + section + " names itself", ref count);
            }

            // A section outside the enum changes nothing, which is the habit every section
            // verb on this view keeps: a caller handing one over has a bug, and showing some
            // other page would hide it.
            tablet.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.Clubs);
            tablet.OpenClassifiedsSection((DripKingsTabletView.ClassifiedsSection)999);
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Clubs,
                "unknown classifieds section rejected", ref count);

            // A category is refused from outside FOR SALE rather than opening FOR SALE itself.
            tablet.OpenForSaleCategory(DripKingsTabletView.ForSaleCategory.Auto);
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Clubs &&
                   tablet.CurrentForSaleCategory ==
                   DripKingsTabletView.ForSaleCategory.Index,
                "a category is refused while the player is not in FOR SALE", ref count);

            tablet.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.ForSale);
            foreach (DripKingsTabletView.ForSaleCategory category in categories)
            {
                tablet.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.ForSale);
                tablet.OpenForSaleCategory(category);
                Assert(tablet.CurrentForSaleCategory == category,
                    "for sale category route " + category, ref count);
                Assert(!string.IsNullOrWhiteSpace(
                        DripKingsTabletView.CategoryTitle(category)),
                    "category " + category + " names itself", ref count);
            }

            tablet.OpenForSaleCategory(DripKingsTabletView.ForSaleCategory.Auto);
            tablet.OpenForSaleCategory((DripKingsTabletView.ForSaleCategory)999);
            Assert(tablet.CurrentForSaleCategory == DripKingsTabletView.ForSaleCategory.Auto,
                "unknown for sale category rejected", ref count);

            // Up from a category is the FOR SALE index, not the section list: one level.
            tablet.GoUpClassifieds();
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.ForSale &&
                   tablet.CurrentForSaleCategory ==
                   DripKingsTabletView.ForSaleCategory.Index,
                "up from a category is the FOR SALE index", ref count);

            tablet.GoUpClassifieds();
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Index,
                "up from a section is the CLASSIFIEDS index", ref count);
            Assert(tablet.CurrentApp == DripKingsTabletView.App.Classifieds,
                "walking up the tree never leaves the app", ref count);

            // And the app is re-entered at its root, which is the one behaviour that tells a
            // menu from a tab row.
            tablet.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.SocialMedia);
            tablet.GoHome();
            tablet.OpenApp(DripKingsTabletView.App.Classifieds);
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Index,
                "re-entering CLASSIFIEDS lands on the index, not the last section", ref count);

            tablet.GoHome();
        }

        /// <summary>
        /// The pagers: that every list has one, that a page index is always inside its list,
        /// that a turn past either end is refused, and - the assertion the item exists for -
        /// that the five pagers are five, not one.
        ///
        /// <para><b>The last of those is the only way the per-screen decision can be checked
        /// at all.</b> Parts are drawn on three screens off one catalogue, so a page index
        /// held against the catalogue would look right on every screen in isolation and be
        /// wrong the moment a player walked from one to the next. Nothing on screen says
        /// which of the two was built; this does.</para>
        ///
        /// <para>Driven off the enum rather than a list written here, so a sixth list is
        /// covered the turn it is added.</para>
        /// </summary>
        private static void ListPagers(DripKingsTabletView tablet, ref int count)
        {
            var lists = (DripKingsTabletView.PagedList[])
                Enum.GetValues(typeof(DripKingsTabletView.PagedList));

            foreach (DripKingsTabletView.PagedList list in lists)
            {
                int capacity = DripKingsTabletView.ListCapacity(list);
                int items = DripKingsTabletView.ListCount(list);
                int pages = ListPaging.PageCount(items, capacity);

                Assert(capacity >= 1, "list " + list + " draws at least one row", ref count);
                Assert(items >= 0, "list " + list + " has a length", ref count);
                Assert(tablet.PageOf(list) >= 0 && tablet.PageOf(list) < pages,
                    "list " + list + " opens on a page it has", ref count);

                // A turn past the end is refused and changes nothing, which is what makes the
                // pager draw only the buttons that would do something.
                int before = tablet.PageOf(list);
                tablet.TurnPage(list, -1);
                Assert(tablet.PageOf(list) == before,
                    "list " + list + " refuses a turn before its first page", ref count);
                tablet.TurnPage(list, pages);
                Assert(tablet.PageOf(list) == before,
                    "list " + list + " refuses a turn past its last page", ref count);
                tablet.TurnPage(list, 0);
                Assert(tablet.PageOf(list) == before,
                    "list " + list + " ignores a turn of no pages", ref count);
            }

            tablet.TurnPage((DripKingsTabletView.PagedList)999, 1);
            Assert(tablet.PageOf((DripKingsTabletView.PagedList)999) == 0,
                "unknown paged list rejected", ref count);

            // The five pagers are five. Turning one may only move one, and the three parts
            // screens are the pair this is really about: they share a catalogue and must not
            // share a page. Done by turning every list that can turn and counting what moved.
            foreach (DripKingsTabletView.PagedList list in lists)
            {
                int capacity = DripKingsTabletView.ListCapacity(list);
                if (ListPaging.PageCount(DripKingsTabletView.ListCount(list), capacity) < 2)
                    continue;

                var before = new int[lists.Length];
                for (int i = 0; i < lists.Length; i++) before[i] = tablet.PageOf(lists[i]);

                tablet.TurnPage(list, 1);

                for (int i = 0; i < lists.Length; i++)
                    Assert(lists[i] == list
                            ? tablet.PageOf(lists[i]) == before[i] + 1
                            : tablet.PageOf(lists[i]) == before[i],
                        "turning " + list + " moves " + list + " and not " + lists[i],
                        ref count);

                tablet.TurnPage(list, -1);
            }

            tablet.GoHome();
        }

        /// <summary>
        /// Every marker name the gate should insist on for this run: each suite's, then
        /// this runner's own, which is logged last and only on success.
        /// </summary>
        private static string DeclaredRoster()
        {
            var names = new string[Suites.Length + 1];
            for (int i = 0; i < Suites.Length; i++)
                names[i] = Suites[i].Marker;
            names[Suites.Length] = OwnMarker;
            return string.Join(", ", names);
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
