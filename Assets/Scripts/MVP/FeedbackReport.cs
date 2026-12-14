using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The bug-report button: what a tester presses instead of typing a message from
    /// memory.
    ///
    /// The queue item asks for reports that "arrive with context instead of scattered
    /// messages", which is two problems rather than one. Context is the easy half: the
    /// game knows the build, the day, the balance and the screen, and a tester does not.
    /// The scatter is the half that decides the mechanism. A report only stops being
    /// scattered if the context travels inside the message the tester was already going to
    /// send, wherever they send it, so the primary output here is the clipboard: press,
    /// paste, type the three lines. A file is written beside it as the fallback for a
    /// clipboard that did not take, never as the thing a tester is asked to go and find
    /// and attach.
    ///
    /// <para><b>No form, no endpoint, no mail.</b> There is no server behind this game and
    /// no address to post to, and inventing one here would be the owner's decision to make,
    /// not a run's. A <c>mailto:</c> link was the other candidate and is worse than it
    /// looks: the body is length-capped by the mail client, several clients truncate
    /// silently, and a machine with no mail client configured opens nothing at all and
    /// gives the tester no sign that the press did anything.</para>
    ///
    /// <para><b>What makes the context real rather than decorative:</b>
    /// <see cref="Context.BuildId"/>. A report that cannot name the build it came from is
    /// a report that cannot be closed - the beta mints a new timestamped player on every
    /// build, and "it broke in the beta" is true of all of them. Unity stamps every player
    /// with a GUID readable at runtime as <see cref="Application.buildGUID"/>, and
    /// <c>MvpWindowsBuild</c> now logs the same GUID beside the output folder when the
    /// build is made, so a pasted report ties back to a folder on the owner's disk with no
    /// version string for anyone to remember to bump.</para>
    ///
    /// <para><b>Not beta-only</b>, unlike <see cref="TesterCredits"/>. Twice now a run has
    /// found the same shape of bug - a tester-facing feature compiled out of the build the
    /// testers are handed - and gating this one behind
    /// <see cref="TesterCredits.BetaDefine"/> would set up the third. A launch player that
    /// can report a bug is wanted anyway; a beta player that cannot is the failure.</para>
    ///
    /// The split here follows the one in <see cref="TesterCredits"/> and in the build
    /// prune: <see cref="Compose"/> is pure and takes every fact as an argument, so the
    /// gate can pin the wording of a report from a build and a save it is not running in,
    /// while <see cref="Collect"/> reads the live state and <see cref="Write"/> is the only
    /// part that touches a disk - and takes its folder, so the gate writes into a throwaway
    /// rather than into the player's own.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value, which is the
    /// last line of every report.
    /// </summary>
    public static class FeedbackReport
    {
        /// <summary>First line of a report, so a pasted block is recognisable at a glance.</summary>
        public const string Heading = "DRIP KINGS BUG REPORT";

        /// <summary>The button's caption, in the tablet's header.</summary>
        public const string ButtonLabel = "REPORT A BUG";

        /// <summary>Folder under <see cref="Application.persistentDataPath"/> for the copies.</summary>
        public const string FolderName = "feedback";

        /// <summary>Start of every saved report's file name.</summary>
        public const string FilePrefix = "dripkings-bug-";

        /// <summary>End of every saved report's file name. Plain text, to be pasted.</summary>
        public const string FileExtension = ".txt";

        /// <summary>
        /// The three questions, left blank for the tester to fill in. They are the half of
        /// the item that is not context: a context block on its own produces a report that
        /// says what the build was and not what went wrong, and the shape of what to say is
        /// the thing a scattered message is missing. Three, in this order, because the
        /// second is what turns "it's broken" into something reproducible and the third is
        /// what makes it fixable.
        /// </summary>
        public static readonly string[] Questions =
        {
            "What happened:",
            "What you expected instead:",
            "Steps that get back to it:"
        };

        /// <summary>
        /// What the report says about itself, at the bottom where it cannot push the
        /// context off the top of a chat message. Wrapped by hand: a report is read in a
        /// chat window as often as in a text editor, and a paragraph on one long line
        /// wraps differently in every one of them.
        /// </summary>
        public static readonly string[] Footer =
        {
            "Paste this whole block. The lines above the questions are filled in by the",
            "button, so the report can be matched to the build it came from.",
            TesterCredits.ValueNotice
        };

        /// <summary>Said after a press that filed a report and reached the clipboard.</summary>
        public const string CopiedNotice =
            "Report copied to the clipboard. Paste it into your bug report; a copy is saved.";

        /// <summary>Said when the clipboard refused but the copy on disk landed.</summary>
        public const string SavedOnlyNotice =
            "Report saved in the feedback folder. The clipboard was not available.";

        /// <summary>Said when the clipboard took it and nothing could be written.</summary>
        public const string CopiedOnlyNotice =
            "Report copied to the clipboard. No copy could be saved to disk.";

        /// <summary>Said when a press achieved nothing, which must not look like success.</summary>
        public const string FailedNotice =
            "Could not file a report. Nothing was copied and nothing was saved.";

        /// <summary>What the log line a press writes is prefixed with.</summary>
        public const string LogMarker = "DRIP_KINGS_FEEDBACK_FILED";

        /// <summary>How a build with no GUID - the Editor, in play mode - is named.</summary>
        public const string EditorBuildId = "editor";

        /// <summary>Stands in for any fact the game could not read.</summary>
        public const string UnknownValue = "unknown";

        /// <summary>
        /// Everything a report states about the build and the save, gathered in one place
        /// so <see cref="Compose"/> can be handed a state this machine is not in. Plain
        /// settable properties rather than a constructor of sixteen arguments, which is the
        /// one place in this project where the house style would cost more than it buys.
        /// </summary>
        public sealed class Context
        {
            /// <summary>When the report was filed, already formatted for a reader.</summary>
            public string When { get; set; }

            /// <summary>Which player this is: a release or a development build.</summary>
            public string Flavour { get; set; }

            /// <summary>Whether the beta tester tools are compiled into this player.</summary>
            public bool BetaChannel { get; set; }

            /// <summary>Unity's per-build GUID, which is what ties a report to a folder.</summary>
            public string BuildId { get; set; }

            /// <summary>The Editor version the player was built with.</summary>
            public string UnityVersion { get; set; }

            /// <summary>Windows player, Editor, and so on.</summary>
            public string Platform { get; set; }

            /// <summary>Where the tester was standing when they pressed the button.</summary>
            public string Place { get; set; }

            /// <summary>The in-game day, from <see cref="SimulationClock"/>.</summary>
            public int Day { get; set; }

            /// <summary>The balance at the moment of the press.</summary>
            public int Credits { get; set; }

            /// <summary>How much of that balance the tester button handed over.</summary>
            public int GrantedCredits { get; set; }

            /// <summary>How many catalogue parts this save owns.</summary>
            public int PartsOwned { get; set; }

            /// <summary>How many of those are fitted, which is the quiet stall.</summary>
            public int PartsFitted { get; set; }

            /// <summary>How many parts the catalogue holds, so the counts above have a scale.</summary>
            public int PartCount { get; set; }

            /// <summary>Whether the mechanic shop has been bought.</summary>
            public bool OwnsShop { get; set; }

            /// <summary>The chosen track, as the hub names it.</summary>
            public string Track { get; set; }

            /// <summary>Where the player's log file is, for the owner to ask for.</summary>
            public string LogPath { get; set; }
        }

        /// <summary>
        /// What one press produced. Separate from the press itself so the caller can say
        /// what happened without re-reading the clipboard or the disk, neither of which can
        /// be asked afterwards.
        /// </summary>
        public sealed class Filing
        {
            internal Filing(string report, string savedPath, bool copied)
            {
                Report = report;
                SavedPath = savedPath;
                Copied = copied;
            }

            /// <summary>The report text, whether or not it reached anywhere.</summary>
            public string Report { get; }

            /// <summary>Where the copy was written, or null when none was.</summary>
            public string SavedPath { get; }

            /// <summary>Whether the clipboard took it.</summary>
            public bool Copied { get; }

            /// <summary>Whether a copy reached the disk.</summary>
            public bool Saved => !string.IsNullOrEmpty(SavedPath);

            /// <summary>
            /// The line for the tablet's notice strip. Four outcomes rather than two,
            /// because a press that copied nothing and saved nothing must not read like one
            /// that worked: a tester who is told their report was filed stops reporting it.
            /// </summary>
            public string Notice
            {
                get
                {
                    if (Copied && Saved) return CopiedNotice;
                    if (Copied) return CopiedOnlyNotice;
                    if (Saved) return SavedOnlyNotice;
                    return FailedNotice;
                }
            }
        }

        /// <summary>Where copies are written in a real player.</summary>
        public static string DefaultFolder =>
            Path.Combine(Application.persistentDataPath, FolderName);

        /// <summary>
        /// The report, from facts alone. Pure: no save is read, no define is consulted and
        /// no clock is asked, so the gate can compose the report a launch player on day 180
        /// with a bought shop would produce, which is not a state the Editor can be in.
        /// </summary>
        public static string Compose(Context context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var text = new StringBuilder();
            text.AppendLine(Heading);
            Field(text, "when", Text(context.When));
            Field(text, "build", Text(context.Flavour) + " player, " +
                                 (context.BetaChannel ? "beta channel" : "launch channel") +
                                 ", id " + Text(context.BuildId));
            Field(text, "unity", Text(context.UnityVersion) + " on " + Text(context.Platform));
            Field(text, "screen", Text(context.Place));
            Field(text, "day", context.Day.ToString(CultureInfo.InvariantCulture));
            Field(text, "credits", Credits(context));
            Field(text, "parts", context.PartsOwned.ToString(CultureInfo.InvariantCulture) +
                                 " of " + context.PartCount.ToString(CultureInfo.InvariantCulture) +
                                 " owned, " + context.PartsFitted.ToString(CultureInfo.InvariantCulture) +
                                 " fitted");
            Field(text, "shop", context.OwnsShop ? "owned" : "not owned");
            Field(text, "track", Text(context.Track));
            Field(text, "log", Text(context.LogPath));

            foreach (string question in Questions)
            {
                text.AppendLine();
                text.AppendLine(question);
            }

            text.AppendLine();
            foreach (string line in Footer) text.AppendLine(line);
            return text.ToString();
        }

        /// <summary>
        /// The balance, and how much of it was handed over by the tester button. The
        /// granted figure is only mentioned when there is one: a launch player's report
        /// should not carry a line about a button that build does not have, and a beta
        /// report that omitted it would be the economy feedback problem
        /// <see cref="TesterCredits.GrantedTotal"/> exists to prevent.
        /// </summary>
        private static string Credits(Context context)
        {
            string held = context.Credits.ToString(CultureInfo.InvariantCulture) + " held";
            return context.GrantedCredits > 0
                ? held + ", " + context.GrantedCredits.ToString(CultureInfo.InvariantCulture) +
                  " of it granted by the tester button"
                : held;
        }

        private static void Field(StringBuilder text, string label, string value) =>
            text.AppendLine(label + ": " + value);

        /// <summary>A fact the game could not read says so, rather than leaving a blank.</summary>
        private static string Text(string value) =>
            string.IsNullOrEmpty(value) ? UnknownValue : value.Trim();

        /// <summary>
        /// The live state, read at the moment of the press. Everything here goes through the
        /// same classes the screens read, so a report cannot disagree with what the tester
        /// is looking at while they write it.
        /// </summary>
        public static Context Collect(string place, DateTime when)
        {
            int owned = 0;
            int fitted = 0;
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
            {
                if (!ClassifiedsMarket.OwnsPart(i)) continue;
                owned++;
                if (ClassifiedsMarket.InstalledPart(i)) fitted++;
            }

            return new Context
            {
                When = when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                Flavour = Debug.isDebugBuild ? "development" : "release",
                BetaChannel = TesterCredits.BetaChannel,
                BuildId = BuildId(),
                UnityVersion = Application.unityVersion,
                Platform = Application.platform.ToString(),
                Place = place,
                Day = SimulationClock.Day,
                Credits = ClassifiedsMarket.Credits,
                GrantedCredits = TesterCredits.GrantedTotal,
                PartsOwned = owned,
                PartsFitted = fitted,
                PartCount = ClassifiedsMarket.PartCount,
                OwnsShop = ClassifiedsMarket.OwnsShop,
                Track = TrackCatalog.Selected != null
                    ? TrackCatalog.Selected.DisplayName
                    : UnknownValue,
                LogPath = Application.consoleLogPath
            };
        }

        /// <summary>
        /// This build's GUID, or <see cref="EditorBuildId"/> in the Editor, where there is
        /// no build to name. Named rather than left blank so a report written in play mode
        /// cannot be mistaken for one from a player whose GUID failed to read.
        /// </summary>
        public static string BuildId()
        {
            string id = Application.buildGUID;
            return string.IsNullOrEmpty(id) ? EditorBuildId : id;
        }

        /// <summary>The file name a report filed at that moment is saved under.</summary>
        public static string FileNameFor(DateTime when) =>
            FilePrefix + when.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
            FileExtension;

        /// <summary>
        /// Writes the copy and returns where it went, or null when it could not be written.
        /// Null rather than an exception: a press that cannot reach the disk still has the
        /// clipboard, and a tester whose game threw while reporting a bug has a second bug
        /// to report and no way left to report it.
        /// <para>
        /// The folder is a parameter for the same reason the build prune's root is one: the
        /// gate exercises the half that can actually damage something, against a throwaway
        /// folder of its own making, rather than trusting it.
        /// </para>
        /// </summary>
        public static string Write(string folder, string fileName, string report)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(fileName)) return null;
            if (report == null) return null;

            try
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, fileName);
                File.WriteAllText(path, report);
                return path;
            }
            catch (Exception error)
            {
                Debug.LogWarning("DRIP_KINGS_FEEDBACK: could not save a copy under " + folder +
                                 " (" + error.GetType().Name + ": " + error.Message +
                                 "). The clipboard copy is unaffected.");
                return null;
            }
        }

        /// <summary>
        /// Puts the report on the system clipboard, which is the route that actually ends
        /// the scatter: the context travels inside whatever message the tester was already
        /// sending. Returns whether it was taken, and never throws - a headless or
        /// locked-down machine has no clipboard, and that is a reason to fall back to the
        /// file, not to break the press.
        /// </summary>
        public static bool CopyToClipboard(string report)
        {
            if (string.IsNullOrEmpty(report)) return false;
            try
            {
                GUIUtility.systemCopyBuffer = report;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>One press, in a real player: collect, compose, save, copy, say so.</summary>
        public static Filing Submit(string place) =>
            Submit(place, DefaultFolder, DateTime.Now);

        /// <summary>
        /// One press, with the folder and the clock handed in. The log line is written
        /// whatever the outcome, so the owner can tell a report that was filed from one the
        /// tester believes they filed, which is the difference between a missing report and
        /// a broken button.
        /// </summary>
        public static Filing Submit(string place, string folder, DateTime when)
        {
            string report = Compose(Collect(place, when));
            string path = Write(folder, FileNameFor(when), report);
            bool copied = CopyToClipboard(report);

            Debug.Log(LogMarker + ": screen " + Text(place) + " | build " + BuildId() +
                      " | clipboard " + (copied ? "yes" : "no") +
                      " | saved " + (string.IsNullOrEmpty(path) ? "no" : path));
            return new Filing(report, path, copied);
        }
    }
}
