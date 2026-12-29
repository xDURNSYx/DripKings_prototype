#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers FREE ROAM's second piece: the launcher tile, the section tree, and the
    /// pick-a-car list that the player's own property fills.
    ///
    /// <para><b>The assertion this suite exists for, and it is not about a screen.</b> The
    /// piece before this one split the vehicle a player is driving from the cars they own, so
    /// this page has to ask two questions that used to be one: which rows exist is property
    /// (<see cref="CarOwnership.Count"/>, <see cref="CarOwnership.IdAt"/>), and which row is
    /// marked DRIVING is the vehicle under the player
    /// (<see cref="CarOwnership.DrivenVehicleId"/>). While a hire is out those two disagree on
    /// purpose, and a page that read only the first would tell somebody sitting in a hired
    /// sedan that they are in their own coupe. That case is driven here rather than reasoned
    /// about, because no screen in a batch run has eyes.</para>
    ///
    /// <para>Runs entirely inside <see cref="SimulationStore.Isolate()"/>, like the cue suite
    /// and for the same reason: it buys cars, sells them, takes a vehicle on hire and puts the
    /// player on foot, and none of that may touch the owner's save even if it throws halfway.
    /// Two assertions at the end check the owner's balance is exactly where it was.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class FreeRoamSmokeTests
    {
        /// <summary>
        /// The longest a notice or a row line may be. The rects these land in are a single
        /// <c>NoWrap</c> line, so a line longer than its rect spills past it silently and the
        /// layout walk measures the rect and never the glyphs - the gap this project has
        /// written down and not closed. Measured here rather than eyeballed, the way the cue
        /// suite measures a cue.
        /// </summary>
        private const int LineLimit = 108;

        [MenuItem("Drip Kings/MVP/Run Free Roam Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);

            int count = 0;
            GameObject host = null;
            try
            {
                host = new GameObject("Drip Kings Free Roam Smoke");
                var tablet = host.AddComponent<DripKingsTabletView>();

                TheTile(ref count);
                TheWords(ref count);
                TheTree(tablet, ref count);

                using (SimulationStore.Isolate())
                {
                    TheList(tablet, ref count);
                    TheDrivenRow(ref count);
                    ThePager(tablet, ref count);
                }

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance is exactly where it was: every verb this suite " +
                    "calls writes through the store, so the save was never in its blast radius",
                    ref count);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref count);

                Debug.Log("DRIP_KINGS_ROAM_PASS: " + count + " assertions passed. " +
                    DripKingsTabletView.LauncherApps().Length + " launcher tiles against a " +
                    "true ceiling of " + (DripKingsTabletView.TileCapacity - 1) +
                    " apps plus the panel; " +
                    (Enum.GetValues(typeof(DripKingsTabletView.FreeRoamSection)).Length - 1) +
                    " sections; the pick-a-car list is the loaner plus the roster.");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_ROAM_FAIL: " + exception);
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
        /// The tile, and the launcher's real ceiling.
        ///
        /// <para><b>The second assertion here is the one worth reading.</b>
        /// <see cref="DripKingsTabletView.TileCapacity"/> is six and every suite in this
        /// project has held the launcher to it, but the tester / MORE APPS panel takes the
        /// first free slot of its own - <c>slot = Mathf.Min(apps.Length, TileCapacity - 1)</c>
        /// - so a sixth app and the panel are both drawn in slot five, on top of each other,
        /// with every suite still green. The layout walk cannot see it: it measures each rect
        /// against the footer rule and never against another rect. This checks the launcher
        /// against the ceiling it actually has rather than the one it states, which fails the
        /// sixth app here instead of leaving it to be found in a screenshot. The general
        /// case - any two widgets on any page in the same place - is still owed, and the queue
        /// gives it to whichever run fills the last slot.</para>
        /// </summary>
        private static void TheTile(ref int count)
        {
            DripKingsTabletView.App[] tiles = DripKingsTabletView.LauncherApps();
            Assert(Array.IndexOf(tiles, DripKingsTabletView.App.FreeRoam) >= 0,
                "FREE ROAM has a launcher tile, or the tree it carries is unreachable",
                ref count);
            Assert(tiles.Length <= DripKingsTabletView.TileCapacity - 1,
                "the launcher's apps leave the tester / MORE APPS panel a slot of its own: " +
                tiles.Length + " apps against a true ceiling of " +
                (DripKingsTabletView.TileCapacity - 1) + ", because the panel is drawn at " +
                "slot Min(apps, TileCapacity - 1) and a sixth app would be drawn underneath it",
                ref count);

            Assert(Array.IndexOf(DripKingsTabletView.ReachableApps(),
                       DripKingsTabletView.App.FreeRoam) >= 0,
                "FREE ROAM is among the apps a player can reach", ref count);

            // Each app is named once on the launcher. A tile drawn twice would take two slots
            // and move the panel, which is how the ceiling above gets spent without an app
            // being added.
            for (int i = 0; i < tiles.Length; i++)
                for (int j = i + 1; j < tiles.Length; j++)
                    Assert(tiles[i] != tiles[j],
                        "every launcher tile names a different app", ref count);
        }

        /// <summary>
        /// Every line this app draws from a table: the app's own name and subtitle, each
        /// section's title, each section's notice.
        /// </summary>
        private static void TheWords(ref int count)
        {
            Assert(DripKingsTabletView.AppTitle(DripKingsTabletView.App.FreeRoam) ==
                   "FREE ROAM",
                "the app is named FREE ROAM, which is the owner's own word for this section",
                ref count);
            Assert(DripKingsTabletView.AppTitle(DripKingsTabletView.App.FreeRoam) !=
                   DripKingsTabletView.AppTitle(DripKingsTabletView.App.Home),
                "the app has a name of its own rather than falling through to HOME's",
                ref count);
            Assert(DripKingsTabletView.AppSubtitle(DripKingsTabletView.App.FreeRoam) !=
                   DripKingsTabletView.AppSubtitle(DripKingsTabletView.App.Home),
                "the tile has a line of its own rather than falling through to HOME's",
                ref count);

            var sections = (DripKingsTabletView.FreeRoamSection[])
                Enum.GetValues(typeof(DripKingsTabletView.FreeRoamSection));

            foreach (DripKingsTabletView.FreeRoamSection section in sections)
            {
                string title = DripKingsTabletView.SectionTitle(section);
                string notice = DripKingsTabletView.NoticeForFreeRoam(section);

                Assert(!string.IsNullOrWhiteSpace(title),
                    section + " has a title", ref count);
                Assert(title.Trim() == title && !title.Contains("  "),
                    section + "'s title is tidy: it is drawn into a fixed rect", ref count);
                Assert(!string.IsNullOrWhiteSpace(notice),
                    section + " says what it is for", ref count);
                Assert(notice.Trim() == notice && !notice.Contains("  "),
                    section + "'s notice is tidy", ref count);
                Assert(notice.IndexOf('\n') < 0 && notice.IndexOf('\r') < 0,
                    section + "'s notice is one line, because the rect it lands in is one",
                    ref count);
                Assert(notice.Length <= LineLimit,
                    section + "'s notice fits the rect: " + notice.Length +
                    " characters against a " + LineLimit + " limit", ref count);
                Assert(notice.EndsWith("."),
                    section + "'s notice is a finished sentence", ref count);
            }

            // Each section's title is its own. Two sections sharing one would make every row
            // name and every heading in this tree ambiguous, and the rows are drawn from the
            // enum, so nothing on screen would say which page a player had opened.
            for (int i = 0; i < sections.Length; i++)
                for (int j = i + 1; j < sections.Length; j++)
                    Assert(DripKingsTabletView.SectionTitle(sections[i]) !=
                           DripKingsTabletView.SectionTitle(sections[j]),
                        sections[i] + " and " + sections[j] + " are named differently",
                        ref count);

            // The index's title is the app's, because the index *is* the app's home screen -
            // the arrangement CLASSIFIEDS has, where SectionTitle(Index) returns CLASSIFIEDS.
            Assert(DripKingsTabletView.SectionTitle(
                       DripKingsTabletView.FreeRoamSection.Index) ==
                   DripKingsTabletView.AppTitle(DripKingsTabletView.App.FreeRoam),
                "the index is titled with the app's own name", ref count);

            // The section still unbuilt says so. This is the honest-page rule rather than a
            // style check: a page that read like a counter with no till behind it is the dead
            // end CUES exists to stop one level deeper.
            //
            // **RENTAL CARS came off this list on 2026-12-29** and the removal is the whole
            // record of it: FREE ROAM piece 3's front half put a real counter behind that row,
            // so the notice is now RentalCars.CounterNotice and says what is out and what is
            // owed. This assertion failing is exactly how that landing announced itself, which
            // is what a tripwire of this kind is for - and the rule it enforces has not been
            // relaxed, it has been met. The counter's own honesty, including that damage is
            // not charged yet, is held by the RENTAL suite.
            foreach (DripKingsTabletView.FreeRoamSection unbuilt in new[]
                     {
                         DripKingsTabletView.FreeRoamSection.Ride
                     })
                Assert(DripKingsTabletView.NoticeForFreeRoam(unbuilt)
                           .IndexOf("not built yet", StringComparison.Ordinal) >= 0,
                    DripKingsTabletView.SectionTitle(unbuilt) +
                    " says it is not built yet rather than implying something is there",
                    ref count);

            // And the section that was on that list is now held to the opposite: it must not
            // say it is unbuilt, because it is. A notice that went back to a skeleton line
            // while the counter still worked would be the same dishonesty pointing the other
            // way, and nothing else in this project would catch it.
            Assert(DripKingsTabletView.NoticeForFreeRoam(
                           DripKingsTabletView.FreeRoamSection.Rental)
                       .IndexOf("not built yet", StringComparison.Ordinal) < 0,
                "RENTAL CARS no longer says it is unbuilt, because a counter is behind it",
                ref count);

            // And MY CARS says the thing the queue requires it to say: that picking a car does
            // not change the car in the scene. Checked against the words rather than trusted,
            // because the whole reason this piece was allowed to ship with the art decision
            // open is that the page owns up to it.
            string myCars = DripKingsTabletView.NoticeForFreeRoam(
                DripKingsTabletView.FreeRoamSection.MyCars);
            Assert(myCars.IndexOf("scene", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   myCars.IndexOf("art", StringComparison.OrdinalIgnoreCase) >= 0,
                "MY CARS says the scene still draws one shape until real car art lands, which " +
                "is what keeps its rows from being controls that silently change nothing",
                ref count);

            // Every line this page puts in the heading, in all three tenures, is one line that
            // fits. Driven for real further down; here only measured.
            Assert(DripKingsTabletView.DrivenVehicleLine.Length <= LineLimit,
                "the driven-vehicle heading fits the rect", ref count);
        }

        /// <summary>
        /// The tree: where the app opens, where each verb goes, what it refuses, and the walk
        /// back up.
        /// </summary>
        private static void TheTree(DripKingsTabletView tablet, ref int count)
        {
            tablet.OpenApp(DripKingsTabletView.App.FreeRoam);
            Assert(tablet.CurrentApp == DripKingsTabletView.App.FreeRoam,
                "the launcher opens the app", ref count);
            Assert(tablet.CurrentFreeRoamSection ==
                   DripKingsTabletView.FreeRoamSection.Index,
                "the app opens on its own index: an app whose home screen is a menu opens on " +
                "its menu", ref count);

            foreach (DripKingsTabletView.FreeRoamSection section in
                     Enum.GetValues(typeof(DripKingsTabletView.FreeRoamSection)))
            {
                tablet.OpenFreeRoamSection(section);
                Assert(tablet.CurrentFreeRoamSection == section,
                    "FREE ROAM walks to " + DripKingsTabletView.SectionTitle(section),
                    ref count);

                tablet.GoUpFreeRoam();
                Assert(tablet.CurrentFreeRoamSection ==
                       DripKingsTabletView.FreeRoamSection.Index,
                    "the way up from " + DripKingsTabletView.SectionTitle(section) +
                    " is the section index", ref count);
            }

            // A section that is not one is refused and changes nothing, the way every other
            // section verb on this view refuses.
            tablet.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.MyCars);
            tablet.OpenFreeRoamSection((DripKingsTabletView.FreeRoamSection)999);
            Assert(tablet.CurrentFreeRoamSection ==
                   DripKingsTabletView.FreeRoamSection.MyCars,
                "an unknown FREE ROAM section is refused and the page does not move",
                ref count);

            // Re-opening the app winds the tree back, exactly as CLASSIFIEDS does: landing a
            // player two rows deep would hide the other sections behind a back button they
            // have no reason to press.
            tablet.OpenApp(DripKingsTabletView.App.FreeRoam);
            Assert(tablet.CurrentFreeRoamSection ==
                   DripKingsTabletView.FreeRoamSection.Index,
                "re-opening FREE ROAM winds its tree back to the index", ref count);

            // And the two trees are independent. One GoUp verb reading both would be a second
            // place each tree's shape is written down, and this is what says they are not.
            tablet.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.Rental);
            tablet.OpenApp(DripKingsTabletView.App.Classifieds);
            tablet.OpenClassifiedsSection(DripKingsTabletView.ClassifiedsSection.ForLease);
            tablet.GoUpClassifieds();
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Index,
                "walking up the CLASSIFIEDS tree moves the CLASSIFIEDS tree", ref count);

            tablet.OpenApp(DripKingsTabletView.App.FreeRoam);
            tablet.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.Ride);
            tablet.GoUpFreeRoam();
            Assert(tablet.CurrentClassifiedsSection ==
                   DripKingsTabletView.ClassifiedsSection.Index &&
                   tablet.CurrentFreeRoamSection ==
                   DripKingsTabletView.FreeRoamSection.Index,
                "walking up the FREE ROAM tree moves the FREE ROAM tree and not the other",
                ref count);

            tablet.GoHome();
        }

        /// <summary>
        /// The list itself: what fills it, what each row names, and that it moves when the
        /// player's property does.
        /// </summary>
        private static void TheList(DripKingsTabletView tablet, ref int count)
        {
            CarOwnership.Forget();

            Assert(DripKingsTabletView.ListCount(
                       DripKingsTabletView.PagedList.FreeRoamCars) == 1,
                "a save that owns nothing still draws one row: the loaner. An empty page on " +
                "the one screen whose job is to say what you are driving would be a dead end",
                ref count);
            Assert(DripKingsTabletView.FreeRoamCarIdAt(0) == CarOwnership.StarterCar,
                "row nought is the loaner", ref count);

            // A row outside the list reads as the loaner rather than throwing, the habit
            // CarOwnership.IdAt has: a roster that shrank between a draw and a press - a car
            // sold on D-BAY's page while this pager sat on page two - recovers forward onto a
            // vehicle that is always there.
            Assert(DripKingsTabletView.FreeRoamCarIdAt(-4) == CarOwnership.StarterCar &&
                   DripKingsTabletView.FreeRoamCarIdAt(99) == CarOwnership.StarterCar,
                "a row outside the list reads as the loaner", ref count);

            ClassifiedsMarket.Receive(1000000);
            for (int i = 0; i < CarCatalog.Count; i++)
                CarOwnership.TryBuy(i);

            Assert(CarOwnership.Count == CarCatalog.Count,
                "every listing in the paper was bought, or the sweep below is measuring a " +
                "shorter roster than it thinks", ref count);
            Assert(DripKingsTabletView.ListCount(
                       DripKingsTabletView.PagedList.FreeRoamCars) ==
                   CarOwnership.Count + 1,
                "the list is the loaner plus the roster: " + (CarOwnership.Count + 1) +
                " rows", ref count);

            // Row by row, against the roster the page reads rather than against a copy of the
            // arithmetic. The ids have to line up in order, because a pager hands out a window
            // of row indices and nothing else says which car each one draws.
            for (int row = 1; row <= CarOwnership.Count; row++)
                Assert(DripKingsTabletView.FreeRoamCarIdAt(row) ==
                       CarOwnership.IdAt(row - 1),
                    "row " + row + " draws roster entry " + (row - 1), ref count);

            // Every row names a vehicle the ownership record can answer about, which is what
            // lets the row draw a name, a shape and a condition at all. Knows() rather than
            // Owns(), because the loaner is known and owned by nobody.
            int rows = DripKingsTabletView.ListCount(
                DripKingsTabletView.PagedList.FreeRoamCars);
            for (int row = 0; row < rows; row++)
            {
                string id = DripKingsTabletView.FreeRoamCarIdAt(row);
                Assert(CarOwnership.Knows(id),
                    "row " + row + " names a vehicle the record knows", ref count);
                Assert(!string.IsNullOrWhiteSpace(CarOwnership.NameOf(id)),
                    "row " + row + " has a name to draw", ref count);
                Assert(CarOwnership.NameOf(id) != CarOwnership.NoVehicleName,
                    "row " + row + " is a vehicle rather than the on-foot sentinel", ref count);
                Assert(CarOwnership.BodyClassOf(id) != CarCatalog.BodyClass.Unknown &&
                       Enum.IsDefined(typeof(CarCatalog.BodyClass),
                           CarOwnership.BodyClassOf(id)),
                    "row " + row + " has a shape to draw, which the parts page sorts by",
                    ref count);
                Assert(CarOwnership.ConditionOf(id) > 0 &&
                       CarOwnership.ConditionOf(id) <= CarValuation.Permille,
                    "row " + row + " has a condition to draw", ref count);
            }

            // Each row is a different vehicle. Two rows drawing one car would make DRIVE THIS
            // on either of them look like a choice when it is not.
            for (int a = 0; a < rows; a++)
                for (int b = a + 1; b < rows; b++)
                    Assert(DripKingsTabletView.FreeRoamCarIdAt(a) !=
                           DripKingsTabletView.FreeRoamCarIdAt(b),
                        "row " + a + " and row " + b + " draw different vehicles", ref count);

            // DRIVE THIS behind every row, which is the verb the queue names. Each one has to
            // actually take the wheel - the page offers the button on every row that is not
            // already being driven, so a row whose verb refused would be a dead control.
            for (int row = 0; row < rows; row++)
            {
                string id = DripKingsTabletView.FreeRoamCarIdAt(row);
                Assert(CarOwnership.TryDrive(id),
                    "row " + row + " can be driven", ref count);
                Assert(CarOwnership.DrivenVehicleId == id,
                    "pressing row " + row + " puts the player in that vehicle", ref count);
            }

            // The list shrinks when a car leaves the save, and the loaner row survives it.
            // The sale happens on another screen entirely, which is the case ClampPage is for.
            string sold = CarOwnership.IdAt(0);
            CarOwnership.TryDrive(CarOwnership.StarterCar);
            Assert(CarOwnership.TrySell(sold), "a car can be sold back", ref count);
            Assert(DripKingsTabletView.ListCount(
                       DripKingsTabletView.PagedList.FreeRoamCars) ==
                   CarOwnership.Count + 1,
                "the list falls with the roster when a car is sold elsewhere", ref count);
            Assert(DripKingsTabletView.FreeRoamCarIdAt(0) == CarOwnership.StarterCar,
                "the loaner is still row nought after a sale", ref count);

            tablet.GoHome();
        }

        /// <summary>
        /// Which row is marked DRIVING, in all three tenures. <b>The reason this suite
        /// exists.</b>
        /// </summary>
        private static void TheDrivenRow(ref int count)
        {
            CarOwnership.Forget();
            ClassifiedsMarket.Receive(1000000);
            Assert(CarOwnership.TryBuy(0), "a car to own", ref count);
            string owned = CarOwnership.IdAt(0);
            Assert(CarOwnership.TryDrive(owned), "and to be out in", ref count);

            Assert(CarOwnership.DrivenVehicleId == owned &&
                   CarOwnership.HasVehicle && !CarOwnership.DrivingHiredVehicle,
                "the owned row is the driven row while the player is in it", ref count);
            Assert(DripKingsTabletView.DrivenVehicleLine
                       .IndexOf(CarOwnership.NameOf(owned), StringComparison.Ordinal) >= 0,
                "the heading names the car the player is in", ref count);

            // The hire. ActiveCarId still names the owned car - that is what it is for - so a
            // page reading it would mark that row DRIVING while the player sits in something
            // else entirely. Both halves are asserted, because the bug is the gap between
            // them rather than either one.
            Assert(CarOwnership.TryHire("roam-test-hire", 900,
                       CarCatalog.BodyClass.Sedan, CarValuation.Permille),
                "a vehicle can be taken on hire", ref count);
            Assert(CarOwnership.ActiveCarId == owned,
                "the owned slot still names the player's own car while a hire is out, which " +
                "is exactly why the page may not read it to decide what is being driven",
                ref count);
            Assert(CarOwnership.DrivenVehicleId != owned &&
                   CarOwnership.DrivingHiredVehicle,
                "what the player is driving is the hire, so no row on this page is the " +
                "driven row", ref count);

            int rows = DripKingsTabletView.ListCount(
                DripKingsTabletView.PagedList.FreeRoamCars);
            for (int row = 0; row < rows; row++)
                Assert(!IsDrivingRow(row),
                    "row " + row + " is not marked DRIVING while the player is out in a hire",
                    ref count);
            Assert(DripKingsTabletView.DrivenVehicleLine
                       .IndexOf("hire", StringComparison.OrdinalIgnoreCase) >= 0,
                "the heading says the player is out in a hire rather than leaving the page " +
                "with nothing marked and nothing said", ref count);

            // Taking one of your own back leaves the hire out rather than handing it back,
            // which is what TryDrive does and what the heading promises.
            Assert(CarOwnership.TryDrive(owned), "the player can take their own car back",
                ref count);
            Assert(CarOwnership.HasHire,
                "the hire is still out after taking an owned car, which is what the heading " +
                "told the player would happen", ref count);
            Assert(IsDrivingRow(RowOf(owned)),
                "the owned row is marked DRIVING again", ref count);

            Assert(CarOwnership.EndHire(), "the hire can be handed back", ref count);

            // On foot. The loaner's id is the empty string and an unknown vehicle reads as the
            // NoVehicle sentinel, so a page comparing ids alone would match the loaner row for
            // a player who is in nothing at all.
            CarOwnership.DriveNothing();
            Assert(!CarOwnership.HasVehicle, "the player can be on foot", ref count);
            rows = DripKingsTabletView.ListCount(
                DripKingsTabletView.PagedList.FreeRoamCars);
            for (int row = 0; row < rows; row++)
                Assert(!IsDrivingRow(row),
                    "row " + row + " is not marked DRIVING for a player on foot - the loaner " +
                    "row above all, whose id is the empty string", ref count);
            Assert(DripKingsTabletView.DrivenVehicleLine
                       .IndexOf("foot", StringComparison.OrdinalIgnoreCase) >= 0,
                "the heading says the player is on foot", ref count);

            CarOwnership.TryDrive(CarOwnership.StarterCar);
            Assert(IsDrivingRow(0),
                "handing the loaner back marks row nought", ref count);
        }

        /// <summary>
        /// Whether the page would mark that row DRIVING, worked out the way
        /// <c>DrawMyCars</c> works it out. Here rather than in the view because it is one
        /// line and a <c>MonoBehaviour</c>'s draw method cannot be asked a question; if it
        /// ever grows past one line it belongs on the view with the suite reading it.
        /// </summary>
        private static bool IsDrivingRow(int row) =>
            CarOwnership.HasVehicle && !CarOwnership.DrivingHiredVehicle &&
            CarOwnership.DrivenVehicleId == DripKingsTabletView.FreeRoamCarIdAt(row);

        /// <summary>Which row draws that vehicle, or -1.</summary>
        private static int RowOf(string id)
        {
            int rows = DripKingsTabletView.ListCount(
                DripKingsTabletView.PagedList.FreeRoamCars);
            for (int row = 0; row < rows; row++)
                if (DripKingsTabletView.FreeRoamCarIdAt(row) == id) return row;
            return -1;
        }

        /// <summary>
        /// The pager, on the one list in the game whose length the player sets by buying
        /// things. Four rows against a capacity of three is a second page a player can reach
        /// in an ordinary save, which no other list here can yet say.
        /// </summary>
        private static void ThePager(DripKingsTabletView tablet, ref int count)
        {
            CarOwnership.Forget();
            ClassifiedsMarket.Receive(1000000);
            for (int i = 0; i < CarCatalog.Count; i++)
                CarOwnership.TryBuy(i);

            int rows = DripKingsTabletView.ListCount(
                DripKingsTabletView.PagedList.FreeRoamCars);
            int capacity = DripKingsTabletView.ListCapacity(
                DripKingsTabletView.PagedList.FreeRoamCars);
            int pages = ListPaging.PageCount(rows, capacity);

            Assert(pages > 1,
                "a player who has bought every car in the paper has more rows than one page " +
                "holds: " + rows + " against a capacity of " + capacity +
                ". This is the save in which a control in the pager's own column would be " +
                "drawn on top of the pager, which is why DRIVE OUT is a tab", ref count);

            tablet.OpenApp(DripKingsTabletView.App.FreeRoam);
            tablet.OpenFreeRoamSection(DripKingsTabletView.FreeRoamSection.MyCars);

            Assert(tablet.PageOf(DripKingsTabletView.PagedList.FreeRoamCars) == 0,
                "the list opens on its first page", ref count);
            tablet.TurnPage(DripKingsTabletView.PagedList.FreeRoamCars, 1);
            Assert(tablet.PageOf(DripKingsTabletView.PagedList.FreeRoamCars) == 1,
                "the list turns to its second page", ref count);

            // And the clamp that makes a shrinking list safe: a player left on page two of a
            // list that is now one page lands on page one rather than on nothing. The sale is
            // the one a player makes on D-BAY's page while standing here.
            CarOwnership.TryDrive(CarOwnership.StarterCar);
            for (int guard = 0; CarOwnership.Count > 0 && guard <= CarCatalog.Count; guard++)
                if (!CarOwnership.TrySell(CarOwnership.IdAt(0))) break;
            Assert(CarOwnership.Count == 0, "every car was sold back", ref count);
            Assert(tablet.PageOf(DripKingsTabletView.PagedList.FreeRoamCars) == 0,
                "a page index past the end of a list that shrank clamps back into it on read, " +
                "so selling every car from another screen cannot strand a reader", ref count);

            tablet.GoHome();
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
