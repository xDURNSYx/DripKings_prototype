namespace DripKings.MVP
{
    /// <summary>
    /// Where the clock stands inside a day. A position, so exactly one value is true at a
    /// time, and never a set.
    ///
    /// <para><see cref="Unknown"/> sits at nought on purpose. A corrupt or hand-edited save
    /// reads back as nought, and with <see cref="Daytime"/> there instead, a broken save
    /// would claim to be daytime rather than admit it did not know. Nothing hands
    /// <see cref="Unknown"/> to a caller: <see cref="SimulationClock.Phase"/> reads it as
    /// <see cref="SimulationClock.FirstPhase"/>, the same way the track catalogue reads a
    /// bad saved index as the default rather than throwing.</para>
    /// </summary>
    public enum DayPhase
    {
        /// <summary>No phase recorded. A fresh or corrupt save, never a live answer.</summary>
        Unknown = 0,

        /// <summary>Legitimate hours: circuit racing and work off the paper.</summary>
        Daytime = 1,

        /// <summary>After dark: the hangout, wagers, and eventually police.</summary>
        Night = 2
    }

    /// <summary>
    /// The hours an activity is open in. A <i>set</i>, which is why it is a second type
    /// rather than a reuse of <see cref="DayPhase"/>.
    ///
    /// <para>One type for both would let a row declare itself the position "Daytime" and be
    /// compared from the wrong side, or let the live phase be read as the set "any hour",
    /// which is true of nothing. The parts catalogue made the same call for the same reason:
    /// a car that could declare itself <c>Anything</c> would fit every part in the game,
    /// silently. Two types make that unsayable rather than something a suite has to catch.</para>
    ///
    /// <para><see cref="Never"/> is nought, so a row that states no hours is shut rather than
    /// open everywhere. A defaulted row must fail closed.</para>
    /// </summary>
    public enum PhaseWindow
    {
        /// <summary>Open in no phase. The zero value: a row that says nothing offers nothing.</summary>
        Never = 0,

        /// <summary>Daylight hours only.</summary>
        DaytimeOnly = 1,

        /// <summary>After dark only.</summary>
        NightOnly = 2,

        /// <summary>Open whatever the clock says.</summary>
        AnyHour = 3
    }

    /// <summary>
    /// What the clock governs: one row per activity, stating the hours it is open in and
    /// whether this build can reach it at all.
    ///
    /// <para>The queue item behind this reads "drive what is available rather than just the
    /// lighting", so the deliverable is the availability rule, not a light. It is a table for
    /// the same reason <see cref="PlayerCues"/> is one: the beta one spec splits the game in
    /// two by the clock - daytime is legal circuit racing and work off the paper, night is the
    /// hangout, wagers and police - and that split is a row per activity rather than an
    /// <c>if</c> written into whichever screen noticed the time. The next four queue items are
    /// each a row here.</para>
    ///
    /// <para><b>A practice lap is still in neither half, and that is stated rather than
    /// guessed.</b> Pressing a track button on the hub loads a course with no entry and no
    /// purse, and that is not a lane here: it is not a sanctioned event and it is not a street
    /// wager, so <see cref="TrackCatalog"/> owns it and the TRACK suite covers it. What the
    /// legal-circuit row governs is the sign-up card in <see cref="CircuitRacing"/> - the
    /// entry, the purse and the hours - rather than the act of driving, which a player may do
    /// at any hour for nothing. Declaring practice night-only to make this table look busy
    /// would have stranded every save sitting in daytime, which is the dead end this project
    /// has now found four times from four directions.</para>
    ///
    /// <para><b><see cref="Reach.Planned"/> is not a flag anyone has to remember to turn.</b>
    /// The gate asserts that the hub offers every <see cref="Reach.Open"/> lane and offers no
    /// planned one, so a row left planned after its feature lands fails as loudly as a row
    /// opened before its button exists. That is the bug class this project keeps meeting -
    /// DEV REFILL in a release player, the newspaper view no scene reaches, the tester refill
    /// compiled out of the only build that needed it - caught from both sides at once.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class DayNightCycle
    {
        /// <summary>
        /// Something a player can go and do. Named rather than numbered so a row can be moved
        /// without rewriting a save or a suite; nothing persists these values.
        /// </summary>
        public enum Activity
        {
            /// <summary>Not an activity. The zero value, so a defaulted lookup finds nothing.</summary>
            Unknown = 0,

            /// <summary>The garage: paint, and the showroom car.</summary>
            Garage,

            /// <summary>The tablet: the paper, D-BAY, DEP BOYS, every shop in the game.</summary>
            Tablet,

            /// <summary>Errands and deliveries off the paper. The floor under the economy.</summary>
            PaperJobs,

            /// <summary>Daytime racing, no police, a known payout.</summary>
            LegalCircuitRace,

            /// <summary>Where NPC racers turn up after dark. Wagers and pink slips.</summary>
            StreetHangout
        }

        /// <summary>Whether this build can reach the activity at all, apart from the hours.</summary>
        public enum Reach
        {
            /// <summary>
            /// On the queue, not in the build. The zero value, so a row nobody finished
            /// reads as unreachable rather than as something a screen should offer.
            /// </summary>
            Planned = 0,

            /// <summary>In the build and reachable, during the hours the row states.</summary>
            Open
        }

        /// <summary>One row: an activity, the hours it keeps, and whether it exists yet.</summary>
        public sealed class Lane
        {
            internal Lane(Activity activity, string displayName, PhaseWindow window, Reach reach,
                string plannedUnder)
            {
                Activity = activity;
                DisplayName = displayName;
                Window = window;
                Reach = reach;
                PlannedUnder = plannedUnder;
            }

            /// <summary>Which activity this row is about.</summary>
            public Activity Activity { get; }

            /// <summary>
            /// How a screen names it. Matched against the hub's own button names by the gate,
            /// which is what ties this table to what a player can actually press.
            /// </summary>
            public string DisplayName { get; }

            /// <summary>The hours it is open in.</summary>
            public PhaseWindow Window { get; }

            /// <summary>Whether the build carries it.</summary>
            public Reach Reach { get; }

            /// <summary>
            /// The queue item that will deliver it, for a planned row; empty for an open one.
            /// Printed to a player rather than kept as a comment, because "not in this build
            /// yet" with nothing after it reads as a bug.
            /// </summary>
            public string PlannedUnder { get; }
        }

        /// <summary>
        /// The lanes. Open rows first, then the planned ones in the order the queue delivers
        /// them, so reading this table top to bottom is reading what the game becomes.
        /// </summary>
        private static readonly Lane[] lanes =
        {
            // Both of these keep no hours. A garage and a tablet that shut at night would be
            // a rule nothing asked for, and shutting the tablet would close D-BAY, which is
            // where a broke player sells a car or a wrong part back - the escape hatch the
            // selling item exists to provide. An escape hatch with opening hours is not one.
            new Lane(Activity.Garage, "GARAGE", PhaseWindow.AnyHour, Reach.Open, ""),
            new Lane(Activity.Tablet, "TABLET", PhaseWindow.AnyHour, Reach.Open, ""),

            // The first lane the clock actually governs. Named after the app a player presses
            // rather than after the activity, because that is what DisplayName is for: the
            // board is read off the paper, so its front door is the tablet's DK JOBS tile and
            // not a button on the hub. A hub button would be a second route to one screen,
            // and the gate holds every open lane to a route a player can press, wherever that
            // route lives. See DayWork.
            new Lane(Activity.PaperJobs, "DK JOBS", PhaseWindow.DaytimeOnly, Reach.Open, ""),

            // The second lane the clock governs, and the first one a player drives to. Its
            // route is a hub button rather than a tablet tile, because entering an event ends
            // with a course being loaded and the hub is the only screen that loads one. See
            // CircuitRacing: the purse is stated on the sign-up card before the entry is
            // paid, which is the "known payout" half of the queue item, and the hours here
            // are the "daytime" half.
            new Lane(Activity.LegalCircuitRace, "CIRCUIT", PhaseWindow.DaytimeOnly, Reach.Open, ""),

            // The first lane that is open at night rather than shut by it, which is what makes
            // the phase worth moving in both directions: before this row opened, waiting for
            // nightfall opened nothing and the caption on the hub's clock button said so. Its
            // route is a hub button, like the circuit's, because arriving is a course being
            // loaded. See StreetHangout: the hours are this row, the place is a spot in the
            // test district, and the crowd is a cadence per racer.
            new Lane(Activity.StreetHangout, "THE HANGOUT", PhaseWindow.NightOnly, Reach.Open, "")
        };

        /// <summary>How many lanes exist. For a test that walks the table.</summary>
        public static int Count => lanes.Length;

        /// <summary>The lane at that position, or null when out of range.</summary>
        public static Lane At(int index) =>
            index >= 0 && index < lanes.Length ? lanes[index] : null;

        /// <summary>The row for that activity, or null when the table has none.</summary>
        public static Lane For(Activity activity)
        {
            for (int i = 0; i < lanes.Length; i++)
                if (lanes[i].Activity == activity) return lanes[i];
            return null;
        }

        /// <summary>
        /// Whether a window admits a phase. The one comparison, so no screen writes its own.
        /// A window of <see cref="PhaseWindow.Never"/>, or a phase of
        /// <see cref="DayPhase.Unknown"/>, admits nothing: neither side gets the benefit of
        /// the doubt.
        /// </summary>
        public static bool Admits(PhaseWindow window, DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Daytime:
                    return window == PhaseWindow.DaytimeOnly || window == PhaseWindow.AnyHour;
                case DayPhase.Night:
                    return window == PhaseWindow.NightOnly || window == PhaseWindow.AnyHour;
                default:
                    return false;
            }
        }

        /// <summary>Whether that activity would be open in that phase, build aside.</summary>
        public static bool KeepsHours(Activity activity, DayPhase phase)
        {
            Lane lane = For(activity);
            return lane != null && Admits(lane.Window, phase);
        }

        /// <summary>
        /// Whether a player can go and do it right now: the build carries it <i>and</i> the
        /// clock is inside its hours. Both halves, because either one alone is a button that
        /// disappoints.
        /// </summary>
        public static bool OpenNow(Activity activity)
        {
            Lane lane = For(activity);
            return lane != null && lane.Reach == Reach.Open &&
                   Admits(lane.Window, SimulationClock.Phase);
        }

        /// <summary>
        /// Why it is not available, or null when it is. One line, in the cue style: what is
        /// true, not what to do about it.
        /// </summary>
        public static string WhyShut(Activity activity)
        {
            Lane lane = For(activity);
            if (lane == null) return "There is no such place.";
            if (lane.Reach != Reach.Open)
                return "Not in this build yet - " + lane.PlannedUnder + ".";
            if (Admits(lane.Window, SimulationClock.Phase)) return null;
            return lane.Window == PhaseWindow.NightOnly
                ? "After dark only."
                : "Daylight hours only.";
        }

        /// <summary>
        /// How a phase is spelled on screen. Here once, so the hub and every screen after it
        /// cannot word the same clock two ways - the reason the fitment label lives in one
        /// place too.
        /// </summary>
        public static string PhaseLabel(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Daytime: return "DAYTIME";
                case DayPhase.Night: return "NIGHT";
                default: return "UNKNOWN";
            }
        }

        /// <summary>The clock as a player reads it: which day, and which half of it.</summary>
        public static string ClockLine() =>
            "DAY " + SimulationClock.Day + "  ·  " + PhaseLabel(SimulationClock.Phase);

        /// <summary>
        /// What the button that moves the clock should say, given where the clock stands.
        /// Phrased as the thing that happens next rather than as "advance phase", because a
        /// player is choosing to let the evening come, not stepping a counter.
        /// </summary>
        public static string NextPhaseLabel() =>
            SimulationClock.Phase == DayPhase.Night
                ? "SLEEP UNTIL MORNING"
                : "WAIT FOR NIGHTFALL";

        /// <summary>
        /// The line under that button: what the coming phase opens, or that it opens nothing
        /// yet. Honest about an empty night rather than implying there is something out there.
        /// </summary>
        public static string NextPhaseCaption()
        {
            DayPhase next = SimulationClock.Phase == DayPhase.Night
                ? DayPhase.Daytime
                : DayPhase.Night;
            for (int i = 0; i < lanes.Length; i++)
                if (lanes[i].Reach == Reach.Open && Admits(lanes[i].Window, next) &&
                    !Admits(lanes[i].Window, SimulationClock.Phase))
                    return lanes[i].DisplayName + " OPENS";
            return PhaseLabel(next) + " OPENS NOTHING NEW YET";
        }

        /// <summary>
        /// The lanes this build can reach. The hub draws from this, and the gate holds the
        /// two to each other.
        /// </summary>
        public static Lane[] OpenLanes()
        {
            int open = 0;
            for (int i = 0; i < lanes.Length; i++)
                if (lanes[i].Reach == Reach.Open) open++;
            var found = new Lane[open];
            int next = 0;
            for (int i = 0; i < lanes.Length; i++)
                if (lanes[i].Reach == Reach.Open) found[next++] = lanes[i];
            return found;
        }

        /// <summary>
        /// What the clock will open later, as one line for the hub. A planned lane is named
        /// here and nowhere a player can press, which is the whole of the rule the gate holds.
        /// </summary>
        public static string PlannedLine()
        {
            string line = "";
            for (int i = 0; i < lanes.Length; i++)
            {
                if (lanes[i].Reach == Reach.Open) continue;
                string hours = lanes[i].Window == PhaseWindow.NightOnly ? "AFTER DARK" : "BY DAY";
                line += (line.Length > 0 ? "   ·   " : "") + lanes[i].DisplayName + " " + hours;
            }
            return line.Length > 0 ? "STILL TO COME:   " + line : "";
        }
    }
}
