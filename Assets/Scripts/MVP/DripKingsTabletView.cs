using System;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// A single offline tablet launcher for the existing simulated marketplace.
    /// Apps share the same local inventory/credit balance; none contacts a real store.
    ///
    /// This half owns the state and is headless on purpose: the smoke tests drive it on a
    /// bare GameObject, and the screens in DripKingsTabletView.Ui.cs only read it.
    /// </summary>
    public sealed partial class DripKingsTabletView : MonoBehaviour
    {
        /// <summary>
        /// The apps on the slate. <c>Classifieds</c> is appended rather than slotted in
        /// beside the three it is going to absorb, so no existing member changes its ordinal:
        /// nothing saves an app today, but <c>DayNightCycleSmokeTests.PlayerRoutes</c> walks
        /// this enum to build the list of routes a player can press, and a renumbering would
        /// be a silent change to what that walk compares.
        ///
        /// <para><c>FreeRoam</c> is appended for the same reason, and it is the first app added
        /// since the launcher stopped being typed into the screen: it is a tile because
        /// <see cref="LauncherApps"/> names it, and it is a route a player can press because
        /// <see cref="ReachableApps"/> reads that list. Nothing else had to be told.</para>
        /// </summary>
        public enum App { Home, DBay, DepBoys, DAutoZone, Jobs, Gazette, Classifieds, FreeRoam }

        /// <summary>
        /// Where in the FREE ROAM tree the player is standing: its own index, the cars they own,
        /// or one of the two pieces still to come.
        ///
        /// <para><b>A tree rather than a tab row, following CLASSIFIEDS rather than D-BAY.</b>
        /// The owner's hub redesign names three things under FREE ROAM — choose one of your own
        /// cars, rent a car, call a taxi — and the queue splits them across three runs. Three
        /// tabs would exactly fill <see cref="TabCapacity"/> and leave the heading nothing to
        /// grow into, while a nav row page holds <see cref="NavRowCapacity"/> of five and lets
        /// the two unbuilt rows say so in a line of their own, which a tab cannot do.</para>
        ///
        /// <para>Not saved, like the other four section members: it is where a player is
        /// standing this minute, not a decision about their game.</para>
        /// </summary>
        public enum FreeRoamSection { Index, MyCars, Rental, Ride }

        /// <summary>
        /// What D-BAY is showing. The paper now carries cars as well as parts and the screen
        /// has room for one list at a time, so the app has two pages rather than a longer
        /// one: the part rows run from 340 to 533 and the footer note sits at 543, which
        /// leaves no vertical space for a second list underneath.
        ///
        /// A property rather than a private field, deliberately. Every run on this queue that
        /// went looking for a player's choice found it in a private field on a
        /// <see cref="MonoBehaviour"/> — unreachable by the batch gate, so nothing had ever
        /// covered it. This one is readable, and <see cref="OpenDBaySection"/> is the only way
        /// to set it, which is what lets the suite drive it headless.
        ///
        /// Not saved. A section is where a player is standing this minute, not a decision
        /// about their game, and <see cref="TrackCatalog"/> exists for the kind that is.
        /// </summary>
        public enum DBaySection { Parts, Cars }

        /// <summary>
        /// What DK JOBS is showing. The app now carries two unrelated things — the day-work
        /// board, which pays today, and the standing positions, which are an application and
        /// a shop for sale — and the page has room for three rows, not five. Two pages rather
        /// than a longer one, exactly as D-BAY split when the paper took on cars.
        ///
        /// Not saved, for the same reason a D-BAY section is not: it is where a player is
        /// standing this minute, not a decision about their game.
        ///
        /// <para>A third page now, for the forecourt's pumps. The careers page sells the
        /// station on a row that is already two rows in one, and the page runs out at the
        /// footer rule with no fourth row to have - so the one control the business has could
        /// not go there without pushing something off the bottom of the slate. The same
        /// measurement that split D-BAY, DK JOBS and DEP BOYS before it.</para>
        /// </summary>
        public enum JobsSection { DayWork, Careers, Pumps }

        /// <summary>
        /// What DEP BOYS is showing: the fitting counter it has always been, or the bodywork
        /// counter the damage item added.
        ///
        /// Two pages rather than one longer one, for the reason the other two split and this
        /// time measured rather than guessed: the paint row sits at 337 and three part rows
        /// run to 561, while the footer rule is at 572. There was no fourth row to have, so a
        /// repair bill squeezed onto this page would have had to push the paint row or the
        /// parts off the bottom of the slate.
        ///
        /// <para>A third page now, for the booth as a business. The same measurement decided
        /// it and the measurement is worth stating, because the obvious home was wrong: the
        /// other two businesses are listed on DK JOBS / CAREERS, whose three rows run from
        /// 330 to 562 against a footer rule at 572 - there is no fourth row to have there
        /// either, and DK JOBS already draws <see cref="TabCapacity"/> tabs, so it cannot
        /// grow a page to put one on. DEP BOYS had a free tab and already owns the paint,
        /// which is why the booth is sold at its own counter rather than beside the garage
        /// and the forecourt. The listing moving to a FOR SALE page of its own is the
        /// property item's business, not this one's.</para>
        ///
        /// Not saved, like the other two: it is where a player is standing this minute.
        /// </summary>
        public enum ServiceSection { Fitting, Bodywork, Paint }

        /// <summary>
        /// What CLASSIFIEDS is showing. The owner's decision of 2026-12-20, confirmed
        /// 2026-12-27: CLASSIFIEDS absorbs D-BAY, DAUTO ZONE and DK JOBS, and their listings
        /// become its subsections.
        ///
        /// <para><b>An index member rather than a tab row, and that is the shape decision this
        /// item turns on.</b> Every app that grew a second page here grew it as a tab beside
        /// the heading, and <see cref="TabCapacity"/> is three — what the heading leaves room
        /// for, and a figure the gate fails a fourth tab against. This app has five sections
        /// and one of them breaks down into three more, so tabs cannot carry it: the nav is a
        /// page of rows that opens a page, with <c>Index</c> being the row page itself. That
        /// also makes the tree extensible, which the owner's words ask for in as many words —
        /// "any section breaking down again as before".</para>
        ///
        /// Not saved, like the other three sections: it is where a player is standing this
        /// minute, not a decision about their game.
        /// </summary>
        public enum ClassifiedsSection { Index, HelpWanted, ForSale, ForLease, Clubs, SocialMedia }

        /// <summary>
        /// What FOR SALE is showing: its own index, or one of the three categories under it.
        /// A second level rather than three more rows on the first, because the owner's words
        /// put AUTO, AUTO PARTS and BUSINESS under FOR SALE rather than beside HELP WANTED,
        /// and a tree that flattens itself at the first opportunity is not a tree.
        /// </summary>
        public enum ForSaleCategory { Index, Auto, AutoParts, Business }

        public App CurrentApp { get; private set; } = App.Home;
        public bool AtHome => CurrentApp == App.Home;

        /// <summary>
        /// Which D-BAY page is in view. Parts by default, which is the page this app has
        /// always opened on. The reason has changed: cars can now be bought and sold, so
        /// opening here is no longer about hiding a page nobody can act on. It stays because
        /// parts are what a player with no money can still afford to look at.
        /// </summary>
        public DBaySection CurrentSection { get; private set; } = DBaySection.Parts;

        /// <summary>
        /// Which DK JOBS page is in view. The day-work board, because it is the page that
        /// pays today: a broke player sent here by a cue is looking for a round, not for a
        /// shop they cannot afford.
        /// </summary>
        public JobsSection CurrentJobsSection { get; private set; } = JobsSection.DayWork;

        /// <summary>
        /// Which DEP BOYS page is in view. The fitting counter, because that is the page this
        /// app has always opened on and the one a player arrives at holding a part. A car
        /// with nothing wrong with it is the usual case, so opening on a bill of nought would
        /// be opening on an empty page.
        /// </summary>
        public ServiceSection CurrentServiceSection { get; private set; } = ServiceSection.Fitting;

        /// <summary>
        /// Where in the CLASSIFIEDS tree the player is standing. The index, because an app
        /// whose job is to be a menu opens on its menu — and because landing anywhere else
        /// would mean a player's last visit decided what the app is for.
        /// </summary>
        public ClassifiedsSection CurrentClassifiedsSection { get; private set; } =
            ClassifiedsSection.Index;

        /// <summary>
        /// Which FOR SALE category is in view, or its index. Reset whenever the section
        /// changes, so FOR SALE opens on its own index rather than on whichever category was
        /// last looked at: the breadcrumb a player walked back out of is not a destination.
        /// </summary>
        public ForSaleCategory CurrentForSaleCategory { get; private set; } =
            ForSaleCategory.Index;

        /// <summary>
        /// Where in the FREE ROAM tree the player is standing. The index, for the reason
        /// CLASSIFIEDS opens on its own: an app whose home screen is a menu opens on its menu,
        /// and landing anywhere else would let a player's last visit decide what the app is for.
        /// </summary>
        public FreeRoamSection CurrentFreeRoamSection { get; private set; } =
            FreeRoamSection.Index;

        /// <summary>
        /// Every list on the tablet that is longer than its screen can be, named per screen
        /// rather than per catalogue.
        ///
        /// <para><b>Per screen is the decision, and it is the one thing here that could have
        /// gone the obvious way.</b> One catalogue - parts - is drawn on three pages: D-BAY,
        /// DAUTO ZONE and the DEP BOYS fitting counter. A page index held against the
        /// catalogue would mean paging D-BAY to page two silently turns the other two, so a
        /// player who walks from one shop to the next finds it open at page two with nothing
        /// on screen saying why. A page is where a reader is standing, and a reader stands on
        /// a screen, not in a catalogue.</para>
        ///
        /// <para>One enum and one array rather than five fields, so a sixth list is an entry
        /// here instead of a field plus edits wherever the others are read.</para>
        ///
        /// <para><b>The sixth list is the first whose length changes without the catalogue
        /// behind it changing.</b> <c>Business</c> draws the property board, which is however
        /// many businesses are listed on today's date - so the count this pager works against
        /// falls when a run ends and rises when one begins. Nothing had to be added for that:
        /// <see cref="ListPaging.ClampPage"/> already clamps on read rather than on write, and
        /// its own note names exactly this case, "a listing withdrawn". A player left on page
        /// two of a board that is now one page lands on page one instead of on nothing.</para>
        ///
        /// <para><b>The seventh list is the first whose rows are not all the same kind of
        /// thing.</b> <c>Lease</c> draws the lease board, which carries a business a player can
        /// take on beside a business of theirs they can let out - two verbs in one column. It
        /// pages off <see cref="PropertyLeases.RowCount"/> for the same reason <c>Business</c>
        /// pages off the sale board: the count moves with the date and with what the player
        /// owns, and <see cref="ListPaging.ClampPage"/> already clamps on read.</para>
        ///
        /// <para><b>The eighth list is the first drawn from the player's own property rather
        /// than from a catalogue or a board.</b> <c>FreeRoamCars</c> is the loaner plus
        /// <see cref="CarOwnership.Count"/>, so it grows on a purchase and shrinks on a sale -
        /// and a sale can happen on another screen entirely, D-BAY's car page, while this
        /// pager is sitting on page two. <see cref="ListPaging.ClampPage"/> clamping on read
        /// rather than on write is what makes that safe, exactly as it is for the two
        /// boards.</para>
        ///
        /// <para><b>The ninth list is the only one whose rows never change at all.</b>
        /// <c>RentalCars</c> is <see cref="RentalCars.Count"/> - a fixed counter, like the
        /// paper's cars - so it is here for the geometry rather than for the arithmetic: a
        /// fourth car on the counter would run through the footer rule without it, which is
        /// exactly the mistake every list on this tablet was hand-laid into once. Its pager
        /// costs nothing while the fleet is three and is the reason a fourth is a data change
        /// rather than a screen change.</para>
        /// </summary>
        public enum PagedList
        {
            DBayParts, DBayCars, DAutoZone, DepBoysFitting, DayWork, Business, Lease,
            FreeRoamCars, RentalCars
        }

        /// <summary>Raised whenever the visible app changes, so the view can rebuild.</summary>
        public event Action Changed;

        private string notice = "All shops are fictional. Purchases use local game credits only.";
        private int selectedPaint = -1;

        /// <summary>
        /// Which page of each list is in view. Not persisted, deliberately, where the chosen
        /// track and the pump markup are: those are a player's decisions and this is where
        /// they happen to be standing. A save that reopened a shop on page three of a list
        /// that has since shrunk to one page would be restoring a position, not a choice.
        /// </summary>
        private readonly int[] listPage =
            new int[Enum.GetValues(typeof(PagedList)).Length];

        /// <summary>
        /// Which page of a list is in view, clamped against the list as it stands now. Reads
        /// rather than writes do the clamping, so a part sold or a listing withdrawn cannot
        /// leave a player looking at a page that is no longer there and no list has to tell
        /// the pager it changed.
        /// </summary>
        public int PageOf(PagedList list)
        {
            if (!Enum.IsDefined(typeof(PagedList), list)) return 0;
            return ListPaging.ClampPage(listPage[(int)list], ListCount(list),
                ListCapacity(list));
        }

        /// <summary>
        /// Turns a list one page forward or back. Refuses a list that is not one and changes
        /// nothing, the same way the four section verbs refuse a section that is not one.
        ///
        /// <para>A turn past either end is refused rather than clamped silently, because the
        /// pager only draws the button for a page that exists: a turn arriving from nowhere
        /// is a caller's bug and honouring it would hide that bug behind a screen that looks
        /// right. What a player can press and what this will do are the same set.</para>
        /// </summary>
        public void TurnPage(PagedList list, int delta)
        {
            if (!Enum.IsDefined(typeof(PagedList), list)) return;
            if (delta == 0) return;

            int count = ListCount(list);
            int capacity = ListCapacity(list);
            int target = ListPaging.ClampPage(listPage[(int)list], count, capacity) + delta;
            if (target < 0 || target >= ListPaging.PageCount(count, capacity)) return;

            listPage[(int)list] = target;
            Changed?.Invoke();
        }

        /// <summary>
        /// Opens an app, and for CLASSIFIEDS winds its tree back to the index on the way in.
        ///
        /// <para>The three apps with a tab row keep the page they were left on, because a tab
        /// row shows a player every page it has and which one they are looking at. A tree
        /// does not: walking into CLASSIFIEDS and landing three rows deep in SOCIAL MEDIA
        /// would hide the other four sections behind a back button the player has no reason
        /// to press. So the one app whose home screen is a menu opens on its menu.</para>
        /// </summary>
        public void OpenApp(App app)
        {
            if (!Enum.IsDefined(typeof(App), app)) return;
            CurrentApp = app;
            if (app == App.Classifieds) ResetClassifiedsNav();
            // The second app whose home screen is a menu, wound back on the way in for the
            // reason above. Two apps now do this, which is why each winds back its own tree
            // rather than one verb knowing about both.
            if (app == App.FreeRoam) ResetFreeRoamNav();
            notice = NoticeForApp(app);
            Changed?.Invoke();
        }

        /// <summary>What an app says it is for the moment it opens.</summary>
        private static string NoticeForApp(App app)
        {
            switch (app)
            {
                case App.Home:
                    return "Select an app. Your credits and owned parts work across every shop.";
                case App.Classifieds:
                    return NoticeForClassifieds(ClassifiedsSection.Index, ForSaleCategory.Index);
                case App.FreeRoam:
                    return NoticeForFreeRoam(FreeRoamSection.Index);
                default:
                    return "Offline simulator — no real payments, player listings or outside stores.";
            }
        }

        /// <summary>Stands the CLASSIFIEDS tree back at its root, without raising Changed.</summary>
        private void ResetClassifiedsNav()
        {
            CurrentClassifiedsSection = ClassifiedsSection.Index;
            CurrentForSaleCategory = ForSaleCategory.Index;
        }

        /// <summary>Stands the FREE ROAM tree back at its root, without raising Changed.</summary>
        private void ResetFreeRoamNav()
        {
            CurrentFreeRoamSection = FreeRoamSection.Index;
        }

        public void GoHome() => OpenApp(App.Home);

        /// <summary>
        /// Turns D-BAY to one of its pages. Refuses a section that is not one and changes
        /// nothing, the same way <see cref="OpenApp"/> refuses an app that is not one: a
        /// caller handing over a value outside the enum has a bug, and quietly showing it
        /// some other page would hide it.
        ///
        /// The notice says what the page is for, because the notice line is the only place
        /// the paper can say what the page can do without writing it into a row that will
        /// outlive the fact. It said cars could not be bought until they could, and said
        /// nobody would take an offer until the selling item made one.
        /// </summary>
        public void OpenDBaySection(DBaySection section)
        {
            if (!Enum.IsDefined(typeof(DBaySection), section)) return;
            CurrentSection = section;
            notice = section == DBaySection.Cars
                ? "Pre-built cars from local sellers. A dealer buys yours back below asking."
                : "Buy local classified parts; seller postings are coming later.";
            Changed?.Invoke();
        }

        /// <summary>
        /// Turns DK JOBS to one of its pages. Refuses a section that is not one and changes
        /// nothing, exactly as <see cref="OpenDBaySection"/> does: a caller handing over a
        /// value outside the enum has a bug, and quietly showing some other page would hide
        /// it. The notice says what the page is for, which is the only place the app can say
        /// it without writing it into a row that will outlive the fact.
        /// </summary>
        public void OpenJobsSection(JobsSection section)
        {
            if (!Enum.IsDefined(typeof(JobsSection), section)) return;
            CurrentJobsSection = section;
            notice = NoticeFor(section);
            Changed?.Invoke();
        }

        /// <summary>
        /// Turns DEP BOYS to one of its pages. Refuses a section that is not one and changes
        /// nothing, exactly as the other two do.
        ///
        /// The bodywork notice is read off <see cref="CarRepair"/> rather than written here,
        /// so what the counter says about this car - a quote, or that there is nothing to put
        /// right - cannot disagree with what the page below it draws.
        /// </summary>
        public void OpenServiceSection(ServiceSection section)
        {
            if (!Enum.IsDefined(typeof(ServiceSection), section)) return;
            CurrentServiceSection = section;
            notice = NoticeFor(section);
            Changed?.Invoke();
        }

        /// <summary>
        /// Walks CLASSIFIEDS to one of its sections. Refuses a section that is not one and
        /// changes nothing, exactly as the other three section verbs do.
        ///
        /// <para>Changing section always resets the FOR SALE category, including when the
        /// section handed over is FOR SALE itself: that is what makes FOR SALE open on its own
        /// index rather than on whichever of its three a player last looked at. The cost is
        /// that re-pressing FOR SALE from a category page walks you up a level rather than
        /// doing nothing, which is the behaviour a breadcrumb has and a tab does not.</para>
        /// </summary>
        public void OpenClassifiedsSection(ClassifiedsSection section)
        {
            if (!Enum.IsDefined(typeof(ClassifiedsSection), section)) return;
            CurrentClassifiedsSection = section;
            CurrentForSaleCategory = ForSaleCategory.Index;
            notice = NoticeForClassifieds(section, ForSaleCategory.Index);
            Changed?.Invoke();
        }

        /// <summary>
        /// Walks FOR SALE to one of its categories. Refuses a category that is not one, and
        /// refuses any category at all while the player is not standing in FOR SALE.
        ///
        /// <para>The second refusal is the one worth naming. Setting a category from outside
        /// FOR SALE would have to open FOR SALE as well, and a verb that moves a player two
        /// levels is a verb that hides where they came from — a caller asking for a category
        /// from HELP WANTED has a bug, and silently honouring it would bury that bug under a
        /// screen that looks right. The gate drives the two verbs in the order a player
        /// presses them, which is the order they are written to accept.</para>
        /// </summary>
        public void OpenForSaleCategory(ForSaleCategory category)
        {
            if (!Enum.IsDefined(typeof(ForSaleCategory), category)) return;
            if (CurrentClassifiedsSection != ClassifiedsSection.ForSale) return;
            CurrentForSaleCategory = category;
            notice = NoticeForClassifieds(ClassifiedsSection.ForSale, category);
            Changed?.Invoke();
        }

        /// <summary>
        /// The way back up the tree: out of a FOR SALE category to the FOR SALE index, and out
        /// of a section to the section index. One verb rather than two, because what "up"
        /// means is a property of where the player is standing and not of which button they
        /// pressed — a back control that had to know its own depth would be a fourth place
        /// the tree's shape is written down.
        /// </summary>
        public void GoUpClassifieds()
        {
            if (CurrentClassifiedsSection == ClassifiedsSection.ForSale &&
                CurrentForSaleCategory != ForSaleCategory.Index)
            {
                CurrentForSaleCategory = ForSaleCategory.Index;
                notice = NoticeForClassifieds(ClassifiedsSection.ForSale, ForSaleCategory.Index);
                Changed?.Invoke();
                return;
            }

            OpenClassifiedsSection(ClassifiedsSection.Index);
        }

        /// <summary>
        /// Walks FREE ROAM to one of its sections. Refuses a section that is not one and
        /// changes nothing, exactly as the four section verbs above do.
        /// </summary>
        public void OpenFreeRoamSection(FreeRoamSection section)
        {
            if (!Enum.IsDefined(typeof(FreeRoamSection), section)) return;
            CurrentFreeRoamSection = section;
            notice = NoticeForFreeRoam(section);
            Changed?.Invoke();
        }

        /// <summary>
        /// The way back up the FREE ROAM tree, which is one level deep: any section to the
        /// section index. Its own verb rather than <see cref="GoUpClassifieds"/> because "up"
        /// is a property of the tree the player is standing in, and one verb reading two trees
        /// would be a second place each tree's shape is written down.
        /// </summary>
        public void GoUpFreeRoam() => OpenFreeRoamSection(FreeRoamSection.Index);

        /// <summary>
        /// How a FREE ROAM section is named, on its row and in its own heading. Spelled once,
        /// for the reason <see cref="SectionTitle(ClassifiedsSection)"/> is: the row a player
        /// presses and the heading they land on are drawn by different methods, and two
        /// literals would let the gate pass while the screen said something else.
        /// </summary>
        public static string SectionTitle(FreeRoamSection section)
        {
            switch (section)
            {
                case FreeRoamSection.MyCars: return "MY CARS";
                case FreeRoamSection.Rental: return "RENTAL CARS";
                case FreeRoamSection.Ride: return "TAXI / UBER";
                default: return AppTitle(App.FreeRoam);
            }
        }

        /// <summary>
        /// What a FREE ROAM page says it is for, in one line.
        ///
        /// <para><b>MY CARS says the thing this piece is required to say, and it is not a
        /// caveat.</b> Nothing in <c>RaceCarVisuals</c>, <c>ArcadeCarController</c>,
        /// <c>RaceHandlingFeedback</c>, <c>GarageVehiclePreview</c> or <c>CarBodyMesh</c> reads
        /// <see cref="CarOwnership"/> or <see cref="CarCatalog"/> at all, so choosing a car
        /// moves a saved id and every screen that reads it - fitment, the repair bill, the
        /// valuation, the fine - and does not move the thing in the scene. A row that silently
        /// changed nothing visible would be the dead-end control the cue table exists to stop,
        /// so the page says so rather than the queue saying it for it. The fix is a prefab per
        /// body, which is <i>Source real car art</i> in the owner's own section and not a
        /// run's to take.</para>
        ///
        /// <para>RENTAL CARS hands the question to <see cref="RentalCars.CounterNotice"/>,
        /// because that line is the only one on this tablet whose truth changes with the date:
        /// what a hire owes is the days since it was settled, so a notice written here would
        /// have been accurate only on the day nothing was out. TAXI / UBER still says what it
        /// is and that it is not built, following the habit the D-BAY notice set: a page that
        /// says so is the honest version of what is there, where a page implying a fare
        /// counter would be a shop with no till.</para>
        /// </summary>
        public static string NoticeForFreeRoam(FreeRoamSection section)
        {
            switch (section)
            {
                case FreeRoamSection.MyCars:
                    return "Pick the car you drive. The scene still draws one shape until " +
                           "real car art lands.";
                // The counter's own words rather than a line written here, because what this
                // page says changes with what is out and what is owed, and a notice that was
                // a literal would be right only on the day nothing was.
                case FreeRoamSection.Rental:
                    return RentalCars.CounterNotice;
                case FreeRoamSection.Ride:
                    return "Calling a ride is not built yet. Nothing here goes anywhere.";
                default:
                    return "Your own cars, a hire, or a ride. Pick a section.";
            }
        }

        /// <summary>
        /// How a CLASSIFIEDS section is named, on its row and in its own heading. Spelled once
        /// for the reason <see cref="AppTitle"/> is: a row a player presses and the heading
        /// they land on are drawn by different methods, and two literals would let the gate
        /// pass while the screen said something else.
        /// </summary>
        public static string SectionTitle(ClassifiedsSection section)
        {
            switch (section)
            {
                case ClassifiedsSection.HelpWanted: return "HELP WANTED";
                case ClassifiedsSection.ForSale: return "FOR SALE";
                case ClassifiedsSection.ForLease: return "FOR LEASE";
                case ClassifiedsSection.Clubs: return "CLUBS";
                case ClassifiedsSection.SocialMedia: return "SOCIAL MEDIA";
                default: return "CLASSIFIEDS";
            }
        }

        /// <summary>How a FOR SALE category is named, on its row and in its own heading.</summary>
        public static string CategoryTitle(ForSaleCategory category)
        {
            switch (category)
            {
                case ForSaleCategory.Auto: return "AUTO";
                case ForSaleCategory.AutoParts: return "AUTO PARTS";
                case ForSaleCategory.Business: return "BUSINESS";
                default: return "FOR SALE";
            }
        }

        /// <summary>
        /// What a CLASSIFIEDS page says it is for, in one line.
        ///
        /// <para><b>Three of the five sections are still skeletons, and their notices say so
        /// rather than implying a listing that is not there.</b> Those that describe listings
        /// existing today under another app's name say which app, until those listings move —
        /// the habit the D-BAY notice set when it said cars could not be bought until they
        /// could. FOR SALE and FOR LEASE are no longer among them: both read their own board,
        /// so what their heading says is what their page is about to draw.</para>
        /// </summary>
        public static string NoticeForClassifieds(ClassifiedsSection section,
            ForSaleCategory category)
        {
            switch (section)
            {
                case ClassifiedsSection.HelpWanted:
                    return "Day work and standing positions. Still listed under " +
                           AppTitle(App.Jobs) + " until they move here.";
                case ClassifiedsSection.ForSale:
                    return NoticeForCategory(category);
                // The second leaf of this tree with listings of its own. It reads the lease
                // table rather than naming a rent of its own, so the heading under the title
                // says what the rent is doing to the balance this minute.
                case ClassifiedsSection.ForLease:
                    return PropertyLeases.BoardNotice;
                case ClassifiedsSection.Clubs:
                    return "Clubs are not built yet. Nothing here can be joined.";
                case ClassifiedsSection.SocialMedia:
                    return "Sharing progress is not built yet. Nothing here posts anywhere.";
                default:
                    return "Jobs, help wanted and the marketplace. Pick a section.";
            }
        }

        /// <summary>What a FOR SALE category says it is for, in one line.</summary>
        private static string NoticeForCategory(ForSaleCategory category)
        {
            switch (category)
            {
                case ForSaleCategory.Auto:
                    return "Cars from local sellers. Still listed under " +
                           AppTitle(App.DBay) + " until they move here.";
                case ForSaleCategory.AutoParts:
                    return "Parts and upgrades. Still listed under " + AppTitle(App.DBay) +
                           " and " + AppTitle(App.DAutoZone) + " until they move here.";
                // The one leaf of the three that is no longer a skeleton. It reads the board
                // rather than naming a day of its own, so the heading under the title says
                // what is actually on it this minute.
                case ForSaleCategory.Business:
                    return PropertyListings.BoardNotice;
                default:
                    return "Cars, parts and businesses. Pick a category.";
            }
        }

        /// <summary>
        /// What each DK JOBS page says it is for, in one line.
        ///
        /// <para>A switch rather than a conditional pair, now that there are three pages: the
        /// pumps line is read off <see cref="GasStation"/> rather than written here, so the
        /// notice and the page below it cannot disagree about what the forecourt is asking -
        /// the habit <see cref="BodyworkNotice"/> set.</para>
        /// </summary>
        public static string NoticeFor(JobsSection section)
        {
            switch (section)
            {
                case JobsSection.Careers:
                    return "Standing positions and businesses for sale. These do not pay today.";
                case JobsSection.Pumps:
                    return GasStation.RunsStation
                        ? GasStation.PumpPriceNotice
                        : "The forecourt's own page. The station is listed for sale on CAREERS.";
                default:
                    return DayWork.BoardNotice;
            }
        }

        /// <summary>
        /// What each DEP BOYS page says it is for, in one line. A switch rather than a
        /// conditional pair now that there are three, for the reason DK JOBS became one.
        ///
        /// <para>The booth's line is read off <see cref="PaintShop"/> rather than written
        /// here, the same habit <see cref="BodyworkNotice"/> set and the pumps line kept: a
        /// booth that changes hands moves the price on the fitting page, the heading and this
        /// notice together, because all three ask the model rather than stating a number of
        /// their own.</para>
        /// </summary>
        public static string NoticeFor(ServiceSection section)
        {
            switch (section)
            {
                case ServiceSection.Bodywork:
                    return BodyworkNotice;
                case ServiceSection.Paint:
                    return PaintShop.CounterNotice;
                default:
                    return "Paint and part fitting. Labour is free once you own the shop.";
            }
        }

        /// <summary>
        /// What the bodywork counter says about the vehicle the player is in: the quote, or the
        /// reason there is no quote to give. One sentence, built from the repair model so the
        /// notice and the page agree.
        ///
        /// <para>The vehicle, not the car in their name: a counter quoting for a car parked in
        /// the garage while the player stands in front of it in a hire is a counter saying
        /// something untrue. A player on foot is told so, rather than read the first line —
        /// an unknown vehicle's condition is nought, which would have had the counter
        /// cheerfully quoting for a wreck nobody is in.</para>
        /// </summary>
        public static string BodyworkNotice
        {
            get
            {
                string id = CarOwnership.DrivenVehicleId;
                if (!CarOwnership.HasVehicle)
                    return "Bodywork and panel work. Nothing here to put right until you are " +
                           "in something.";
                if (!CarRepair.NeedsRepair(id))
                    return "Bodywork and panel work. Nothing to put right on this car.";
                if (!CarRepair.WorthMending(id))
                    return "Bodywork on " + CarOwnership.NameOf(id) + ": " +
                           CarRepair.WhyNoRepair(id);
                return "Bodywork on " + CarOwnership.NameOf(id) + ": " +
                       CarRepair.BillLine(id) + ".";
            }
        }

        /// <summary>
        /// How an app is named on its tile and in its own header.
        ///
        /// <para>Exists so the batch gate can hold <see cref="DayNightCycle"/> and this
        /// launcher to each other, the same way <c>DripKingsMenuController.HubLaneNames</c>
        /// does for the hub: a lane this build can reach has a route a player can press, and
        /// a lane that is only on the queue has none. Day work is read off the paper rather
        /// than driven to, so its route is a tile here, and the gate can now see that — a
        /// screen cannot be walked in batch mode, but the names it draws from can.</para>
        ///
        /// <para>Spelled once. These were four literals inside the launcher and would have
        /// been compared against a copy of themselves, with the gate passing while the screen
        /// said something else — the drift the hub's own name list was written to stop.</para>
        /// </summary>
        public static string AppTitle(App app)
        {
            switch (app)
            {
                case App.DBay: return "D-BAY";
                case App.DepBoys: return "DEP BOYS";
                case App.DAutoZone: return "DAUTO ZONE";
                case App.Jobs: return "DK JOBS";
                case App.Gazette: return "DK GAZETTE";
                case App.Classifieds: return "CLASSIFIEDS";
                case App.FreeRoam: return "FREE ROAM";
                default: return "HOME";
            }
        }

        /// <summary>
        /// The apps the launcher draws a tile for, in the order it draws them.
        ///
        /// <para><b>This list is the third piece of the CLASSIFIEDS item, and it is a list
        /// rather than five hand-typed tiles because of what the second piece's gate could
        /// not see.</b> D-BAY lost its tile when CLASSIFIEDS took the slot, and nothing
        /// failed: <c>DayNightCycleSmokeTests.PlayerRoutes</c> walked the <see cref="App"/>
        /// enum, so every app in the enum counted as a route a player could press whether or
        /// not any screen offered one. The launcher was typed in one file and the route list
        /// derived from another, and they could only agree because one was a superset of the
        /// other. The tiles are now drawn from this, and the gate reads
        /// <see cref="ReachableApps"/>, so a tile taken away without a route put back is a
        /// failing suite rather than a dead end found by a player.</para>
        ///
        /// <para>D-BAY, DAUTO ZONE and DK JOBS are off the launcher and their pages are
        /// untouched: every listing they carry is reached through the CLASSIFIEDS tree, which
        /// is what the item asked for. DEP BOYS keeps its tile because it is a counter rather
        /// than a listing - a part is fitted there, not bought - and DK GAZETTE because it is
        /// the news, which the owner's hub redesign renames rather than absorbs.</para>
        ///
        /// <para><b>FREE ROAM is the fourth tile, and the first app added to the launcher
        /// rather than taken off it.</b> It goes second because the owner's hub redesign reads
        /// FREE ROAM, CIRCUIT RACES, SOCIAL MEDIA, NEWS, CLASSIFIEDS and the two of those five
        /// that exist as tiles today should sit in that order; it does not go first because
        /// CLASSIFIEDS is where a player with nothing finds work, and three cues walk them
        /// there by name.</para>
        ///
        /// <para><b>The count is now four of the five slots the launcher really has.</b>
        /// <see cref="TileCapacity"/> is six, but the tester / MORE APPS panel takes the first
        /// free slot of its own - <c>slot = Mathf.Min(apps.Length, TileCapacity - 1)</c> - so
        /// five apps plus the panel is the true ceiling and the sixth app would be drawn
        /// underneath the panel with every suite still green, because the layout walk measures
        /// each rect against the footer rule and never against another rect. SOCIAL MEDIA
        /// piece 1 takes the fifth slot and the queue tells that run to add the overlap
        /// assertion before its tile. This run did not need it and did not add it: it is one
        /// app short of the collision, and an assertion written here would be written against
        /// a case this run cannot produce.</para>
        /// </summary>
        public static App[] LauncherApps() =>
            new[] { App.Classifieds, App.FreeRoam, App.DepBoys, App.Gazette };

        /// <summary>
        /// Which apps still hold a CLASSIFIEDS leaf's listings, newest-first in the order
        /// their buttons are drawn, or an empty array for a leaf whose listings do not exist
        /// anywhere yet.
        ///
        /// <para><b>An array rather than one app, and AUTO PARTS is why.</b> Parts are listed
        /// in two shops - D-BAY sells them and buys them back, DAUTO ZONE sells them - and
        /// while the launcher carried a DAUTO ZONE tile, naming only D-BAY here cost nothing.
        /// With the tile gone it would have cost the whole app: DAUTO ZONE would have been in
        /// the enum, drawable, measured by the layout suite and reachable from nowhere.</para>
        ///
        /// <para>Here rather than beside the page that draws the buttons, because this is no
        /// longer a drawing detail: it is half of what <see cref="ReachableApps"/> means, and
        /// the gate reads it.</para>
        /// </summary>
        public static App[] HoldersOf(ClassifiedsSection section, ForSaleCategory category)
        {
            if (section == ClassifiedsSection.HelpWanted) return new[] { App.Jobs };
            if (section != ClassifiedsSection.ForSale) return new App[0];

            switch (category)
            {
                case ForSaleCategory.Auto: return new[] { App.DBay };
                case ForSaleCategory.AutoParts: return new[] { App.DBay, App.DAutoZone };
                case ForSaleCategory.Business: return new[] { App.Jobs };
                default: return new App[0];
            }
        }

        /// <summary>
        /// Every app a player can actually open: the launcher's tiles, and the apps a
        /// CLASSIFIEDS leaf hands them on to. In <see cref="App"/> order, each named once.
        ///
        /// <para>What the gate holds against this is that it covers every app but
        /// <see cref="App.Home"/>. An app in the enum that nothing reaches is a page the
        /// layout suite measures, the day/night table may call open, and no player will ever
        /// see - which is the failure this project has met before from the other end, a
        /// control that goes nowhere.</para>
        /// </summary>
        public static App[] ReachableApps()
        {
            var seen = new System.Collections.Generic.List<App>();
            foreach (App app in LauncherApps())
                if (!seen.Contains(app)) seen.Add(app);

            foreach (ClassifiedsSection section in Enum.GetValues(typeof(ClassifiedsSection)))
                foreach (ForSaleCategory category in Enum.GetValues(typeof(ForSaleCategory)))
                    foreach (App holder in HoldersOf(section, category))
                        if (!seen.Contains(holder)) seen.Add(holder);

            var ordered = new System.Collections.Generic.List<App>();
            foreach (App app in Enum.GetValues(typeof(App)))
                if (seen.Contains(app)) ordered.Add(app);
            return ordered.ToArray();
        }

        /// <summary>The line under an app's name on its tile.</summary>
        public static string AppSubtitle(App app)
        {
            switch (app)
            {
                case App.DBay: return "Classifieds & marketplace";
                case App.DepBoys: return "Mechanic service & paint";
                case App.DAutoZone: return "Auto parts & upgrades";
                case App.Jobs: return "Day work, jobs & shops for sale";
                case App.Gazette: return "Community news & events";
                case App.Classifieds: return "Jobs, help wanted & marketplace";
                case App.FreeRoam: return "Your cars, hires & rides";
                default: return "Your apps";
            }
        }

        private void SetNotice(string message)
        {
            notice = message;
            Changed?.Invoke();
        }
    }
}
