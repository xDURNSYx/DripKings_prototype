#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Exercises the store seam: the two implementations' contract, the isolation scope, and
    /// the thing the seam exists for — that the simulation follows whichever store is in force
    /// and that an isolated run cannot reach the player's save.
    ///
    /// The last two sections are the ones with teeth. Everything else here could pass while
    /// the seam was wired up wrongly: a <c>Store</c> property that was read once and cached,
    /// or a class left calling PlayerPrefs directly, would still hand back the right values in
    /// the game and would quietly write a tuning run into the real save. So the clock, the
    /// market, the site figures and the tuning set are each driven through an isolation and
    /// checked on both sides of it, and a whole run is checked key by key against a snapshot
    /// of the save taken before it.
    ///
    /// Every key this suite writes to the player's save is snapshotted and put back, as the
    /// other suites do.
    /// </summary>
    public static class SimulationStoreSmokeTests
    {
        private const string Prefix = "DripKings.Simulation.";
        private const string DayKey = Prefix + "Day";
        private const string TrafficKey = Prefix + "TrafficPerDay";
        private const string ReturnChanceKey = Prefix + "ReturnChancePercent";
        private const string JobsKey = Prefix + "JobsWaiting";
        private const string SettingsKey = Prefix + "DemandSettings";
        private const string CounterKey = Prefix + "CustomerCounter";
        private const string LastDayKey = Prefix + "CustomerLastDay";
        private const string RosterCountKey = Prefix + "RosterCount";
        private const string RosterNextKey = Prefix + "RosterNext";
        private const string StockPrefix = "DripKings.Classifieds.ShopStock.";

        /// <summary>A key of this suite's own, so the PlayerPrefs contract is checked on nothing real.</summary>
        private const string ProbeKey = Prefix + "StoreSuiteProbe";

        /// <summary>The player-save keys a run must leave exactly as it found them.</summary>
        private static readonly string[] SaveKeys =
        {
            ClassifiedsMarket.CreditsKey,
            // PhaseKey joined DayKey when the clock gained a half of the day. This suite
            // resets the clock outside an isolation on purpose - it is comparing a real save
            // against an isolated one - so both of the clock's keys have to be put back.
            DayKey, SimulationClock.PhaseKey, TrafficKey, ReturnChanceKey, JobsKey,
            CounterKey, LastDayKey, RosterCountKey, RosterNextKey
        };

        [MenuItem("Drip Kings/MVP/Run Simulation Store Tests")]
        public static void Run()
        {
            var savedInts = new Dictionary<string, int>();
            var absentInts = new List<string>();
            bool hadSettings = PlayerPrefs.HasKey(SettingsKey);
            string savedSettings = PlayerPrefs.GetString(SettingsKey, string.Empty);
            bool hadProbe = PlayerPrefs.HasKey(ProbeKey);
            Snapshot(savedInts, absentInts);

            int assertions = 0;
            try
            {
                MemoryContract(ref assertions);
                PlayerSaveContract(ref assertions);
                IsolationScope(ref assertions);
                SimulationFollowsTheStore(ref assertions);
                RunWritesNothingToTheSave(ref assertions);
                FlushesCostNothing(ref assertions);

                Debug.Log("DRIP_KINGS_STORE_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_STORE_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                // A failure part-way through must not leave the simulation isolated, or every
                // suite after this one would be writing into a store that is about to vanish.
                if (SimulationStore.IsIsolated)
                    Debug.LogWarning("DRIP_KINGS_STORE: isolation outlived the suite and was dropped.");
                ShopDemand.ClearRows();
                if (!hadProbe) PlayerPrefs.DeleteKey(ProbeKey);
                if (hadSettings) PlayerPrefs.SetString(SettingsKey, savedSettings);
                else PlayerPrefs.DeleteKey(SettingsKey);
                Restore(savedInts, absentInts);
            }
        }

        /// <summary>
        /// A run's store answers as PlayerPrefs does, including where PlayerPrefs is lenient:
        /// an unwritten key reads as the caller's fallback, and a key written as one kind and
        /// read as the other reads as the fallback rather than throwing. A store that threw
        /// there would turn a harmless read inside a scoring loop into a dead run.
        /// </summary>
        private static void MemoryContract(ref int assertions)
        {
            var store = new MemoryStore();

            Assert(!store.HasKey("absent") && store.GetInt("absent", 7) == 7 &&
                   store.GetString("absent", "fallback") == "fallback",
                "an unwritten key reads as the caller's fallback", ref assertions);

            store.SetInt("day", 12);
            Assert(store.HasKey("day") && store.GetInt("day", 0) == 12,
                "a number written is the number read back", ref assertions);

            store.SetString("settings", "{}");
            Assert(store.HasKey("settings") && store.GetString("settings", string.Empty) == "{}",
                "text written is the text read back", ref assertions);

            Assert(store.GetString("day", "fallback") == "fallback" &&
                   store.GetInt("settings", -1) == -1,
                "a key read as the wrong kind reads as the fallback rather than throwing",
                ref assertions);

            store.SetString("day", "now text");
            Assert(store.GetInt("day", -1) == -1 && store.GetString("day", string.Empty) == "now text",
                "writing the other kind over a key replaces it rather than leaving both",
                ref assertions);

            store.DeleteKey("day");
            Assert(!store.HasKey("day") && store.GetInt("day", 3) == 3,
                "a deleted key is gone", ref assertions);

            int keysBefore = store.KeyCount;
            store.SetInt(null, 1);
            store.SetString(string.Empty, "x");
            Assert(store.KeyCount == keysBefore && !store.HasKey(null) &&
                   !store.HasKey(string.Empty) && store.GetInt(null, 5) == 5,
                "a key that is null or empty is refused and written nowhere", ref assertions);
            store.DeleteKey(null);
            Assert(store.KeyCount == keysBefore,
                "deleting a key that is null does nothing rather than throwing", ref assertions);

            int saves = store.SaveCount;
            store.Save();
            store.Save();
            Assert(store.SaveCount == saves + 2 && store.GetString("settings", string.Empty) == "{}",
                "a flush is counted and costs nothing", ref assertions);

            store.Clear();
            Assert(store.KeyCount == 0 && store.SaveCount == 0 && !store.HasKey("settings"),
                "clearing empties the store so one instance can serve several runs",
                ref assertions);
        }

        /// <summary>
        /// The player's store is PlayerPrefs itself and not a copy of it. Written through the
        /// store and read through PlayerPrefs, and the other way round, on a key of this
        /// suite's own: if these two ever stop being the same place, a build would ship a
        /// garage that cannot see what the market just bought.
        /// </summary>
        private static void PlayerSaveContract(ref int assertions)
        {
            ISimulationStore store = SimulationStore.PlayerSave;

            PlayerPrefs.DeleteKey(ProbeKey);
            Assert(!store.HasKey(ProbeKey) && store.GetInt(ProbeKey, 9) == 9,
                "a key absent from the save reads as the fallback through the store",
                ref assertions);

            store.SetInt(ProbeKey, 31);
            store.Save();
            Assert(PlayerPrefs.GetInt(ProbeKey, 0) == 31,
                "a write through the player's store lands in PlayerPrefs", ref assertions);

            PlayerPrefs.SetInt(ProbeKey, 32);
            Assert(store.GetInt(ProbeKey, 0) == 32 && store.HasKey(ProbeKey),
                "a write to PlayerPrefs is read back through the player's store", ref assertions);

            store.DeleteKey(ProbeKey);
            store.Save();
            Assert(!PlayerPrefs.HasKey(ProbeKey),
                "a delete through the player's store deletes the saved key", ref assertions);

            store.SetInt(null, 1);
            Assert(!store.HasKey(null) && store.GetString(null, "fallback") == "fallback",
                "the player's store refuses a null key rather than throwing", ref assertions);
        }

        /// <summary>
        /// The scope. The default is the player's save, an isolation lasts exactly as long as
        /// its <c>using</c> block, nesting puts back the store that was in force rather than
        /// assuming the save, and an exception leaves nothing swapped — which is the single
        /// failure the seam was built to make impossible.
        /// </summary>
        private static void IsolationScope(ref int assertions)
        {
            Assert(!SimulationStore.IsIsolated &&
                   ReferenceEquals(SimulationStore.Current, SimulationStore.PlayerSave),
                "the simulation writes to the player's save until something isolates it",
                ref assertions);

            var outer = new MemoryStore();
            using (SimulationStore.Isolate(outer))
            {
                Assert(SimulationStore.IsIsolated &&
                       ReferenceEquals(SimulationStore.Current, outer),
                    "an isolation puts its own store in force", ref assertions);

                var inner = new MemoryStore();
                using (SimulationStore.Isolate(inner))
                    Assert(ReferenceEquals(SimulationStore.Current, inner),
                        "an isolation inside another one takes over", ref assertions);

                Assert(ReferenceEquals(SimulationStore.Current, outer),
                    "a nested isolation puts back the store that was in force, not the save",
                    ref assertions);
            }

            Assert(!SimulationStore.IsIsolated,
                "an isolation ends with its using block", ref assertions);

            SimulationStore.Isolation refused = SimulationStore.Isolate(null);
            Assert(!refused.IsHeld && !SimulationStore.IsIsolated,
                "a null store is refused and the save stays in force", ref assertions);
            refused.Dispose();
            Assert(!SimulationStore.IsIsolated,
                "disposing a refused isolation changes nothing", ref assertions);

            SimulationStore.Isolation twice = SimulationStore.Isolate(new MemoryStore());
            twice.Dispose();
            twice.Dispose();
            Assert(!SimulationStore.IsIsolated,
                "disposing an isolation twice is harmless", ref assertions);

            try
            {
                using (SimulationStore.Isolate(new MemoryStore()))
                    throw new InvalidOperationException("thrown on purpose");
            }
            catch (InvalidOperationException)
            {
                // Expected: the point is what the store is afterwards.
            }
            Assert(!SimulationStore.IsIsolated &&
                   ReferenceEquals(SimulationStore.Current, SimulationStore.PlayerSave),
                "an exception inside an isolation still puts the player's save back",
                ref assertions);
        }

        /// <summary>
        /// Each simulation class reads and writes through whichever store is in force. One
        /// assertion per class, because a class left calling PlayerPrefs directly, or caching
        /// the store in a field, would pass every other test in this file.
        /// </summary>
        private static void SimulationFollowsTheStore(ref int assertions)
        {
            PlayerPrefs.SetInt(ClassifiedsMarket.CreditsKey, 4242);
            SimulationClock.Reset();
            SimulationClock.AdvanceDays(11);
            CustomerFlow.SetTrafficPerDay(5);
            CustomerFlow.SetReturnChancePercent(22);
            var stored = new DemandSettings();
            stored.BayCount = 7;
            ShopDemand.SaveSettings(stored);
            PlayerPrefs.Save();

            using (SimulationStore.Isolate())
            {
                Assert(SimulationClock.Day == SimulationClock.FirstDay,
                    "the clock reads an isolated store's day, not the player's", ref assertions);
                // Nought, not the old 1000: an isolated store holds no balance until something
                // puts one there, and the starting allowance is granted to the player's save
                // rather than defaulted into every reader of the key.
                Assert(ClassifiedsMarket.Credits == 0,
                    "the market reads an isolated store's balance, not the player's",
                    ref assertions);
                Assert(CustomerFlow.TrafficPerDay == CustomerFlow.DefaultTrafficPerDay &&
                       CustomerFlow.ReturnChancePercent == CustomerFlow.DefaultReturnChancePercent,
                    "the site's figures come from the store in force", ref assertions);
                Assert(!ShopDemand.HasStoredSettings && ShopDemand.Settings.BayCount != 7,
                    "a tuning set stored in the save is not visible to an isolated run",
                    ref assertions);

                // The documented divergence, pinned so a later reader meets it here rather
                // than in a bug: the garage is the player's own save and stays on PlayerPrefs,
                // so while a run is isolated the two deliberately disagree.
                Assert(LocalGarage.SavedCredits == 4242,
                    "the garage keeps reading the player's balance while a run is isolated",
                    ref assertions);

                SimulationClock.AdvanceDays(4);
                ClassifiedsMarket.Receive(50);
                CustomerFlow.SetTrafficPerDay(3);
                Assert(SimulationClock.Day == SimulationClock.FirstDay + 4 &&
                       ClassifiedsMarket.Credits == 50 &&
                       CustomerFlow.TrafficPerDay == 3,
                    "writes inside an isolation are read back inside it", ref assertions);
            }

            Assert(SimulationClock.Day == 12,
                "the player's day is where it was before the isolation", ref assertions);
            Assert(PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, 0) == 4242 &&
                   ClassifiedsMarket.Credits == 4242,
                "credits received inside an isolation never reach the player's balance",
                ref assertions);
            Assert(CustomerFlow.TrafficPerDay == 5 && CustomerFlow.ReturnChancePercent == 22,
                "the site's figures are the player's again", ref assertions);
            Assert(ShopDemand.HasStoredSettings && ShopDemand.Settings.BayCount == 7,
                "the tuning set in the save is untouched", ref assertions);
        }

        /// <summary>
        /// The whole point of the item, checked key by key: a tuning run writes nothing to the
        /// player's save. The old harness captured five values and wrote them back, which left
        /// everything it had not thought of — the roster slots, the per-customer keys, the id
        /// counter — to be torn down instead. This asserts the stronger thing: not that the
        /// save was put back, but that it was never written.
        /// </summary>
        private static void RunWritesNothingToTheSave(ref int assertions)
        {
            PlayerPrefs.SetInt(ClassifiedsMarket.CreditsKey, 777);
            SimulationClock.Reset();
            SimulationClock.AdvanceDays(8);
            CustomerFlow.SetTrafficPerDay(5);
            CustomerFlow.SetReturnChancePercent(22);
            PlayerPrefs.SetInt(JobsKey, 3);
            PlayerPrefs.SetInt(StockPrefix + "0", 2);
            PlayerPrefs.Save();

            var before = new Dictionary<string, int>();
            foreach (string key in SaveKeys) before[key] = PlayerPrefs.GetInt(key, int.MinValue);
            for (int part = 0; part < ClassifiedsMarket.PartCount; part++)
                before[StockPrefix + part] = PlayerPrefs.GetInt(StockPrefix + part, int.MinValue);

            var plan = new DemandTuning.RunPlan();
            plan.Label = "store isolation";
            plan.Days = 6;
            plan.TrafficPerDay = 3;
            DemandTuning.RunResult result = DemandTuning.Run(plan);
            Assert(result.Ran && result.Summary.RowCount == 18,
                "the run under test actually simulated something", ref assertions);

            foreach (KeyValuePair<string, int> pair in before)
                Assert(PlayerPrefs.GetInt(pair.Key, int.MinValue) == pair.Value,
                    "a run leaves '" + pair.Key + "' exactly as it was", ref assertions);

            Assert(ShopDemand.JobsWaiting == 3 && ClassifiedsMarket.ShopStock(0) == 2,
                "a run leaves the player's work queue and shelf alone rather than tearing them down",
                ref assertions);
            Assert(ShopDemand.RowCount == 0,
                "a run clears the logged rows, which no store holds", ref assertions);
            Assert(!SimulationStore.IsIsolated,
                "a run hands the player's save back when it finishes", ref assertions);
        }

        /// <summary>
        /// Where the sweep's time went. The simulation asks for a flush after almost every
        /// write, and on the player's save each one of those was a registry write; on a run's
        /// store they are counted and cost nothing. This is the figure behind the item rather
        /// than a wall-clock assertion, which would be flaky on a loaded machine.
        /// </summary>
        private static void FlushesCostNothing(ref int assertions)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                CustomerFlow.Reset();
                ShopDemand.Reset();
                SimulationClock.Reset();
                ClassifiedsMarket.ClearShopStock();
                CustomerFlow.SetTrafficPerDay(4);
                for (int part = 0; part < ClassifiedsMarket.PartCount; part++)
                    ClassifiedsMarket.Restock(part, 6);

                int flushesBefore = store.SaveCount;
                for (int day = 0; day < 3; day++)
                {
                    if (day > 0) SimulationClock.AdvanceDay();
                    ShopDemand.Row[] rows;
                    ShopDemand.TryServeToday(out rows);
                }
                int flushes = store.SaveCount - flushesBefore;

                Assert(flushes >= 20,
                    "three simulated days ask for a flush dozens of times, and each one used " +
                    "to be a registry write (" + flushes + ")", ref assertions);
                Assert(store.KeyCount > 0 && ShopDemand.RowCount == 12,
                    "the run's state and its rows are both there, in memory", ref assertions);
            }

            ShopDemand.ClearRows();
            Assert(!SimulationStore.IsIsolated && ShopDemand.RowCount == 0,
                "the harness leaves nothing isolated and no rows behind", ref assertions);
        }

        private static void Snapshot(Dictionary<string, int> saved, List<string> absent)
        {
            foreach (string key in SaveKeys) Capture(key, saved, absent);
            Capture(ProbeKey, saved, absent);
            for (int part = 0; part < ClassifiedsMarket.PartCount; part++)
                Capture(StockPrefix + part, saved, absent);
            for (int id = CustomerFlow.FirstCustomerId; id <= 64; id++)
            {
                Capture(Prefix + "Customer." + id + ".Visits", saved, absent);
                Capture(Prefix + "Customer." + id + ".FirstSeen", saved, absent);
                Capture(Prefix + "Customer." + id + ".Reputation", saved, absent);
                Capture(Prefix + "Customer." + id + ".NextVisit", saved, absent);
            }
            for (int slot = 0; slot < CustomerFlow.MaxRosterSize; slot++)
                Capture(Prefix + "Roster." + slot, saved, absent);
        }

        private static void Capture(string key, Dictionary<string, int> saved, List<string> absent)
        {
            if (saved.ContainsKey(key) || absent.Contains(key)) return;
            if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetInt(key, 0);
            else absent.Add(key);
        }

        private static void Restore(Dictionary<string, int> saved, List<string> absent)
        {
            foreach (KeyValuePair<string, int> pair in saved)
                PlayerPrefs.SetInt(pair.Key, pair.Value);
            foreach (string key in absent)
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
