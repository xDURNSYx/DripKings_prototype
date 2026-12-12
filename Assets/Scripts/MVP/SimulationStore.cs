using System;
using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The key-value store the simulation writes through, behind an interface.
    ///
    /// Every verb in <see cref="SimulationClock"/>, <see cref="CustomerFlow"/>,
    /// <see cref="ShopDemand"/> and <see cref="ClassifiedsMarket"/> used to call
    /// <c>PlayerPrefs</c> directly, which on Windows is the registry. That is a reasonable
    /// prototype store for a player's save, which is written a few times a minute, and a poor
    /// one for a tuning run, which writes thousands of keys a second: a 180-day sweep of 18
    /// plans took 866 seconds, and almost none of it was arithmetic. A customer that joins the
    /// clientele and later drops out of it creates and deletes four keys, and a run churns
    /// through hundreds of customers.
    ///
    /// So the store is a seam. The game keeps <see cref="PlayerPrefsStore"/>, byte for byte
    /// the same save it had; a tuning run swaps in <see cref="MemoryStore"/> for the length of
    /// the run. That also retires the harness's most dangerous code: the tuning pass used to
    /// capture the player's balance, day, tuning set and site figures before a run and write
    /// them back afterwards, so a bug in the restore, or an exception at the wrong moment,
    /// could cost a real save its clientele or hand it a sweep's simulated credits. An
    /// isolated run cannot touch the save at all, which is a guarantee rather than a careful
    /// sequence of writes.
    ///
    /// In-game credits only. This is where a prototype balance is written down; it has no
    /// exchange, no convertibility and no real-world value, and a real economy needs a
    /// server-authoritative ledger rather than either implementation here.
    /// </summary>
    public interface ISimulationStore
    {
        /// <summary>Whether this key has a value, of either kind.</summary>
        bool HasKey(string key);

        /// <summary>This key's whole-number value, or the caller's fallback when it has none.</summary>
        int GetInt(string key, int defaultValue);

        /// <summary>Writes a whole number.</summary>
        void SetInt(string key, int value);

        /// <summary>This key's text value, or the caller's fallback when it has none.</summary>
        string GetString(string key, string defaultValue);

        /// <summary>Writes text.</summary>
        void SetString(string key, string value);

        /// <summary>Forgets a key, of either kind.</summary>
        void DeleteKey(string key);

        /// <summary>
        /// Flushes writes to wherever this store keeps them. The player's save spends real time
        /// here; a run's store has nowhere to flush to and does nothing, which is the whole of
        /// the speed-up.
        /// </summary>
        void Save();
    }

    /// <summary>
    /// The player's save: <c>PlayerPrefs</c>, exactly as every simulation verb called it
    /// before the seam existed. Straight delegation, deliberately with no caching layer in
    /// front of it, so the game's persistence behaviour is unchanged and a save written by an
    /// older build still reads.
    /// </summary>
    public sealed class PlayerPrefsStore : ISimulationStore
    {
        public bool HasKey(string key) => Usable(key) && PlayerPrefs.HasKey(key);

        public int GetInt(string key, int defaultValue) =>
            Usable(key) ? PlayerPrefs.GetInt(key, defaultValue) : defaultValue;

        public void SetInt(string key, int value)
        {
            if (Usable(key)) PlayerPrefs.SetInt(key, value);
        }

        public string GetString(string key, string defaultValue) =>
            Usable(key) ? PlayerPrefs.GetString(key, defaultValue) : defaultValue;

        public void SetString(string key, string value)
        {
            if (Usable(key)) PlayerPrefs.SetString(key, value);
        }

        public void DeleteKey(string key)
        {
            if (Usable(key)) PlayerPrefs.DeleteKey(key);
        }

        public void Save() => PlayerPrefs.Save();

        private static bool Usable(string key) => !string.IsNullOrEmpty(key);
    }

    /// <summary>
    /// A store that lives for the length of one run and is then thrown away.
    ///
    /// Two dictionaries rather than one of <c>object</c>, so a read of the wrong kind cannot
    /// box, unbox or throw: a key written as a number and read as text reads as the caller's
    /// fallback, which is what <c>PlayerPrefs</c> does. <see cref="Save"/> does nothing on
    /// purpose. Nothing here is persisted, nothing here is shared between runs, and a run that
    /// crashes leaves no trace of itself behind.
    /// </summary>
    public sealed class MemoryStore : ISimulationStore
    {
        private readonly Dictionary<string, int> numbers = new Dictionary<string, int>(256);
        private readonly Dictionary<string, string> text = new Dictionary<string, string>(8);

        /// <summary>Keys currently held, of both kinds. For a test that wants to see the churn.</summary>
        public int KeyCount => numbers.Count + text.Count;

        /// <summary>
        /// How many flushes were asked for and did nothing. Counted rather than ignored because
        /// it is the figure that says where the sweep's time used to go: a run asks for tens of
        /// thousands of these, and each one was a registry write.
        /// </summary>
        public int SaveCount { get; private set; }

        public bool HasKey(string key) =>
            Usable(key) && (numbers.ContainsKey(key) || text.ContainsKey(key));

        public int GetInt(string key, int defaultValue)
        {
            int value;
            return Usable(key) && numbers.TryGetValue(key, out value) ? value : defaultValue;
        }

        public void SetInt(string key, int value)
        {
            if (!Usable(key)) return;
            numbers[key] = value;
            text.Remove(key);
        }

        public string GetString(string key, string defaultValue)
        {
            string value;
            return Usable(key) && text.TryGetValue(key, out value) ? value : defaultValue;
        }

        public void SetString(string key, string value)
        {
            if (!Usable(key)) return;
            text[key] = value;
            numbers.Remove(key);
        }

        public void DeleteKey(string key)
        {
            if (!Usable(key)) return;
            numbers.Remove(key);
            text.Remove(key);
        }

        public void Save() => SaveCount++;

        /// <summary>Empties the store, so one instance can serve several runs.</summary>
        public void Clear()
        {
            numbers.Clear();
            text.Clear();
            SaveCount = 0;
        }

        private static bool Usable(string key) => !string.IsNullOrEmpty(key);
    }

    /// <summary>
    /// Which store the simulation is writing through right now.
    ///
    /// The player's save is the default and is what the game always uses; nothing swaps it
    /// except a tuning run, and only for the length of that run. The swap is handed back as an
    /// <see cref="Isolation"/> rather than as a second call to put the old store back, because
    /// a restore a caller has to remember is a restore that will be missed on an exception —
    /// and this is the one failure the seam exists to make impossible. A <c>using</c> block
    /// restores it on any exit, and nesting works: each isolation remembers the store that was
    /// in force when it began rather than assuming the save.
    ///
    /// Not thread-safe, and not meant to be: the simulation runs on Unity's main thread, as
    /// <c>PlayerPrefs</c> itself requires.
    /// </summary>
    public static class SimulationStore
    {
        /// <summary>The player's save. The default, and the only store the game uses.</summary>
        public static readonly ISimulationStore PlayerSave = new PlayerPrefsStore();

        private static ISimulationStore current = PlayerSave;

        /// <summary>
        /// The store in force. Never null: a null handed in is refused, and a store that
        /// somehow went missing reads as the player's save rather than throwing inside a
        /// scoring loop.
        /// </summary>
        public static ISimulationStore Current => current ?? PlayerSave;

        /// <summary>Whether something other than the player's save is in force.</summary>
        public static bool IsIsolated => !ReferenceEquals(Current, PlayerSave);

        /// <summary>
        /// Takes the simulation off the player's save and onto a fresh in-memory store until
        /// the returned isolation is disposed. An isolated run starts from an empty store,
        /// which is to say from a save with no day, no clientele, no shelf and no balance;
        /// every number a run depends on is written by the run's own setup, so this is the same
        /// starting point the old capture-and-restore produced, without the player's keys being
        /// in the blast radius.
        /// </summary>
        public static Isolation Isolate() => Isolate(new MemoryStore());

        /// <summary>
        /// Isolates onto a particular store, for a test that wants to look at what a run wrote.
        /// A null store is refused: the isolation is returned already spent, so the run goes
        /// ahead on the player's save rather than on nothing at all, matching the rest of the
        /// simulation's refusals, which write nothing and carry on.
        /// </summary>
        public static Isolation Isolate(ISimulationStore store)
        {
            if (store == null) return Isolation.Spent;
            var isolation = new Isolation(current);
            current = store;
            return isolation;
        }

        /// <summary>
        /// One swap of the store, and the thing that puts it back. Disposing twice is harmless;
        /// the second has nothing left to do.
        /// </summary>
        public sealed class Isolation : IDisposable
        {
            /// <summary>An isolation that changed nothing, for a refused swap.</summary>
            public static readonly Isolation Spent = new Isolation();

            private readonly ISimulationStore previous;
            private bool held;

            internal Isolation(ISimulationStore previous)
            {
                this.previous = previous;
                held = true;
            }

            private Isolation()
            {
                previous = null;
                held = false;
            }

            /// <summary>Whether this isolation is still the one in force.</summary>
            public bool IsHeld => held;

            /// <summary>Puts back the store that was in force when this isolation began.</summary>
            public void Dispose()
            {
                if (!held) return;
                held = false;
                current = previous ?? PlayerSave;
            }
        }
    }
}
