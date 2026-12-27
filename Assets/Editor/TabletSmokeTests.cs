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
