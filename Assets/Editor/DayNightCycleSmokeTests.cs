#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the half of the day the clock stands in, and the table of what that governs.
    ///
    /// Three themes, in the order they matter.
    ///
    /// <para><b>One clock, not two.</b> The phase lives inside the day rather than beside it,
    /// so the rollover is the only thing that moves the date as a consequence of time passing,
    /// and <see cref="SimulationClock.AdvanceDay"/> leaves the phase exactly where it was. That
    /// second property is the load-bearing one: the 180-day demand sweep steps whole days and
    /// reads nothing but the date, so a day step that also flipped the phase would be a second
    /// clock inside the first and would have quietly produced a different table from the one
    /// the demand finding was read off. It is asserted from both phases and across a long run
    /// of cycles rather than at one convenient example.</para>
    ///
    /// <para><b>A window is not a phase.</b> <see cref="PhaseWindow"/> is a set and
    /// <see cref="DayPhase"/> is a position, and the whole point of them being two types is
    /// that neither can be compared from the wrong side. <see cref="DayNightCycle.Admits"/> is
    /// swept across every pair of the two rather than sampled, against an expectation written
    /// out independently of the implementation.</para>
    ///
    /// <para><b>The screens and the table are held to each other.</b> Every lane this build
    /// can reach has a route a player can press - a hub button or a tablet tile - and no lane
    /// that is only on the queue has one. Both directions fail. That is this project's recurring bug - DEV REFILL in a release player,
    /// a newspaper view no scene opens, a tester refill compiled out of the only build that
    /// needed it - and it has been found four times by reading code rather than by a gate, so
    /// here it is a gate.
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: there is nothing to
    /// snapshot and nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class DayNightCycleSmokeTests
    {
        /// <summary>How many whole day/night cycles the long run steps. Past any sweep length.</summary>
        private const int CycleRun = 200;

        [MenuItem("Drip Kings/MVP/Run Day Night Cycle Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    ZeroValues(ref assertions);
                    PhaseReads(ref assertions);
                    PhaseWrites(ref assertions);
                    Rollover(ref assertions);
                    DayStepsLeaveThePhaseAlone(ref assertions);
                    TimePassingCostsNothing(ref assertions);
                    AdmitsSweep(ref assertions);
                    TableShape(ref assertions);
                    EveryAppIsReachable(ref assertions);
                    HubAndTableAgree(ref assertions);
                    OpenAndShut(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_CYCLE_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_CYCLE_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>
        /// Every one of these enums has to fail safe at nought, because nought is what a save
        /// that was never written, or was written wrong, reads back as. A phase defaults to
        /// not knowing, a window to opening nothing, a lane to being unreachable, and an
        /// activity to being no activity. Any of them defaulting to the permissive value would
        /// be a corrupt save that claimed to be a working one.
        /// </summary>
        private static void ZeroValues(ref int count)
        {
            Assert((int)DayPhase.Unknown == 0, "an unrecorded phase is the zero value", ref count);
            Assert((int)PhaseWindow.Never == 0, "a window that states nothing is shut", ref count);
            Assert((int)DayNightCycle.Reach.Planned == 0,
                "a lane nobody finished is unreachable by default", ref count);
            Assert((int)DayNightCycle.Activity.Unknown == 0,
                "a defaulted activity is no activity", ref count);
            Assert(DayPhase.Daytime != DayPhase.Night, "the two halves are distinct", ref count);
        }

        private static void PhaseReads(ref int count)
        {
            SimulationClock.Reset();
            Assert(SimulationClock.FirstPhase == DayPhase.Daytime,
                "a save opens in daylight, not at night", ref count);
            Assert(SimulationClock.Phase == SimulationClock.FirstPhase,
                "a reset clock stands in the first phase", ref count);
            Assert(SimulationClock.Day == SimulationClock.FirstDay,
                "a reset clock stands on the first day", ref count);

            // A phase key holding something outside the enum must read as the default rather
            // than as Unknown, or every caller would have to handle a third case.
            foreach (int corrupt in new[] { 0, -1, 3, 99, int.MinValue, int.MaxValue })
            {
                SimulationStore.Current.SetInt("DripKings.Simulation.Phase", corrupt);
                SimulationStore.Current.Save();
                Assert(SimulationClock.Phase == SimulationClock.FirstPhase,
                    "a phase of " + corrupt + " reads as the first phase", ref count);
                Assert(SimulationClock.Phase != DayPhase.Unknown,
                    "a corrupt phase is never handed to a caller as Unknown", ref count);
            }

            // And it recovers forward from one rather than sticking.
            Assert(SimulationClock.AdvanceToNextPhase() && SimulationClock.Phase == DayPhase.Night,
                "the clock recovers forward from a corrupt phase", ref count);
        }

        private static void PhaseWrites(ref int count)
        {
            SimulationClock.Reset();

            Assert(SimulationClock.SetPhase(DayPhase.Night) &&
                   SimulationClock.Phase == DayPhase.Night,
                "the clock can be put into the night", ref count);
            Assert(SimulationClock.SetPhase(DayPhase.Daytime) &&
                   SimulationClock.Phase == DayPhase.Daytime,
                "and back into the day", ref count);

            int day = SimulationClock.Day;
            Assert(SimulationClock.SetPhase(DayPhase.Night) && SimulationClock.Day == day,
                "setting the phase does not move the date", ref count);

            // Refusal rather than a clamp, following the market's verbs: a caller asking for a
            // phase that does not exist has a bug, and quietly choosing one would hide it.
            foreach (DayPhase bad in new[] { DayPhase.Unknown, (DayPhase)3, (DayPhase)(-1) })
            {
                Assert(!SimulationClock.SetPhase(bad),
                    "a phase of " + (int)bad + " is refused", ref count);
                Assert(SimulationClock.Phase == DayPhase.Night && SimulationClock.Day == day,
                    "a refused phase writes nothing at all", ref count);
            }
        }

        private static void Rollover(ref int count)
        {
            SimulationClock.Reset();
            int firstDay = SimulationClock.Day;

            Assert(SimulationClock.AdvanceToNextPhase(),
                "the clock runs on from the morning", ref count);
            Assert(SimulationClock.Phase == DayPhase.Night,
                "daytime runs on into that same night", ref count);
            Assert(SimulationClock.Day == firstDay,
                "nightfall is the same date, not the next one", ref count);

            Assert(SimulationClock.AdvanceToNextPhase(),
                "the clock runs on from the night", ref count);
            Assert(SimulationClock.Phase == DayPhase.Daytime,
                "night runs on into a morning", ref count);
            Assert(SimulationClock.Day == firstDay + 1,
                "and that morning is the next date", ref count);

            // The long run: the two counters must stay one clock, not drift into two. A phase
            // that advanced the date on both steps, or on neither, passes the two assertions
            // above and fails here.
            SimulationClock.Reset();
            int start = SimulationClock.Day;
            for (int i = 0; i < CycleRun; i++)
            {
                Assert(SimulationClock.AdvanceToNextPhase() &&
                       SimulationClock.Phase == DayPhase.Night &&
                       SimulationClock.Day == start + i,
                    "cycle " + i + " reaches its night on its own date", ref count);
                Assert(SimulationClock.AdvanceToNextPhase() &&
                       SimulationClock.Phase == DayPhase.Daytime &&
                       SimulationClock.Day == start + i + 1,
                    "cycle " + i + " ends on the next morning", ref count);
            }
            Assert(SimulationClock.Day == start + CycleRun,
                CycleRun + " cycles advance exactly " + CycleRun + " days", ref count);

            // All or nothing at the rollover. A date that cannot move must leave the clock at
            // the end of its last night rather than at the start of a morning that never came.
            SimulationStore.Current.SetInt("DripKings.Simulation.Day", int.MaxValue);
            SimulationStore.Current.Save();
            Assert(SimulationClock.SetPhase(DayPhase.Night), "set up the last night", ref count);
            Assert(!SimulationClock.AdvanceToNextPhase(),
                "a rollover the date cannot take is refused", ref count);
            Assert(SimulationClock.Phase == DayPhase.Night &&
                   SimulationClock.Day == int.MaxValue,
                "a refused rollover moves neither the phase nor the date", ref count);
        }

        /// <summary>
        /// The property the demand sweep rests on. Stepping days is what the simulation does,
        /// and it must not touch the phase: if it did, the clock would be two clocks, and the
        /// 180-day table two runs built the demand finding on would have changed underneath it.
        /// </summary>
        private static void DayStepsLeaveThePhaseAlone(ref int count)
        {
            foreach (DayPhase held in new[] { DayPhase.Daytime, DayPhase.Night })
            {
                SimulationClock.Reset();
                Assert(SimulationClock.SetPhase(held), "hold the clock at " + held, ref count);
                int day = SimulationClock.Day;

                Assert(SimulationClock.AdvanceDay() && SimulationClock.Phase == held &&
                       SimulationClock.Day == day + 1,
                    "a day step from " + held + " keeps the phase", ref count);
                Assert(SimulationClock.AdvanceDays(37) && SimulationClock.Phase == held &&
                       SimulationClock.Day == day + 38,
                    "a multi-day step from " + held + " keeps the phase", ref count);

                // The sweep's own shape: many whole days, no phase in sight.
                for (int i = 0; i < 180; i++) SimulationClock.AdvanceDay();
                Assert(SimulationClock.Phase == held,
                    "180 day steps from " + held + " leave the phase untouched", ref count);
                Assert(SimulationClock.Day == day + 218,
                    "and the date is exactly the steps taken", ref count);

                Assert(!SimulationClock.AdvanceDays(0) && !SimulationClock.AdvanceDays(-4) &&
                       SimulationClock.Phase == held,
                    "a refused day step leaves the phase alone too", ref count);
            }

            // A reset returns both, not one. A reset that put the date back and kept the hour
            // would show up exactly once: as a sweep whose first day started at dusk.
            Assert(SimulationClock.SetPhase(DayPhase.Night), "stand the clock at night", ref count);
            SimulationClock.Reset();
            Assert(SimulationClock.Day == SimulationClock.FirstDay &&
                   SimulationClock.Phase == SimulationClock.FirstPhase,
                "a reset returns the date and the hour together", ref count);
        }

        /// <summary>
        /// Time passing is not an income and not a bill. Jobs and races arrive with the next
        /// queue items; until then a night is a night, and the gate says so rather than the
        /// next run having to find out.
        /// </summary>
        private static void TimePassingCostsNothing(ref int count)
        {
            SimulationClock.Reset();
            ClassifiedsMarket.Receive(500);
            ClassifiedsMarket.Restock(0, 5);

            int credits = ClassifiedsMarket.Credits;
            int stock = ClassifiedsMarket.ShopStock(0);

            for (int i = 0; i < 10; i++) SimulationClock.AdvanceToNextPhase();

            Assert(ClassifiedsMarket.Credits == credits,
                "five days and nights move no credits on their own", ref count);
            Assert(ClassifiedsMarket.ShopStock(0) == stock,
                "and take no stock off the shelf", ref count);
            Assert(SimulationClock.Day == SimulationClock.FirstDay + 5,
                "ten phase steps are five whole days", ref count);
            Assert(SimulationClock.Phase == SimulationClock.FirstPhase,
                "an even number of steps ends where it started", ref count);
        }

        /// <summary>
        /// Every window against every phase, with the expectation written out here rather than
        /// derived from the thing under test. Neither side gets the benefit of the doubt: a
        /// window of Never opens to nobody, and a phase of Unknown is admitted nowhere.
        /// </summary>
        private static void AdmitsSweep(ref int count)
        {
            var windows = new[]
            {
                PhaseWindow.Never, PhaseWindow.DaytimeOnly, PhaseWindow.NightOnly,
                PhaseWindow.AnyHour
            };
            var phases = new[] { DayPhase.Unknown, DayPhase.Daytime, DayPhase.Night };

            foreach (PhaseWindow window in windows)
                foreach (DayPhase phase in phases)
                {
                    bool expected =
                        (window == PhaseWindow.AnyHour &&
                         (phase == DayPhase.Daytime || phase == DayPhase.Night)) ||
                        (window == PhaseWindow.DaytimeOnly && phase == DayPhase.Daytime) ||
                        (window == PhaseWindow.NightOnly && phase == DayPhase.Night);

                    Assert(DayNightCycle.Admits(window, phase) == expected,
                        window + " against " + phase + " admits " + expected, ref count);
                }

            Assert(!DayNightCycle.Admits(PhaseWindow.Never, DayPhase.Daytime) &&
                   !DayNightCycle.Admits(PhaseWindow.Never, DayPhase.Night),
                "a window of Never opens in neither half", ref count);
            Assert(!DayNightCycle.Admits(PhaseWindow.AnyHour, DayPhase.Unknown),
                "even an all-hours window does not admit a phase it cannot read", ref count);
            Assert(!DayNightCycle.Admits((PhaseWindow)99, DayPhase.Daytime),
                "a window outside the enum opens nothing", ref count);
        }

        private static void TableShape(ref int count)
        {
            Assert(DayNightCycle.Count > 0, "the table has rows", ref count);
            Assert(DayNightCycle.At(-1) == null && DayNightCycle.At(DayNightCycle.Count) == null,
                "a position outside the table is nothing", ref count);
            Assert(DayNightCycle.For(DayNightCycle.Activity.Unknown) == null,
                "the zero activity has no row", ref count);

            for (int i = 0; i < DayNightCycle.Count; i++)
            {
                DayNightCycle.Lane lane = DayNightCycle.At(i);
                Assert(lane != null, "row " + i + " exists", ref count);
                Assert(!string.IsNullOrEmpty(lane.DisplayName),
                    "row " + i + " is named", ref count);
                Assert(lane.Activity != DayNightCycle.Activity.Unknown,
                    "row " + i + " names a real activity", ref count);
                Assert(lane.Window != PhaseWindow.Never,
                    "row " + i + " keeps some hours; a row open never is a row nobody wrote",
                    ref count);

                // Exactly one row per activity. Two rows for one activity would let the table
                // answer the same question two ways depending on which was found first.
                int matches = 0;
                for (int j = 0; j < DayNightCycle.Count; j++)
                    if (DayNightCycle.At(j).Activity == lane.Activity) matches++;
                Assert(matches == 1, lane.Activity + " has exactly one row", ref count);
                Assert(ReferenceEquals(DayNightCycle.For(lane.Activity), lane),
                    lane.Activity + " is found by name", ref count);

                // A planned row must say which queue item will deliver it: "not in this build
                // yet" with nothing after it reads to a player as a bug.
                if (lane.Reach == DayNightCycle.Reach.Open)
                    Assert(lane.PlannedUnder == "",
                        lane.Activity + " is built, so it waits on nothing", ref count);
                else
                    Assert(!string.IsNullOrEmpty(lane.PlannedUnder),
                        lane.Activity + " names the queue item that will deliver it", ref count);
            }

            // Every activity in the enum except the zero value has a row, so the enum and the
            // table cannot drift into disagreement about what the clock governs.
            foreach (DayNightCycle.Activity activity in
                     Enum.GetValues(typeof(DayNightCycle.Activity)))
            {
                if (activity == DayNightCycle.Activity.Unknown) continue;
                Assert(DayNightCycle.For(activity) != null,
                    activity + " has a row in the table", ref count);
            }
        }

        /// <summary>
        /// Every name a player can press, wherever it lives: the hub's lane buttons and the
        /// apps the tablet actually offers a way into. Day work is read off the paper rather
        /// than driven to, so its route is on the tablet and not a hub button, and a rule that
        /// only knew about the hub would have forced a second door onto one screen to satisfy
        /// a gate. Both lists are derived from the same sources the screens draw from, so
        /// neither can be a copy the gate compares against itself.
        ///
        /// <para><b>Reachable apps, not the <c>App</c> enum, and that change is the third
        /// piece of the CLASSIFIEDS item.</b> This walked the enum until now, so an app
        /// counted as a route whether or not any screen offered one - which held only while
        /// every app had a launcher tile. D-BAY lost its tile to CLASSIFIEDS in the first
        /// piece and nothing here noticed; the third piece takes DAUTO ZONE's and DK JOBS'
        /// too, and reaches all three through the CLASSIFIEDS tree instead. Asking the enum
        /// would have passed either way, which is to say it was not asking anything.</para>
        /// </summary>
        private static string[] PlayerRoutes()
        {
            string[] hub = DripKingsMenuController.HubLaneNames();
            DripKingsTabletView.App[] apps = DripKingsTabletView.ReachableApps();
            var routes = new string[hub.Length + apps.Length];
            Array.Copy(hub, routes, hub.Length);
            for (int i = 0; i < apps.Length; i++)
                routes[hub.Length + i] = DripKingsTabletView.AppTitle(apps[i]);
            return routes;
        }

        /// <summary>
        /// Every app the tablet can draw is an app a player can open, and the launcher is not
        /// the only way in.
        ///
        /// <para>This is the assertion the third piece of the CLASSIFIEDS item needed before
        /// it could take three tiles off the launcher. An app left in the enum with no tile
        /// and no leaf handing a player on to it is a page the layout suite still measures,
        /// the day/night table may still call open, and nobody can reach - the same dead
        /// control this project has met from the other end, with the screens and the table
        /// disagreeing in silence.</para>
        /// </summary>
        private static void EveryAppIsReachable(ref int count)
        {
            DripKingsTabletView.App[] reachable = DripKingsTabletView.ReachableApps();
            foreach (DripKingsTabletView.App app in
                     Enum.GetValues(typeof(DripKingsTabletView.App)))
            {
                if (app == DripKingsTabletView.App.Home) continue;
                Assert(Array.IndexOf(reachable, app) >= 0,
                    DripKingsTabletView.AppTitle(app) +
                    " is reachable: a launcher tile, or a CLASSIFIEDS leaf that opens it",
                    ref count);
            }

            Assert(Array.IndexOf(reachable, DripKingsTabletView.App.Home) < 0,
                "HOME is not listed as an app a player opens: it is where the launcher is",
                ref count);

            for (int i = 0; i < reachable.Length; i++)
                for (int j = i + 1; j < reachable.Length; j++)
                    Assert(reachable[i] != reachable[j],
                        "every reachable app is named once, so the route list cannot be " +
                        "padded by an app that is reached twice", ref count);

            // The launcher is a subset of what is reachable, never the whole of it: three of
            // the six apps are reached only through the tree after the third piece of the
            // CLASSIFIEDS item.
            DripKingsTabletView.App[] tiles = DripKingsTabletView.LauncherApps();
            Assert(tiles.Length < reachable.Length,
                "the launcher offers fewer apps than a player can reach, which is what the " +
                "CLASSIFIEDS tree is for", ref count);
            for (int i = 0; i < tiles.Length; i++)
                Assert(Array.IndexOf(reachable, tiles[i]) >= 0,
                    DripKingsTabletView.AppTitle(tiles[i]) +
                    " has a tile, so it is reachable", ref count);
        }

        /// <summary>
        /// The assertion with teeth, and it bites both ways. A lane this build can reach must
        /// have a route a player can press - a hub button, a launcher tile, or a CLASSIFIEDS
        /// leaf that opens the app - and a lane that is only on the queue must have none. The
        /// first catches a row opened before its screen exists; the second catches a control
        /// that goes nowhere, which is the failure this project has met five times.
        ///
        /// <para>Its teeth were blunt until the third piece of the CLASSIFIEDS item: the route
        /// list was the <c>App</c> enum, so a lane named after an app passed whether or not any
        /// screen offered a way in. DK JOBS is the lane that proves the difference - it has no
        /// hub button and, as of that piece, no tile either, so it now passes on the two leaves
        /// that open it and on nothing else.</para>
        /// </summary>
        private static void HubAndTableAgree(ref int count)
        {
            string[] hub = PlayerRoutes();
            Assert(hub != null && hub.Length > 0, "the hub offers something", ref count);
            Assert(Array.IndexOf(hub, DripKingsTabletView.AppTitle(
                       DripKingsTabletView.App.Jobs)) >= 0,
                "the tablet's own app names are among the routes, or the day-work lane would " +
                "be held to a hub button it deliberately does not have", ref count);

            DayNightCycle.Lane[] open = DayNightCycle.OpenLanes();
            int expectedOpen = 0;
            for (int i = 0; i < DayNightCycle.Count; i++)
                if (DayNightCycle.At(i).Reach == DayNightCycle.Reach.Open) expectedOpen++;
            Assert(open.Length == expectedOpen,
                "the open lanes are exactly the rows marked open", ref count);

            for (int i = 0; i < open.Length; i++)
                Assert(open[i].Reach == DayNightCycle.Reach.Open,
                    "every lane returned as open says it is", ref count);

            for (int i = 0; i < DayNightCycle.Count; i++)
            {
                DayNightCycle.Lane lane = DayNightCycle.At(i);
                bool onTheHub = Array.IndexOf(hub, lane.DisplayName) >= 0;

                if (lane.Reach == DayNightCycle.Reach.Open)
                    Assert(onTheHub,
                        lane.DisplayName + " is reachable, so a screen offers a way in",
                        ref count);
                else
                    Assert(!onTheHub,
                        lane.DisplayName + " is only on the queue, so no screen may offer a " +
                        "control for it", ref count);
            }
        }

        private static void OpenAndShut(ref int count)
        {
            // The garage and the tablet keep no hours, and the tablet is the reason why: it
            // carries D-BAY, which is where a broke player sells a car or a wrong part back.
            // An escape hatch with opening hours is not an escape hatch. Day work, the legal
            // circuit and the yard, which the last three queue items opened, are the lanes that
            // answer to the clock - and the yard is the first of them that answers the other
            // way round.
            foreach (DayPhase phase in new[] { DayPhase.Daytime, DayPhase.Night })
            {
                Assert(SimulationClock.SetPhase(phase), "stand the clock at " + phase, ref count);

                Assert(DayNightCycle.OpenNow(DayNightCycle.Activity.Tablet),
                    "the tablet is open at " + phase + "; the escape hatch never shuts",
                    ref count);
                Assert(DayNightCycle.OpenNow(DayNightCycle.Activity.Garage),
                    "the garage is open at " + phase, ref count);
                Assert(DayNightCycle.WhyShut(DayNightCycle.Activity.Tablet) == null,
                    "an open lane has no reason to give at " + phase, ref count);

                // The three lanes the clock actually governs, and the only ones that answer
                // differently in the two halves of the day. Both directions matter for each:
                // a daylight lane open at night would make the phase decorative, and a lane
                // shut by day would be a floor nobody can stand on and a card nobody can race.
                bool byDay = phase == DayPhase.Daytime;
                Assert(DayNightCycle.OpenNow(DayNightCycle.Activity.LegalCircuitRace) == byDay,
                    "the circuit is open at " + phase + ": " + byDay, ref count);
                string circuit = DayNightCycle.WhyShut(DayNightCycle.Activity.LegalCircuitRace);
                if (byDay)
                    Assert(circuit == null,
                        "an open card has no reason to give in daylight", ref count);
                else
                    Assert(circuit != null && circuit.Contains("Daylight"),
                        "a shut card blames the hour rather than the build, because the " +
                        "build does carry it now", ref count);

                Assert(DayNightCycle.OpenNow(DayNightCycle.Activity.PaperJobs) == byDay,
                    "day work is open at " + phase + ": " + byDay, ref count);
                string dayWork = DayNightCycle.WhyShut(DayNightCycle.Activity.PaperJobs);
                if (byDay)
                    Assert(dayWork == null,
                        "an open board has no reason to give in daylight", ref count);
                else
                    Assert(dayWork != null && dayWork.Contains("Daylight"),
                        "a shut board blames the hour rather than the build, because the " +
                        "build does carry it now", ref count);

                // The hangout is the mirror image, and the reason the phase is worth moving in
                // both directions: it is the first lane that is open at night and shut by day.
                // Before it landed, every lane the clock governed was a daylight one, so
                // waiting for nightfall opened nothing and the hub's own caption said so.
                Assert(DayNightCycle.OpenNow(DayNightCycle.Activity.StreetHangout) == !byDay,
                    "the hangout is open at " + phase + ": " + !byDay, ref count);
                string yard = DayNightCycle.WhyShut(DayNightCycle.Activity.StreetHangout);
                if (byDay)
                    Assert(yard != null && yard.Contains("After dark"),
                        "a shut yard blames the hour rather than the build, because the " +
                        "build does carry it now", ref count);
                else
                    Assert(yard == null,
                        "an open yard has no reason to give after dark", ref count);
            }

            Assert(DayNightCycle.WhyShut(DayNightCycle.Activity.Unknown) != null,
                "an activity with no row still answers rather than returning null", ref count);
            Assert(!DayNightCycle.OpenNow(DayNightCycle.Activity.Unknown),
                "and is not open", ref count);

            // The hours each governed lane keeps, read without the build in the way. The
            // hangout's pair is the one that says the two halves of the day are not the same
            // shape: one lane that shuts at sunset and one that opens there.
            Assert(DayNightCycle.KeepsHours(DayNightCycle.Activity.StreetHangout, DayPhase.Night) &&
                   !DayNightCycle.KeepsHours(DayNightCycle.Activity.StreetHangout, DayPhase.Daytime),
                "the hangout is written down as an after-dark lane", ref count);
            Assert(DayNightCycle.KeepsHours(DayNightCycle.Activity.PaperJobs, DayPhase.Daytime) &&
                   !DayNightCycle.KeepsHours(DayNightCycle.Activity.PaperJobs, DayPhase.Night),
                "day work is written down as a daylight lane", ref count);
            Assert(DayNightCycle.KeepsHours(DayNightCycle.Activity.LegalCircuitRace,
                       DayPhase.Daytime) &&
                   !DayNightCycle.KeepsHours(DayNightCycle.Activity.LegalCircuitRace,
                       DayPhase.Night),
                "the legal circuit is written down as a daylight lane", ref count);
            Assert(!DayNightCycle.KeepsHours(DayNightCycle.Activity.Unknown, DayPhase.Daytime),
                "an activity with no row keeps no hours", ref count);
        }

        private static void Wording(ref int count)
        {
            Assert(DayNightCycle.PhaseLabel(DayPhase.Daytime) !=
                   DayNightCycle.PhaseLabel(DayPhase.Night),
                "the two halves read differently", ref count);
            Assert(!string.IsNullOrEmpty(DayNightCycle.PhaseLabel(DayPhase.Unknown)),
                "even an unreadable phase has something to print", ref count);

            SimulationClock.Reset();
            string morning = DayNightCycle.NextPhaseLabel();
            string morningClock = DayNightCycle.ClockLine();
            Assert(SimulationClock.SetPhase(DayPhase.Night), "stand at night", ref count);
            string nightLabel = DayNightCycle.NextPhaseLabel();

            Assert(morning != nightLabel,
                "the button that moves the clock says different things at different hours",
                ref count);
            Assert(!string.IsNullOrEmpty(morning) && !string.IsNullOrEmpty(nightLabel),
                "and says something in both", ref count);
            Assert(!string.IsNullOrEmpty(DayNightCycle.NextPhaseCaption()),
                "the line under it says something too", ref count);

            Assert(morningClock.Contains(DayNightCycle.PhaseLabel(DayPhase.Daytime)),
                "the clock line names the half of the day", ref count);
            Assert(morningClock.Contains(SimulationClock.FirstDay.ToString()),
                "and the date", ref count);

            // Every planned lane is named somewhere a player can read it. A row that exists
            // only in the source is a plan, not a cycle.
            string planned = DayNightCycle.PlannedLine();
            int stillToCome = 0;
            for (int i = 0; i < DayNightCycle.Count; i++)
            {
                DayNightCycle.Lane lane = DayNightCycle.At(i);
                if (lane.Reach == DayNightCycle.Reach.Open) continue;
                stillToCome++;
                Assert(planned.Contains(lane.DisplayName),
                    lane.DisplayName + " is named in the line the hub prints", ref count);
            }

            // And the line disappears entirely when there is nothing left to promise. With the
            // hangout open every row in the table is now reachable, so a "STILL TO COME:" with
            // nothing after it is exactly what the hub would print if this were left to a
            // length check on the array rather than on its contents.
            Assert((planned.Length > 0) == (stillToCome > 0),
                "the hub promises something later only while a lane is still planned", ref count);

            // Waiting for nightfall opens something now, which it did not before the yard
            // landed: every lane the clock governed was a daylight one, so the caption under
            // the hub's clock button read "NIGHT OPENS NOTHING NEW YET" and a night cost and
            // earned nothing at either end.
            SimulationClock.Reset();
            Assert(DayNightCycle.NextPhaseCaption().Contains(
                       DayNightCycle.For(DayNightCycle.Activity.StreetHangout).DisplayName),
                "the coming night is advertised by the lane that opens in it", ref count);
            Assert(SimulationClock.SetPhase(DayPhase.Night), "stand at night again", ref count);
            Assert(DayNightCycle.NextPhaseCaption().Contains(
                       DayNightCycle.For(DayNightCycle.Activity.LegalCircuitRace).DisplayName) ||
                   DayNightCycle.NextPhaseCaption().Contains(
                       DayNightCycle.For(DayNightCycle.Activity.PaperJobs).DisplayName),
                "and the coming morning by one of the lanes that opens in it", ref count);
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
