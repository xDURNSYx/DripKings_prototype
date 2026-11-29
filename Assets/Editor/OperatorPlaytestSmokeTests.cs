#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Test operator feedback fixes without changing the real player's credits or save.
    /// Runs all existing tablet and race suites after the checks.
    /// </summary>
    public static class OperatorPlaytestSmokeTests
    {
        [MenuItem("Drip Kings/MVP/Run Operator Playtest Smoke Tests")]
        public static void Run()
        {
            const string balanceKey = "DripKings.MVP.Credits";
            const string starterKey = "DripKings.MVP.1000CreditTestGrantV1";
            const string colorKey = "DripKings.MVP.Color";
            bool hadBalance = PlayerPrefs.HasKey(balanceKey);
            bool hadStarter = PlayerPrefs.HasKey(starterKey);
            bool hadColor = PlayerPrefs.HasKey(colorKey);
            int oldBalance = PlayerPrefs.GetInt(balanceKey, 0);
            int oldStarter = PlayerPrefs.GetInt(starterKey, 0);
            int oldColor = PlayerPrefs.GetInt(colorKey, 0);
            int checkedCount = 0;
            try
            {
                PlayerPrefs.DeleteKey(starterKey);
                PlayerPrefs.SetInt(balanceKey, 0);
                Check(LocalGarage.EnsureStarterTestCredits(), "new grant executes", ref checkedCount);
                Check(LocalGarage.SavedCredits == 1000, "depleted player starts with 1000 testing credits", ref checkedCount);
                PlayerPrefs.SetInt(balanceKey, 500);
                Check(!LocalGarage.EnsureStarterTestCredits() &&
                    LocalGarage.SavedCredits == 500, "grant cannot repeat after spending", ref checkedCount);

                PlayerPrefs.DeleteKey(starterKey);
                PlayerPrefs.SetInt(balanceKey, 5000);
                Check(LocalGarage.EnsureStarterTestCredits() &&
                    LocalGarage.SavedCredits == 5000, "existing larger balance never reduced", ref checkedCount);

                PlayerPrefs.SetInt(balanceKey, 47);
                Check(LocalGarage.AddDeveloperTestCredits() && LocalGarage.SavedCredits == 1047,
                    "explicit dev refill adds 1000 while preserving 47 existing credits", ref checkedCount);
                Check(!LocalGarage.AddDeveloperTestCredits(1001) && LocalGarage.SavedCredits == 1047,
                    "test credit grants above 1000 are refused", ref checkedCount);

                PlayerPrefs.SetInt(colorKey, 0);
                PlayerPrefs.Save();
                Check(LocalGarage.PaintName(1) == "Electric Blue" &&
                    LocalGarage.PaintColor(1) == Color.blue, "paint choices have names and visible colors",
                    ref checkedCount);
                Check(!LocalGarage.BuySavedPaint(-1) && !LocalGarage.BuySavedPaint(0) &&
                    LocalGarage.SavedCredits == 1047, "invalid or already-applied paint is never charged",
                    ref checkedCount);
                Check(LocalGarage.BuySavedPaint(1) && LocalGarage.SavedPaintIndex == 1 &&
                    LocalGarage.SavedCredits == 1022, "selected blue paint costs exactly 25 credits",
                    ref checkedCount);
                Check(!LocalGarage.BuySavedPaint(1) && LocalGarage.SavedCredits == 1022,
                    "repeat purchase of currently applied color does not debit", ref checkedCount);

                Check(!RaceHandlingFeedback.IsSlide(0f, 4f, true) &&
                    !RaceHandlingFeedback.IsSlide(10f, 4f, false) &&
                    !RaceHandlingFeedback.IsSlide(10f, 0.1f, true),
                    "skid feedback needs moving speed, handbrake and sideways slip", ref checkedCount);
                Check(RaceHandlingFeedback.IsSlide(10f, 1.3f, true),
                    "real sideways velocity with e-brake enables skid feedback", ref checkedCount);
                Check(RaceDistrictStreets.CheckpointPositions.Length == 4 &&
                    RaceDistrictStreets.CheckpointPositions[1] == new Vector3(0, 2, 15) &&
                    RaceDistrictStreets.CheckpointPositions[3] == new Vector3(25, 2, -10),
                    "road district is aligned to existing race checkpoint positions", ref checkedCount);

                Check(MvpRaceRestart.MilesPerHour(Vector3.zero) == 0,
                    "zero velocity is zero mph", ref checkedCount);
                Check(MvpRaceRestart.MilesPerHour(Vector3.forward * 10f) == 22,
                    "10 meters per second displays 22 mph", ref checkedCount);
                Check(MvpRaceRestart.MilesPerHour(Vector3.up * -100f) == 0,
                    "falling velocity does not register driving speed", ref checkedCount);

                Debug.Log("DRIP_KINGS_OPERATOR_FIXES_PASS: " + checkedCount + " assertions passed");
            }
            catch (Exception error)
            {
                Debug.LogError("DRIP_KINGS_OPERATOR_FIXES_FAIL: " + error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                if (hadBalance) PlayerPrefs.SetInt(balanceKey, oldBalance);
                else PlayerPrefs.DeleteKey(balanceKey);
                if (hadStarter) PlayerPrefs.SetInt(starterKey, oldStarter);
                else PlayerPrefs.DeleteKey(starterKey);
                if (hadColor) PlayerPrefs.SetInt(colorKey, oldColor);
                else PlayerPrefs.DeleteKey(colorKey);
                PlayerPrefs.Save();
            }
            TabletSmokeTests.Run();
        }

        private static void Check(bool value, string label, ref int count)
        {
            if (!value) throw new InvalidOperationException(label);
            count++;
        }
    }
}
#endif
