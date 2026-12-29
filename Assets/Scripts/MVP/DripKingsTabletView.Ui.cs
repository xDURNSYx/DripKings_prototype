using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DripKings.MVP
{
    /// <summary>
    /// The tablet's screens, drawn into a rect the menu owns. Rebuilt whole on every state
    /// change, because the slate is small and entirely described by the save data.
    /// </summary>
    public sealed partial class DripKingsTabletView
    {
        /// <param name="driveOut">
        /// Leaves the tablet for the chosen course, and says whether it went. Handed in for
        /// the reason <paramref name="buyPaint"/> is: the hub is the only screen in the game
        /// that loads a scene, and a tablet page that loaded one itself would be a second
        /// place the build check and the pause state are dealt with. A <c>Func&lt;bool&gt;</c>
        /// rather than an <c>Action</c> because the route can refuse - a course missing from
        /// this build - and a button that refuses in silence is the dead end the cue table
        /// exists to stop. Null in a headless render, which draws the control and presses
        /// nothing.
        /// </param>
        internal void Render(RectTransform root, Func<int, bool> buyPaint, Func<bool> driveOut)
        {
            DripKingsUi.Panel(root, "Tablet Frame", 92f, 172f, 1096f, 450f,
                new Color32(5, 9, 17, 255));
            DripKingsUi.Panel(root, "Tablet Screen", 100f, 181f, 1080f, 430f,
                DripKingsUi.Screen);
            DripKingsUi.Panel(root, "Tablet Rule", 100f, 181f, 1080f, 4f, DripKingsUi.Gold);

            DripKingsUi.Label(root, "Tablet Title", 133f, 197f, 520f, 35f,
                "DK  /  DRIP KINGS TABLET", 24, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft,
                FontStyles.Bold, false);
            DripKingsUi.Label(root, "Credits", 787f, 199f, 208f, 32f,
                ClassifiedsMarket.Credits + " CREDITS", 18, DripKingsUi.Gold,
                TextAlignmentOptions.MidlineRight, FontStyles.Bold, false);

            // The bug-report button sits in the header rather than on the home screen, and
            // that placement is the point rather than a space-saving compromise: a report
            // names the screen the tester was looking at when they pressed it, which it
            // cannot do if the tester has to walk back to the launcher first - by then the
            // honest answer to "where were you" is "the home screen". The gap between the
            // title and the credits is the one slot free on every page in every build.
            DripKingsUi.SmallButton(root, "Report Bug", 657f, 197f, 128f, 33f,
                FeedbackReport.ButtonLabel, FileBugReport);

            if (!AtHome)
                DripKingsUi.SmallButton(root, "Home", 1011f, 197f, 141f, 33f, "HOME", GoHome);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (AtHome)
                DripKingsUi.SmallButton(root, "Dev Credits", 1001f, 197f, 153f, 33f,
                    "DEV +1000 CR", AddTestCredits);
#endif

            DripKingsUi.Panel(root, "Tablet Hairline", 124f, ContentCeilingY, 1032f, 1f,
                DripKingsUi.Hairline);

            // Every page draws into its own node rather than straight onto the slate, and
            // that node is what lets the gate see cramping. The chrome above and below it -
            // the frame, the screen, the footer rule and the notice line under the rule -
            // legitimately reaches past the bottom of the content area, so a walk measuring
            // the slate as a whole would have to carry a list of names to excuse. With the
            // page in a node of its own the rule is a statement about a subtree: nothing a
            // page draws may fall outside the content area. A full-size node, so every
            // coordinate on every page below still means what it meant.
            RectTransform page = DripKingsUi.Fill(root, PageNodeName);

            if (AtHome) DrawHome(page);
            else
            {
                switch (CurrentApp)
                {
                    case App.DBay: DrawMarket(page); break;
                    case App.DepBoys: DrawService(page, buyPaint); break;
                    case App.DAutoZone: DrawPartsStore(page); break;
                    case App.Jobs: DrawJobs(page); break;
                    case App.Gazette: DrawGazette(page); break;
                    case App.Classifieds: DrawClassifieds(page); break;
                    case App.FreeRoam: DrawFreeRoam(page, driveOut); break;
                }
            }

            DripKingsUi.Panel(root, "Tablet Footer Rule", 126f, FooterRuleY, 1028f, 1f,
                new Color(1f, 1f, 1f, 0.16f));
            DripKingsUi.Label(root, "Tablet Notice", 145f, 576f, 990f, 28f, notice, 15,
                DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
        }

        // ------------------------------------------------------------------------- home

        private void DrawHome(RectTransform root)
        {
            DripKingsUi.Label(root, "Home Heading", 147f, 259f, 1000f, 39f,
                "YOUR STREET. YOUR BUSINESS. YOUR APPS.", 23, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);

            // Every tile is named from AppTitle and AppSubtitle rather than from a literal
            // here, and the tiles themselves now come from DripKingsTabletView.LauncherApps
            // rather than being typed one per line. That is the third piece of the
            // CLASSIFIEDS item: D-BAY, DAUTO ZONE and DK JOBS are off the launcher and
            // reached through the tree, so what a player can press had to stop being a thing
            // this file knows on its own. See LauncherApps for why the gate needed that.
            //
            // The squeeze piece 1 wrote about is over. Three tiles fit in one row where six
            // did not fit in two, so the slot the tester panel takes is the first free one
            // after the tiles rather than a slot bought off a tile - and the statement that
            // credits have no real-world value is no longer competing for space with an app.
            App[] apps = LauncherApps();
            for (int i = 0; i < apps.Length && i < TileCapacity; i++)
                AppTile(root, TileX(i), TileY(i), apps[i], TileTint(apps[i]));

            // The tester top-up in a beta player, "MORE APPS COMING" in every other build,
            // and in the first slot the tiles left free either way. Which slot that is now
            // follows from how many apps the launcher offers, so retiring an app moves the
            // panel up instead of leaving a hole where the app was.
            int slot = Mathf.Min(apps.Length, TileCapacity - 1);
            if (TesterCredits.Available) DrawTesterCredits(root, TileX(slot), TileY(slot));
            else DrawMoreApps(root, TileX(slot), TileY(slot));

            // The nudge sits in the strip between the second row of tiles and the footer
            // rule, not in the notice line below it: the notice carries the scope statement
            // and this screen's own feedback, and a cue that overwrote either would be
            // trading one piece of information for another. See PlayerCues.
            PlayerCues.Cue cue = PlayerCues.For(PlayerCues.Place.Tablet);
            if (cue != null)
                DripKingsUi.Label(root, "Home Cue", 155f, 545f, 1000f, 24f, cue.Text, 15,
                    DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Normal,
                    false);
        }

        /// <summary>
        /// How many tiles the launcher has room for: two rows of three, which run to the cue
        /// strip at 545 and the footer rule at 572. Stated as a number the gate can read, the
        /// way <see cref="TabCapacity"/> and <see cref="NavRowCapacity"/> are, so a seventh
        /// app fails the suite rather than being drawn through the rule.
        /// </summary>
        public const int TileCapacity = 6;

        /// <summary>How many tiles sit in a row, and the grid they sit on.</summary>
        public const int TileColumns = 3;

        private const float TileLeft = 155f;
        private const float TileTop = 308f;
        private const float TileStepX = 336f;
        private const float TileStepY = 126f;

        /// <summary>One tile's size, which the panel in a free slot borrows.</summary>
        public const float TileWidth = 316f;

        /// <summary>One tile's height.</summary>
        public const float TileHeight = 108f;

        /// <summary>Where a launcher slot sits, counted left to right and then down.</summary>
        public static float TileX(int slot) => TileLeft + (slot % TileColumns) * TileStepX;

        /// <summary>The row a launcher slot sits on.</summary>
        public static float TileY(int slot) => TileTop + (slot / TileColumns) * TileStepY;

        /// <summary>
        /// The lowest point a tile reaches, derived so the gate's footer-rule assertion and
        /// this grid cannot drift apart - the arrangement <see cref="NavRowsBottom"/> has.
        /// </summary>
        public static float TilesBottom => TileY(TileCapacity - 1) + TileHeight;

        /// <summary>
        /// The accent stripe down a tile's left edge. Per app rather than per slot, so a tile
        /// keeps its colour when the app above it on the launcher is retired.
        /// </summary>
        private static Color TileTint(App app)
        {
            switch (app)
            {
                case App.Classifieds: return new Color32(59, 107, 153, 255);
                case App.DepBoys: return new Color32(161, 91, 62, 255);
                case App.DAutoZone: return new Color32(85, 132, 96, 255);
                case App.Jobs: return new Color32(99, 82, 149, 255);
                case App.Gazette: return new Color32(139, 108, 58, 255);
                // Its own stripe rather than the default, which is CLASSIFIEDS' blue: two
                // tiles in the same colour on the same row is the kind of thing nothing in
                // this project measures, since the layout walk reads rects and not pixels.
                case App.FreeRoam: return new Color32(62, 128, 134, 255);
                default: return new Color32(59, 107, 153, 255);
            }
        }

        /// <summary>
        /// What stands in the first free slot in a build with no tester top-up. Decoration,
        /// which is why the tester panel is allowed to take the slot from it.
        /// </summary>
        private static void DrawMoreApps(RectTransform root, float x, float y)
        {
            DripKingsUi.Panel(root, "More Apps", x + 2f, y + 9f, 318f, 97f,
                new Color(0.15f, 0.20f, 0.29f, 0.50f));
            DripKingsUi.Label(root, "More Apps Title", x + 16f, y + 20f, 283f, 47f,
                "MORE APPS COMING", 19, DripKingsUi.Muted, TextAlignmentOptions.Center,
                FontStyles.Bold);
            DripKingsUi.Label(root, "More Apps Note", x + 13f, y + 69f, 290f, 23f,
                "Clubs · GPS · Racing events", 14, DripKingsUi.Muted,
                TextAlignmentOptions.Center);
        }

        /// <summary>
        /// The beta tester top-up, drawn in the slot "MORE APPS COMING" has in every other
        /// build. The two notices sit above the button rather than in the footer notice
        /// line: the footer carries this screen's feedback and is overwritten by the next
        /// thing that happens, and a statement that credits have no real-world value is not
        /// a statement that may scroll away a moment after it is read. Every word comes from
        /// <see cref="TesterCredits"/> so the panel cannot spell the scope line its own way.
        ///
        /// <para>Drawn against a slot rather than at a fixed corner, because which slot is
        /// free now follows from how many apps the launcher offers - see <c>DrawHome</c>.</para>
        /// </summary>
        private void DrawTesterCredits(RectTransform root, float x, float y)
        {
            DripKingsUi.Panel(root, "Tester Credits Panel", x + 2f, y + 9f, 318f, 97f,
                new Color(0.15f, 0.20f, 0.29f, 0.50f));
            DripKingsUi.Label(root, "Tester Credits Title", x + 16f, y + 15f, 290f, 20f,
                TesterCredits.PanelTitle, 15, DripKingsUi.Gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Tester Credits Value Note", x + 16f, y + 34f, 290f, 16f,
                TesterCredits.ValueNotice, 11, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            DripKingsUi.Label(root, "Tester Credits Beta Note", x + 16f, y + 50f, 290f, 16f,
                TesterCredits.BetaNotice, 11, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            DripKingsUi.SmallButton(root, "Tester Credits Button", x + 16f, y + 71f, 290f, 28f,
                TesterCredits.ButtonLabel, GrantTesterCredits);
        }

        private void GrantTesterCredits()
        {
            SetNotice(TesterCredits.Grant()
                ? TesterCredits.GrantedNotice
                : TesterCredits.RefusedNotice);
        }

        /// <summary>
        /// Where the tester was standing, for the report to state. Built from the page in
        /// view rather than from the app enum alone, so a report filed from the launcher
        /// says so instead of naming whichever app was opened last.
        /// </summary>
        internal string FeedbackPlace =>
            "TABLET / " + (AtHome ? "HOME" : CurrentApp.ToString().ToUpperInvariant());

        /// <summary>
        /// Files a report and says what became of it. The notice is the only feedback a
        /// press gets, so it distinguishes a report that reached the clipboard from one
        /// that reached nothing: a tester told their report was filed stops reporting it.
        /// </summary>
        private void FileBugReport() =>
            SetNotice(FeedbackReport.Submit(FeedbackPlace).Notice);

        private void AppTile(RectTransform root, float x, float y, App app, Color tint)
        {
            string title = AppTitle(app);
            string subtitle = AppSubtitle(app);
            DripKingsUi.Panel(root, title + " Tile", x, y, TileWidth, TileHeight,
                DripKingsUi.Tile);
            DripKingsUi.Panel(root, title + " Accent", x, y, 9f, TileHeight, tint);
            DripKingsUi.Label(root, title + " Title", x + 21f, y + 13f, 277f, 44f, title, 28,
                DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, title + " Subtitle", x + 21f, y + 55f, 280f, 28f, subtitle,
                15, DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            DripKingsUi.SmallButton(root, title + " Open", x + 227f, y + 72f, 78f, 28f, "OPEN",
                () => OpenApp(app));
        }

        // ----------------------------------------------------------------- content area

        /// <summary>
        /// The bottom of the content area: the rule the notice line sits under. Nothing a
        /// page draws may reach past it, which is now measured rather than remembered — see
        /// <c>DripKings.EditorTools.TabletLayoutSmokeTests</c>, which renders every page and
        /// walks the rects it produced.
        /// </summary>
        public const float FooterRuleY = 572f;

        /// <summary>
        /// The top of the content area: the hairline under the slate's own header, where the
        /// title, the credit balance and the bug-report button live. A page drawn over that
        /// header is the same failure as a row drawn through the footer rule, and the same
        /// walk catches it.
        /// </summary>
        public const float ContentCeilingY = 241f;

        /// <summary>
        /// The node every page draws into. Named here rather than at the one call site
        /// because the gate has to find it: the whole point of the node is that what a page
        /// drew can be told apart from the chrome drawn around it.
        /// </summary>
        public const string PageNodeName = "Tablet Page";

        // ---------------------------------------------------------------------- catalogs

        /// <summary>
        /// How many catalogue rows one page of a list draws: as many of them as fit between
        /// <c>RowTop</c> and <see cref="RowCeilingY"/>, worked out rather than written down.
        ///
        /// <para><b>This was a literal 3 and it is now a derivation, which is the item in one
        /// line.</b> It read as a number the gate could check, but what the gate checked was
        /// that the catalogues were short enough for it - three separate assertions saying a
        /// catalogue fits one page, which is a tripwire against the data rather than a
        /// statement about the screen. Two lists clamped to it with a <c>Mathf.Min</c>, which
        /// hid any listing past the third, and three screens ignored it and drew every
        /// listing, which would have run a fourth through the footer rule. Both are the same
        /// mistake: a window computed where the rows are drawn.</para>
        ///
        /// <para>Every list now draws a window from <see cref="ListPaging"/> and carries a
        /// pager, so a fourth listing lands on a second page instead of being hidden, drawn
        /// through the rule, or failing a suite. What the gate checks now is the other
        /// direction: that paging reaches every listing there is.</para>
        /// </summary>
        public static int CatalogRowCapacity =>
            ListPaging.RowCapacity(RowTop, RowStep, RowHeight, RowCeilingY);

        private const float RowTop = 340f;
        private const float RowStep = 66f;

        /// <summary>
        /// How tall one catalogue row is. Named rather than left as the 61 typed into each of
        /// the three row panels, because it is half of what decides how many of them fit.
        /// </summary>
        private const float RowHeight = 61f;

        // ------------------------------------------------------------------------ pager

        /// <summary>
        /// The column every row's action button sits in - BUY, WORK, SELL - and now the
        /// column the pager sits in under them. Reused rather than chosen, so the control
        /// that turns a page lines up with the controls that act on a row.
        /// </summary>
        public const float PagerX = 896f;

        /// <summary>The pager's own width, which is one action button's.</summary>
        public const float PagerWidth = 205f;

        /// <summary>Where the pager strip sits, and how tall it is.</summary>
        public const float PagerY = 539f;

        /// <summary>The pager's height.</summary>
        public const float PagerHeight = 30f;

        /// <summary>
        /// The gap a row keeps clear of the pager strip below it.
        /// </summary>
        public const float PagerGap = 6f;

        /// <summary>
        /// The lowest point a row of any list may reach: the top of the pager strip, less the
        /// gap. Derived rather than typed, which is the whole point of it - before this, the
        /// row capacity was a literal 3 with the arithmetic that justified it written out in
        /// the comment beside it, and three screens drew every listing and trusted the
        /// catalogue to stay short of it.
        ///
        /// <para>The ceiling is the pager strip rather than the footer rule, because every
        /// list that can page has to leave room for the thing that pages it. The rule is
        /// still what the strip itself is held above.</para>
        /// </summary>
        public static float RowCeilingY => PagerY - PagerGap;

        /// <summary>
        /// The lowest point the pager strip reaches, derived so the gate's footer-rule
        /// assertion and this geometry cannot drift apart - the same arrangement
        /// <see cref="NavRowsBottom"/> has.
        /// </summary>
        public static float PagerBottom => PagerY + PagerHeight;

        /// <summary>Where a notice line under a list starts.</summary>
        public const float NoticeX = 168f;

        /// <summary>The gap a notice line keeps clear of the pager strip beside it.</summary>
        public const float NoticeGap = 12f;

        /// <summary>
        /// How wide a notice line under a list may be drawn. Two widths, not one, and the
        /// conditional is deliberate: a notice shares the strip's band, so while a list pages
        /// it has to stop short of the pager, and while it does not there is no reason to
        /// narrow it.
        ///
        /// <para>A single narrow width would have been cleaner and is the wrong call here.
        /// These notices are drawn with wrapping off, so a line longer than its rect spills
        /// past it silently - the day-work board's notice already does, at roughly 1,070
        /// pixels of glyphs in a 950-wide rect - and narrowing every notice to make room for
        /// a pager that no list needs today would widen an overflow nobody has asked for to
        /// pay for a control nobody would see.</para>
        /// </summary>
        public static float NoticeWidth(bool paging, float full) =>
            paging ? PagerX - NoticeGap - NoticeX : full;

        /// <summary>
        /// How long each list is. Read off the catalogues rather than written down, so a
        /// listing added anywhere moves the pager the same turn it moves the screen.
        /// </summary>
        public static int ListCount(PagedList list)
        {
            switch (list)
            {
                case PagedList.DBayCars: return CarCatalog.Count;
                case PagedList.DayWork: return DayWork.Count;
                // The board, not the table behind it: a business that is not listed today is
                // not a row this page draws, and one that has been bought is not either. So
                // this count falls and rises with the date, which is the one thing no other
                // list here does - see the note on PagedList.
                case PagedList.Business: return PropertyListings.AvailableCount;
                // The lease board, which moves with the date like the sale board above it and
                // also with what the player owns: a business bought stops being leasable and
                // starts being lettable, which is a row either way.
                case PagedList.Lease: return PropertyLeases.RowCount;
                // The loaner and then every car the player owns. The loaner is a row because
                // it is a vehicle - it has a body, takes parts, bends and mends, and
                // CarOwnership.TryDrive("") is the verb that hands it back - and because
                // without it a save that owns nothing would draw an empty page on the one
                // screen whose job is to say what you are driving. Roster() is owned cars
                // only, which is why this is a count and not Roster().Length.
                case PagedList.FreeRoamCars: return CarOwnership.Count + 1;
                // The counter, which is fixed: three cars whatever the save says. Read off
                // the fleet rather than written down anyway, for the reason every count here
                // is - the pager exists so that a fourth car is a data change and not a
                // screen change.
                case PagedList.RentalCars: return RentalCars.Count;
                default: return ClassifiedsMarket.PartCount;
            }
        }

        /// <summary>
        /// How many rows each list's screen can draw. The fitting counter has its own row
        /// geometry - shorter rows, a smaller step, and a paint block above them - so it gets
        /// its own derivation rather than borrowing the catalogue's.
        /// </summary>
        public static int ListCapacity(PagedList list) =>
            list == PagedList.DepBoysFitting ? FittingRowCapacity : CatalogRowCapacity;

        /// <summary>
        /// The pager strip: a page back, which page of how many, and a page forward. Drawn
        /// only for a list that has more than one page, so neither button is ever a control
        /// that refuses - the rule this project has now applied to DEV REFILL in a release
        /// player, to a round that is not going, and to a part DEP BOYS would not fit.
        /// </summary>
        private void PagerStrip(RectTransform root, string name, PagedList list)
        {
            int count = ListCount(list);
            int capacity = ListCapacity(list);
            if (ListPaging.PageCount(count, capacity) < 2) return;

            int page = PageOf(list);
            PagedList which = list;

            if (ListPaging.HasPrevious(page, count, capacity))
                DripKingsUi.SmallButton(root, name + " Prev", PagerX, PagerY, 60f,
                    PagerHeight, "< PREV", () => TurnPage(which, -1));

            DripKingsUi.Label(root, name + " Page", PagerX + 64f, PagerY + 1f, 77f,
                PagerHeight - 2f, ListPaging.Label(page, count, capacity), 14,
                DripKingsUi.Muted, TextAlignmentOptions.Center, FontStyles.Bold, false);

            if (ListPaging.HasNext(page, count, capacity))
                DripKingsUi.SmallButton(root, name + " Next", PagerX + PagerWidth - 60f,
                    PagerY, 60f, PagerHeight, "NEXT >", () => TurnPage(which, 1));
        }

        /// <summary>Whether a list is long enough to need its pager drawn.</summary>
        private static bool Pages(PagedList list) =>
            ListPaging.PageCount(ListCount(list), ListCapacity(list)) > 1;

        /// <summary>
        /// How many page tabs fit in the gap right of an app heading, and the geometry they
        /// sit on. Spelled here rather than as literals in each app that grew a second page,
        /// because DK JOBS has just grown a third and three apps were already repeating the
        /// same two numbers - the drift <see cref="PageTab"/> itself was factored out to stop,
        /// met one level up.
        ///
        /// <para>The capacity is what the heading leaves room for: <see cref="Header"/>'s own
        /// title rect now stops short of the leftmost tab, so a fourth tab would have to be
        /// drawn over the app's name. Read by the gate, as <see cref="CatalogRowCapacity"/>
        /// is, so a fourth page fails the suite rather than being found in a screenshot.</para>
        /// </summary>
        public const int TabCapacity = 3;

        /// <summary>Where the rightmost tab sits, and where the row of them is.</summary>
        public const float TabRightmost = 1017f;

        /// <summary>The row of tabs, in the gap beside an app heading.</summary>
        public const float TabRow = 262f;

        /// <summary>One tab's width, and the step between two of them.</summary>
        public const float TabWidth = 100f;

        /// <summary>The step between tabs: a tab's width and the gap after it.</summary>
        public const float TabStep = 112f;

        /// <summary>
        /// Where a tab sits, counted from the right. Slot 0 is the rightmost, which is the
        /// page an app opened on before it had tabs at all.
        /// </summary>
        public static float TabX(int slotFromRight) => TabRightmost - slotFromRight * TabStep;

        /// <summary>The left edge of the leftmost tab an app may draw.</summary>
        public static float LeftmostTabX => TabX(TabCapacity - 1);

        /// <summary>The gap the heading keeps clear of the leftmost tab.</summary>
        public const float HeaderTitleGap = 12f;

        /// <summary>
        /// How wide an app's name may be drawn: up to the leftmost tab, less the gap. Derived
        /// rather than typed, so adding a page and moving the tab row cannot leave a heading
        /// rect reaching underneath the tabs.
        /// </summary>
        public static float HeaderTitleWidth => LeftmostTabX - HeaderTitleGap - 150f;

        // -------------------------------------------------------------------- nav rows

        /// <summary>
        /// How many nav rows a menu page may draw, and the geometry they sit on.
        ///
        /// <para>A second row geometry beside <see cref="CatalogRowCapacity"/> rather than a
        /// reuse of it, because the two measure different things: a catalogue row carries a
        /// price, a badge and up to three buttons and is 66 apart, while a nav row carries a
        /// name and one button and is 48. Five of these fit where three of those do, which is
        /// the whole reason CLASSIFIEDS can be a tree at all - its five sections would not fit
        /// as catalogue rows and cannot fit as tabs, which cap at
        /// <see cref="TabCapacity"/>.</para>
        ///
        /// <para>Stated as a number the gate can read, as the catalogue capacity is: the last
        /// row runs to <c>330 + 4*48 + 42 = 564</c> against a footer rule at 572, so a sixth
        /// section needs a page to go on before it is added rather than being discovered as a
        /// row drawn through the rule.</para>
        /// </summary>
        public const int NavRowCapacity = 5;

        private const float NavRowTop = 330f;
        private const float NavRowStep = 48f;
        private const float NavRowHeight = 42f;

        /// <summary>Where a nav row sits, counted from the top of the menu.</summary>
        public static float NavRowY(int slot) => NavRowTop + slot * NavRowStep;

        /// <summary>
        /// The lowest point any nav row reaches, derived rather than typed so the gate's
        /// footer-rule assertion and this geometry cannot drift apart.
        /// </summary>
        public static float NavRowsBottom => NavRowY(NavRowCapacity - 1) + NavRowHeight;

        private void DrawMarket(RectTransform root)
        {
            Header(root, AppTitle(App.DBay), CurrentSection == DBaySection.Cars
                ? "Pre-built cars listed by local sellers. Prices are asking prices."
                : "Buy local classified parts; seller postings are coming later.");
            SectionTab(root, "Cars Tab", TabX(1), TabRow, DBaySection.Cars, "CARS");
            SectionTab(root, "Parts Tab", TabX(0), TabRow, DBaySection.Parts, "PARTS");

            if (CurrentSection == DBaySection.Cars) DrawCarListings(root);
            else DrawCatalog(root, true, PagedList.DBayParts);
        }

        /// <summary>
        /// One of D-BAY's two page buttons, in the gap to the right of the app heading. The
        /// page in view is drawn in gold and still pressable, so a tap that changes nothing
        /// is harmless rather than a dead control.
        /// </summary>
        private void SectionTab(RectTransform root, string name, float x, float y,
            DBaySection section, string label) =>
            PageTab(root, name, x, y, CurrentSection == section, label,
                () => OpenDBaySection(section));

        /// <summary>
        /// One page button, in the gap to the right of an app heading. Shared by D-BAY and
        /// DK JOBS rather than written twice: the second app to grow a second page is where a
        /// copied tab row starts drifting from the first.
        /// </summary>
        private static void PageTab(RectTransform root, string name, float x, float y,
            bool selected, string label, UnityEngine.Events.UnityAction onClick)
        {
            DripKingsUi.Panel(root, name + " Marker", x, y + 34f, TabWidth, 3f,
                selected ? DripKingsUi.Gold : DripKingsUi.Hairline);
            DripKingsUi.SmallButton(root, name, x, y, TabWidth, 32f, label, onClick);
        }

        /// <summary>
        /// The cars for sale, and the cars already bought. A row carries the seller's line,
        /// the car's condition in words, and either the asking price with a button that pays
        /// it or, once the car is the player's, the dealer's offer with a button that takes it
        /// and either a button that takes the wheel or a mark saying they are already in it.
        ///
        /// <para>A row doubles as the player's own garage entry, which is why selling is here
        /// rather than on a page of its own: it is the one screen in the game where a car
        /// appears at all, and an escape hatch on a screen nobody opens is not a hatch. The
        /// consequence worth naming is that a car whose listing left the paper would have no
        /// row and so no way out; nothing withdraws a listing today, and the day something
        /// does, this screen needs a fleet of its own rather than a borrowed one.</para>
        ///
        /// Every figure comes from <see cref="CarCatalog"/> — the price, the words for the
        /// condition, the count of rows — so the screen cannot price a car its own way or
        /// describe the same condition differently from whatever shows an owned car later.
        /// </summary>
        private void DrawCarListings(RectTransform root)
        {
            int page = PageOf(PagedList.DBayCars);
            int capacity = ListCapacity(PagedList.DBayCars);
            int first = ListPaging.FirstRow(page, CarCatalog.Count, capacity);
            int rows = ListPaging.RowsOnPage(page, CarCatalog.Count, capacity);

            // The slot is where the row is drawn and the index is which listing it draws.
            // Keeping the two apart is what lets a listing past the third be reached at all;
            // the row still carries the listing's own index in its name, so a failure names
            // the car rather than the slot it happened to land in.
            for (int slot = 0; slot < rows; slot++)
            {
                int i = first + slot;
                CarCatalog.Listing listing = CarCatalog.Get(i);
                int index = i;
                bool owned = CarOwnership.Owns(listing.Id);
                bool driving = owned && CarOwnership.ActiveCarId == listing.Id;
                float y = RowTop + slot * RowStep;
                DripKingsUi.Panel(root, "Car " + i, 154f, y, 970f, RowHeight, DripKingsUi.Tile);
                DripKingsUi.Label(root, "Car Name " + i, 171f, y + 5f, 520f, 30f, listing.Name,
                    21, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold,
                    false);
                DripKingsUi.Label(root, "Car Note " + i, 171f, y + 34f, 620f, 22f,
                    listing.Description, 14, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
                // The body goes beside the condition because the parts page is now sorted by
                // it: a player cannot be expected to match "Coupes only" against a car whose
                // shape no screen ever told them.
                DripKingsUi.Label(root, "Car Condition " + i, 742f, y + 34f, 160f, 22f,
                    CarCatalog.BodyLabel(listing.Body) + " - " + CarCatalog.ConditionLabel(i),
                    14, DripKingsUi.Muted, TextAlignmentOptions.MidlineRight, FontStyles.Normal,
                    false);
                if (owned)
                {
                    // The row the player owns carries both halves of what they can do with
                    // it, so the one button slot becomes two. SELL comes first because it is
                    // the escape hatch: a player reading this row because they are broke is
                    // looking for the thing that pays, not the thing that changes which car
                    // they are sitting in.
                    DripKingsUi.SmallButton(root, "Sell Car " + i, 896f, y + 12f, 100f, 38f,
                        "SELL " + CarOwnership.SellBackPriceOf(listing.Id) + " CR",
                        () => SellCar(listing.Id, listing.Name));

                    if (driving)
                        DripKingsUi.Label(root, "Car Owned " + i, 1001f, y + 11f, 100f, 39f,
                            "DRIVING", 15, DripKingsUi.Gold, TextAlignmentOptions.Center,
                            FontStyles.Bold, false);
                    else
                        DripKingsUi.SmallButton(root, "Drive " + i, 1001f, y + 12f, 100f, 38f,
                            "DRIVE", () => DriveCar(listing.Id, listing.Name));
                }
                else
                    DripKingsUi.SmallButton(root, "Buy Car " + i, 896f, y + 12f, 205f, 38f,
                        "BUY " + CarCatalog.AskingPrice(i) + " CR",
                        () => BuyCar(index, listing.Name));
            }

            DripKingsUi.Label(root, "Cars Note", NoticeX, 543f,
                NoticeWidth(Pages(PagedList.DBayCars), 850f), 23f,
                "Each car is one car: a listing sells once, and a dealer buys back below " +
                "asking. Game credits only, no real-world value.", 14,
                DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            PagerStrip(root, "Cars", PagedList.DBayCars);
        }

        private void DrawPartsStore(RectTransform root)
        {
            Header(root, AppTitle(App.DAutoZone),
                "Retail parts catalog. Uses the same saved Garage inventory.");
            DrawCatalog(root, false, PagedList.DAutoZone);
        }

        /// <summary>
        /// The parts list, drawn for the car the player is actually in: the ones that fit
        /// first, the ones that do not still listed underneath and still buyable.
        ///
        /// <para><b>Weighted, not filtered, which is the item in one line.</b> Hiding a part
        /// that will not fit would make the wrong purchase impossible and the resale counter
        /// pointless. So the order leans and the row says so, and nothing stops the player
        /// paying for a part that will not go on — the row marks it before they do, and D-BAY
        /// buys it back after, at a loss.</para>
        ///
        /// <para>The order comes from <see cref="PartFitting.OrderForDrivenCar"/> and the row
        /// names keep the part's own index, so a row is still named after the part it draws
        /// rather than after the slot it landed in.</para>
        /// </summary>
        private void DrawCatalog(RectTransform root, bool classifieds, PagedList list)
        {
            int[] order = PartFitting.OrderForDrivenCar();
            int page = PageOf(list);
            int capacity = ListCapacity(list);
            int first = ListPaging.FirstRow(page, order.Length, capacity);
            int rows = ListPaging.RowsOnPage(page, order.Length, capacity);

            // The window is cut out of the fitment order, not out of the catalogue, which is
            // the one subtlety here. The order is a permutation of every listing weighted by
            // what fits the car being driven, so the page a part sits on moves when the
            // player changes car - which is the same promise the order itself makes, that
            // what fits is nearer the top. Paging a filtered list would have hidden a part a
            // player owns; paging a weighted one only reorders what they page through.
            for (int slot = 0; slot < rows; slot++)
            {
                int i = order[first + slot];
                var part = ClassifiedsMarket.GetPart(i);
                bool fits = PartFitting.FitsDrivenCar(i);
                // Same geometry as the car rows, off the same constants, so the capacity is
                // a true statement about both lists rather than about whichever one it was
                // written for.
                float y = RowTop + slot * RowStep;
                int index = i;
                DripKingsUi.Panel(root, "Part " + i, 154f, y, 970f, RowHeight, DripKingsUi.Tile);
                DripKingsUi.Label(root, "Part Name " + i, 171f, y + 5f, 520f, 30f, part.Name, 21,
                    DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Part Note " + i, 171f, y + 34f, 620f, 22f,
                    part.Description, 14, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
                // The same slot the car rows put a condition in, and for the same job: the
                // one fact about this row that decides whether buying it was a mistake.
                DripKingsUi.Label(root, "Part Fit " + i, 742f, y + 34f, 160f, 22f,
                    PartFitting.LabelForDrivenCar(i), 14,
                    fits ? DripKingsUi.Muted : DripKingsUi.Gold,
                    TextAlignmentOptions.MidlineRight, FontStyles.Normal, false);

                if (ClassifiedsMarket.OwnsPart(i))
                {
                    // An owned row carries the way out, exactly as an owned car's does. SELL
                    // is the recoverable half of the wrong-part item, and a player holding a
                    // part they cannot fit has no other screen to take it to.
                    DripKingsUi.SmallButton(root, "Sell Part " + i, 896f, y + 12f, 100f, 38f,
                        "SELL " + ClassifiedsMarket.PartSellBackPrice(i) + " CR",
                        () => SellPart(index, part.Name));
                    DripKingsUi.Label(root, "Owned " + i, 1001f, y + 11f, 100f, 39f,
                        ClassifiedsMarket.InstalledPart(i) ? "FITTED" : "OWNED", 15,
                        DripKingsUi.Gold, TextAlignmentOptions.Center, FontStyles.Bold, false);
                }
                else
                    DripKingsUi.SmallButton(root, "Buy " + i, 896f, y + 12f, 205f, 38f,
                        "BUY " + ClassifiedsMarket.PartPrice(i) + " CR",
                        () => BuyPart(index, part.Name));
            }

            if (classifieds)
                DripKingsUi.Label(root, "Classifieds Note", NoticeX, 543f,
                    NoticeWidth(Pages(list), 850f), 23f,
                    "Prototype listings only. Player-created advertisements are not connected.",
                    14, DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal,
                    false);

            PagerStrip(root, classifieds ? "Parts" : "Store Parts", list);
        }

        /// <summary>
        /// Pays the asking price for a car. The notice says which car is now the player's and
        /// whether they are in it, because a purchase that changes nothing visible is the one
        /// thing a button must not do.
        /// </summary>
        private void BuyCar(int index, string carName)
        {
            if (!CarOwnership.TryBuy(index))
            {
                SetNotice("Cannot buy " + carName + ": " +
                    CarCatalog.AskingPrice(index) + " CR asked, " +
                    ClassifiedsMarket.Credits + " CR in hand.");
                return;
            }

            string id = CarCatalog.Get(index).Id;
            SetNotice(CarOwnership.ActiveCarId == id
                ? carName + " bought. You are driving it."
                : carName + " bought. DRIVE on its row takes the wheel.");
        }

        /// <summary>
        /// Sells a car back to a dealer. The notice has three jobs, because all three are
        /// things a player would otherwise discover by looking for something that is gone:
        /// what the car fetched, that any fitted parts went with it, and which car they are
        /// sitting in now.
        /// </summary>
        private void SellCar(string id, string carName)
        {
            int offer = CarOwnership.SellBackPriceOf(id);
            bool wasDriving = CarOwnership.ActiveCarId == id;
            int parts = wasDriving ? ClassifiedsMarket.FittedPartCount : 0;

            if (!CarOwnership.TrySell(id))
            {
                SetNotice("Cannot sell " + carName + ": not yours to sell.");
                return;
            }

            string note = carName + " sold for " + offer + " CR";
            if (parts > 0)
                note += ", with " + parts + " fitted part" + (parts == 1 ? "" : "s") + " on it";
            note += ".";
            if (wasDriving)
                note += " Now driving " + CarOwnership.NameOf(CarOwnership.ActiveCarId) + ".";
            SetNotice(note);
        }

        /// <summary>Takes the wheel of a car the player already owns.</summary>
        private void DriveCar(string id, string carName)
        {
            SetNotice(CarOwnership.TryDrive(id)
                ? "Now driving " + carName + "."
                : "Cannot drive " + carName + ": not yours.");
        }

        /// <summary>
        /// Buys a part, fitting or not. The notice is where a wrong purchase is owned up to:
        /// telling a player to "install through DEP BOYS" a part that DEP BOYS will refuse is
        /// the dead-end pattern the cue table exists to stop, so a part that will not go on
        /// this car says what it needs and where it can be sold instead.
        /// </summary>
        private void BuyPart(int index, string partName)
        {
            if (!ClassifiedsMarket.BuyPart(index))
            {
                SetNotice("Cannot purchase " + partName + ": check credits or ownership.");
                return;
            }

            SetNotice(PartFitting.FitsDrivenCar(index)
                ? partName + " purchased. Install through DEP BOYS."
                : partName + " purchased, but it will not fit " +
                  CarOwnership.NameOf(CarOwnership.ActiveCarId) + ". " +
                  ClassifiedsMarket.FitmentLabel(index) + "; SELL on its row buys it back.");
        }

        /// <summary>
        /// Sells a part back. The notice carries what it fetched and, when it was fitted, that
        /// it has come off the car — a figure the player would otherwise find by noticing their
        /// car is worth less.
        /// </summary>
        private void SellPart(int index, string partName)
        {
            int offer = ClassifiedsMarket.PartSellBackPrice(index);
            bool wasFitted = ClassifiedsMarket.InstalledPart(index);

            if (!ClassifiedsMarket.SellPart(index))
            {
                SetNotice("Cannot sell " + partName + ": not yours to sell.");
                return;
            }

            SetNotice(partName + " sold for " + offer + " CR" +
                (wasFitted ? ", taken off the car." : "."));
        }

        // ----------------------------------------------------------------------- service

        private void DrawService(RectTransform root, Func<int, bool> buyPaint)
        {
            ServiceSection current = CurrentServiceSection;
            bool fitting = current == ServiceSection.Fitting;
            Header(root, "DEP BOYS", SubtitleFor(current));
            // The two tabs that were here keep their slots, and the booth takes the one that
            // was free. Slot 0 is the rightmost, so nothing that was already on this heading
            // moves a pixel - the cheapest way to add a page to an app the LAYOUT walk has
            // already measured.
            PageTab(root, "Paint Shop Tab", TabX(2), TabRow,
                current == ServiceSection.Paint, "BOOTH",
                () => OpenServiceSection(ServiceSection.Paint));
            PageTab(root, "Fitting Tab", TabX(1), TabRow, fitting, "FITTING",
                () => OpenServiceSection(ServiceSection.Fitting));
            PageTab(root, "Bodywork Tab", TabX(0), TabRow,
                current == ServiceSection.Bodywork, "BODY",
                () => OpenServiceSection(ServiceSection.Bodywork));

            if (current == ServiceSection.Bodywork)
            {
                DrawBodywork(root);
                return;
            }

            if (current == ServiceSection.Paint)
            {
                DrawPaintShop(root);
                return;
            }

            DripKingsUi.Panel(root, "Paint Row", 154f, 337f, 970f, 55f, DripKingsUi.Tile);
            if (!LocalGarage.IsValidPaint(selectedPaint))
                selectedPaint = LocalGarage.SavedPaintIndex;

            DripKingsUi.Label(root, "Paint Heading", 173f, 341f, 320f, 28f,
                "CUSTOM PAINT SHOP", 19, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft,
                FontStyles.Bold, false);
            DripKingsUi.Label(root, "Paint Preview", 173f, 366f, 330f, 20f,
                "PREVIEW: " + LocalGarage.PaintName(selectedPaint), 15, DripKingsUi.Gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            for (int i = 0; i < LocalGarage.PaintStyleCount; i++)
            {
                int index = i;
                DripKingsUi.Swatch(root, "Service Paint " + i, 539f + i * 65f, 348f, 53f, 32f,
                    LocalGarage.PaintColor(i), i == selectedPaint, () => SelectPaint(index));
            }

            if (LocalGarage.SavedPaintIndex == selectedPaint)
                DripKingsUi.Label(root, "Paint Applied", 904f, 348f, 199f, 32f,
                    "ALREADY APPLIED", 14, DripKingsUi.Gold, TextAlignmentOptions.Center,
                    FontStyles.Bold, false);
            else
                // The asking price rather than the catalogue price: a save that owns the booth
                // is charged for the paint and not for the job, and the button has to say so
                // or the purchase is a business whose effect a player cannot see.
                DripKingsUi.SmallButton(root, "Paint Buy", 908f, 347f, 195f, 36f,
                    "PAINT " + PaintShop.ResprayPrice + " CR", () => BuyPaint(buyPaint));

            int page = PageOf(PagedList.DepBoysFitting);
            int capacity = FittingRowCapacity;
            int count = ClassifiedsMarket.PartCount;
            int first = ListPaging.FirstRow(page, count, capacity);
            int rows = ListPaging.RowsOnPage(page, count, capacity);

            for (int slot = 0; slot < rows; slot++)
            {
                int i = first + slot;
                var part = ClassifiedsMarket.GetPart(i);
                float y = FittingRowTop + slot * FittingRowStep;
                int index = i;
                DripKingsUi.Panel(root, "Service Part " + i, 154f, y, 970f, FittingRowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Service Part Name " + i, 173f, y + 4f, 465f, 30f,
                    part.Name, 19, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft,
                    FontStyles.Bold, false);

                if (ClassifiedsMarket.InstalledPart(i))
                    DripKingsUi.Label(root, "Installed " + i, 893f, y + 6f, 208f, 30f,
                        "INSTALLED", 17, DripKingsUi.Gold, TextAlignmentOptions.Center,
                        FontStyles.Bold, false);
                else if (!ClassifiedsMarket.OwnsPart(i))
                    DripKingsUi.Label(root, "Not Owned " + i, 810f, y + 6f, 285f, 30f,
                        "BUY PART FIRST", 16, DripKingsUi.Muted, TextAlignmentOptions.Center,
                        FontStyles.Bold, false);
                // A part this car cannot take gets a reason instead of a button.
                // PayToInstall would refuse it, and a button that charges nothing and does
                // nothing is the dead control two runs have already gone and removed from
                // this project.
                else if (!PartFitting.FitsDrivenCar(i))
                    DripKingsUi.Label(root, "Wrong Fit " + i, 810f, y + 6f, 285f, 30f,
                        "WON'T FIT THIS CAR", 16, DripKingsUi.Gold, TextAlignmentOptions.Center,
                        FontStyles.Bold, false);
                else
                    DripKingsUi.SmallButton(root, "Install " + i, 875f, y + 5f, 220f, 34f,
                        // Reads the one question about the bill rather than asking after the
                        // shop: a player who has driven the miles fits a simple part
                        // themselves and should be told so, and a shop owner reads exactly
                        // what they read before.
                        (MechanicSkill.NoLabourCharge(i) ? "SELF-INSTALL " : "INSTALL ")
                        + ClassifiedsMarket.LaborPrice(i) + " CR",
                        () => InstallPart(index, part.Name));
            }

            PagerStrip(root, "Fitting", PagedList.DepBoysFitting);
        }

        /// <summary>The line under the app's name, per page.</summary>
        private static string SubtitleFor(ServiceSection section)
        {
            switch (section)
            {
                case ServiceSection.Bodywork:
                    return "Panel and bodywork. Parts and labour, quoted against the car you " +
                           "drive.";
                case ServiceSection.Paint:
                    return "The spray booth as a business: what it costs, what it charges, " +
                           "and what it has taken.";
                default:
                    return "Choose a visible paint color, or pay labor to install an owned " +
                           "part.";
            }
        }

        /// <summary>
        /// The spray booth: the listing that sells it, what it charges this save, and what it
        /// has taken since it changed hands.
        ///
        /// <para><b>Three rows on the careers page's own geometry</b>, because that is the
        /// page this listing would have been on if there had been room - 330, 410 and 490, the
        /// last running to 562 against a footer rule at 572. Copied rather than re-measured so
        /// the two business listings in this build read the same way.</para>
        ///
        /// <para><b>Every line comes from <see cref="PaintShop"/>.</b> What it costs, what a
        /// respray is asked of an owner against everybody else, what the booth has taken and
        /// how many jobs pay it off - the screen states none of them in its own words, so a
        /// re-priced booth cannot leave the page saying something the model does not.</para>
        ///
        /// <para><b>And the page says what the booth cannot do yet.</b> No build serves a
        /// demand day, so the takings row reads nought resprays for ever on a save that never
        /// runs the sweep - the hole the forecourt's "0 of N fills" sits in. Saying so on the
        /// page is the honest half of shipping it, and it is the difference between a readout
        /// with nothing behind it and a button that lies.</para>
        /// </summary>
        private void DrawPaintShop(RectTransform root)
        {
            const float rowTop = 330f;
            const float rowStep = 80f;
            const float rowHeight = 72f;

            // The deed heads the row and decides whether a BUY belongs on it; who runs the
            // booth decides what the line under it says, because that line is a price. Same
            // split as the forecourt's row on CAREERS, and for the same reason.
            bool owned = PaintShop.OwnsPaintShop;
            bool runsBooth = PaintShop.RunsPaintShop;

            // The booth is a listing on the property board like the other two, so its row is
            // drawn the same way the careers rows now are: a BUY only on the days it is on the
            // board, and otherwise the day it is back. See DrawCareers.
            int boothListing = PropertyListings.IndexOf("spray-booth");

            DripKingsUi.Panel(root, "Booth Row", 154f, rowTop, 970f, rowHeight,
                DripKingsUi.Tile);
            DripKingsUi.Label(root, "Booth Title", 170f, rowTop + 6f, 602f, 28f,
                owned
                    ? "YOUR SPRAY BOOTH"
                    : runsBooth ? "SPRAY BOOTH ON YOUR LEASE" : "SPRAY BOOTH FOR SALE",
                20, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Booth Note", 170f, rowTop + 36f, 700f, 24f,
                owned ? PaintShop.ForSaleNotice
                      : runsBooth
                          ? PropertyLeases.RunningNotice(boothListing)
                          : PropertyListings.WaitNotice(boothListing), 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            if (PropertyListings.IsAvailableToday(boothListing))
                DripKingsUi.SmallButton(root, "Buy Booth", 884f, rowTop + 19f, 213f, 36f,
                    "BUY " + PropertyListings.PriceOf(boothListing) + " CR",
                    () => BuyListing(boothListing));
            else
                DripKingsUi.Label(root, "Booth Owned", 884f, rowTop + 22f, 213f, 32f,
                    owned ? "BOOTH OWNED" : PropertyListings.StatusLabel(boothListing),
                    17, DripKingsUi.Gold, TextAlignmentOptions.Center,
                    FontStyles.Bold, false);

            float priceTop = rowTop + rowStep;
            DripKingsUi.Panel(root, "Booth Price Row", 154f, priceTop, 970f, rowHeight,
                DripKingsUi.Tile);
            DripKingsUi.Label(root, "Booth Price Title", 170f, priceTop + 6f, 602f, 28f,
                "A RESPRAY COSTS YOU  " + PaintShop.ResprayPrice + " CR", 19,
                DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Booth Price Note", 170f, priceTop + 36f, 930f, 24f,
                PaintShop.CounterNotice, 14, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            float takingsTop = rowTop + 2f * rowStep;
            DripKingsUi.Panel(root, "Booth Takings Row", 154f, takingsTop, 970f, rowHeight,
                DripKingsUi.Tile);
            DripKingsUi.Label(root, "Booth Takings Title", 170f, takingsTop + 6f, 602f, 28f,
                "THE BOOTH TODAY", 19, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft,
                FontStyles.Bold, false);
            DripKingsUi.Label(root, "Booth Takings Note", 170f, takingsTop + 34f, 930f, 36f,
                owned ? PaintShop.BoothNotice : PaintShop.TakingsNotice, 13,
                DripKingsUi.Muted, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        }

        // The booth's own purchase handler is gone with the other two: every press that buys a
        // business now goes through BuyListing, which is the board's one door. The sentence it
        // used to say - the one naming what a respray costs its owner afterwards - was the half
        // of it worth keeping and moved onto the listing itself rather than being dropped. See
        // PropertyListings.Listing.Bought.

        // --------------------------------------------------------------- fitting rows

        /// <summary>
        /// Where the fitting counter's parts rows start, how far apart they are, and how tall
        /// they are. Its own geometry rather than the catalogue's, because this page carries
        /// a paint block above the rows and so has less height to spend on them.
        ///
        /// <para><b>The rows moved to make room for the pager, and that is the one visible
        /// change on this page.</b> They sat at 404 and stepped by 54, which left the last of
        /// three running to 561 - under the footer rule at 572 but straight through the strip
        /// that turns the page. Starting at 392 and stepping by 48 puts the third row's foot
        /// at 532, clear of the strip, and keeps the capacity at three: the alternative was
        /// to leave the geometry alone and let this page hold two rows, which would have
        /// split today's three parts across two pages to buy a control nothing yet needs.</para>
        /// </summary>
        private const float FittingRowTop = 392f;

        /// <summary>The step between two fitting rows.</summary>
        private const float FittingRowStep = 48f;

        /// <summary>One fitting row's height.</summary>
        private const float FittingRowHeight = 44f;

        /// <summary>
        /// How many parts the fitting counter draws on one page, derived from its own rows
        /// against the same ceiling every other list is held to.
        /// </summary>
        public static int FittingRowCapacity =>
            ListPaging.RowCapacity(FittingRowTop, FittingRowStep, FittingRowHeight,
                RowCeilingY);

        /// <summary>
        /// The bodywork counter: what state the car being driven is in, what putting it right
        /// would cost split into parts and labour, and either a button that pays or the reason
        /// there is nothing to pay.
        ///
        /// <para>The quote is itemised rather than given as one figure, because the split is
        /// the item: a bill with a labour line on it is a bill an owner can see themselves
        /// saving, which is the garage economy the scope doc asks damage to feed. A shop owner
        /// reads "NONE, YOUR SHOP" where everyone else reads a charge.</para>
        ///
        /// <para>The page names the car it is quoting for. A quote is for the car in front of
        /// the counter, and parts bolted to another car in the fleet are not what a panel
        /// beater touches - so a player with two cars is told which one this is about rather
        /// than left to assume.</para>
        ///
        /// <para>A car with nothing wrong with it gets the reason and no button, and a player
        /// who cannot cover the bill gets the figure and no button, never a button that
        /// refuses. Both lines come from <see cref="CarRepair.WhyNoRepair"/>, so the counter
        /// cannot word a refusal the model would not give.</para>
        /// </summary>
        private void DrawBodywork(RectTransform root)
        {
            // The vehicle in front of the counter, hire included, and not the car in the
            // player's name - the same read the notice above this page makes, so the tile and
            // the page cannot name two different cars.
            string id = CarOwnership.DrivenVehicleId;

            DripKingsUi.Panel(root, "Body Row", 154f, 337f, 970f, 104f, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Body Car", 173f, 344f, 600f, 30f,
                CarOwnership.NameOf(id).ToUpperInvariant(), 21, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Body Condition", 173f, 374f, 540f, 26f,
                "CONDITION  " + CarRepair.ConditionLine(id), 17, DripKingsUi.Gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);

            // Beside the condition rather than under it, because the two are read together:
            // one is what is wrong with the car today and the other is what has already been
            // done about it. A rebuild count a player can only infer from a sale price is a
            // hidden charge, which is what this page exists not to have.
            DripKingsUi.Label(root, "Body History", 723f, 374f, 382f, 26f,
                CarRepair.HistoryLine(id), 15, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineRight, FontStyles.Normal, false);

            bool needed = CarRepair.NeedsRepair(id);
            DripKingsUi.Label(root, "Body Quote", 173f, 402f, 700f, 26f,
                needed ? CarRepair.BillLine(id) : "NO WORK OWING", 16,
                needed ? DripKingsUi.Cream : DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            string why = CarRepair.WhyNoRepair(id);
            if (why.Length == 0)
                DripKingsUi.SmallButton(root, "Repair", 875f, 391f, 230f, 38f,
                    "REPAIR  " + CarRepair.TotalBill(id) + " CR", RepairDrivenCar);
            else
                DripKingsUi.Label(root, "Body Why", 760f, 396f, 345f, 30f, why, 14,
                    DripKingsUi.Muted, TextAlignmentOptions.MidlineRight, FontStyles.Normal,
                    false);

            // What a repair does and does not do, said where a player reads it rather than
            // left to be inferred from a number moving. A wreck never ends a car, so the
            // second line is the one that matters to a player who cannot pay today.
            DripKingsUi.Label(root, "Body Note", 173f, 455f, 930f, 24f,
                "A repair puts the panels back to showroom and puts a rebuild on the car's "
                + "record. A rebuilt car books lower for good, down to a floor it never "
                + "passes.", 15, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            DripKingsUi.Label(root, "Body Note Two", 173f, 481f, 930f, 24f,
                "So mending one is never a way to make money. A damaged car still drives, "
                + "still races and still sells. The bill will keep.",
                15, DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal,
                false);
        }

        private void RepairDrivenCar()
        {
            string id = CarOwnership.DrivenVehicleId;
            string name = CarOwnership.NameOf(id);
            int bill = CarRepair.TotalBill(id);
            // Read before the work, because the repair is what changes it.
            int lost = CarRepair.ValueLostToHistoryBy(id);

            SetNotice(CarRepair.TryRepair(id)
                ? name + " put right for " + bill + " CR. Back to showroom condition" +
                  (lost > 0
                      ? ", and " + lost + " CR off its book value for the rebuild."
                      : ", with no further value lost: its record is as low as it goes.")
                : "No work done on " + name + ": " + CarRepair.WhyNoRepair(id));
        }

        private void SelectPaint(int index)
        {
            selectedPaint = index;
            Changed?.Invoke();
        }

        private void BuyPaint(Func<int, bool> buyPaint)
        {
            bool success = buyPaint != null && buyPaint(selectedPaint);
            SetNotice(success
                ? LocalGarage.PaintName(selectedPaint) + " paint purchased and saved in your Garage."
                : "Paint unavailable: check credit balance.");
        }

        private void InstallPart(int index, string partName)
        {
            SetNotice(ClassifiedsMarket.PayToInstall(index)
                ? partName + " installed. Labor and ownership saved."
                : "Installation failed: check credits and saved ownership.");
        }

        // -------------------------------------------------------------------------- jobs

        /// <summary>
        /// DK JOBS, on one of its three pages: the day-work board that pays today, the
        /// standing positions that do not, and the pumps of a forecourt the player owns.
        ///
        /// <para>The tabs read left to right in the order the pages were added, so the two a
        /// player already knows have not swapped places - they have both moved one slot left,
        /// which is what the tab geometry is now spelled once for.</para>
        /// </summary>
        private void DrawJobs(RectTransform root)
        {
            JobsSection section = CurrentJobsSection;
            Header(root, AppTitle(App.Jobs), SubtitleFor(section));
            PageTab(root, "Day Work Tab", TabX(2), TabRow,
                section == JobsSection.DayWork, "DAY WORK",
                () => OpenJobsSection(JobsSection.DayWork));
            PageTab(root, "Careers Tab", TabX(1), TabRow,
                section == JobsSection.Careers, "CAREERS",
                () => OpenJobsSection(JobsSection.Careers));
            PageTab(root, "Pumps Tab", TabX(0), TabRow,
                section == JobsSection.Pumps, "PUMPS",
                () => OpenJobsSection(JobsSection.Pumps));

            if (section == JobsSection.DayWork) DrawDayWork(root);
            else if (section == JobsSection.Careers) DrawCareers(root);
            else DrawPumps(root);
        }

        /// <summary>The line under the app's name, per page.</summary>
        private static string SubtitleFor(JobsSection section)
        {
            switch (section)
            {
                case JobsSection.Careers:
                    return "Employment and business opportunities across the district.";
                case JobsSection.Pumps:
                    return "What your forecourt asks for a fill, against the pump baseline.";
                default:
                    return "Errands and deliveries off the paper. Daylight hours, one round " +
                           "each a day.";
            }
        }

        /// <summary>
        /// The forecourt's pumps: what it is asking, what the asking price is a share of, and
        /// the two presses that move it.
        ///
        /// <para><b>Every line on this page comes from <see cref="GasStation"/>.</b> The share,
        /// the baseline, what is left of a fill once the fuel is paid for, and what the next
        /// press would ask - the screen states none of them in its own words, so a re-tuned
        /// forecourt cannot leave the page saying something the model does not.</para>
        ///
        /// <para><b>A dial at the end of its band gets a mark and no button</b>, which is the
        /// rule this project has now applied to the same bug class four times: a button that
        /// would be refused is a dead control, and <see cref="GasStation.MarkupUpLabel"/> is
        /// empty exactly when <see cref="GasStation.CanRaiseMarkup"/> is false.</para>
        ///
        /// <para><b>And the page says what the dial is not.</b> One catchment and one set of
        /// weights mean one best share, so this is a lookup rather than a decision for beta
        /// one. Saying so on the page is the honest half of shipping it.</para>
        /// </summary>
        private void DrawPumps(RectTransform root)
        {
            // Runs rather than owns: this page is the dial, the tank and the takings, and all
            // three belong to whoever holds the keys. A tenant prices the pumps they are
            // paying rent on; an owner who has let the place out is looking at a forecourt
            // somebody else is running, which is what the rent is instead of.
            if (!GasStation.RunsStation)
            {
                DripKingsUi.Panel(root, "Pump Row", 154f, 330f, 970f, 76f, DripKingsUi.Tile);
                DripKingsUi.Label(root, "Pump Title", 172f, 336f, 700f, 30f,
                    "NO FORECOURT YET", 20, DripKingsUi.Cream,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                // "A station is listed for sale on CAREERS" was true every day of every save
                // and is now true only on some of them, which is the point of the item: the
                // line reads the board rather than asserting a listing that may be off it.
                DripKingsUi.Label(root, "Pump Note", 172f, 368f, 930f, 26f,
                    PropertyListings.WaitNotice(PropertyListings.IndexOf("gas-station")) +
                    " Pricing the pumps is the owner's to do.", 15, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
                return;
            }

            DripKingsUi.Panel(root, "Pump Row", 154f, 330f, 970f, 112f, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Pump Title", 172f, 336f, 600f, 30f,
                "PUMP PRICE  " + GasStation.MarkupPercent + "%", 20, DripKingsUi.Gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Pump Price Note", 172f, 368f, 690f, 26f,
                GasStation.PumpPriceNotice, 15, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            DripKingsUi.Label(root, "Pump Baseline Note", 172f, 398f, 690f, 38f,
                GasStation.PumpBaselineNotice, 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, true);

            string up = GasStation.MarkupUpLabel;
            if (up.Length > 0)
                DripKingsUi.SmallButton(root, "Pump Up", 884f, 340f, 213f, 36f, up, RaiseMarkup);
            else
                DripKingsUi.Label(root, "Pump Ceiling", 884f, 342f, 213f, 32f,
                    "TOP OF THE BAND", 15, DripKingsUi.Gold, TextAlignmentOptions.Center,
                    FontStyles.Bold, false);

            string down = GasStation.MarkupDownLabel;
            if (down.Length > 0)
                DripKingsUi.SmallButton(root, "Pump Down", 884f, 388f, 213f, 36f, down,
                    LowerMarkup);
            else
                DripKingsUi.Label(root, "Pump Floor", 884f, 390f, 213f, 32f,
                    "AT COST", 15, DripKingsUi.Gold, TextAlignmentOptions.Center,
                    FontStyles.Bold, false);

            DripKingsUi.Panel(root, "Pump Trade Row", 154f, 452f, 970f, 76f, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Pump Trade Title", 172f, 458f, 600f, 28f,
                "THE FORECOURT TODAY", 19, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Pump Trade Note", 172f, 488f, 930f, 26f,
                GasStation.ServedOn(SimulationClock.Day) + " of " +
                GasStation.DailyFillCapacity + " fills through the pumps. " +
                GasStation.TankLine + ".", 15, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            DripKingsUi.Label(root, "Pump Dial Note", 172f, 536f, 930f, 26f,
                GasStation.MarkupDialNotice, 13, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
        }

        /// <summary>
        /// Puts the asking price up a step. The notice carries what the forecourt now asks
        /// and what is left of it, because a press that moves one percentage in a heading is
        /// the kind of feedback a player misses.
        /// </summary>
        private void RaiseMarkup()
        {
            SetNotice(GasStation.TryNudgeMarkup(1)
                ? GasStation.PumpPriceNotice
                : "The pumps are already at the top of the band: " +
                  GasStation.MaxMarkupPercent + "% of the baseline.");
        }

        /// <summary>Puts the asking price down a step.</summary>
        private void LowerMarkup()
        {
            SetNotice(GasStation.TryNudgeMarkup(-1)
                ? GasStation.PumpPriceNotice
                : "The pumps are already at what the fuel costs you: " +
                  GasStation.MinMarkupPercent + "% of the baseline.");
        }

        /// <summary>
        /// The day-work board: a row per round, each with what it pays and either a button
        /// that works it or the reason it is not going.
        ///
        /// <para><b>A round that cannot be taken gets a badge and no button.</b> That is the
        /// rule three runs of this queue have now applied to the same bug class — DEV REFILL
        /// in a release player, a button that charges nothing, a part DEP BOYS would refuse —
        /// and the reason itself goes in the notice line, where there is room for a sentence.
        /// Both come from <see cref="DayWork"/>, so the screen cannot word the clock or the
        /// ceiling its own way.</para>
        ///
        /// <para>Same geometry as the parts and cars lists, off the same constants, so
        /// <see cref="CatalogRowCapacity"/> is a true statement about this list too — and a
        /// fourth round now lands on a second page rather than being clamped out of sight,
        /// which is what the <c>Mathf.Min</c> here used to do to it.</para>
        /// </summary>
        private void DrawDayWork(RectTransform root)
        {
            int page = PageOf(PagedList.DayWork);
            int capacity = ListCapacity(PagedList.DayWork);
            int first = ListPaging.FirstRow(page, DayWork.Count, capacity);
            int rows = ListPaging.RowsOnPage(page, DayWork.Count, capacity);

            for (int slot = 0; slot < rows; slot++)
            {
                int i = first + slot;
                DayWork.Job job = DayWork.At(i);
                int index = i;
                float y = RowTop + slot * RowStep;
                bool going = DayWork.CanTake(i);

                DripKingsUi.Panel(root, "Round " + i, 154f, y, 970f, RowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Round Name " + i, 171f, y + 5f, 520f, 30f, job.Name, 21,
                    DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Round Note " + i, 171f, y + 34f, 620f, 22f,
                    job.Description, 14, DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft,
                    FontStyles.Normal, false);
                DripKingsUi.Label(root, "Round Pay " + i, 742f, y + 34f, 160f, 22f,
                    "PAYS " + job.Pay + " CR", 14, going ? DripKingsUi.Muted : DripKingsUi.Gold,
                    TextAlignmentOptions.MidlineRight, FontStyles.Normal, false);

                if (going)
                    DripKingsUi.SmallButton(root, "Work " + i, 896f, y + 12f, 205f, 38f,
                        "WORK  +" + job.Pay + " CR", () => TakeRound(index));
                else
                    DripKingsUi.Label(root, "Round Status " + i, 896f, y + 11f, 205f, 39f,
                        DayWork.StatusLabel(i), 15, DripKingsUi.Muted,
                        TextAlignmentOptions.Center, FontStyles.Bold, false);
            }

            DripKingsUi.Label(root, "Day Work Note", NoticeX, 543f,
                NoticeWidth(Pages(PagedList.DayWork), 950f), 23f, DayWork.BoardNotice,
                13, DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal,
                false);
            PagerStrip(root, "Day Work", PagedList.DayWork);
        }

        /// <summary>
        /// Works one round. The notice carries the pay and the running total, because a press
        /// that changes one number in a header is the kind of feedback a player misses; a
        /// refused press says why, in the model's own words.
        /// </summary>
        private void TakeRound(int index)
        {
            DayWork.Job job = DayWork.At(index);
            if (job == null) return;

            if (!DayWork.Take(index))
            {
                SetNotice(job.Name + ": " +
                    (DayWork.WhyUnavailable(index) ?? "that round is not going."));
                return;
            }

            SetNotice(DayWork.PaidNotice(index));
        }

        /// <summary>
        /// The standing positions and the businesses for sale: an application, the garage, and
        /// the forecourt.
        ///
        /// <para>Three rows rather than two, which is why the geometry moved. The page runs
        /// out at the footer rule, so a third row at the old step would have been drawn
        /// underneath it - the clipping this project has found twice before, once on the hub's
        /// sixth button and once in a screenshot. The rows are shorter and the step is smaller
        /// so all three sit above the rule; nothing in the tablet's other lists shares these
        /// numbers, so none of them moved.</para>
        ///
        /// <para><b>The forecourt row is two rows in one, and that is deliberate.</b> Before
        /// it is bought it is a listing with a price. Afterwards it is the only control the
        /// business has: what is in the ground and what a top-up costs. A station that could
        /// be bought and never refilled would be a business a player watches die, which is the
        /// dead end this queue keeps arriving at from new directions - so the row that sells
        /// it is also the row that runs it, until the property items give it a page.</para>
        /// </summary>
        private void DrawCareers(RectTransform root)
        {
            const float rowTop = 330f;
            const float rowStep = 80f;
            const float rowHeight = 72f;

            DripKingsUi.Panel(root, "Job Row", 154f, rowTop, 970f, rowHeight, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Job Title", 170f, rowTop + 6f, 601f, 28f, "MECHANIC WANTED",
                20, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Job Note", 170f, rowTop + 36f, 620f, 24f,
                "An application, not a wage. Paid rounds are on the DAY WORK page.", 14,
                DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            if (ClassifiedsMarket.MechanicApplicationSent)
                DripKingsUi.Label(root, "Job Applied", 886f, rowTop + 22f, 219f, 32f,
                    "APPLICATION SENT", 15, DripKingsUi.Gold, TextAlignmentOptions.Center,
                    FontStyles.Bold, false);
            else
                DripKingsUi.SmallButton(root, "Apply", 903f, rowTop + 19f, 194f, 36f, "APPLY",
                    ApplyForJob);

            // The two listings on this page are now drawn off the property board rather than
            // off the balance. The row still sells the business, but what decides whether a
            // BUY appears is whether it is on the board today, and the press goes through the
            // board's own verb - so this page and CLASSIFIEDS / FOR SALE / BUSINESS cannot
            // disagree about what can be bought, and neither can draw a control that refuses.
            int shopListing = PropertyListings.IndexOf("mechanic-shop");
            int stationListing = PropertyListings.IndexOf("gas-station");

            float shopTop = rowTop + rowStep;
            DripKingsUi.Panel(root, "Shop Row", 154f, shopTop, 970f, rowHeight, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Shop Title", 170f, shopTop + 6f, 602f, 28f,
                ClassifiedsMarket.OwnsShop
                    ? "YOUR MECHANIC SHOP"
                    : ClassifiedsMarket.RunsShop
                        ? "MECHANIC SHOP ON YOUR LEASE"
                        : "MECHANIC SHOP FOR SALE",
                20, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Shop Note", 170f, shopTop + 36f, 638f, 24f,
                ClassifiedsMarket.OwnsShop
                    ? ClassifiedsMarket.ShopForSaleNotice
                    : ClassifiedsMarket.RunsShop
                        ? PropertyLeases.RunningNotice(shopListing)
                        : PropertyListings.WaitNotice(shopListing), 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            if (PropertyListings.IsAvailableToday(shopListing))
                DripKingsUi.SmallButton(root, "Buy Shop", 903f, shopTop + 19f, 194f, 36f,
                    "BUY " + PropertyListings.PriceOf(shopListing) + " CR",
                    () => BuyListing(shopListing));
            else
                DripKingsUi.Label(root, "Shop Owned", 884f, shopTop + 22f, 213f, 32f,
                    ClassifiedsMarket.OwnsShop
                        ? "SHOP OWNED"
                        : PropertyListings.StatusLabel(shopListing),
                    17, DripKingsUi.Gold, TextAlignmentOptions.Center,
                    FontStyles.Bold, false);

            float stationTop = rowTop + 2f * rowStep;
            bool owned = GasStation.OwnsStation;
            // Two questions, not one, since leasing: whose the forecourt is decides what this
            // row is headed and whether a BUY belongs on it, and who runs it decides whether
            // the refill control does. A tenant whose tank runs dry on a day the forecourt is
            // off the board would otherwise be looking at "LISTED DAY 17" with no way to buy
            // stock - a dead end reached by paying rent, which is the worst kind this board
            // could have introduced.
            bool runs = GasStation.RunsStation;
            DripKingsUi.Panel(root, "Station Row", 154f, stationTop, 970f, rowHeight,
                DripKingsUi.Tile);
            DripKingsUi.Label(root, "Station Title", 170f, stationTop + 6f, 602f, 28f,
                owned
                    ? "YOUR GAS STATION"
                    : runs ? "GAS STATION ON YOUR LEASE" : "GAS STATION FOR SALE",
                20, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Station Note", 170f, stationTop + 36f, 700f, 24f,
                runs ? GasStation.ForecourtNotice
                     : PropertyListings.WaitNotice(stationListing), 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            string refill = GasStation.RefillLabel;
            if (PropertyListings.IsAvailableToday(stationListing))
                DripKingsUi.SmallButton(root, "Buy Station", 884f, stationTop + 19f, 213f, 36f,
                    "BUY " + PropertyListings.PriceOf(stationListing) + " CR",
                    () => BuyListing(stationListing));
            else if (!runs)
                DripKingsUi.Label(root, "Station Listing", 884f, stationTop + 22f, 213f, 32f,
                    PropertyListings.StatusLabel(stationListing), 17, DripKingsUi.Gold,
                    TextAlignmentOptions.Center, FontStyles.Bold, false);
            else if (refill.Length > 0)
                DripKingsUi.SmallButton(root, "Refill Station", 884f, stationTop + 19f, 213f, 36f,
                    refill, RefillStation);
            else
                DripKingsUi.Label(root, "Station Status", 884f, stationTop + 22f, 213f, 32f,
                    "TANK FULL", 17, DripKingsUi.Gold, TextAlignmentOptions.Center,
                    FontStyles.Bold, false);
        }

        private void ApplyForJob()
        {
            SetNotice(ClassifiedsMarket.ApplyForMechanicJob()
                ? "Mechanic application saved on this device."
                : "Application already on record.");
        }

        /// <summary>
        /// Buys fuel into the ground, as much as the balance covers. The notice carries what
        /// was spent and what is in the tank, since a press that changes one number in a row
        /// is the kind of feedback a player misses.
        /// </summary>
        private void RefillStation()
        {
            SetNotice(GasStation.TryRefillToFull()
                ? "Fuel delivered. " + GasStation.TankLine + "."
                : "No fuel bought: " + GasStation.ForecourtNotice);
        }

        // ----------------------------------------------------------------------- gazette

        private static void DrawGazette(RectTransform root)
        {
            Header(root, "DK GAZETTE", "Local news, racing community and upcoming district events.");

            DripKingsUi.Panel(root, "Welcome Row", 154f, 328f, 970f, 88f, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Welcome Title", 178f, 341f, 898f, 33f,
                "WELCOME TO DRIP KINGS", 25, DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft,
                FontStyles.Bold, false);
            DripKingsUi.Label(root, "Welcome Note", 178f, 375f, 898f, 28f,
                "Build your car. Earn credits. Find parts and jobs on your tablet.", 17,
                DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            DripKingsUi.Panel(root, "Bulletin Row", 154f, 428f, 970f, 91f, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Bulletin Title", 178f, 442f, 890f, 27f, "RACE BULLETIN", 21,
                DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Bulletin Note", 178f, 473f, 892f, 29f,
                "Live player news and event submissions are planned—not yet online.", 16,
                DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
        }

        // ------------------------------------------------------------------ classifieds

        /// <summary>
        /// CLASSIFIEDS: the nav tree the owner decided on, as a skeleton.
        ///
        /// <para><b>What this is and is not.</b> It is the tree - five sections, three
        /// categories under FOR SALE, a page for each and a way back up from every one of
        /// them. It is not the listings: those still live under D-BAY, DAUTO ZONE and DK JOBS.
        /// Every leaf page says which apps are still holding its listings and carries a button
        /// to each, which is now the only way in: the third piece of this item took those three
        /// apps off the launcher, so this tree is not a shortcut to them but the route. See
        /// <c>DripKingsTabletView.ReachableApps</c>, which the gate holds that against.</para>
        ///
        /// <para><b>Why a menu and not a tab row.</b> See <see cref="ClassifiedsSection"/>:
        /// five sections against a <see cref="TabCapacity"/> of three, and one of the five
        /// breaking down again.</para>
        /// </summary>
        private void DrawClassifieds(RectTransform root)
        {
            ClassifiedsSection section = CurrentClassifiedsSection;
            if (section == ClassifiedsSection.Index)
            {
                DrawClassifiedsIndex(root);
                return;
            }

            if (section == ClassifiedsSection.ForSale &&
                CurrentForSaleCategory == ForSaleCategory.Index)
            {
                DrawForSaleIndex(root);
                return;
            }

            // BUSINESS is the first leaf of this tree with listings of its own, so it takes
            // its own draw rather than the skeleton every other leaf shares. Branched here
            // rather than conditionally inside DrawClassifiedsLeaf, so that page keeps saying
            // exactly what it said for the six leaves that are still skeletons.
            if (section == ClassifiedsSection.ForSale &&
                CurrentForSaleCategory == ForSaleCategory.Business)
            {
                DrawBusinessListings(root);
                return;
            }

            // FOR LEASE is the second leaf with listings of its own, and the first that draws
            // two different verbs in one column. Branched here beside BUSINESS rather than
            // inside the skeleton page, so the five leaves still waiting keep saying exactly
            // what they said.
            if (section == ClassifiedsSection.ForLease)
            {
                DrawLeaseListings(root);
                return;
            }

            DrawClassifiedsLeaf(root, section, CurrentForSaleCategory);
        }

        /// <summary>
        /// The root of the tree: one row per section, each opening a page.
        ///
        /// <para>The rows are drawn from the enum rather than from a list written here, so a
        /// section that exists is a row a player can press and a row a player presses is a
        /// section that exists. <c>Index</c> is skipped because it is this page.</para>
        /// </summary>
        private void DrawClassifiedsIndex(RectTransform root)
        {
            Header(root, AppTitle(App.Classifieds),
                "Jobs, help wanted and the marketplace, in one place.");

            int slot = 0;
            foreach (ClassifiedsSection section in
                     Enum.GetValues(typeof(ClassifiedsSection)))
            {
                if (section == ClassifiedsSection.Index) continue;
                ClassifiedsSection target = section;
                NavRow(root, slot++, SectionTitle(section), SectionRowNote(section),
                    () => OpenClassifiedsSection(target));
            }
        }

        /// <summary>
        /// The FOR SALE index: AUTO, AUTO PARTS and BUSINESS, plus the way back out to the
        /// section list. Three rows where the capacity is five, which is the room the next
        /// category goes in.
        /// </summary>
        private void DrawForSaleIndex(RectTransform root)
        {
            Header(root, SectionTitle(ClassifiedsSection.ForSale),
                "Cars, parts and businesses listed across the district.");
            UpTab(root, "Sections Tab", TabX(0), "SECTIONS");

            int slot = 0;
            foreach (ForSaleCategory category in Enum.GetValues(typeof(ForSaleCategory)))
            {
                if (category == ForSaleCategory.Index) continue;
                ForSaleCategory target = category;
                NavRow(root, slot++, CategoryTitle(category), CategoryRowNote(category),
                    () => OpenForSaleCategory(target));
            }
        }

        /// <summary>
        /// The property board: the businesses that are for sale today, each with what it is
        /// asking, how long it is up for, and the button that buys it.
        ///
        /// <para><b>What this page is for, in one sentence: it is the thing that stops a
        /// business being a price tag.</b> Until this ran, each of the three appeared the
        /// moment the balance covered it, on the page that runs it once bought. A row here is
        /// on the board for a run of days and then gone, so a player watches for one instead
        /// of saving up to a number - which is the whole of the queue item.</para>
        ///
        /// <para><b>The catalogue's geometry, not the nav rows'</b>, because these are
        /// listings rather than a menu: a title, a line off the business's own class, how long
        /// is left, and an action in the column every BUY, WORK and SELL in this app already
        /// sits in. Which means the row count is <see cref="CatalogRowCapacity"/> and the
        /// pager is the same pager, so a fourth business - leasing is the next item on the
        /// queue - lands on a second page rather than through the footer rule.</para>
        ///
        /// <para><b>An empty board draws a row saying so rather than an empty page.</b> On the
        /// days when nothing is up, the honest thing on screen is the date something is, and
        /// the one control that moves a date. A blank page would read as a page that failed to
        /// load, which is a different kind of dead end from the one this item removes.</para>
        ///
        /// <para>The third tab is the route to the page that runs a business once it is
        /// bought. It is not a step up the tree, so it is drawn with
        /// <see cref="PageTab"/> rather than <see cref="UpTab"/> and never marked as the page
        /// in view. Three tabs against a <see cref="TabCapacity"/> of three, which is the
        /// reason the heading's own rect is derived from the leftmost of them.</para>
        /// </summary>
        private void DrawBusinessListings(RectTransform root)
        {
            Header(root, CategoryTitle(ForSaleCategory.Business),
                SectionTitle(ClassifiedsSection.ForSale) + " / " +
                CategoryTitle(ForSaleCategory.Business));

            PageTab(root, "Business Holder Tab", TabX(2), TabRow, false, AppTitle(App.Jobs),
                () => OpenHolder(App.Jobs, ClassifiedsSection.ForSale,
                    ForSaleCategory.Business));
            UpTab(root, "For Sale Tab", TabX(1), SectionTitle(ClassifiedsSection.ForSale));
            UpTab(root, "Sections Tab", TabX(0), "SECTIONS");

            int count = ListCount(PagedList.Business);
            if (count <= 0)
            {
                DripKingsUi.Panel(root, "Board Empty Row", 154f, RowTop, 970f, RowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Board Empty Title", 171f, RowTop + 5f, 520f, 30f,
                    "NOTHING LISTED TODAY", 21, DripKingsUi.Cream,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Board Empty Note", 171f, RowTop + 34f, 930f, 22f,
                    PropertyListings.BoardNotice, 14, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
                return;
            }

            int[] live = PropertyListings.AvailableToday();
            int capacity = ListCapacity(PagedList.Business);
            int page = PageOf(PagedList.Business);
            int first = ListPaging.FirstRow(page, count, capacity);
            int rows = ListPaging.RowsOnPage(page, count, capacity);

            for (int slot = 0; slot < rows && first + slot < live.Length; slot++)
            {
                int listing = live[first + slot];
                int index = listing;
                float y = RowTop + slot * RowStep;

                DripKingsUi.Panel(root, "Listing " + listing, 154f, y, 970f, RowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Listing Name " + listing, 171f, y + 5f, 520f, 30f,
                    PropertyListings.TitleOf(listing), 21, DripKingsUi.Cream,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Listing Note " + listing, 171f, y + 34f, 560f, 22f,
                    PropertyListings.LineOf(listing), 14, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
                DripKingsUi.Label(root, "Listing Run " + listing, 742f, y + 34f, 150f, 22f,
                    PropertyListings.RunLabel(listing), 14, DripKingsUi.Gold,
                    TextAlignmentOptions.MidlineRight, FontStyles.Normal, false);
                DripKingsUi.SmallButton(root, "Buy Listing " + listing, 896f, y + 12f, 205f,
                    38f, "BUY  " + PropertyListings.PriceOf(listing) + " CR",
                    () => BuyListing(index));
            }

            DripKingsUi.Label(root, "Board Note", NoticeX, 543f,
                NoticeWidth(Pages(PagedList.Business), 950f), 23f,
                PropertyListings.BoardNotice, 13, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            PagerStrip(root, "Board", PagedList.Business);
        }

        /// <summary>
        /// Buys a listed business through the board's own door. A refusal says why in the
        /// model's words - not listed today, already yours, or the balance - because the three
        /// reasons are different things to do about and a single "you need N credits" would
        /// have been wrong on two of them.
        /// </summary>
        private void BuyListing(int index)
        {
            if (!PropertyListings.TryBuy(index))
            {
                SetNotice(PropertyListings.WhyUnavailable(index) ??
                    "That business could not be bought.");
                return;
            }

            SetNotice(PropertyListings.BoughtNotice(index));
        }

        /// <summary>
        /// The lease board: a business a player can rent instead of buying, and a business of
        /// theirs they can let out, in one column with the verb that fits each.
        ///
        /// <para><b>One page rather than two, and the row decides which verb it carries.</b>
        /// The alternative was a TO RENT page and a TO LET page, which would have been two
        /// pages that are empty at different times - nothing to rent once all three are owned,
        /// nothing to let until one is. Here a business the player owns swaps its LEASE for a
        /// LET the moment the deed lands, which is the one thing about this feature a player
        /// has to understand and the cheapest place to show it.</para>
        ///
        /// <para><b>The row a player is already on a lease for carries the way out.</b> Not an
        /// extra page and not a confirmation: a lease a player cannot end is a recurring debit
        /// with no control attached, which is the dead end this board exists on the other side
        /// of. Ending settles what is owed first - see
        /// <see cref="PropertyLeases.TryEndLease"/> - so handing the keys back the day before
        /// rent falls due is not a free day.</para>
        ///
        /// <para><b>And the last ending is reported here rather than nowhere.</b> A lease that
        /// stopped because the rent went unpaid stopped while the clock was moving for some
        /// other reason, so there was no press to answer and no screen that would have said so.
        /// The board's own notice carries it until something else ends.</para>
        /// </summary>
        private void DrawLeaseListings(RectTransform root)
        {
            Header(root, SectionTitle(ClassifiedsSection.ForLease),
                AppTitle(App.Classifieds) + " · " +
                SectionTitle(ClassifiedsSection.ForLease));
            UpTab(root, "Sections Tab", TabX(0), "SECTIONS");

            int count = ListCount(PagedList.Lease);
            if (count <= 0)
            {
                DripKingsUi.Panel(root, "Lease Empty Row", 154f, RowTop, 970f, RowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Lease Empty Title", 171f, RowTop + 5f, 520f, 30f,
                    "NOTHING TO RENT OR LET TODAY", 21, DripKingsUi.Cream,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Lease Empty Note", 171f, RowTop + 34f, 930f, 22f,
                    PropertyLeases.BoardNotice, 14, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
                return;
            }

            int[] live = PropertyLeases.Rows();
            int capacity = ListCapacity(PagedList.Lease);
            int page = PageOf(PagedList.Lease);
            int first = ListPaging.FirstRow(page, count, capacity);
            int rows = ListPaging.RowsOnPage(page, count, capacity);

            for (int slot = 0; slot < rows && first + slot < live.Length; slot++)
            {
                int listing = live[first + slot];
                int index = listing;
                string id = PropertyListings.IdOf(listing);
                float y = RowTop + slot * RowStep;

                bool onLease = PropertyLeases.IsLeasedIn(id);
                bool letOut = PropertyLeases.IsLeasedOut(id);
                string note = onLease || letOut
                    ? PropertyLeases.RunningNotice(listing)
                    : PropertyListings.IsOwned(listing)
                        ? PropertyLeases.LetLineOf(listing)
                        : PropertyLeases.LeaseLineOf(listing);

                DripKingsUi.Panel(root, "Lease " + listing, 154f, y, 970f, RowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Lease Name " + listing, 171f, y + 5f, 520f, 30f,
                    PropertyListings.TitleOf(listing), 21, DripKingsUi.Cream,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Lease Note " + listing, 171f, y + 34f, 700f, 22f,
                    note, 14, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

                if (onLease)
                    DripKingsUi.SmallButton(root, "Hand Back " + listing, 896f, y + 12f, 205f,
                        38f, "HAND BACK THE KEYS", () => HandBackLease(index));
                else if (letOut)
                    DripKingsUi.SmallButton(root, "Take Back " + listing, 896f, y + 12f, 205f,
                        38f, "TAKE IT BACK", () => TakeBackLease(index));
                else if (PropertyListings.IsOwned(listing))
                    DripKingsUi.SmallButton(root, "Let " + listing, 896f, y + 12f, 205f, 38f,
                        "LET  +" + PropertyLeases.LetIncomeOf(listing) + " CR/DAY",
                        () => LetListing(index));
                else
                    DripKingsUi.SmallButton(root, "Lease " + listing, 896f, y + 12f, 205f, 38f,
                        "LEASE  " + PropertyLeases.RentOf(listing) + " CR/DAY",
                        () => LeaseListing(index));
            }

            string ended = PropertyLeases.EndedNotice;
            DripKingsUi.Label(root, "Lease Board Note", NoticeX, 543f,
                NoticeWidth(Pages(PagedList.Lease), 950f), 23f,
                string.IsNullOrEmpty(ended) ? PropertyLeases.BoardNotice : ended, 13,
                DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            PagerStrip(root, "Lease Board", PagedList.Lease);
        }

        /// <summary>
        /// Takes a lease on a business through the lease board's own door. A refusal says why
        /// in the model's words, for the reason <see cref="BuyListing"/> does: the four reasons
        /// a lease is refused are four different things to do about.
        /// </summary>
        private void LeaseListing(int index)
        {
            if (!PropertyLeases.TryLeaseIn(index))
            {
                SetNotice(PropertyLeases.WhyNotLeasable(index) ??
                    "That business could not be leased.");
                return;
            }

            SetNotice(PropertyListings.TitleOf(index) + " is on your lease at " +
                PropertyLeases.RentOf(index) + " CR a day, due from tomorrow. You run it from " +
                "now; the rent comes off every time the day turns.");
        }

        /// <summary>Lets out a business the player owns.</summary>
        private void LetListing(int index)
        {
            if (!PropertyLeases.TryLeaseOut(index))
            {
                SetNotice(PropertyLeases.WhyNotLettable(index) ??
                    "That business could not be let.");
                return;
            }

            SetNotice(PropertyListings.TitleOf(index) + " is let at " +
                PropertyLeases.LetIncomeOf(index) + " CR a day. A tenant runs it until you " +
                "take it back, so it earns you rent and nothing else.");
        }

        /// <summary>Hands the keys back on a lease the player is on.</summary>
        private void HandBackLease(int index)
        {
            if (!PropertyLeases.TryHandBack(index))
            {
                SetNotice("That lease could not be ended.");
                return;
            }

            SetNotice(PropertyLeases.EndedNotice);
        }

        /// <summary>Takes a business back off its tenant.</summary>
        private void TakeBackLease(int index)
        {
            if (!PropertyLeases.TryTakeBack(index))
            {
                SetNotice("That tenancy could not be ended.");
                return;
            }

            SetNotice(PropertyLeases.EndedNotice);
        }

        /// <summary>
        /// A leaf of the tree: the section or category a player walked down to, what is going
        /// to live there, and - where those listings exist today under another app - a button
        /// per app still holding them.
        ///
        /// <para><b>The buttons are what keep this honest, and after the third piece of this
        /// item they are load-bearing.</b> A skeleton page that only said "coming later" would
        /// be a dead end, and a dead end reached by taking a tile off the launcher is a
        /// regression however good the tree behind it is. Four of these seven pages open a
        /// real app, five buttons between them, and those are now the only routes to D-BAY,
        /// DAUTO ZONE and DK JOBS - which is why the holder table moved out of this file and
        /// into the state half, where the gate reads it.</para>
        /// </summary>
        private void DrawClassifiedsLeaf(RectTransform root, ClassifiedsSection section,
            ForSaleCategory category)
        {
            bool inForSale = section == ClassifiedsSection.ForSale;
            string title = inForSale ? CategoryTitle(category) : SectionTitle(section);

            Header(root, title, inForSale
                ? SectionTitle(ClassifiedsSection.ForSale) + " · " + CategoryTitle(category)
                : AppTitle(App.Classifieds) + " · " + title);

            // The walk back up, one step at a time: a category page offers FOR SALE and the
            // section list, a section page offers the section list alone. Two tabs at most
            // against a capacity of three, so the heading keeps its room.
            if (inForSale)
                UpTab(root, "For Sale Tab", TabX(1), SectionTitle(ClassifiedsSection.ForSale));
            UpTab(root, "Sections Tab", TabX(0), "SECTIONS");

            float y = NavRowY(0);
            DripKingsUi.Panel(root, "Leaf Row", 154f, y, 970f, 112f, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Leaf Title", 172f, y + 8f, 700f, 30f,
                "NOTHING LISTED HERE YET", 20, DripKingsUi.Cream,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Leaf Note", 172f, y + 42f, 930f, 26f,
                NoticeForClassifieds(section, category), 15, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            App[] holders = HoldersOf(section, category);
            if (holders.Length == 0) return;

            // One button per app still holding these listings, laid from the right so the
            // first-named lands where the single button used to. The holder note narrows to
            // what the buttons leave, because it is the row's own line and a NoWrap label
            // drawn under a button is a line a player cannot read - see HolderNoteWidth.
            DripKingsUi.Label(root, "Leaf Holder Note", 172f, y + 68f,
                HolderNoteWidth(holders.Length), 24f,
                "Its listings are still under " + HolderList(holders) + ".", 14,
                DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

            for (int i = 0; i < holders.Length && i < HolderButtonCapacity; i++)
            {
                App holder = holders[i];
                DripKingsUi.SmallButton(root, "Leaf Open " + AppTitle(holder),
                    HolderButtonX(i), y + 70f, HolderButtonWidth, 30f,
                    "OPEN " + AppTitle(holder),
                    () => OpenHolder(holder, section, category));
            }
        }

        /// <summary>The holders named in a line: "D-BAY and DAUTO ZONE".</summary>
        private static string HolderList(App[] holders)
        {
            string line = "";
            for (int i = 0; i < holders.Length; i++)
            {
                if (i > 0) line += i == holders.Length - 1 ? " and " : ", ";
                line += AppTitle(holders[i]);
            }
            return line;
        }

        /// <summary>One holder button's width, and the step between two of them.</summary>
        public const float HolderButtonWidth = 206f;

        /// <summary>The step between holder buttons: one width and the gap after it.</summary>
        public const float HolderButtonStep = 228f;

        /// <summary>Where the rightmost holder button sits.</summary>
        public const float HolderButtonRightmost = 900f;

        /// <summary>Where the leaf row's own line starts, and the gap it keeps from a button.</summary>
        public const float HolderNoteX = 172f;

        /// <summary>The gap the holder note keeps clear of the leftmost button beside it.</summary>
        public const float HolderNoteGap = 14f;

        /// <summary>
        /// Where a holder button sits, counted from the right. Slot 0 is where the single
        /// button sat before a leaf could name two apps.
        /// </summary>
        public static float HolderButtonX(int slotFromRight) =>
            HolderButtonRightmost - slotFromRight * HolderButtonStep;

        /// <summary>
        /// How many holder buttons one leaf row has room for, worked out rather than written
        /// down: as many as fit between the note's own start and the right of the row, each
        /// leaving the note a readable width. Read by the gate, as
        /// <see cref="TabCapacity"/> is, so a leaf naming more apps than the row can carry
        /// fails the suite rather than drawing a button over the line that names it.
        /// </summary>
        public static int HolderButtonCapacity =>
            1 + Mathf.Max(0, Mathf.FloorToInt((HolderButtonRightmost - HolderNoteX
                - HolderNoteMinWidth - HolderNoteGap) / HolderButtonStep));

        /// <summary>
        /// The narrowest the holder note may be drawn. The shortest true version of that line
        /// names one app - "Its listings are still under D-BAY." - and this is what it takes.
        /// </summary>
        public const float HolderNoteMinWidth = 240f;

        /// <summary>
        /// How wide the holder note may be drawn beside a given number of buttons. Derived,
        /// so a leaf that names a second app narrows its line instead of running underneath
        /// the button that opens it.
        /// </summary>
        public static float HolderNoteWidth(int buttons) =>
            Mathf.Max(HolderNoteMinWidth,
                HolderButtonX(Mathf.Max(0, buttons - 1)) - HolderNoteX - HolderNoteGap);

        /// <summary>
        /// Opens the app holding a leaf's listings, on the page those listings are on: a part
        /// is on D-BAY's or DAUTO ZONE's parts page, a car on D-BAY's cars page, a position on
        /// the day-work board and a business on the careers page. Walking a player to the app
        /// and leaving them on whichever page it opened last would be half a route.
        ///
        /// <para>The app is passed rather than looked up, because a leaf can name more than
        /// one and the button a player pressed is the only thing that says which. An app that
        /// is not one of that leaf's holders is refused and changes nothing, the way the
        /// section verbs refuse a section that is not one.</para>
        ///
        /// <para>Public, like the section verbs and for the same reason: it is a route a
        /// player takes, and after the third piece of this item it is the <i>only</i> route to
        /// three of the apps. A route the batch gate cannot drive is a route nothing covers,
        /// which is the finding every run on this queue that went looking for a player's
        /// choice in a private field came back with.</para>
        /// </summary>
        public void OpenHolder(App holder, ClassifiedsSection section,
            ForSaleCategory category)
        {
            if (Array.IndexOf(HoldersOf(section, category), holder) < 0) return;

            OpenApp(holder);
            if (holder == App.DBay)
                OpenDBaySection(category == ForSaleCategory.Auto
                    ? DBaySection.Cars
                    : DBaySection.Parts);
            else if (holder == App.Jobs)
                OpenJobsSection(section == ClassifiedsSection.HelpWanted
                    ? JobsSection.DayWork
                    : JobsSection.Careers);
        }

        /// <summary>The line on a section's row in the index: what is in it, in three words.</summary>
        private static string SectionRowNote(ClassifiedsSection section)
        {
            switch (section)
            {
                case ClassifiedsSection.HelpWanted: return "Day work and positions";
                case ClassifiedsSection.ForSale: return "Cars, parts, businesses";
                // A count rather than a description, the habit the BUSINESS row set, and the
                // second live row in this index.
                case ClassifiedsSection.ForLease:
                    return PropertyLeases.RowCount == 1
                        ? "1 to rent or let"
                        : PropertyLeases.RowCount + " to rent or let";
                case ClassifiedsSection.Clubs: return "Not built yet";
                case ClassifiedsSection.SocialMedia: return "Not built yet";
                default: return "";
            }
        }

        /// <summary>The line on a category's row in the FOR SALE index.</summary>
        private static string CategoryRowNote(ForSaleCategory category)
        {
            switch (category)
            {
                case ForSaleCategory.Auto: return "Cars from local sellers";
                case ForSaleCategory.AutoParts: return "Parts and upgrades";
                // A count rather than a description, and the only live row in this index.
                // The whole of the property item is that this number changes, so the row a
                // player presses to look is the row that tells them whether to bother.
                case ForSaleCategory.Business:
                    return PropertyListings.AvailableCount == 1
                        ? "1 listed today"
                        : PropertyListings.AvailableCount + " listed today";
                default: return "";
            }
        }

        /// <summary>
        /// One row of a menu page: what it opens, a line saying what is in it, and the button
        /// that goes there. The whole row is 42 high and 48 apart, which is what lets five of
        /// them sit between the heading and the footer rule - see <see cref="NavRowCapacity"/>.
        /// </summary>
        private static void NavRow(RectTransform root, int slot, string label, string note,
            UnityEngine.Events.UnityAction onOpen)
        {
            float y = NavRowY(slot);
            DripKingsUi.Panel(root, label + " Row", 154f, y, 970f, NavRowHeight,
                DripKingsUi.Tile);
            DripKingsUi.Label(root, label + " Title", 172f, y + 6f, 400f, 30f, label, 20,
                DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, label + " Note", 580f, y + 8f, 420f, 26f, note, 14,
                DripKingsUi.Muted, TextAlignmentOptions.MidlineRight, FontStyles.Normal, false);
            DripKingsUi.SmallButton(root, label + " Open", 1020f, y + 7f, 88f, 28f, "OPEN",
                onOpen);
        }

        /// <summary>
        /// A step back up the tree, drawn where a page tab would be. Never marked as the page
        /// in view, because it is not a page: <see cref="PageTab"/>'s gold marker says "you
        /// are here" and a back control saying that would be a lie.
        /// </summary>
        private void UpTab(RectTransform root, string name, float x, string label) =>
            PageTab(root, name, x, TabRow, false, label, GoUpClassifieds);

        // -------------------------------------------------------------------- free roam

        /// <summary>
        /// FREE ROAM, on its index or one of its three sections. Branched the way
        /// <see cref="DrawClassifieds"/> is, for the reason that app became a tree: the owner's
        /// redesign names three things under this one, and three tabs would fill
        /// <see cref="TabCapacity"/> exactly.
        /// </summary>
        private void DrawFreeRoam(RectTransform root, Func<bool> driveOut)
        {
            switch (CurrentFreeRoamSection)
            {
                case FreeRoamSection.MyCars:
                    DrawMyCars(root, driveOut);
                    break;
                case FreeRoamSection.Rental:
                    DrawRentalCars(root);
                    break;
                case FreeRoamSection.Ride:
                    DrawFreeRoamLeaf(root, CurrentFreeRoamSection);
                    break;
                default:
                    DrawFreeRoamIndex(root);
                    break;
            }
        }

        /// <summary>
        /// The root of the tree: one row per section, each opening a page. Drawn from the enum
        /// rather than from a list written here, so a section that exists is a row a player can
        /// press and a row a player presses is a section that exists - the rule
        /// <see cref="DrawClassifiedsIndex"/> set.
        /// </summary>
        private void DrawFreeRoamIndex(RectTransform root)
        {
            Header(root, AppTitle(App.FreeRoam),
                "Your own cars, a hire, or a ride. Three ways out of the garage.");

            int slot = 0;
            foreach (FreeRoamSection section in Enum.GetValues(typeof(FreeRoamSection)))
            {
                if (section == FreeRoamSection.Index) continue;
                FreeRoamSection target = section;
                NavRow(root, slot++, SectionTitle(section), FreeRoamRowNote(section),
                    () => OpenFreeRoamSection(target));
            }
        }

        /// <summary>
        /// The pick-a-car page: the loaner and every car the player owns, the one that is
        /// actually under them marked, and the way out to a course.
        ///
        /// <para><b>It asks two different questions, which is what the piece before this one
        /// made possible.</b> Which rows exist is a question about property, so it is
        /// <see cref="CarOwnership.Count"/> and <see cref="CarOwnership.IdAt"/>; which row is
        /// marked DRIVING is a question about the vehicle under the player, so it is
        /// <see cref="CarOwnership.DrivenVehicleId"/>. While a hire is out those two disagree
        /// on purpose - <c>ActiveCarId</c> still names the owned car the player will land back
        /// in - and a page that marked that row DRIVING would be telling somebody sitting in a
        /// hired sedan that they are in their own coupe.</para>
        ///
        /// <para><b>The statement that the scene does not change is on the page, not in a
        /// comment.</b> No visual class in this project reads which car is being driven, so
        /// every row here moves a saved id and the screens that read it and leaves the shape in
        /// the scene alone. A control that silently changes nothing visible is the dead end
        /// <c>CUES</c> was built to catch, so the row count, the notice and the heading all say
        /// it. The fix is a prefab per body - <i>Source real car art</i>, the owner's call.</para>
        ///
        /// <para><b>The route out is a tab, and that placement is a measurement rather than a
        /// taste.</b> Every other action on a list page sits in the column at
        /// <see cref="PagerX"/>, which is also where the pager strip goes - and this is the
        /// first list in the game that can reach a second page from what a player owns rather
        /// than from a catalogue, since the loaner plus three cars is four rows against a
        /// capacity of three. A DRIVE OUT button in that column would sit on top of the pager
        /// in exactly the save that can afford it, and nothing in this project checks that two
        /// widgets are not in the same place. The tab row is the one strip on this page that no
        /// list can grow into.</para>
        /// </summary>
        private void DrawMyCars(RectTransform root, Func<bool> driveOut)
        {
            Header(root, SectionTitle(FreeRoamSection.MyCars), DrivenVehicleLine);

            // Two tabs of three: the walk back up, and the one control on this page that
            // leaves the tablet. DRIVE OUT is drawn with PageTab rather than UpTab and is
            // never marked as the page in view, because it is not a page - the same
            // arrangement the BUSINESS board's holder tab has.
            PageTab(root, "Drive Out Tab", TabX(1), TabRow, false, "DRIVE OUT",
                () => DriveOut(driveOut));
            FreeRoamUpTab(root, "Free Roam Tab", TabX(0), AppTitle(App.FreeRoam));

            int page = PageOf(PagedList.FreeRoamCars);
            int count = ListCount(PagedList.FreeRoamCars);
            int capacity = ListCapacity(PagedList.FreeRoamCars);
            int first = ListPaging.FirstRow(page, count, capacity);
            int rows = ListPaging.RowsOnPage(page, count, capacity);
            string driven = CarOwnership.DrivenVehicleId;

            for (int slot = 0; slot < rows; slot++)
            {
                int i = first + slot;
                string id = FreeRoamCarIdAt(i);
                bool loaner = string.IsNullOrEmpty(id);
                // Equality against the driven read, and only while the player is in something
                // of their own: an unknown vehicle's id is the NoVehicle sentinel and the
                // loaner's is the empty string, so a player on foot must not match the loaner
                // row by both reading as "nothing in particular".
                bool driving = CarOwnership.HasVehicle &&
                               !CarOwnership.DrivingHiredVehicle && driven == id;
                string carId = id;
                float y = RowTop + slot * RowStep;

                DripKingsUi.Panel(root, "Roam Car " + i, 154f, y, 970f, RowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Roam Car Name " + i, 171f, y + 5f, 520f, 30f,
                    CarOwnership.NameOf(id), 21, DripKingsUi.Cream,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Roam Car Note " + i, 171f, y + 34f, 560f, 22f,
                    loaner
                        ? "The car you started with. Always in the yard."
                        : "Bought from the paper. Yours to sell on D-BAY.", 14,
                    DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal,
                    false);
                // The same column, and the same two facts, the car rows on D-BAY put there:
                // the shape, because the parts page is sorted by it, and the condition,
                // because it is what decides whether the bodywork counter has a quote.
                DripKingsUi.Label(root, "Roam Car State " + i, 742f, y + 34f, 160f, 22f,
                    CarCatalog.BodyLabel(CarOwnership.BodyClassOf(id)) + " - " +
                    CarCatalog.ConditionLabelFor(CarOwnership.ConditionOf(id)), 14,
                    DripKingsUi.Muted, TextAlignmentOptions.MidlineRight, FontStyles.Normal,
                    false);

                if (driving)
                    DripKingsUi.Label(root, "Roam Car Driving " + i, 896f, y + 11f, 205f, 39f,
                        "DRIVING", 15, DripKingsUi.Gold, TextAlignmentOptions.Center,
                        FontStyles.Bold, false);
                else
                    DripKingsUi.SmallButton(root, "Roam Drive " + i, 896f, y + 12f, 205f, 38f,
                        "DRIVE THIS", () => DriveCar(carId, CarOwnership.NameOf(carId)));
            }

            DripKingsUi.Label(root, "Roam Note", NoticeX, 543f,
                NoticeWidth(Pages(PagedList.FreeRoamCars), 850f), 23f,
                "Choosing a car moves what every shop and the police ask about. The car in " +
                "the scene is one shape until real car art lands.", 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            PagerStrip(root, "Roam Cars", PagedList.FreeRoamCars);
        }

        /// <summary>
        /// The rental counter: what can be taken out, what a day of it costs, and what is out
        /// right now.
        ///
        /// <para><b>Every control on this page is drawn only when it would do something</b>,
        /// which is the rule this project has applied to DEV REFILL in a release player, to a
        /// round that is not going and to a part DEP BOYS would not fit. HIRE is a row's
        /// button only while <see cref="RentalCars.CanHire"/>; the car that is out carries a
        /// badge instead. SETTLE appears only when something is owed and the balance covers at
        /// least a day of it, and RETURN only when the keys could actually go back. A player
        /// who can do nothing here sees no buttons and a notice saying why, rather than three
        /// controls that all refuse.</para>
        ///
        /// <para><b>SETTLE and RETURN are tabs, for the measurement FREE ROAM's pick-a-car
        /// list made.</b> Every other action on a list page sits in the column at
        /// <see cref="PagerX"/>, which is where the pager strip also goes. This list is three
        /// rows against a capacity of three, so the pager does not draw today - but the
        /// counter is a catalogue, and the whole reason it pages is that a fourth car should
        /// be a data change rather than a screen change. A page-level control in that column
        /// would turn the fourth car into a widget drawn on top of another one, with every
        /// suite still green. The tab row is the strip no list can grow into, and with the
        /// walk back up it now holds exactly <see cref="TabCapacity"/> - which the suite
        /// asserts, so a fourth page control fails there rather than being drawn over the
        /// heading.</para>
        ///
        /// <para><b>The page says damage is not charged, on every row.</b> It is the next
        /// queue piece, and a counter that implied a damage bill no verb takes would be the
        /// dead-end control <c>CUES</c> exists to stop - the same reason MY CARS says the
        /// scene does not change.</para>
        /// </summary>
        private void DrawRentalCars(RectTransform root)
        {
            Header(root, SectionTitle(FreeRoamSection.Rental),
                RentalCars.HasHire || RentalCars.HasUnknownHire
                    ? DrivenVehicleLine
                    : "Take a car by the day. Nothing is spent at the counter.");

            FreeRoamUpTab(root, "Free Roam Tab", TabX(0), AppTitle(App.FreeRoam));
            if (RentalCars.FeeDue > 0 && ClassifiedsMarket.Credits >= RentalCars.DailyFee)
                PageTab(root, "Rental Settle Tab", TabX(1), TabRow, false, "SETTLE",
                    SettleHire);
            if (RentalCars.CanReturn)
                PageTab(root, "Rental Return Tab", TabX(2), TabRow, false, "RETURN",
                    ReturnHire);

            int page = PageOf(PagedList.RentalCars);
            int count = ListCount(PagedList.RentalCars);
            int capacity = ListCapacity(PagedList.RentalCars);
            int first = ListPaging.FirstRow(page, count, capacity);
            int rows = ListPaging.RowsOnPage(page, count, capacity);

            for (int slot = 0; slot < rows; slot++)
            {
                int i = first + slot;
                int which = i;
                float y = RowTop + slot * RowStep;

                DripKingsUi.Panel(root, "Rental Row " + i, 154f, y, 970f, RowHeight,
                    DripKingsUi.Tile);
                DripKingsUi.Label(root, "Rental Name " + i, 171f, y + 5f, 520f, 30f,
                    RentalCars.NameOf(i), 21, DripKingsUi.Cream,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
                DripKingsUi.Label(root, "Rental Note " + i, 171f, y + 34f, 700f, 22f,
                    RentalCars.HireLineOf(i), 14, DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);

                if (RentalCars.OnHireIndex == i)
                    DripKingsUi.Label(root, "Rental State " + i, 896f, y + 11f, 205f, 39f,
                        "OUT", 15, DripKingsUi.Gold, TextAlignmentOptions.Center,
                        FontStyles.Bold, false);
                else if (RentalCars.CanHire(i))
                    DripKingsUi.SmallButton(root, "Rental Hire " + i, 896f, y + 12f, 205f, 38f,
                        "HIRE", () => HireCar(which));
            }

            DripKingsUi.Label(root, "Rental Note", NoticeX, 543f,
                NoticeWidth(Pages(PagedList.RentalCars), 850f), 23f,
                NoticeForFreeRoam(FreeRoamSection.Rental), 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            PagerStrip(root, "Rental Cars", PagedList.RentalCars);
        }

        /// <summary>
        /// Takes a car off the counter, and says what happened either way.
        ///
        /// <para>The refusal is the counter's own sentence rather than one written here, which
        /// is the arrangement the lease board and the sale board both have: the condition that
        /// hid the button and the reason a press would fail are the same string, so a screen
        /// cannot say one thing while the model means another.</para>
        /// </summary>
        private void HireCar(int index)
        {
            string why = RentalCars.WhyNotHirable(index);
            SetNotice(why ?? (RentalCars.TryHire(index)
                ? RentalCars.NameOf(index) + " is yours by the day. The fee runs from " +
                  "tomorrow."
                : "The counter would not let that car out. Nothing was charged."));
        }

        /// <summary>Clears what the hire owes without giving the car back.</summary>
        private void SettleHire()
        {
            int settled = RentalCars.SettleDueDays();
            SetNotice(settled <= 0
                ? "Nothing was settled. " + RentalCars.CounterNotice
                : settled + " day" + (settled == 1 ? "" : "s") + " settled. " +
                  RentalCars.CounterNotice);
        }

        /// <summary>Hands the keys back, settling the fee on the way.</summary>
        private void ReturnHire()
        {
            string why = RentalCars.WhyNotReturnable;
            SetNotice(why ?? (RentalCars.TryReturn()
                ? "Keys handed back. You are in your own car again."
                : "The counter would not take the keys. " + RentalCars.CounterNotice));
        }

        /// <summary>
        /// A section of this tree with nothing in it yet: TAXI / UBER, naming the queue piece
        /// that will fill it. RENTAL CARS was the other, until this run.
        ///
        /// <para><b>It names no holder app and offers no button out, unlike a CLASSIFIEDS
        /// skeleton, because there is nothing anywhere to be handed on to.</b> A fare does not
        /// exist under another name in this build - no file, type or key under <c>Assets</c>
        /// matches taxi or ride - so a button here would be the thing a skeleton leaf exists to
        /// avoid. What it carries instead is the walk back up, which is the one thing the two
        /// empty CLASSIFIEDS leaves do not have and the reason the queue is moving them.</para>
        /// </summary>
        private void DrawFreeRoamLeaf(RectTransform root, FreeRoamSection section)
        {
            Header(root, SectionTitle(section),
                AppTitle(App.FreeRoam) + " · " + SectionTitle(section));
            FreeRoamUpTab(root, "Free Roam Tab", TabX(0), AppTitle(App.FreeRoam));

            float y = NavRowY(0);
            DripKingsUi.Panel(root, "Roam Leaf Row", 154f, y, 970f, 112f, DripKingsUi.Tile);
            DripKingsUi.Label(root, "Roam Leaf Title", 172f, y + 8f, 700f, 30f,
                "NOTHING HERE YET", 20, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft,
                FontStyles.Bold, false);
            DripKingsUi.Label(root, "Roam Leaf Note", 172f, y + 42f, 930f, 26f,
                NoticeForFreeRoam(section), 15, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            DripKingsUi.Label(root, "Roam Leaf Queue", 172f, y + 70f, 930f, 24f,
                "Rides are the last FREE ROAM piece on the queue: a fare, and somewhere to " +
                "be taken that a player cannot already walk to.", 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
        }

        /// <summary>
        /// A step back up the FREE ROAM tree, drawn where a page tab would be. Its own helper
        /// rather than <see cref="UpTab"/> because that one walks the CLASSIFIEDS tree, and a
        /// back control that walked the wrong tree would leave a player on a page they never
        /// came from.
        /// </summary>
        private void FreeRoamUpTab(RectTransform root, string name, float x, string label) =>
            PageTab(root, name, x, TabRow, false, label, GoUpFreeRoam);

        /// <summary>
        /// Which car a row of the FREE ROAM list draws: row nought is the loaner, and the rest
        /// are the roster in the order it was bought.
        ///
        /// <para>Public and static so the suite can walk the list the way the page does rather
        /// than against a copy of this arithmetic - the habit <see cref="ListCount"/> and
        /// <see cref="HoldersOf"/> both have. A row outside the list reads as the loaner, for
        /// the reason <see cref="CarOwnership.IdAt"/> does: a save whose roster shrank between
        /// a draw and a press recovers forward onto a vehicle that is always there.</para>
        /// </summary>
        public static string FreeRoamCarIdAt(int row) =>
            row <= 0 ? CarOwnership.StarterCar : CarOwnership.IdAt(row - 1);

        /// <summary>
        /// What the MY CARS heading says about the vehicle under the player right now.
        ///
        /// <para>Three answers, because there are three tenures and the page has to be honest
        /// about all of them. A player on foot has no row marked and needs to know why; a
        /// player out in a hire has no row marked either, and needs to know that picking one of
        /// their own leaves the hire out rather than handing it back -
        /// <see cref="CarOwnership.TryDrive"/> writes the owned tenure and touches no hire
        /// key, which is the behaviour this line describes.</para>
        /// </summary>
        public static string DrivenVehicleLine
        {
            get
            {
                if (!CarOwnership.HasVehicle)
                    return "You are on foot. Pick a car to get back behind the wheel.";
                if (CarOwnership.DrivingHiredVehicle)
                    return "You are out in a hire. Taking one of yours leaves the hire out, " +
                           "not back.";
                return "Driving " + CarOwnership.NameOf(CarOwnership.DrivenVehicleId) +
                       ". Every shop asks about this one.";
            }
        }

        /// <summary>The line on a FREE ROAM section's row in the index.</summary>
        private static string FreeRoamRowNote(FreeRoamSection section)
        {
            switch (section)
            {
                // A count rather than a description, the habit the BUSINESS and FOR LEASE rows
                // set: the row a player presses to look is the row that tells them whether
                // there is anything to look at.
                case FreeRoamSection.MyCars:
                    return ListCount(PagedList.FreeRoamCars) == 1
                        ? "1 to drive"
                        : ListCount(PagedList.FreeRoamCars) + " to drive";
                // What is out, or what is on the counter. A count on a row whose page has
                // something on it, and the state of the hire when there is one, because the
                // one thing a player wants off this row without opening it is whether a car
                // of theirs is still somebody else's.
                case FreeRoamSection.Rental:
                    if (RentalCars.HasUnknownHire) return "A hire is out";
                    if (!RentalCars.HasHire) return RentalCars.Count + " on the counter";
                    return RentalCars.FeeDue > 0
                        ? RentalCars.NameOf(RentalCars.OnHireIndex) + " out, " +
                          RentalCars.FeeDue + " CR owed"
                        : RentalCars.NameOf(RentalCars.OnHireIndex) + " out, settled";
                case FreeRoamSection.Ride: return "Not built yet";
                default: return "";
            }
        }

        /// <summary>
        /// Leaves the tablet for the chosen course, and says what happened either way.
        ///
        /// <para>The notice is the whole reason this is a method rather than the callback
        /// wired straight to the tab. A course missing from this build refuses, and a player
        /// pressing DRIVE OUT and staying exactly where they are with nothing said would be
        /// looking at a control that does nothing - which is the failure the cue table and the
        /// <c>CUES</c> tripwire both exist to stop. It also refuses in a headless render,
        /// where there is no route to take.</para>
        /// </summary>
        private void DriveOut(Func<bool> driveOut)
        {
            if (driveOut != null && driveOut()) return;
            SetNotice("Cannot drive out: no course in this build to drive to.");
        }

        // ---------------------------------------------------------------------- helpers

        /// <summary>
        /// An app's name and the line under it.
        ///
        /// <para>The title's rect now stops a gap short of the leftmost tab rather than
        /// running 780 wide into the tab row. No app's name was ever long enough to reach
        /// that far, so nothing on screen moves; what changes is that the heading and the
        /// tabs no longer overlap as rectangles, which is what makes
        /// <see cref="TabCapacity"/> a statement the gate can check instead of a hope.</para>
        /// </summary>
        private static void Header(RectTransform root, string title, string subtitle)
        {
            DripKingsUi.Label(root, "Header", 150f, 259f, HeaderTitleWidth, 42f, title, 31,
                DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            DripKingsUi.Label(root, "Header Note", 152f, 298f, 960f, 23f, subtitle, 16,
                DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void AddTestCredits()
        {
            SetNotice(LocalGarage.AddDeveloperTestCredits()
                ? "+1,000 TEST CREDITS ADDED. Development mode only."
                : "Test refill unavailable. No credits were changed.");
        }
#endif
    }
}
