#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using DripKings.MVP;

namespace DripKings.EditorTools
{
    /// <summary>Deterministic Edit Mode smoke checks; callable from menu or Unity -executeMethod.</summary>
    public static class MvpSmokeTests
    {
        /// <summary>
        /// Assertions passed in this run. Counted rather than typed: the marker line used to
        /// carry the literal "25 assertions passed" and would have kept saying 25 while the
        /// suite grew or shrank, which is the drift every other suite in this project avoids
        /// by counting. The gate reads the marker, not the number, but a number nobody
        /// maintains is worse than none.
        /// </summary>
        private static int assertions;

        [MenuItem("Drip Kings/MVP/Run Smoke Tests")]
        public static void Run()
        {
            assertions = 0;
            GameObject go = new GameObject("MVP Smoke Test Race");
            try
            {
                var race = go.AddComponent<CheckpointRace>();
                race.ResetRace();
                Check(race.NextCheckpoint == 0 && race.CompletedLaps == 0 && !race.Finished, "initial state");

                race.ReachCheckpoint(1);
                Check(race.NextCheckpoint == 0, "out-of-order gate ignored");

                race.ReachCheckpoint(0);
                race.ReachCheckpoint(0);
                Check(race.NextCheckpoint == 1, "duplicate gate ignored");

                race.ReachCheckpoint(1);
                race.ReachCheckpoint(2);
                race.ReachCheckpoint(3);
                Check(race.Finished && race.CompletedLaps == 1, "four gates finish lap");

                race.ReachCheckpoint(0);
                Check(race.CompletedLaps == 1, "finish cannot repeat");

                race.ResetRace();
                Check(!race.Finished && race.CompletedLaps == 0 && race.NextCheckpoint == 0, "restart clears progress");
                var raceSettings = new SerializedObject(race);
                raceSettings.FindProperty("checkpointCount").intValue = 0;
                raceSettings.FindProperty("lapsToFinish").intValue = -2;
                raceSettings.ApplyModifiedPropertiesWithoutUndo();
                race.ResetRace();
                raceSettings.Update();
                Check(raceSettings.FindProperty("checkpointCount").intValue == 1 && raceSettings.FindProperty("lapsToFinish").intValue == 1, "invalid race settings clamp to one");
                race.ReachCheckpoint(0);
                Check(race.Finished && race.CompletedLaps == 1, "clamped race completes only after gate");
                raceSettings.FindProperty("checkpointCount").intValue = 4;
                raceSettings.FindProperty("lapsToFinish").intValue = 1;
                raceSettings.ApplyModifiedPropertiesWithoutUndo();
                race.ResetRace();
                // A finish must never advertise an unearned payout. What a finish pays is the
                // circuit's decision now, not a serialized field here, so these laps run inside
                // an isolated store: the player's own save may legitimately hold an open entry,
                // and a smoke test must not collect somebody's purse or spend their grid. The
                // circuit's own suite covers a finish that is paid for.
                race.Configure(null);
                using (SimulationStore.Isolate())
                {
                    CircuitRacing.ClearRecord();
                    race.ReachCheckpoint(0);
                    race.ReachCheckpoint(1);
                    race.ReachCheckpoint(2);
                    race.ReachCheckpoint(3);
                    Check(race.Finished && race.AwardedCredits == 0,
                        "a finish with no circuit entry behind it awards no credits");
                    Check(ClassifiedsMarket.Credits == 0, "and moves no credits at all");
                    Check(CircuitRacing.FinishNotice(race.AwardedCredits).Contains("PRACTICE"),
                        "and the finish line calls it practice rather than reading as winnings gone missing");
                    race.ResetRace();
                    Check(race.AwardedCredits == 0 && !race.Finished,
                        "an unpaid restart clears finish state");
                }
                // Preserve the operator's existing local progress even if an assertion fails.
                const string creditsKey = "DripKings.MVP.Credits";
                const string paintKey = "DripKings.MVP.Color";
                bool hadCredits = PlayerPrefs.HasKey(creditsKey);
                bool hadPaint = PlayerPrefs.HasKey(paintKey);
                int oldCredits = PlayerPrefs.GetInt(creditsKey);
                int oldPaint = PlayerPrefs.GetInt(paintKey);
                try
                {
                    PlayerPrefs.SetInt(creditsKey, 25);
                    PlayerPrefs.SetInt(paintKey, 0);
                    PlayerPrefs.Save();
                    Check(LocalGarage.BuySavedPaint(), "menu paint purchase succeeds");
                    Check(LocalGarage.SavedCredits == 0 && LocalGarage.SavedPaintIndex == 1, "menu paint purchase persists");
                    Check(!LocalGarage.BuySavedPaint() && LocalGarage.SavedCredits == 0, "insufficient credits rejected");
                    var garage = go.AddComponent<LocalGarage>();
                    race.Configure(garage);
                    // The garage used to be the thing that paid a finish: 50 credits through
                    // AwardCredits, on every crossing of the last gate, and the R key resets
                    // the race. That is the printer the circuit item closed. A configured
                    // garage now paints the car and prints the balance, and pays nothing, so
                    // a finish leaves the player's own save exactly where it was however many
                    // laps are driven.
                    race.ResetRace();
                    using (SimulationStore.Isolate())
                    {
                        CircuitRacing.ClearRecord();
                        race.ReachCheckpoint(0);
                        race.ReachCheckpoint(1);
                        race.ReachCheckpoint(2);
                        race.ReachCheckpoint(3);
                        Check(race.Finished && race.AwardedCredits == 0,
                            "a finish pays nothing through the garage");
                        Check(LocalGarage.SavedCredits == 0,
                            "and the player's own balance is untouched by it");
                        race.ReachCheckpoint(0);
                        Check(LocalGarage.SavedCredits == 0 && race.AwardedCredits == 0,
                            "and crossing the line again still pays nothing");
                        race.ResetRace();
                        Check(race.AwardedCredits == 0, "race restart clears displayed reward");
                    }
                    PlayerPrefs.SetInt(creditsKey, 0);
                    PlayerPrefs.Save();
                    garage.AwardCredits(30);
                    Check(LocalGarage.SavedCredits == 30 && LocalGarage.SavedPaintIndex == 1, "race reward preserves menu paint");
                    Check(garage.BuyNextPaint(), "race paint purchase succeeds");
                    Check(LocalGarage.SavedCredits == 5 && LocalGarage.SavedPaintIndex == 2, "race paint purchase persists");
                    garage.AwardCredits(0);
                    garage.AwardCredits(-10);
                    Check(LocalGarage.SavedCredits == 5 && LocalGarage.SavedPaintIndex == 2, "nonpositive reward ignored");
                    PlayerPrefs.SetInt(creditsKey, int.MaxValue - 2);
                    PlayerPrefs.Save();
                    garage.AwardCredits(10);
                    Check(LocalGarage.SavedCredits == int.MaxValue && LocalGarage.SavedPaintIndex == 2, "reward saturates without overflow");
                    // A corrupted serialized price must never mint credits or allow free paint.
                    var serializedGarage = new SerializedObject(garage);
                    var serializedPrice = serializedGarage.FindProperty("paintCost");
                    serializedPrice.intValue = -50;
                    serializedGarage.ApplyModifiedPropertiesWithoutUndo();
                    PlayerPrefs.SetInt(creditsKey, 0);
                    PlayerPrefs.Save();
                    Check(!garage.BuyNextPaint() && LocalGarage.SavedCredits == 0 && LocalGarage.SavedPaintIndex == 2, "negative paint price cannot grant free paint");
                    PlayerPrefs.SetInt(creditsKey, 1);
                    PlayerPrefs.Save();
                    Check(garage.BuyNextPaint() && LocalGarage.SavedCredits == 0 && LocalGarage.SavedPaintIndex == 3, "negative paint price clamps to one credit");
                }
                finally
                {
                    if (hadCredits) PlayerPrefs.SetInt(creditsKey, oldCredits);
                    else PlayerPrefs.DeleteKey(creditsKey);
                    if (hadPaint) PlayerPrefs.SetInt(paintKey, oldPaint);
                    else PlayerPrefs.DeleteKey(paintKey);
                    PlayerPrefs.Save();
                }
                Debug.Log("DRIP_KINGS_MVP_SMOKE_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_MVP_SMOKE_FAIL: " + exception);
                // In headless automation, explicitly return failure rather than relying on Unity logs.
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("DRIP_KINGS_MVP_SMOKE_FAIL: " + label);
            assertions++;
        }
    }
}
#endif
