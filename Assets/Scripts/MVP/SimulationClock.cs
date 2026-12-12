using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// In-game day counter for the NPC customer demand simulation.
    ///
    /// Advanced only by an explicit method call. There is no real-time clock, no coroutine,
    /// no Update and no scene object, so a batch run or an editor test can step a hundred
    /// days without waiting a hundred frames, and a run is reproducible. Lives apart from
    /// <see cref="ClassifiedsMarket"/> on purpose: the market holds prices, stock and the
    /// credit balance, while the day is simulation time that later items (arrivals per day,
    /// revenue per day, payback days) read without the market owning it.
    ///
    /// Writes go through <see cref="SimulationStore"/>, which is the player's PlayerPrefs save
    /// in the game and a run's own in-memory store inside a tuning run. PlayerPrefs is a
    /// prototype store, matching the rest of the MVP ledger, and is not suitable for a real
    /// multiplayer economy.
    /// </summary>
    public static class SimulationClock
    {
        private const string DayKey = "DripKings.Simulation.Day";

        /// <summary>
        /// The store in force. Read through a property rather than held in a field, so a run
        /// that isolates the simulation takes effect on the next call instead of on the next
        /// domain reload.
        /// </summary>
        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>The day a fresh simulation starts on. Days are 1-based so a logged row reads naturally.</summary>
        public const int FirstDay = 1;

        /// <summary>The current in-game day. Never below <see cref="FirstDay"/>.</summary>
        public static int Day => Mathf.Max(FirstDay, Store.GetInt(DayKey, FirstDay));

        /// <summary>Advances the clock by one day. Returns false only if the counter cannot move.</summary>
        public static bool AdvanceDay() => AdvanceDays(1);

        /// <summary>
        /// Advances several days at once, all or nothing. Rejects a non-positive count, or one
        /// that would overflow the counter, rather than clamping it, so a caller's bad argument
        /// surfaces instead of being silently absorbed. Mirrors the market's verbs, which refuse
        /// rather than saturate, and writes nothing when refused.
        /// </summary>
        public static bool AdvanceDays(int count)
        {
            if (count <= 0) return false;
            int day = Day;
            if (count > int.MaxValue - day) return false;
            Store.SetInt(DayKey, day + count);
            Store.Save();
            return true;
        }

        /// <summary>Returns the clock to day one. For a fresh simulation run or a test.</summary>
        public static void Reset()
        {
            Store.SetInt(DayKey, FirstDay);
            Store.Save();
        }
    }
}
