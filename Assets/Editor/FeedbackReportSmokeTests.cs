#if UNITY_EDITOR
using System;
using System.IO;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the bug-report button: what a report says, what a press does with it, and
    /// what it says to the tester afterwards.
    ///
    /// The composition is pure, so this suite pins the report a build and a save this
    /// machine is not in would produce - a launch player on day 180 with a bought shop,
    /// which the Editor cannot be. That is the same split as the tester credits suite and
    /// for the same reason: the state that matters most to a beta is the one the gate
    /// cannot stand in.
    ///
    /// The write is exercised against a throwaway folder under the temp path, created and
    /// removed here, rather than against the player's own feedback folder. Writing files is
    /// the half of this that can damage something; the alternative is trusting it.
    ///
    /// What is deliberately not asserted: that the clipboard took the report. A headless
    /// batch Editor on a machine with no window server has no clipboard, and a suite that
    /// demanded one would fail for a reason that has nothing to do with the feature. What
    /// is asserted is that the attempt cannot throw, which is the behaviour a tester
    /// depends on - a game that throws while reporting a bug leaves them with two bugs and
    /// no way to report either.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value, which is the
    /// line an assertion below insists every report ends with.
    /// </summary>
    public static class FeedbackReportSmokeTests
    {
        /// <summary>
        /// The longest the tablet's notice line may be. It lands in a 990-pixel rect at 15
        /// point with wrapping off, and a notice that reads "Report copied to the clip" is
        /// worse than no notice: a tester who cannot see what happened presses again.
        /// </summary>
        private const int NoticeWidth = 120;

        [MenuItem("Drip Kings/MVP/Run Feedback Report Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                CheckTheWording(ref assertions);
                CheckTheComposition(ref assertions);
                CheckTheCollection(ref assertions);
                CheckTheFiling(ref assertions);

                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_FEEDBACK_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_FEEDBACK_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>
        /// What the button and its notices say. The four outcomes are pinned apart from one
        /// another because the failure mode worth preventing is a press that achieved
        /// nothing reading like one that worked.
        /// </summary>
        private static void CheckTheWording(ref int assertions)
        {
            string[] notices =
            {
                FeedbackReport.CopiedNotice, FeedbackReport.SavedOnlyNotice,
                FeedbackReport.CopiedOnlyNotice, FeedbackReport.FailedNotice
            };

            foreach (string notice in notices)
            {
                Assert(!string.IsNullOrEmpty(notice), "every notice is written", ref assertions);
                Assert(notice.Length <= NoticeWidth,
                    "the notice fits the strip without clipping: " + notice.Length + " of " +
                    NoticeWidth + " - '" + notice + "'", ref assertions);
                Assert(notice.Trim() == notice,
                    "no notice carries stray whitespace into a left-aligned rect",
                    ref assertions);
            }

            Assert(FeedbackReport.FailedNotice.IndexOf("Nothing", StringComparison.OrdinalIgnoreCase) >= 0,
                "a press that filed nothing says so plainly: '" +
                FeedbackReport.FailedNotice + "'", ref assertions);
            Assert(FeedbackReport.SavedOnlyNotice.IndexOf(
                       "clipboard", StringComparison.OrdinalIgnoreCase) >= 0,
                "a press the clipboard refused names the clipboard, so the tester knows why " +
                "pasting will not work", ref assertions);

            Assert(FeedbackReport.ButtonLabel.Length <= 16,
                "the caption fits its 128-pixel header slot at 13 point: '" +
                FeedbackReport.ButtonLabel + "'", ref assertions);
            Assert(FeedbackReport.ButtonLabel.IndexOf("BUG", StringComparison.OrdinalIgnoreCase) >= 0,
                "the button says what it is for: '" + FeedbackReport.ButtonLabel + "'",
                ref assertions);

            // The same guard the cue and tester suites carry: this project has twice shipped
            // a tester-facing route that only existed in a development build.
            string[] lines =
            {
                FeedbackReport.ButtonLabel, FeedbackReport.CopiedNotice,
                FeedbackReport.SavedOnlyNotice, FeedbackReport.CopiedOnlyNotice,
                FeedbackReport.FailedNotice
            };
            foreach (string line in lines)
                Assert(line.IndexOf("DEV ", StringComparison.OrdinalIgnoreCase) < 0,
                    "no line on this button points a tester at a development-only route: '" +
                    line + "'", ref assertions);

            Assert(FeedbackReport.Questions.Length == 3,
                "three questions: what happened, what was expected, how to get back to it",
                ref assertions);
            foreach (string question in FeedbackReport.Questions)
            {
                Assert(!string.IsNullOrEmpty(question) && question.EndsWith(":",
                           StringComparison.Ordinal),
                    "each question leaves a line to answer on: '" + question + "'",
                    ref assertions);
            }
        }

        /// <summary>
        /// The report itself, composed from facts rather than from this machine. Every line
        /// the owner needs in order to close a report is checked by name, because a context
        /// block that is missing the build is the problem this item exists to fix.
        /// </summary>
        private static void CheckTheComposition(ref int assertions)
        {
            var launch = new FeedbackReport.Context
            {
                When = "2026-12-14 06:41",
                Flavour = "release",
                BetaChannel = false,
                BuildId = "9f2c1ae4d0b7432fa1c5e6d78b90fa31",
                UnityVersion = "6000.3.2f1",
                Platform = "WindowsPlayer",
                Place = "TABLET / DBAY",
                Day = 180,
                Credits = 4120,
                GrantedCredits = 0,
                PartsOwned = 3,
                PartsFitted = 2,
                PartCount = 4,
                OwnsShop = true,
                Track = "COAST RUN",
                LogPath = @"C:\Users\tester\AppData\LocalLow\DripKings\Player.log"
            };

            string report = FeedbackReport.Compose(launch);
            Assert(!string.IsNullOrEmpty(report), "a report is produced", ref assertions);
            Assert(report.StartsWith(FeedbackReport.Heading, StringComparison.Ordinal),
                "a pasted report names itself on its first line", ref assertions);

            string[] mustCarry =
            {
                "9f2c1ae4d0b7432fa1c5e6d78b90fa31", "6000.3.2f1", "WindowsPlayer",
                "TABLET / DBAY", "180", "4120", "COAST RUN", "Player.log",
                "release player", "launch channel", "3 of 4 owned", "2 fitted", "owned"
            };
            foreach (string fact in mustCarry)
                Assert(report.IndexOf(fact, StringComparison.Ordinal) >= 0,
                    "the report states '" + fact + "'", ref assertions);

            foreach (string question in FeedbackReport.Questions)
                Assert(report.IndexOf(question, StringComparison.Ordinal) >= 0,
                    "the report asks '" + question + "'", ref assertions);

            Assert(report.IndexOf(TesterCredits.ValueNotice, StringComparison.Ordinal) >= 0,
                "every report ends by saying credits have no real-world value, in the one " +
                "wording the project uses for it", ref assertions);
            Assert(report.IndexOf("granted by the tester button", StringComparison.Ordinal) < 0,
                "a launch report carries no line about a button that build does not have",
                ref assertions);

            // The same facts from a beta player that has topped itself up. The granted
            // figure is what makes a tester's economy feedback readable, so a beta report
            // that omitted it would be the problem TesterCredits.GrantedTotal exists for.
            launch.BetaChannel = true;
            launch.Flavour = "development";
            launch.GrantedCredits = 750;
            string beta = FeedbackReport.Compose(launch);
            Assert(beta.IndexOf("beta channel", StringComparison.Ordinal) >= 0,
                "a beta report says which channel it came from", ref assertions);
            Assert(beta.IndexOf("development player", StringComparison.Ordinal) >= 0,
                "and whether the player was a development build, which changes how it ran",
                ref assertions);
            Assert(beta.IndexOf("750 of it granted by the tester button",
                       StringComparison.Ordinal) >= 0,
                "a topped-up save says how much of the balance it was handed", ref assertions);

            // A fact the game could not read says so rather than leaving a blank line that
            // reads as a fact of nothing.
            var empty = new FeedbackReport.Context { PartCount = 4 };
            string sparse = FeedbackReport.Compose(empty);
            Assert(sparse.IndexOf(FeedbackReport.UnknownValue, StringComparison.Ordinal) >= 0,
                "an unreadable fact is named as unknown rather than left blank", ref assertions);
            Assert(sparse.IndexOf("not owned", StringComparison.Ordinal) >= 0,
                "and a save with no shop says not owned rather than saying nothing",
                ref assertions);

            bool refused = false;
            try { FeedbackReport.Compose(null); }
            catch (ArgumentNullException) { refused = true; }
            Assert(refused, "composing from no context is refused rather than guessed at",
                ref assertions);

            Assert(FeedbackReport.Compose(launch) == beta,
                "the same facts compose the same report every time, which is what makes two " +
                "reports comparable", ref assertions);
        }

        /// <summary>
        /// The live read. Runs inside an isolation, so this asks what a save of the suite's
        /// own making would report without the owner's save being in the blast radius.
        /// </summary>
        private static void CheckTheCollection(ref int assertions)
        {
            using (SimulationStore.Isolate())
            {
                var when = new DateTime(2026, 12, 14, 6, 41, 0, DateTimeKind.Local);
                FeedbackReport.Context fresh = FeedbackReport.Collect("TABLET / HOME", when);

                Assert(fresh != null, "a context is collected", ref assertions);
                Assert(fresh.When == "2026-12-14 06:41",
                    "the report is stamped with the moment of the press, not of the build: '" +
                    fresh.When + "'", ref assertions);
                Assert(fresh.Place == "TABLET / HOME",
                    "the screen the tester was on is carried through as given", ref assertions);
                Assert(fresh.PartCount == ClassifiedsMarket.PartCount,
                    "the catalogue size comes from the catalogue", ref assertions);
                Assert(fresh.PartsOwned == 0 && fresh.PartsFitted == 0,
                    "a fresh save owns nothing and has nothing fitted", ref assertions);
                Assert(fresh.Credits == 0 && !fresh.OwnsShop,
                    "and holds no credits and no shop", ref assertions);
                Assert(fresh.Day == SimulationClock.Day,
                    "the day comes from the simulation clock", ref assertions);
                Assert(!string.IsNullOrEmpty(fresh.UnityVersion),
                    "the Editor version is readable", ref assertions);
                Assert(!string.IsNullOrEmpty(fresh.Track),
                    "the chosen track is named: '" + fresh.Track + "'", ref assertions);
                Assert(fresh.BetaChannel == TesterCredits.BetaChannel,
                    "the channel is read from the build rather than assumed", ref assertions);

                // A save part-way through: a part bought and not fitted is the quiet stall
                // the cue run found, and a report that does not distinguish owning from
                // fitting cannot tell a bug from a player who has not paid the labour yet.
                Assert(ClassifiedsMarket.Receive(5000), "the test save is funded", ref assertions);
                Assert(ClassifiedsMarket.BuyPart(0) && ClassifiedsMarket.BuyPart(1),
                    "two parts are bought", ref assertions);
                Assert(ClassifiedsMarket.PayToInstall(0), "one of them is fitted", ref assertions);

                FeedbackReport.Context used = FeedbackReport.Collect("TABLET / DEPBOYS", when);
                Assert(used.PartsOwned == 2 && used.PartsFitted == 1,
                    "the report counts owned and fitted apart: " + used.PartsOwned + " and " +
                    used.PartsFitted, ref assertions);
                Assert(used.Credits == ClassifiedsMarket.Credits,
                    "the balance in the report is the balance on the screen", ref assertions);

                string report = FeedbackReport.Compose(used);
                Assert(report.IndexOf("2 of " + ClassifiedsMarket.PartCount + " owned, 1 fitted",
                           StringComparison.Ordinal) >= 0,
                    "and the composed report says so in those words", ref assertions);
            }

            Assert(!SimulationStore.IsIsolated,
                "the collection checks handed the player's save back", ref assertions);
        }

        /// <summary>
        /// The press, end to end, against a folder of this suite's own making. The real
        /// feedback folder is never written to and never removed: a suite that deletes a
        /// tester's un-sent reports would destroy the thing the feature exists to produce.
        /// </summary>
        private static void CheckTheFiling(ref int assertions)
        {
            var when = new DateTime(2026, 12, 14, 6, 41, 7, DateTimeKind.Local);
            string fileName = FeedbackReport.FileNameFor(when);

            Assert(fileName.StartsWith(FeedbackReport.FilePrefix, StringComparison.Ordinal) &&
                   fileName.EndsWith(FeedbackReport.FileExtension, StringComparison.Ordinal),
                "a saved report is a named text file: '" + fileName + "'", ref assertions);
            Assert(fileName.IndexOf("20261214-064107", StringComparison.Ordinal) >= 0,
                "the file name carries the moment, so two reports in one session do not " +
                "overwrite each other: '" + fileName + "'", ref assertions);
            Assert(fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0,
                "and is a name every file system will take", ref assertions);

            Assert(FeedbackReport.DefaultFolder.IndexOf(FeedbackReport.FolderName,
                       StringComparison.Ordinal) >= 0,
                "copies go to a folder of their own under the save path, not loose beside " +
                "the save", ref assertions);

            string root = Path.Combine(Path.GetTempPath(),
                "dripkings-feedback-gate-" + Guid.NewGuid().ToString("N"));
            try
            {
                using (SimulationStore.Isolate())
                {
                    FeedbackReport.Filing filing = FeedbackReport.Submit(
                        "TABLET / HOME", root, when);

                    Assert(filing != null && !string.IsNullOrEmpty(filing.Report),
                        "a press produces a report", ref assertions);
                    Assert(filing.Saved, "and saves a copy where it was told to", ref assertions);
                    Assert(File.Exists(filing.SavedPath),
                        "the copy is on disk at " + filing.SavedPath, ref assertions);
                    Assert(File.ReadAllText(filing.SavedPath) == filing.Report,
                        "the file holds the report, whole", ref assertions);
                    Assert(MvpWindowsBuild.SamePath(Path.GetDirectoryName(filing.SavedPath), root),
                        "and nothing was written outside the folder it was handed",
                        ref assertions);
                    Assert(filing.Notice == FeedbackReport.CopiedNotice ||
                           filing.Notice == FeedbackReport.SavedOnlyNotice,
                        "a press that saved says so, whether or not this machine has a " +
                        "clipboard: '" + filing.Notice + "'", ref assertions);

                    // The clipboard attempt cannot throw. Whether it succeeds is a property
                    // of the machine - a headless batch Editor has no clipboard - and is
                    // deliberately not asserted.
                    FeedbackReport.CopyToClipboard(filing.Report);
                    Assert(!FeedbackReport.CopyToClipboard(null),
                        "copying nothing is refused rather than clearing the tester's " +
                        "clipboard", ref assertions);
                }

                // A folder that cannot be written returns null rather than throwing. Blocked
                // with a file standing where the folder would go, which fails the same way
                // on every file system this could ever build for - a tester's disk being
                // full or read-only is the real case and cannot be staged here.
                string blocker = Path.Combine(root, "blocker");
                File.WriteAllText(blocker, "not a folder");
                Assert(FeedbackReport.Write(blocker, fileName, "x") == null,
                    "a folder that cannot be created reports no path, rather than throwing " +
                    "out of a press made to report some other bug", ref assertions);
                Assert(FeedbackReport.Write(null, fileName, "x") == null &&
                       FeedbackReport.Write(root, null, "x") == null &&
                       FeedbackReport.Write(root, fileName, null) == null,
                    "a write with a piece missing is refused and writes nothing",
                    ref assertions);
            }
            finally
            {
                try { if (Directory.Exists(root)) Directory.Delete(root, true); }
                catch (Exception) { /* a throwaway folder outliving the suite is not a failure */ }
            }

            Assert(!Directory.Exists(root),
                "the suite removed the folder it created", ref assertions);
            Assert(!SimulationStore.IsIsolated,
                "the filing checks handed the player's save back", ref assertions);
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
