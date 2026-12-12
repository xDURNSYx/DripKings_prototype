#if UNITY_EDITOR
using System;
using System.IO;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Runs the tuning sweep and reports what it found.
    ///
    /// Separate from the smoke suites on purpose. The suites have to stay fast, because the
    /// verification gate runs them on every unattended run; a full sweep is eighteen runs of
    /// 180 in-game days and is a thing you ask for. So the gate keeps a short sweep as a
    /// regression on the harness, and this is the one that produces the answer.
    ///
    /// Writes the report beside the verification logs and prints it, so a batch run with
    /// <c>-executeMethod DripKings.EditorTools.DemandTuningReport.Run</c> leaves the numbers
    /// in the Unity log as well as in a file.
    ///
    /// In-game credits only. The sweep measures simulated credit flow on a store of its own
    /// and never writes the player's balance; nothing here has any real-world value.
    /// </summary>
    public static class DemandTuningReport
    {
        /// <summary>
        /// Marker the report lines are prefixed with, for grepping a batch log. Deliberately
        /// not <c>DRIP_KINGS_TUNING</c>: that belongs to the smoke suite, and the gate greps
        /// for <c>DRIP_KINGS_\w+_PASS</c>, so two meanings behind one marker would make a
        /// sweep's pass count look like a suite's verdict.
        /// </summary>
        public const string Marker = "DRIP_KINGS_SWEEP";

        [MenuItem("Drip Kings/MVP/Run Demand Tuning Sweep (180 days)")]
        public static void Run() => Report(DemandTuning.DefaultDays);

        [MenuItem("Drip Kings/MVP/Run Demand Tuning Sweep (30 days)")]
        public static void RunQuick() => Report(30);

        private static void Report(int days)
        {
            try
            {
                DateTime started = DateTime.UtcNow;
                DemandTuning.RunResult[] results =
                    DemandTuning.Sweep(DemandTuning.DefaultSweep(days));
                double seconds = (DateTime.UtcNow - started).TotalSeconds;

                string report = DemandTuning.FormatReport(results);
                string path = WriteReport(report, days);

                Debug.Log(Marker + "_REPORT: " + results.Length + " runs of " + days +
                          " days in " + seconds.ToString("0.0") + "s, " +
                          DemandTuning.PassCount(results) + " passing. " +
                          (path == null ? "report not written" : "Report: " + path) +
                          Environment.NewLine + report);

                foreach (DemandTuning.RunResult result in results)
                    Debug.Log(Marker + "_RUN: " + DemandTuning.FormatRunLine(result));

                // Not a _PASS marker: this is a sweep's answer, not a suite's verdict, and the
                // gate greps for pass markers to decide whether a run may commit.
                Debug.Log(Marker + "_VERDICT: " + DemandTuning.PassCount(results) + " of " +
                          results.Length + " runs met all four criteria");
            }
            catch (Exception exception)
            {
                Debug.LogError(Marker + "_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>
        /// Writes the report next to the verification logs, and returns null rather than
        /// throwing if it cannot: a sweep whose numbers reached the log has still answered the
        /// question, and losing the answer because a spreadsheet held the file open would be
        /// the worse outcome.
        /// </summary>
        private static string WriteReport(string report, int days)
        {
            try
            {
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                string directory = Path.Combine(projectRoot ?? ".", "Logs");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory,
                    "demand-tuning-" + days + "d-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv");
                File.WriteAllText(path, report);
                return path;
            }
            catch (Exception exception)
            {
                Debug.LogWarning(Marker + ": could not write the report file: " + exception.Message);
                return null;
            }
        }
    }
}
#endif
