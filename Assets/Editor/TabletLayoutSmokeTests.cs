#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Measures what the tablet actually draws, page by page, and holds every widget inside
    /// the slate: below the header hairline, above the footer rule, and within the screen's
    /// left and right edges.
    ///
    /// <para><b>Why this is a render and not arithmetic.</b> Most other layout statements in
    /// this project are a constant compared against a copy of itself —
    /// <see cref="DripKingsTabletView.CatalogRowCapacity"/> said three rows fit, and three
    /// rows fitting was then never checked; it is derived from the row geometry now, which is
    /// the one direction arithmetic can be trusted in. Twice a page has been re-laid and verified by
    /// eye, because batch mode has no eyes: the careers page when it grew a third row, and
    /// DK JOBS when it grew a third tab. This suite builds the real widgets through the real
    /// draw calls and measures the rects they land in, so cramping fails a suite rather than
    /// being found in a screenshot.</para>
    ///
    /// <para><b>Two saves, not one.</b> A row swaps a single BUY button for a SELL and a
    /// DRIVE, a careers row swaps a price for a refill, and the pumps page is a notice until
    /// a forecourt exists — so the widest a page ever gets is the owner's version of it, and
    /// a sweep of a fresh save alone would measure the narrow half of the screen and call the
    /// page safe. Both sweeps run inside an isolated store, so nothing here reads or writes
    /// the player's own save.</para>
    /// </summary>
    public static class TabletLayoutSmokeTests
    {
        /// <summary>The design box every tablet coordinate is measured in.</summary>
        private const float DesignWidth = 1280f;
        private const float DesignHeight = 720f;

        /// <summary>
        /// The slate's own left and right edges, from the "Tablet Screen" panel in
        /// <see cref="DripKingsTabletView"/>: a row that runs past either is off the screen
        /// the same way a row below the footer rule is, and the same walk catches it.
        /// </summary>
        private const float ScreenLeft = 100f;
        private const float ScreenRight = 1180f;

        /// <summary>Half a pixel, so a rect that lands exactly on an edge is not a failure.</summary>
        private const float Tolerance = 0.5f;

        private static int assertions;

        /// <summary>
        /// Every page the tablet can draw, and how to put the view on it. Spelled as the
        /// routes a player presses rather than as a list of draw methods, so a page that is
        /// reachable in the game is measured here and a page that is not cannot be listed.
        /// </summary>
        private static readonly (string Label, Action<DripKingsTabletView> Open)[] Pages =
        {
            ("HOME", t => t.GoHome()),
            ("D-BAY / PARTS", t => Open(t, DripKingsTabletView.App.DBay,
                () => t.OpenDBaySection(DripKingsTabletView.DBaySection.Parts))),
            ("D-BAY / CARS", t => Open(t, DripKingsTabletView.App.DBay,
                () => t.OpenDBaySection(DripKingsTabletView.DBaySection.Cars))),
            ("DEP BOYS / FITTING", t => Open(t, DripKingsTabletView.App.DepBoys,
                () => t.OpenServiceSection(DripKingsTabletView.ServiceSection.Fitting))),
            ("DEP BOYS / BODY", t => Open(t, DripKingsTabletView.App.DepBoys,
                () => t.OpenServiceSection(DripKingsTabletView.ServiceSection.Bodywork))),
            ("DEP BOYS / BOOTH", t => Open(t, DripKingsTabletView.App.DepBoys,
                () => t.OpenServiceSection(DripKingsTabletView.ServiceSection.Paint))),
            ("DAUTO ZONE", t => Open(t, DripKingsTabletView.App.DAutoZone, null)),
            ("DK JOBS / DAY WORK", t => Open(t, DripKingsTabletView.App.Jobs,
                () => t.OpenJobsSection(DripKingsTabletView.JobsSection.DayWork))),
            ("DK JOBS / CAREERS", t => Open(t, DripKingsTabletView.App.Jobs,
                () => t.OpenJobsSection(DripKingsTabletView.JobsSection.Careers))),
            ("DK JOBS / PUMPS", t => Open(t, DripKingsTabletView.App.Jobs,
                () => t.OpenJobsSection(DripKingsTabletView.JobsSection.Pumps))),
            ("DK GAZETTE", t => Open(t, DripKingsTabletView.App.Gazette, null)),

            // CLASSIFIEDS is a tree rather than a tab row, so its pages are listed as the
            // walk down to them: opening the app lands on the index, a section is one press
            // from there, and a FOR SALE category is two. Written as the presses a player
            // makes rather than as a draw call, which is this array's own rule - a page that
            // cannot be walked to may not be listed here.
            ("CLASSIFIEDS / INDEX", t => Open(t, DripKingsTabletView.App.Classifieds, null)),
            ("CLASSIFIEDS / HELP WANTED", t => Open(t,
                DripKingsTabletView.App.Classifieds,
                () => t.OpenClassifiedsSection(
                    DripKingsTabletView.ClassifiedsSection.HelpWanted))),
            ("CLASSIFIEDS / FOR SALE", t => Open(t, DripKingsTabletView.App.Classifieds,
                () => t.OpenClassifiedsSection(
                    DripKingsTabletView.ClassifiedsSection.ForSale))),
            ("CLASSIFIEDS / FOR SALE / AUTO", t => Open(t,
                DripKingsTabletView.App.Classifieds, () =>
                {
                    t.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.ForSale);
                    t.OpenForSaleCategory(DripKingsTabletView.ForSaleCategory.Auto);
                })),
            ("CLASSIFIEDS / FOR SALE / AUTO PARTS", t => Open(t,
                DripKingsTabletView.App.Classifieds, () =>
                {
                    t.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.ForSale);
                    t.OpenForSaleCategory(DripKingsTabletView.ForSaleCategory.AutoParts);
                })),
            ("CLASSIFIEDS / FOR SALE / BUSINESS", t => Open(t,
                DripKingsTabletView.App.Classifieds, () =>
                {
                    t.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.ForSale);
                    t.OpenForSaleCategory(DripKingsTabletView.ForSaleCategory.Business);
                })),
            ("CLASSIFIEDS / FOR LEASE", t => Open(t, DripKingsTabletView.App.Classifieds,
                () => t.OpenClassifiedsSection(
                    DripKingsTabletView.ClassifiedsSection.ForLease))),
            ("CLASSIFIEDS / CLUBS", t => Open(t, DripKingsTabletView.App.Classifieds,
                () => t.OpenClassifiedsSection(
                    DripKingsTabletView.ClassifiedsSection.Clubs))),
            ("CLASSIFIEDS / SOCIAL MEDIA", t => Open(t, DripKingsTabletView.App.Classifieds,
                () => t.OpenClassifiedsSection(
                    DripKingsTabletView.ClassifiedsSection.SocialMedia))),

            // FREE ROAM is the second tree on the slate, so its pages are listed the same way
            // CLASSIFIEDS' are: the presses a player makes, not the draw calls behind them.
            // MY CARS is the page this sweep most needs of the four - it is the only one whose
            // widget count changes between the two saves, because a fresh save draws the
            // loaner alone and an owner's draws a bought car beside it.
            ("FREE ROAM / INDEX", t => Open(t, DripKingsTabletView.App.FreeRoam, null)),
            ("FREE ROAM / MY CARS", t => Open(t, DripKingsTabletView.App.FreeRoam,
                () => t.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.MyCars))),
            ("FREE ROAM / RENTAL CARS", t => Open(t, DripKingsTabletView.App.FreeRoam,
                () => t.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.Rental))),
            ("FREE ROAM / TAXI / UBER", t => Open(t, DripKingsTabletView.App.FreeRoam,
                () => t.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.Ride))),
        };

        private static void Open(DripKingsTabletView tablet, DripKingsTabletView.App app,
            Action section)
        {
            tablet.OpenApp(app);
            section?.Invoke();
        }

        [MenuItem("Drip Kings/MVP/Run Tablet Layout Smoke Tests")]
        public static void Run()
        {
            assertions = 0;
            GameObject host = null;
            try
            {
                host = new GameObject("Drip Kings Tablet Layout Smoke", typeof(RectTransform));
                RectTransform root = Frame(host);
                var tablet = host.AddComponent<DripKingsTabletView>();

                Check(DripKingsTabletView.FooterRuleY > DripKingsTabletView.ContentCeilingY,
                    "the footer rule sits below the header hairline");
                Check(DripKingsTabletView.CatalogRowCapacity >= 1,
                    "a list can draw at least one row");
                Check(ScreenRight > ScreenLeft, "the slate has width");

                // The nav tree's own capacity, as arithmetic beside the render walk below.
                // The walk already measures what the five rows land on, so this adds the one
                // thing a walk cannot say: that the capacity is a true statement about the
                // geometry rather than a number that happens to be right for the sections
                // there are today. A sixth CLASSIFIEDS section fails here first, which is a
                // clearer failure than the row that would run through the rule.
                Check(DripKingsTabletView.NavRowsBottom <= DripKingsTabletView.FooterRuleY,
                    "the nav rows fit above the footer rule: " +
                    DripKingsTabletView.NavRowCapacity + " rows run to " +
                    DripKingsTabletView.NavRowsBottom.ToString("0.#") +
                    ", the rule is at " + DripKingsTabletView.FooterRuleY);
                Check(SectionCount() <= DripKingsTabletView.NavRowCapacity,
                    "the CLASSIFIEDS sections fit one menu: " + SectionCount() +
                    " sections against a capacity of " +
                    DripKingsTabletView.NavRowCapacity +
                    ". The index draws every section, so a further one needs paging or a " +
                    "page of its own before it is added");
                Check(CategoryCount() <= DripKingsTabletView.NavRowCapacity,
                    "the FOR SALE categories fit one menu: " + CategoryCount() +
                    " against a capacity of " + DripKingsTabletView.NavRowCapacity);
                // The second tree's index, held to the same capacity by the same arithmetic.
                // Its three sections are the owner's three - own car, hire, ride - so a fourth
                // would be a change to the redesign rather than a row to squeeze in.
                Check(FreeRoamSectionCount() <= DripKingsTabletView.NavRowCapacity,
                    "the FREE ROAM sections fit one menu: " + FreeRoamSectionCount() +
                    " against a capacity of " + DripKingsTabletView.NavRowCapacity);

                // The launcher's grid, checked the way the nav rows are: derived geometry
                // against the edges it must not cross. Every slot is checked, not just the
                // ones an app stands in today, because the third piece of the CLASSIFIEDS
                // item left three of the six free and the next app to arrive will take one.
                for (int slot = 0; slot < DripKingsTabletView.TileCapacity; slot++)
                {
                    Check(DripKingsTabletView.TileX(slot) + DripKingsTabletView.TileWidth
                            <= ScreenRight + Tolerance,
                        "launcher slot " + slot + " is on the slate: it runs to " +
                        (DripKingsTabletView.TileX(slot) + DripKingsTabletView.TileWidth)
                            .ToString("0.#"));
                    Check(DripKingsTabletView.TileX(slot) >= ScreenLeft - Tolerance,
                        "launcher slot " + slot + " starts on the slate");
                }
                Check(DripKingsTabletView.TilesBottom <= DripKingsTabletView.FooterRuleY,
                    "the launcher's last slot sits above the footer rule: it runs to " +
                    DripKingsTabletView.TilesBottom.ToString("0.#") + ", the rule is at " +
                    DripKingsTabletView.FooterRuleY);
                Check(DripKingsTabletView.LauncherApps().Length
                        <= DripKingsTabletView.TileCapacity,
                    "the launcher's apps fit its grid: " +
                    DripKingsTabletView.LauncherApps().Length + " tiles against a capacity " +
                    "of " + DripKingsTabletView.TileCapacity +
                    ". A seventh app needs a row or a page of its own before it is added");

                // The pager strip, and the band the rows are held out of to make room for it.
                // Arithmetic rather than render, for the reason named on PagerStrip: the
                // strip is drawn only for a list with more than one page, and no catalogue in
                // the game is yet longer than one page, so the walk below cannot reach it.
                // This is the same arrangement NavRowsBottom has - derived geometry checked
                // against the rule it must not cross - and it is what the walk would have
                // said if there were data enough to make it draw.
                Check(DripKingsTabletView.PagerBottom <= DripKingsTabletView.FooterRuleY,
                    "the pager strip sits above the footer rule: it runs to " +
                    DripKingsTabletView.PagerBottom.ToString("0.#") + ", the rule is at " +
                    DripKingsTabletView.FooterRuleY);
                Check(DripKingsTabletView.RowCeilingY < DripKingsTabletView.PagerY,
                    "a row stops above the pager strip: rows end by " +
                    DripKingsTabletView.RowCeilingY.ToString("0.#") +
                    ", the strip starts at " + DripKingsTabletView.PagerY);
                Check(DripKingsTabletView.PagerX + DripKingsTabletView.PagerWidth
                        <= ScreenRight + Tolerance,
                    "the pager strip is on the slate: it runs to " +
                    (DripKingsTabletView.PagerX + DripKingsTabletView.PagerWidth)
                        .ToString("0.#"));

                // A notice line shares the strip's band, so while a list pages it has to stop
                // short of the pager. Derived, so the two cannot be moved apart; checked here,
                // because the narrow case is the one that never renders today.
                Check(DripKingsTabletView.NoticeX +
                        DripKingsTabletView.NoticeWidth(true, 950f) +
                        DripKingsTabletView.NoticeGap <= DripKingsTabletView.PagerX,
                    "a notice beside a pager stops short of it: it runs to " +
                    (DripKingsTabletView.NoticeX +
                     DripKingsTabletView.NoticeWidth(true, 950f)).ToString("0.#") +
                    ", the pager starts at " + DripKingsTabletView.PagerX);

                // The capacities, each derived from its own row geometry rather than typed.
                Check(DripKingsTabletView.FittingRowCapacity >= 1,
                    "the fitting counter can draw at least one row");

                // **This replaces three assertions that said the opposite.** Until this run
                // the gate checked that each catalogue was short enough for one screen - a
                // tripwire against the data, which is what a fourth listing tripped. Paging
                // makes the data's length the screen's business rather than the gate's, so
                // what is checked now is that paging reaches every listing there is: swept
                // across counts no catalogue has yet, because the counts that matter are the
                // ones nobody will check by hand.
                PagingCovers(DripKingsTabletView.CatalogRowCapacity, "a catalogue list");
                PagingCovers(DripKingsTabletView.FittingRowCapacity, "the fitting counter");

                // And the three real catalogues against the window their screens will draw,
                // so a listing added tomorrow is still reachable rather than merely paged.
                PagingReaches(ClassifiedsMarket.PartCount,
                    DripKingsTabletView.CatalogRowCapacity, "the parts catalogue");
                PagingReaches(ClassifiedsMarket.PartCount,
                    DripKingsTabletView.FittingRowCapacity, "the fitting counter's parts");
                PagingReaches(CarCatalog.Count,
                    DripKingsTabletView.CatalogRowCapacity, "the car catalogue");
                PagingReaches(DayWork.Count,
                    DripKingsTabletView.CatalogRowCapacity, "the day-work board");

                // And the property board, which is the first of these whose length is not a
                // catalogue's. It is however many businesses are for sale on today's date, so
                // this walks the board as it stands this minute rather than a fixed count -
                // and the sweep of every count a board could have is PagingCovers above.
                PagingReaches(DripKingsTabletView.ListCount(
                        DripKingsTabletView.PagedList.Business),
                    DripKingsTabletView.ListCapacity(DripKingsTabletView.PagedList.Business),
                    "the property board");

                // And the pick-a-car list, which is the first of these whose length is the
                // player's own property: the loaner plus however many cars are owned. It is
                // also the only one that can be longer than one page in a save a player can
                // actually reach - the loaner and three bought cars is four rows against a
                // capacity of three - which is why the DRIVE OUT control is in the tab row and
                // not in the column the pager lands in.
                PagingReaches(DripKingsTabletView.ListCount(
                        DripKingsTabletView.PagedList.FreeRoamCars),
                    DripKingsTabletView.ListCapacity(
                        DripKingsTabletView.PagedList.FreeRoamCars),
                    "the pick-a-car list");

                // And the rental counter, which is a fixed catalogue again - and is paged for
                // exactly the reason the three above are: a fourth car on the counter should
                // land on a second page rather than through the footer rule. It is the list
                // whose pager is least likely to be seen and the one whose absence would be
                // found last, which is why the walk is cheaper than the discovery.
                PagingReaches(DripKingsTabletView.ListCount(
                        DripKingsTabletView.PagedList.RentalCars),
                    DripKingsTabletView.ListCapacity(
                        DripKingsTabletView.PagedList.RentalCars),
                    "the rental counter");

                using (SimulationStore.Isolate())
                {
                    int bare = Sweep(tablet, root, "a fresh save");
                    StockUp();
                    int owner = Sweep(tablet, root, "an owner's save");

                    // Proves the second sweep measured something the first could not. Without
                    // it a purchase verb that quietly refused would leave this suite running
                    // the same ten pages twice and reporting twenty.
                    Check(owner != bare,
                        "an owner's save draws a different slate from a fresh one: " +
                        owner + " widgets against " + bare);
                }

                Debug.Log("DRIP_KINGS_LAYOUT_PASS: " + assertions +
                    " layout assertions across " + Pages.Length + " pages in two saves.");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_LAYOUT_FAIL: " + exception);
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
        /// The rect the tablet is drawn into, measured the way the menu measures its own page
        /// root: the top-left corner of a 1280x720 design box.
        /// </summary>
        private static RectTransform Frame(GameObject host)
        {
            var rect = (RectTransform)host.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(DesignWidth, DesignHeight);
            return rect;
        }

        /// <summary>
        /// Draws every page in turn against whatever the save currently says, and measures
        /// each one. Returns the number of widgets drawn across the sweep, which is what
        /// tells one save's slate from another's.
        /// </summary>
        private static int Sweep(DripKingsTabletView tablet, RectTransform root, string save)
        {
            int widgets = 0;
            for (int i = 0; i < Pages.Length; i++)
            {
                Clear(root);
                Pages[i].Open(tablet);
                tablet.Render(root, null, null);
                widgets += Measure(root, Pages[i].Label + ", " + save);
            }

            Clear(root);
            return widgets;
        }

        /// <summary>
        /// Measures one drawn page. Everything the page itself drew lives under the page
        /// node, which is why that node exists: the chrome around it - the slate, its frame,
        /// the footer rule and the notice line under it - legitimately reaches past the rule,
        /// and a walk that could not tell the two apart would have to carry a list of names
        /// to excuse, which is the drift this project keeps factoring out.
        /// </summary>
        private static int Measure(RectTransform root, string where)
        {
            Transform page = root.Find(DripKingsTabletView.PageNodeName);
            Check(page != null, where + ": the page node is drawn");

            var pageRect = (RectTransform)page;
            var corners = new Vector3[4];
            pageRect.GetWorldCorners(corners);
            float originX = corners[1].x;
            float originY = corners[1].y;

            RectTransform[] drawn = pageRect.GetComponentsInChildren<RectTransform>(true);
            Check(drawn.Length > 1, where + ": the page drew something");

            string lowest = null, highest = null, leftmost = null, rightmost = null;
            float bottomMost = float.MinValue, topMost = float.MaxValue;
            float leftEdge = float.MaxValue, rightEdge = float.MinValue;

            for (int i = 0; i < drawn.Length; i++)
            {
                if (drawn[i] == pageRect) continue;

                drawn[i].GetWorldCorners(corners);
                for (int c = 0; c < 4; c++)
                {
                    float x = corners[c].x - originX;
                    float y = originY - corners[c].y;
                    if (y > bottomMost) { bottomMost = y; lowest = Name(drawn[i]); }
                    if (y < topMost) { topMost = y; highest = Name(drawn[i]); }
                    if (x < leftEdge) { leftEdge = x; leftmost = Name(drawn[i]); }
                    if (x > rightEdge) { rightEdge = x; rightmost = Name(drawn[i]); }
                }
            }

            Check(bottomMost <= DripKingsTabletView.FooterRuleY + Tolerance,
                where + ": every row sits above the footer rule - '" + lowest +
                "' runs to " + bottomMost.ToString("0.#") + ", the rule is at " +
                DripKingsTabletView.FooterRuleY);
            Check(topMost >= DripKingsTabletView.ContentCeilingY - Tolerance,
                where + ": nothing is drawn over the header - '" + highest +
                "' starts at " + topMost.ToString("0.#") + ", the hairline is at " +
                DripKingsTabletView.ContentCeilingY);
            Check(leftEdge >= ScreenLeft - Tolerance,
                where + ": nothing runs off the left of the slate - '" + leftmost +
                "' starts at " + leftEdge.ToString("0.#"));
            Check(rightEdge <= ScreenRight + Tolerance,
                where + ": nothing runs off the right of the slate - '" + rightmost +
                "' runs to " + rightEdge.ToString("0.#"));

            return drawn.Length - 1;
        }

        /// <summary>
        /// A widget's name with its parent's in front of it, because a button's caption is a
        /// child called "Label" and a failure naming "Label" names nothing.
        /// </summary>
        private static string Name(RectTransform rect)
        {
            Transform parent = rect.parent;
            if (parent == null || parent.name == DripKingsTabletView.PageNodeName)
                return rect.name;
            return parent.name + " / " + rect.name;
        }

        /// <summary>
        /// Buys everything a player can own, so the second sweep measures the widest each
        /// page gets: an owned part carries SELL beside its badge where a listing carries one
        /// BUY, a bought car carries SELL and DRIVE, the careers rows become the controls of
        /// two businesses, and the pumps page stops being a notice. Every verb is the real
        /// one and a refusal is tolerated - whether a purchase is allowed belongs to the
        /// suites that own it, and this one only needs the screen it leaves behind.
        /// </summary>
        private static void StockUp()
        {
            ClassifiedsMarket.Receive(1000000);
            CarOwnership.TryBuy(0);

            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
            {
                ClassifiedsMarket.BuyPart(i);
                ClassifiedsMarket.PayToInstall(i);
            }

            // The three businesses are bought through their own verbs rather than through
            // PropertyListings, and that is deliberate: the property board only sells a
            // business on the days it is listed, and this sweep runs on day one of a fresh
            // isolated store, where two of the three are not. Going through the board would
            // buy one business instead of three and leave the second sweep measuring most of
            // the first sweep's slate. PropertyListingsSmokeTests holds the other half of
            // this - that the raw verbs stay ungated - so the two cannot drift apart.
            ClassifiedsMarket.ApplyForMechanicJob();
            ClassifiedsMarket.BuyMechanicShop();
            GasStation.TryBuy();
            // And the booth, so its own page is measured owned as well as for sale: the row
            // swaps a BUY button for a badge and the takings row swaps one notice for another,
            // which is exactly the width difference this second sweep exists to catch.
            PaintShop.TryBuy();

            // A dented car, so the bodywork counter draws a quote and a REPAIR button rather
            // than the one line it shows for a car with nothing wrong with it. Half condition
            // is picked only to be clearly short of showroom; what a bill comes to is the
            // repair suite's business, not this one's.
            CarOwnership.SetConditionOf(CarOwnership.ActiveCarId, 500);
        }

        /// <summary>
        /// How many rows the CLASSIFIEDS index draws: every section but the index itself,
        /// counted off the enum the page is drawn from rather than from a number written here,
        /// so adding a section moves this count the same turn it moves the screen.
        /// </summary>
        private static int SectionCount() =>
            Enum.GetValues(typeof(DripKingsTabletView.ClassifiedsSection)).Length - 1;

        /// <summary>How many rows the FREE ROAM index draws, counted the same way.</summary>
        private static int FreeRoamSectionCount() =>
            Enum.GetValues(typeof(DripKingsTabletView.FreeRoamSection)).Length - 1;

        /// <summary>How many rows the FOR SALE index draws, counted the same way.</summary>
        private static int CategoryCount() =>
            Enum.GetValues(typeof(DripKingsTabletView.ForSaleCategory)).Length - 1;

        /// <summary>
        /// Walks every page of a list of <paramref name="count"/> items and proves the pages
        /// are a partition of it: every item is drawn, on exactly one page, in order, and no
        /// page draws past the end.
        ///
        /// <para>This is the assertion that replaced "the catalogue fits one page". The old
        /// one could only be satisfied by not adding listings; this one is satisfied by the
        /// screen being able to show them, which is the property the item was about.</para>
        /// </summary>
        private static void PagingReaches(int count, int capacity, string what)
        {
            int pages = ListPaging.PageCount(count, capacity);
            var seen = new bool[count < 0 ? 0 : count];
            int drawn = 0;

            for (int page = 0; page < pages; page++)
            {
                int first = ListPaging.FirstRow(page, count, capacity);
                int rows = ListPaging.RowsOnPage(page, count, capacity);

                Check(rows <= capacity,
                    what + ": page " + (page + 1) + " draws no more rows than fit - " + rows +
                    " against a capacity of " + capacity);
                Check(first + rows <= count,
                    what + ": page " + (page + 1) + " draws nothing past the end of the list");

                for (int slot = 0; slot < rows; slot++)
                {
                    int index = first + slot;
                    Check(!seen[index],
                        what + ": item " + index + " is drawn on one page only");
                    seen[index] = true;
                    drawn++;
                }
            }

            Check(drawn == count,
                what + ": paging reaches every item - " + drawn + " of " + count +
                " drawn across " + pages + " page" + (pages == 1 ? "" : "s"));
        }

        /// <summary>
        /// The same proof swept across counts no catalogue has yet, which is the point of it:
        /// today every list is one page long, so a sweep of the real counts alone would check
        /// the one case that cannot go wrong. Nought through three pages' worth, plus the
        /// boundaries either side of each page's end, where an off-by-one lives.
        /// </summary>
        private static void PagingCovers(int capacity, string what)
        {
            for (int count = 0; count <= capacity * 3 + 2; count++)
                PagingReaches(count, capacity, what + " of " + count);

            // A page index from outside the list is clamped back into it rather than read as
            // an empty page, which is what keeps a shrinking catalogue from stranding a
            // reader. Checked at both ends, because only one of them is reachable by pressing
            // a button and the other arrives from a list that got shorter.
            Check(ListPaging.ClampPage(-5, capacity * 2, capacity) == 0,
                what + ": a page before the first clamps to the first");
            Check(ListPaging.ClampPage(99, capacity * 2, capacity) ==
                    ListPaging.PageCount(capacity * 2, capacity) - 1,
                what + ": a page past the last clamps to the last");
            Check(ListPaging.PageCount(0, capacity) == 1,
                what + ": an empty list is one empty page, not none");
            Check(ListPaging.RowsOnPage(0, 0, capacity) == 0,
                what + ": an empty list draws no rows");
            Check(!ListPaging.HasPrevious(0, capacity * 2, capacity),
                what + ": the first page has nothing before it");
            Check(!ListPaging.HasNext(ListPaging.PageCount(capacity * 2, capacity) - 1,
                    capacity * 2, capacity),
                what + ": the last page has nothing after it");
        }

        private static void Clear(RectTransform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);
        }

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException(label);
            assertions++;
        }
    }
}
#endif
