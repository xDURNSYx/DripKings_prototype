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
            bool hadBalance = PlayerPrefs.HasKey(balanceKey);
            bool hadStarter = PlayerPrefs.HasKey(starterKey);
            int oldBalance = PlayerPrefs.GetInt(balanceKey, 0);
            int oldStarter = PlayerPrefs.GetInt(starterKey, 0);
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
