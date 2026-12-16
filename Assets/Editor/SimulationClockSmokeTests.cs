#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>Exercises the in-game day counter while restoring the player's own save key.</summary>
    public static class SimulationClockSmokeTests
    {
        private const string DayKey = SimulationClock.DayKey;

        /// <summary>
        /// Every key the clock writes, asked for rather than listed. This suite named the day
        /// key as a literal and restored that one key; when the clock gained a phase, a reset
        /// here started writing a second key that nothing put back. Reading the clock's own
        /// list means the next key it gains is restored without this file being touched.
        /// </summary>
        private static readonly string[] ClockKeys = SimulationClock.Keys;

        [MenuItem("Drip Kings/MVP/Run Simulation Clock Tests")]
        public static void Run()
        {
            var had = new bool[ClockKeys.Length];
            var saved = new int[ClockKeys.Length];
            for (int i = 0; i < ClockKeys.Length; i++)
            {
                had[i] = PlayerPrefs.HasKey(ClockKeys[i]);
                saved[i] = PlayerPrefs.GetInt(ClockKeys[i], 0);
            }

            int assertions = 0;
            try
            {
                PlayerPrefs.DeleteKey(DayKey);
                PlayerPrefs.Save();

                Assert(SimulationClock.FirstDay == 1, "a simulation starts on day one", ref assertions);
                Assert(SimulationClock.Day == SimulationClock.FirstDay,
                    "an unwritten clock reads as the first day", ref assertions);
                Assert(SimulationClock.AdvanceDay() && SimulationClock.Day == 2,
                    "one tick advances one day", ref assertions);
                Assert(SimulationClock.AdvanceDay() && SimulationClock.AdvanceDay() &&
                       SimulationClock.Day == 4,
                    "ticks accumulate rather than toggling", ref assertions);
                Assert(PlayerPrefs.GetInt(DayKey, 0) == 4,
                    "the day persists to its own key", ref assertions);
                Assert(SimulationClock.AdvanceDays(10) && SimulationClock.Day == 14,
                    "several days can be stepped in one call", ref assertions);
                Assert(!SimulationClock.AdvanceDays(0) && !SimulationClock.AdvanceDays(-3) &&
                       SimulationClock.Day == 14,
                    "a non-positive step is refused and moves nothing", ref assertions);
                Assert(!SimulationClock.AdvanceDays(int.MaxValue) && SimulationClock.Day == 14,
                    "a step that would overflow the counter is refused outright", ref assertions);

                // A corrupt or hand-edited save must not produce a day zero or a negative day.
                PlayerPrefs.SetInt(DayKey, -7);
                PlayerPrefs.Save();
                Assert(SimulationClock.Day == SimulationClock.FirstDay,
                    "a day below the first day reads as the first day", ref assertions);
                Assert(SimulationClock.AdvanceDay() && SimulationClock.Day == 2,
                    "the clock recovers forward from a bad saved day", ref assertions);

                // The clock is simulation time only: it moves no credits and no stock.
                int credits = ClassifiedsMarket.Credits;
                int stock = ClassifiedsMarket.ShopStock(0);
                Assert(SimulationClock.AdvanceDays(5) && ClassifiedsMarket.Credits == credits &&
                       ClassifiedsMarket.ShopStock(0) == stock,
                    "advancing a day moves no credits and no stock on its own", ref assertions);

                SimulationClock.Reset();
                Assert(SimulationClock.Day == SimulationClock.FirstDay,
                    "a reset returns the clock to day one", ref assertions);
                Assert(SimulationClock.AdvanceDay() && SimulationClock.Day == 2,
                    "the clock still advances after a reset", ref assertions);

                Debug.Log("DRIP_KINGS_CLOCK_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_CLOCK_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                for (int i = 0; i < ClockKeys.Length; i++)
                {
                    if (had[i]) PlayerPrefs.SetInt(ClockKeys[i], saved[i]);
                    else PlayerPrefs.DeleteKey(ClockKeys[i]);
                }
                PlayerPrefs.Save();
            }
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
