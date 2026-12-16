#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the after-dark yard: the place, the crowd, and the record of who has been met.
    ///
    /// Five themes, in the order they matter.
    ///
    /// <para><b>The yard is somewhere, and it is not on the course.</b> A place a player drives
    /// to is a spot in a scene, so the gate holds it against the two numbers that bound it -
    /// the south connector's asphalt and the warehouse's north face, both built by
    /// <see cref="RaceDistrictStreets"/> - and against the four checkpoint gates, none of which
    /// may fall inside it. A yard overlapping the course would be a lot a racer drives through
    /// at speed, and a yard inside the warehouse would be cars parked in a building. Neither
    /// can be seen in batch mode, which is exactly why the arithmetic is kept out of the scene
    /// component and checked here.</para>
    ///
    /// <para><b>The crowd is a cadence, and the floor is one car.</b> Attendance is swept over
    /// several hundred nights rather than sampled: the same night always draws the same crowd,
    /// nobody arrives before their first night, and the yard is never empty after dark. That
    /// last one is the property a player feels - a drive out to an empty lot on a night they
    /// could not have predicted is the dead end this project keeps meeting - and it rests on
    /// one row of the cast rather than on the arithmetic of five, so it is asserted rather than
    /// reasoned about.</para>
    ///
    /// <para><b>The record is the identity the next two items hang off.</b> A wager needs
    /// somebody to haggle with, so the yard writes down who the player has stood in a lot with
    /// and on which night. The sweep walks nights until every face is known and holds that
    /// against a bound derived from the cast rather than typed.</para>
    ///
    /// <para><b>Nothing is run for money out here.</b> A hundred nights of driving out move no
    /// credits in either direction and take nothing off the shop's shelf. The yard is the first
    /// lane in the game that is open and pays nothing, and that has to be a fact rather than an
    /// omission nobody checked.</para>
    ///
    /// <para><b>The hours bite from the night side.</b> Every lane the clock governed before
    /// this one shut at sunset; this is the first that opens there, so <see cref="Visit"/> is
    /// refused in daylight and the yard says which hour it keeps rather than which build it is
    /// in.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: there is nothing to
    /// snapshot and nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class StreetHangoutSmokeTests
    {
        /// <summary>How many nights the attendance sweep walks. Past any cadence by a long way.</summary>
        private const int NightRun = 400;

        [MenuItem("Drip Kings/MVP/Run Street Hangout Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    CastShape(ref assertions);
                    ThePlace(ref assertions);
                    Parking(ref assertions);
                    Hours(ref assertions);
                    AttendanceSweep(ref assertions);
                    TheFloor(ref assertions);
                    Meeting(ref assertions);
                    EveryFaceIsReachable(ref assertions);
                    NothingIsRunForMoney(ref assertions);
                    CorruptSaves(ref assertions);
                    KeysAndClearing(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_HANGOUT_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_HANGOUT_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        private static void CastShape(ref int count)
        {
            Assert(StreetHangout.Count > 0, "somebody comes out to the yard", ref count);
            Assert(StreetHangout.At(-1) == null && StreetHangout.At(StreetHangout.Count) == null,
                "a position outside the cast is nobody", ref count);
            Assert(StreetHangout.IndexOf(null) < 0 && StreetHangout.IndexOf("") < 0 &&
                   StreetHangout.IndexOf("nobody-at-all") < 0,
                "an id nobody carries finds nobody", ref count);

            var ids = new HashSet<string>();
            var names = new HashSet<string>();
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);
                Assert(racer != null, "racer " + i + " exists", ref count);
                Assert(!string.IsNullOrEmpty(racer.Id), "racer " + i + " carries an id", ref count);
                Assert(ids.Add(racer.Id), "racer " + i + "'s id is its own", ref count);
                Assert(racer.Id == racer.Id.ToLowerInvariant() && !racer.Id.Contains(" "),
                    racer.Id + " is spelled as an id rather than as a name", ref count);
                Assert(!string.IsNullOrEmpty(racer.Name), "racer " + i + " has a handle",
                    ref count);
                Assert(names.Add(racer.Name), racer.Name + " is the only one of them", ref count);
                Assert(!string.IsNullOrEmpty(racer.Ride) && !string.IsNullOrEmpty(racer.Line),
                    racer.Name + " states a ride and a line", ref count);

                // A cadence of nought is somebody who exists and never arrives, and a first
                // night before the first day is somebody who was out there before the save was.
                Assert(racer.ShowsEveryNights >= 1,
                    racer.Name + " comes out at some interval", ref count);
                Assert(racer.FirstNight >= SimulationClock.FirstDay,
                    racer.Name + " is not out there before the game starts", ref count);

                Assert(StreetHangout.IndexOf(racer.Id) == i,
                    racer.Name + " is found by id, which is the only bridge back to a position",
                    ref count);
            }
        }

        /// <summary>
        /// The yard as a location: on a course this build carries, in the gap the district
        /// leaves for it, and clear of the four gates a race is run through.
        /// </summary>
        private static void ThePlace(ref int count)
        {
            Assert(!string.IsNullOrEmpty(StreetHangout.SceneName), "the yard names its course",
                ref count);
            Assert(StreetHangout.TrackIndex >= 0,
                "and that course is one of the catalogue's tracks", ref count);
            Assert(TrackCatalog.TrackAt(StreetHangout.TrackIndex).SceneName ==
                   StreetHangout.SceneName,
                "the track index points back at the same scene", ref count);
            Assert(StreetHangout.TrackLoadable ==
                   TrackCatalog.IsAvailable(StreetHangout.TrackIndex),
                "loadability is the catalogue's answer rather than a second opinion", ref count);

            // The same check the track suite makes, from the yard's side: a lane whose course
            // is missing from the build is a button that throws on load, with no way back.
            var inBuild = new HashSet<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    inBuild.Add(Path.GetFileNameWithoutExtension(scene.path));
            Assert(inBuild.Contains(StreetHangout.SceneName),
                "the hub offers a drive out to the yard but scene '" + StreetHangout.SceneName +
                "' is not an enabled entry in the build's scene list, so pressing it would " +
                "throw on load. Add it under File > Build Profiles.", ref count);

            float north = StreetHangout.LotCenter.z + StreetHangout.LotSize.y * 0.5f;
            float south = StreetHangout.LotCenter.z - StreetHangout.LotSize.y * 0.5f;
            Assert(StreetHangout.LotSize.x > 0f && StreetHangout.LotSize.y > 0f,
                "the yard has a footprint", ref count);
            Assert(north <= StreetHangout.RoadEdgeZ,
                "the yard stops at the road rather than running over it", ref count);
            Assert(south >= StreetHangout.WarehouseFaceZ,
                "and stops at the warehouse rather than inside it", ref count);
            Assert(StreetHangout.RoadEdgeZ > StreetHangout.WarehouseFaceZ,
                "the gap the yard fills is the right way round", ref count);

            // Not on the course. A lot a race is driven through is not a place anybody parks.
            Vector3[] gates = RaceDistrictStreets.CheckpointPositions;
            for (int i = 0; i < gates.Length; i++)
                Assert(!StreetHangout.InsideLot(gates[i]),
                    "checkpoint gate " + i + " is clear of the yard", ref count);

            Assert(StreetHangout.InsideLot(StreetHangout.LotCenter),
                "the middle of the yard is in the yard", ref count);
            Assert(!StreetHangout.InsideLot(StreetHangout.LotCenter + new Vector3(0f, 0f, 40f)) &&
                   !StreetHangout.InsideLot(StreetHangout.LotCenter + new Vector3(60f, 0f, 0f)),
                "and a point well outside it is not", ref count);
        }

        /// <summary>
        /// The spaces. Checked here rather than looked at, because a batch gate cannot see a
        /// scene but can prove the spaces are distinct, roomy, inside the yard and enough for
        /// everybody before a single cube is built.
        /// </summary>
        private static void Parking(ref int count)
        {
            Assert(StreetHangout.SlotCount > StreetHangout.Count,
                "there is a space spare, so a racer added to the cast has somewhere to park",
                ref count);
            Assert(StreetHangout.SlotPosition(-1) == Vector3.zero &&
                   StreetHangout.SlotPosition(StreetHangout.SlotCount) == Vector3.zero,
                "a space outside the yard is nowhere", ref count);

            var seen = new List<Vector3>();
            for (int i = 0; i < StreetHangout.SlotCount; i++)
            {
                Vector3 slot = StreetHangout.SlotPosition(i);
                Assert(StreetHangout.InsideLot(slot),
                    "space " + i + " is inside the yard", ref count);
                for (int j = 0; j < seen.Count; j++)
                    Assert(Vector3.Distance(seen[j], slot) >= StreetHangout.SlotSpacing - 0.01f,
                        "space " + i + " is a car's width clear of space " + j, ref count);
                seen.Add(slot);
            }

            Assert(StreetHangout.SlotSpacing > 2f,
                "the spaces are wider than a car, so nothing parks inside anything else",
                ref count);

            // The row sits centred across the yard, so adding a space widens it both ways
            // instead of walking it out of the lot - the row of hub buttons learned the same
            // lesson one level up.
            float first = StreetHangout.SlotPosition(0).x;
            float last = StreetHangout.SlotPosition(StreetHangout.SlotCount - 1).x;
            Assert(Mathf.Abs((first + last) * 0.5f - StreetHangout.LotCenter.x) < 0.01f,
                "the row of spaces is centred on the yard", ref count);
        }

        private static void Hours(ref int count)
        {
            Assert(StreetHangout.Lane == DayNightCycle.Activity.StreetHangout,
                "the yard names its own lane in the cycle table", ref count);
            Assert(Array.IndexOf(DripKingsMenuController.HubLaneNames(),
                       DayNightCycle.For(StreetHangout.Lane).DisplayName) >= 0,
                "and a player can press that lane's name on the hub", ref count);

            SimulationClock.Reset();
            Assert(!StreetHangout.OpenNow, "the yard is shut in daylight", ref count);
            Assert(StreetHangout.WhyShut() != null &&
                   StreetHangout.WhyShut().Contains("After dark"),
                "and blames the hour rather than the build", ref count);

            Assert(SimulationClock.SetPhase(DayPhase.Night), "stand the clock at night",
                ref count);
            Assert(StreetHangout.OpenNow, "the yard is open after dark", ref count);
            Assert(StreetHangout.WhyShut() == null,
                "and has no reason to give when it is", ref count);
        }

        /// <summary>
        /// Attendance over several hundred nights. The same night always draws the same crowd,
        /// nobody is out before their first night, and the crowd is always a subset of the cast
        /// that fits in the yard.
        /// </summary>
        private static void AttendanceSweep(ref int count)
        {
            int sizes = 0;
            var seenSizes = new HashSet<int>();

            for (int night = 1; night <= NightRun; night++)
            {
                int[] here = StreetHangout.PresentOn(night);
                Assert(here.Length == StreetHangout.PresentCountOn(night),
                    "night " + night + " counts exactly as many cars as it lists", ref count);
                Assert(here.Length <= StreetHangout.Count &&
                       here.Length <= StreetHangout.SlotCount,
                    "night " + night + " fits in the cast and in the yard", ref count);

                // The same night twice is the same crowd. A hangout whose crowd is a dice roll
                // cannot be learned, which is the whole content of the place before wagers.
                int[] again = StreetHangout.PresentOn(night);
                Assert(again.Length == here.Length, "night " + night + " is the same twice over",
                    ref count);
                for (int i = 0; i < here.Length; i++)
                    Assert(again[i] == here[i],
                        "night " + night + " draws the same faces in the same order", ref count);

                seenSizes.Add(here.Length);
                sizes = seenSizes.Count;
            }

            Assert(sizes > 1,
                "the yard is busier on some nights than others; one crowd size for every night " +
                "would be a cadence doing nothing", ref count);

            // Nobody arrives before they exist, swept rather than sampled.
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);
                for (int night = 0; night < racer.FirstNight; night++)
                    Assert(!StreetHangout.IsPresentOn(i, night),
                        racer.Name + " is not out on night " + night, ref count);
                Assert(StreetHangout.IsPresentOn(i, racer.FirstNight),
                    racer.Name + " is out on their first night", ref count);
                Assert(StreetHangout.IsPresentOn(i, racer.FirstNight + racer.ShowsEveryNights),
                    racer.Name + " is out again one interval later", ref count);
                Assert(!StreetHangout.IsPresentOn(-1, racer.FirstNight) &&
                       !StreetHangout.IsPresentOn(StreetHangout.Count, racer.FirstNight),
                    "and nobody outside the cast is out with them", ref count);
            }
        }

        /// <summary>
        /// The floor: the yard is never empty after dark. A drive out to an empty lot on a
        /// night a player could not have predicted is the failure this whole place exists to
        /// avoid, and it rests on one row of the cast rather than on five cadences happening
        /// to overlap.
        /// </summary>
        private static void TheFloor(ref int count)
        {
            for (int night = 1; night <= NightRun; night++)
                Assert(StreetHangout.PresentCountOn(night) >= 1,
                    "somebody is in the yard on night " + night, ref count);

            // And at least one of them keeps a cadence that guarantees it, rather than the
            // floor being a coincidence of the others.
            bool everyNight = false;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetHangout.At(i).ShowsEveryNights == 1 &&
                    StreetHangout.At(i).FirstNight <= SimulationClock.FirstDay)
                    everyNight = true;
            Assert(everyNight,
                "somebody runs the yard and is out every night, which is what the floor above " +
                "actually rests on", ref count);
        }

        /// <summary>
        /// The record: a night out, and a first meeting with everybody parked up in it.
        /// </summary>
        private static void Meeting(ref int count)
        {
            StreetHangout.ClearRecord();
            SimulationClock.Reset();

            Assert(StreetHangout.NightsAttended == 0 && StreetHangout.MetCount == 0 &&
                   StreetHangout.LastVisitDay == 0,
                "a fresh save has been nowhere and met nobody", ref count);
            for (int i = 0; i < StreetHangout.Count; i++)
                Assert(!StreetHangout.HasMet(i) && StreetHangout.MetOnNight(i) == 0,
                    "and knows none of them by name", ref count);

            // Daylight: refused outright. A player cannot be written down as having met a crowd
            // that is not there, which is the shape of hole the circuit entry closes by naming
            // its course.
            Assert(!StreetHangout.Visit(), "a drive out in daylight is refused", ref count);
            Assert(StreetHangout.NightsAttended == 0 && StreetHangout.MetCount == 0,
                "and writes nothing at all", ref count);

            Assert(SimulationClock.SetPhase(DayPhase.Night), "wait for nightfall", ref count);
            int night = SimulationClock.Day;
            int outThere = StreetHangout.PresentCount;
            Assert(outThere >= 1, "there is somebody out there to meet", ref count);

            Assert(StreetHangout.Visit(), "the first night out is recorded", ref count);
            Assert(StreetHangout.NightsAttended == 1 && StreetHangout.LastVisitDay == night,
                "one night, on tonight's date", ref count);
            Assert(StreetHangout.VisitedTonight, "and the yard knows they have been", ref count);
            Assert(StreetHangout.MetCount == outThere,
                "exactly the crowd that was parked up is now known", ref count);
            for (int i = 0; i < StreetHangout.Count; i++)
                Assert(StreetHangout.HasMet(i) == StreetHangout.IsHereTonight(i),
                    "a face is known only if it was there", ref count);
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetHangout.HasMet(i))
                    Assert(StreetHangout.MetOnNight(i) == night,
                        "and the night it was met is written down", ref count);

            // A second drive out the same night counts no second night and meets nobody new:
            // the date is the token, exactly as it is for a day-work round and a circuit entry.
            int met = StreetHangout.MetCount;
            Assert(!StreetHangout.Visit(), "a second drive out tonight records no second night",
                ref count);
            Assert(StreetHangout.NightsAttended == 1 && StreetHangout.MetCount == met &&
                   StreetHangout.LastVisitDay == night,
                "and changes nothing", ref count);

            // The next night is a night, and the crowd it draws may be different.
            Assert(SimulationClock.AdvanceToNextPhase() && SimulationClock.AdvanceToNextPhase(),
                "run the clock on to the next night", ref count);
            Assert(SimulationClock.Phase == DayPhase.Night && SimulationClock.Day == night + 1,
                "which is the next date, after dark", ref count);
            Assert(!StreetHangout.VisitedTonight, "and is a night they have not been out on",
                ref count);
            Assert(StreetHangout.Visit() && StreetHangout.NightsAttended == 2,
                "so driving out counts a second night", ref count);
            Assert(StreetHangout.MetCount >= met,
                "and the faces known never go backwards", ref count);
        }

        /// <summary>
        /// Every face can be met, and within a bound the cast itself states rather than one
        /// typed here: the latest first night plus the longest interval. A racer who could not
        /// be met inside that is a row in the table that a player would never reach.
        /// </summary>
        private static void EveryFaceIsReachable(ref int count)
        {
            StreetHangout.ClearRecord();
            SimulationClock.Reset();

            int bound = 0;
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);
                int latest = racer.FirstNight + racer.ShowsEveryNights;
                if (latest > bound) bound = latest;
            }
            Assert(bound > 0, "the cast states a bound on how long meeting everybody takes",
                ref count);

            int nightsOut = 0;
            while (SimulationClock.Day <= bound)
            {
                if (SimulationClock.Phase == DayPhase.Night)
                {
                    if (StreetHangout.Visit()) nightsOut++;
                    Assert(StreetHangout.NightsAttended == nightsOut,
                        "night " + SimulationClock.Day + " is counted once", ref count);
                }
                if (!SimulationClock.AdvanceToNextPhase()) break;
            }

            Assert(StreetHangout.MetCount == StreetHangout.Count,
                "every face in the yard has been met within " + bound + " nights of going out " +
                "every night; a racer who cannot be met inside their own interval is a row " +
                "nobody would ever reach", ref count);
            for (int i = 0; i < StreetHangout.Count; i++)
                Assert(StreetHangout.MetOnNight(i) > 0 &&
                       StreetHangout.MetOnNight(i) <= bound,
                    StreetHangout.At(i).Name + " was met on a night inside that bound", ref count);
        }

        /// <summary>
        /// Nothing is run for money out here. A hundred nights of driving out move no credits in
        /// either direction and take nothing off the shelf - the yard is the first lane in this
        /// game that is open and pays nothing, and the next item is the one that changes it.
        /// </summary>
        private static void NothingIsRunForMoney(ref int count)
        {
            StreetHangout.ClearRecord();
            SimulationClock.Reset();
            ClassifiedsMarket.Receive(500);
            ClassifiedsMarket.Restock(0, 7);

            int credits = ClassifiedsMarket.Credits;
            int stock = ClassifiedsMarket.ShopStock(0);
            int dayWork = DayWork.Earned;
            int circuit = CircuitRacing.Earned;

            for (int i = 0; i < 100; i++)
            {
                SimulationClock.AdvanceToNextPhase();
                StreetHangout.Visit();
            }

            Assert(StreetHangout.NightsAttended > 0,
                "the sweep really did go out there", ref count);
            Assert(ClassifiedsMarket.Credits == credits,
                "a hundred nights in the yard move no credits", ref count);
            Assert(ClassifiedsMarket.ShopStock(0) == stock,
                "and take nothing off the shelf", ref count);
            Assert(DayWork.Earned == dayWork && CircuitRacing.Earned == circuit,
                "and are not written down as wages or winnings either", ref count);
        }

        /// <summary>
        /// A corrupt or hand-edited save reads as "nothing we know of" rather than as a negative
        /// that would let the next night under-count, which is the habit every counter in this
        /// project keeps.
        /// </summary>
        private static void CorruptSaves(ref int count)
        {
            StreetHangout.ClearRecord();

            foreach (int corrupt in new[] { -1, -99, int.MinValue })
            {
                SimulationStore.Current.SetInt(StreetHangout.NightsAttendedKey, corrupt);
                SimulationStore.Current.SetInt(StreetHangout.LastVisitKey, corrupt);
                SimulationStore.Current.Save();
                Assert(StreetHangout.NightsAttended == 0,
                    "a nights-out count of " + corrupt + " reads as none", ref count);
                Assert(StreetHangout.LastVisitDay == 0,
                    "and a last visit of " + corrupt + " reads as never", ref count);
                Assert(!StreetHangout.VisitedTonight,
                    "so the yard does not think they are already out there", ref count);
            }

            StreetHangout.ClearRecord();
            Assert(StreetHangout.NightsAttended == 0 && StreetHangout.LastVisitDay == 0,
                "and clearing the record puts it back to nothing", ref count);
            Assert(StreetHangout.MetOnNight(-1) == 0 &&
                   StreetHangout.MetOnNight(StreetHangout.Count) == 0 &&
                   !StreetHangout.HasMet(-1),
                "a racer outside the cast has never been met", ref count);
        }

        /// <summary>
        /// Every key the yard writes is named by <see cref="StreetHangout.Keys"/>, and clearing
        /// the record leaves none of them behind. The clock learned this three runs ago: four
        /// suites named its one key as a literal and each would have left the second one behind
        /// when it gained a phase.
        /// </summary>
        private static void KeysAndClearing(ref int count)
        {
            string[] keys = StreetHangout.Keys();
            var unique = new HashSet<string>();
            for (int i = 0; i < keys.Length; i++)
            {
                Assert(!string.IsNullOrEmpty(keys[i]), "key " + i + " is a key", ref count);
                Assert(keys[i].StartsWith(StreetHangout.Prefix),
                    keys[i] + " is written under the yard's own prefix, so nothing of the " +
                    "player's save is in reach of a clear", ref count);
                Assert(unique.Add(keys[i]), keys[i] + " is named once", ref count);
            }
            Assert(keys.Length == StreetHangout.Count + 2,
                "the key list is a met-record each, plus the two counters", ref count);

            // Write to all of them, then clear, and check the store has nothing left.
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                SimulationClock.Reset();
                SimulationClock.SetPhase(DayPhase.Night);
                for (int i = 0; i < 20; i++)
                {
                    StreetHangout.Visit();
                    SimulationClock.AdvanceToNextPhase();
                    SimulationClock.AdvanceToNextPhase();
                }

                Assert(StreetHangout.NightsAttended > 0 && StreetHangout.MetCount > 0,
                    "twenty nights out leave something in the store", ref count);
                for (int i = 0; i < keys.Length; i++)
                    Assert(store.HasKey(keys[i]),
                        keys[i] + " is one of the keys a night out actually writes", ref count);

                StreetHangout.ClearRecord();
                for (int i = 0; i < keys.Length; i++)
                    Assert(!store.HasKey(keys[i]),
                        keys[i] + " is gone once the record is cleared", ref count);
                Assert(StreetHangout.NightsAttended == 0 && StreetHangout.MetCount == 0 &&
                       StreetHangout.LastVisitDay == 0,
                    "and the yard reads as never visited", ref count);
            }
        }

        private static void Wording(ref int count)
        {
            StreetHangout.ClearRecord();
            SimulationClock.Reset();

            Assert(StreetHangout.StatusLabel(-1) == "" &&
                   StreetHangout.StatusLabel(StreetHangout.Count) == "",
                "a racer outside the cast has no badge", ref count);

            // By day every badge says the same thing, and it is the hour rather than the build.
            for (int i = 0; i < StreetHangout.Count; i++)
                Assert(StreetHangout.StatusLabel(i) == "AFTER DARK",
                    "in daylight every badge names the hour", ref count);
            Assert(StreetHangout.CrowdLine().Contains("EMPTY"),
                "and the yard is honestly empty rather than silent", ref count);

            Assert(SimulationClock.SetPhase(DayPhase.Night), "stand at night", ref count);
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                string badge = StreetHangout.StatusLabel(i);
                Assert(!string.IsNullOrEmpty(badge), "racer " + i + " gets a badge", ref count);
                Assert(StreetHangout.IsHereTonight(i) == (badge == "NEW FACE" ||
                                                          badge == "HERE TONIGHT"),
                    "and the badge agrees with whether they are in the yard", ref count);
            }

            Assert(StreetHangout.CrowdLine().Contains(
                       StreetHangout.PresentCount == 1 ? "ONE" : StreetHangout.PresentCount
                           .ToString()),
                "after dark the yard says how many cars are in it", ref count);

            // The notice has to say the thing that is missing. A place with nothing to press
            // and no reason given is the dead control this project has met six times.
            Assert(StreetHangout.VenueNotice.Contains("money"),
                "the yard says plainly that nothing is run for money out there yet", ref count);
            Assert(StreetHangout.VenueNotice.Contains(StreetHangout.NightsAttended.ToString()),
                "and counts the nights the player has been", ref count);
            Assert(StreetHangout.ArrivedNotice().Contains(StreetHangout.VenueName) &&
                   StreetHangout.ArrivedNotice().Contains(SimulationClock.Day.ToString()),
                "arriving names the place and the night", ref count);

            // A badge changes the moment a face is known, so the page is a list that fills in
            // rather than one that reads the same on night one and night fifty. Before the
            // visit below, everybody out there is a NEW FACE; after it, they are known.
            bool strangers = false;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetHangout.IsHereTonight(i) && StreetHangout.StatusLabel(i) == "NEW FACE")
                    strangers = true;
            Assert(strangers, "an unmet face in the yard reads as a stranger", ref count);

            StreetHangout.Visit();
            bool known = false;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetHangout.IsHereTonight(i) && StreetHangout.StatusLabel(i) ==
                    "HERE TONIGHT") known = true;
            Assert(known, "and reads as known once the player has stood in the yard with them",
                ref count);
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
