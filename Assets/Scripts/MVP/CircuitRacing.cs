using System;

namespace DripKings.MVP
{
    /// <summary>
    /// Sanctioned daytime racing: an entry paid at the gate, a purse stated before the car
    /// moves, and no police. The queue item's three words are each a rule here - "daytime"
    /// is the lane in <see cref="DayNightCycle"/>, "known payout" is a purse printed on the
    /// sign-up card rather than a serialized field nobody sees, and "no police" is the
    /// absence of the risk items further down the queue.
    ///
    /// <para><b>"No police" survived the police item, and it means what it says.</b> Nobody
    /// patrols a sanctioned event. What a suspended licence closes is the gate rather than the
    /// course: see <see cref="PolicePenalty"/> for why this lane is the only one a ban touches,
    /// and <see cref="WhyUnavailable"/> for where it is read.</para>
    ///
    /// <para><b>The payout this replaces was neither known nor bounded.</b>
    /// <see cref="CheckpointRace"/> carried <c>finishReward = 50</c> and handed it over
    /// through <c>LocalGarage.AwardCredits</c> on every finish. Nothing told a player it was
    /// coming, nothing wrote down that it had been paid, it went round
    /// <see cref="ClassifiedsMarket.Receive"/> - the one credit verb - and
    /// <see cref="MvpRaceRestart"/> resets the race on the R key, so a finished course paid
    /// 50 credits again every time a player drove back through the last gate. Fifty credits a
    /// lap, no day spent, no ceiling: the mechanic shop at 500 was ten laps away. That is the
    /// money printer this item had to close, and closing it is most of what this class
    /// is.</para>
    ///
    /// <para><b>What bounds it now.</b> An entry costs credits, and a purse is paid once per
    /// event per in-game day, keyed by the day the way the day-work board keys a round. The
    /// deeper bound is that a circuit purse cannot be collected by pressing a button: the
    /// gates are driven through, which is minutes at the wheel rather than a click, and that
    /// is the honest difference between this lane and the relief board. Day work needed a
    /// ceiling because time was free; racing is the thing time is spent on, which is the beta
    /// one spec's "climbing has to mean racing".</para>
    ///
    /// <para><b>An entry is the token, and it names its course.</b> A finish pays only when
    /// an entry is open, taken today, for the event whose scene the player is actually in.
    /// Without the scene check a player could enter the long coast event and collect its
    /// purse by driving the four-gate district, which is the same shape of hole as pricing a
    /// resale off retail: not a tuning question, a hole that has to be unsayable.</para>
    ///
    /// <para><b>Practice is still free, and says so.</b> The hub's track buttons load a
    /// course with no entry and no purse. A finish there pays nothing and the finish line
    /// says why, rather than leaving a player to wonder where the 50 credits went - the
    /// dead-control lesson this project has met six times.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/> and money moves through
    /// <see cref="ClassifiedsMarket"/>'s two verbs, so a suite can run a season of racing
    /// without the player's save being in the blast radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CircuitRacing
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.Circuit.";

        /// <summary>Where the running total of circuit winnings is written down.</summary>
        public const string EarnedKey = Prefix + "EarnedV1";

        /// <summary>Which event the player has paid into, by id. Empty when none.</summary>
        public const string EntryEventKey = Prefix + "Entry.Event";

        /// <summary>The day that entry was paid for. An entry is good for its own day only.</summary>
        public const string EntryDayKey = Prefix + "Entry.Day";

        /// <summary>
        /// Which lane of the day/night table this card is. Named here rather than looked up
        /// by the screens, so the hours, the reason a shut card gives and the button a player
        /// presses are all one row.
        /// </summary>
        public const DayNightCycle.Activity Lane = DayNightCycle.Activity.LegalCircuitRace;

        /// <summary>One sanctioned event: which course, what it costs, what it pays.</summary>
        public sealed class Event
        {
            internal Event(string id, string name, string sceneName, string description,
                int entryFee, int purse, int miles)
            {
                Id = id;
                Name = name;
                SceneName = sceneName;
                Description = description;
                EntryFee = entryFee;
                Purse = purse;
                Miles = miles;
            }

            /// <summary>
            /// Stable name for this event, written into the save. Never an index and never
            /// the scene name: the card is content and content gets reordered, and part
            /// ownership keyed off a catalogue position is the exposure seven runs have now
            /// flagged. A course could also be renamed without the event changing.
            /// </summary>
            public string Id { get; }

            /// <summary>How the event is billed on the card.</summary>
            public string Name { get; }

            /// <summary>
            /// The course it is run on, as <see cref="TrackCatalog"/> spells it. An event is
            /// bound to a course rather than to whichever track happens to be selected,
            /// because the purse is paid for finishing <i>that</i> course.
            /// </summary>
            public string SceneName { get; }

            /// <summary>The line under the name: what the course actually is.</summary>
            public string Description { get; }

            /// <summary>What it costs to take the grid, in whole credits.</summary>
            public int EntryFee { get; }

            /// <summary>What finishing pays, in whole credits. Known before the entry is paid.</summary>
            public int Purse { get; }

            /// <summary>
            /// How far the course is, in whole miles. The one thing on this card that is
            /// genuinely driven rather than pressed: a purse is settled at a finish line in a
            /// scene, so these miles are the only ones in the build a player actually covers.
            /// The figures are this run's judgement and neither doc names them.
            /// </summary>
            public int Miles { get; }

            /// <summary>What a finish is actually worth once the entry is paid for.</summary>
            public int NetPurse => Purse - EntryFee;
        }

        // Two events, the cheap short one first, so the card reads as a ladder rather than as
        // two prices in no order - the same shape the day-work board takes. The figures are
        // this run's judgement and neither doc names them; what they are measured against is
        // asserted in the suite rather than stated here, because an assertion that moves with
        // the catalogue is worth more than a comment that does not. The district sprint nets
        // 50, which is deliberately what the old unbounded finish reward paid: the figure the
        // build has always used, now earned once a day for an entry instead of once a lap for
        // nothing. Ids are spelled once, here, and never derived from the name or the scene.
        private static readonly Event[] events =
        {
            new Event("street-sprint", "DISTRICT SPRINT", TrackCatalog.StreetTrackScene,
                "Four gates round the test district. One lap, flag to flag.", 10, 60, 3),
            new Event("coast-open", "FRONT BEACH OPEN", TrackCatalog.CoastRunScene,
                "The full coast run, west end to the Hathaway Bridge.", 25, 150, 9)
        };

        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>How many events the card carries.</summary>
        public static int Count => events.Length;

        /// <summary>The event at that position, or null when out of range.</summary>
        public static Event At(int index) => IsValid(index) ? events[index] : null;

        /// <summary>Position of the event with that id, or -1. The only bridge back to an index.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < events.Length; i++)
                if (events[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// Which track in <see cref="TrackCatalog"/> this event is run on, or -1 when the
        /// catalogue carries no such course. The menu asks before it charges anybody: an
        /// event whose course this build cannot load would take an entry fee and strand the
        /// player on a dead menu, which is the failure <c>EnsureSelectedTrackIsInThisBuild</c>
        /// exists to prevent from the other side.
        /// </summary>
        public static int TrackIndexOf(int index)
        {
            Event race = At(index);
            return race == null ? -1 : TrackCatalog.IndexOfScene(race.SceneName);
        }

        /// <summary>
        /// Whether this build can actually load the event's course. Kept apart from the rules
        /// below so the rules can be tested without a build's scene list, exactly as
        /// <see cref="TrackCatalog.IsAvailable"/> is kept apart from the selection it guards.
        /// </summary>
        public static bool TrackLoadable(int index)
        {
            int track = TrackIndexOf(index);
            return track >= 0 && TrackCatalog.IsAvailable(track);
        }

        /// <summary>What the best-paid event on the card pays.</summary>
        public static int HighestPurse
        {
            get
            {
                int best = 0;
                for (int i = 0; i < events.Length; i++)
                    if (events[i].Purse > best) best = events[i].Purse;
                return best;
            }
        }

        /// <summary>The cheapest way onto a grid. What a broke player has to get back to.</summary>
        public static int CheapestEntryFee
        {
            get
            {
                int cheapest = int.MaxValue;
                for (int i = 0; i < events.Length; i++)
                    if (events[i].EntryFee < cheapest) cheapest = events[i].EntryFee;
                return events.Length == 0 ? 0 : cheapest;
            }
        }

        /// <summary>What a whole day's card pays out if every event is won.</summary>
        public static int FullCardPurse
        {
            get
            {
                int total = 0;
                for (int i = 0; i < events.Length; i++) total += events[i].Purse;
                return total;
            }
        }

        /// <summary>
        /// What a day of racing is actually worth: every purse, less every entry. The figure
        /// that says how long climbing takes, which is why the suite holds it against the
        /// day-work board above and the mechanic shop below.
        /// </summary>
        public static int FullCardNet
        {
            get
            {
                int total = 0;
                for (int i = 0; i < events.Length; i++) total += events[i].NetPurse;
                return total;
            }
        }

        /// <summary>
        /// What the circuit has paid this save, ever. Floors at nought, so a corrupt or
        /// hand-edited key reads as "none that we know of" rather than as a negative. A
        /// counter, not a ceiling - the same call the day-work board and the tester top-up
        /// both make, and for the same reason: winnings are indistinguishable from wages once
        /// they are in the balance, and an economy report is unreadable without the split.
        /// </summary>
        public static int Earned => Math.Max(0, Store.GetInt(EarnedKey, 0));

        /// <summary>Whether the card is open at all right now: the build and the clock.</summary>
        public static bool OpenNow => DayNightCycle.OpenNow(Lane);

        /// <summary>
        /// The day this event last paid out, or nought for never. A negative reads as never,
        /// following the clock's habit of recovering from a corrupt save rather than trusting
        /// it.
        /// </summary>
        public static int LastWonDay(int index) =>
            IsValid(index) ? Math.Max(0, Store.GetInt(WonKey(events[index].Id), 0)) : 0;

        /// <summary>
        /// Whether this event has already paid out today. A day recorded <i>ahead</i> of the
        /// clock - a save whose clock was reset - reads as not today, so a reset reopens the
        /// card rather than locking it until the date catches up.
        /// </summary>
        public static bool WonToday(int index) =>
            IsValid(index) && LastWonDay(index) == SimulationClock.Day;

        /// <summary>
        /// The event the player has an entry open for, or -1. An entry counts only while it
        /// names a real event, was paid for today, and has not already been collected on.
        /// </summary>
        public static int OpenEntryIndex
        {
            get
            {
                int index = IndexOf(Store.GetString(EntryEventKey, ""));
                if (index < 0) return -1;
                if (Store.GetInt(EntryDayKey, 0) != SimulationClock.Day) return -1;
                return WonToday(index) ? -1 : index;
            }
        }

        /// <summary>Whether the player is on a grid they have paid for.</summary>
        public static bool HasOpenEntry => OpenEntryIndex >= 0;

        /// <summary>How many events could be entered right now.</summary>
        public static int AvailableCount
        {
            get
            {
                int open = 0;
                for (int i = 0; i < events.Length; i++)
                    if (CanEnter(i)) open++;
                return open;
            }
        }

        /// <summary>Whether this event can be entered right now.</summary>
        public static bool CanEnter(int index) => WhyUnavailable(index) == null;

        /// <summary>
        /// Why this event cannot be entered, or null when it can. One line in the cue
        /// register: what is true, not what to do about it. The clock's half of it comes from
        /// <see cref="DayNightCycle.WhyShut"/> rather than being worded again here.
        ///
        /// <para>An event already entered is "unavailable" in the sense that matters to the
        /// sign-up card - there is nothing more to pay - but it is not a dead end: the card
        /// offers a way back to the grid instead of an ENTER button, so a player who drove
        /// off and came back is not charged twice.</para>
        /// </summary>
        public static string WhyUnavailable(int index)
        {
            if (!IsValid(index)) return "There is no such event on the card.";

            if (OpenEntryIndex == index)
                return "You are on this grid already. Finish the course to collect " +
                       events[index].Purse + " CR.";

            string shut = DayNightCycle.WhyShut(Lane);
            if (shut != null) return shut;

            // The one thing a suspended licence blocks in this build, and the reason it is
            // this one is in PolicePenalty: the sanctioned card is the best legal income
            // there is and a sanctioned card is the thing you need a licence for, while the
            // day-work board and the tablet stay open so a banned player is never stranded.
            // "No police" above is still true of this lane - there is no patrol at a
            // sanctioned event, there is a gate that reads your licence. Checked after the
            // open entry so a ban laid down after an entry was paid cannot eat the fee.
            string licence = PolicePenalty.WhyNoLicence();
            if (licence != null) return licence;

            if (WonToday(index))
                return "Already run today. The card is redrawn in the morning.";

            Event race = events[index];
            int balance = ClassifiedsMarket.Credits;
            if (balance < race.EntryFee)
                return "The entry is " + race.EntryFee + " CR and you are holding " +
                       balance + " CR.";
            if (race.Purse <= 0) return "That event pays nothing.";
            if (balance - race.EntryFee > int.MaxValue - race.Purse)
                return "That purse will not fit in the balance.";
            if (Earned > int.MaxValue - race.Purse)
                return "That purse will not fit in the circuit record.";
            return null;
        }

        /// <summary>
        /// The badge on a row, in two or three words. Kept beside
        /// <see cref="WhyUnavailable"/> rather than in the screen because they are two
        /// registers of one answer - a badge in a narrow slot and a sentence in the notice
        /// line - and a screen writing its own badge would be a second opinion about whether
        /// an event is enterable.
        /// </summary>
        public static string StatusLabel(int index)
        {
            if (!IsValid(index)) return "";
            if (OpenEntryIndex == index) return "ON THE GRID";
            if (CanEnter(index)) return TrackLoadable(index) ? "OPEN" : "NOT IN BUILD";
            if (!OpenNow) return DayNightCycle.KeepsHours(Lane, DayPhase.Daytime) &&
                                 SimulationClock.Phase == DayPhase.Night
                ? "AT SUNRISE"
                : "CLOSED";
            if (PolicePenalty.Suspended) return "NO LICENCE";
            if (WonToday(index)) return "RUN TODAY";
            if (ClassifiedsMarket.Credits < events[index].EntryFee) return "ENTRY UNPAID";
            return "CLOSED";
        }

        /// <summary>
        /// What the card says about itself under the rows: what this lane is, and what it has
        /// paid this save. Here rather than in the screen so the circuit cannot be described
        /// one way on the hub and another way wherever it is next drawn.
        /// </summary>
        public static string CardNotice =>
            "Sanctioned daytime racing. No police, the purse is stated before you enter, and " +
            "each event pays once a day. Won so far: " + Earned + " CR.";

        /// <summary>What the notice line says once an entry is paid.</summary>
        public static string EnteredNotice(int index)
        {
            Event race = At(index);
            return race == null
                ? ""
                : "Entered " + race.Name + " for " + race.EntryFee + " CR. Finish the course " +
                  "to collect " + race.Purse + " CR.";
        }

        /// <summary>
        /// What the finish line says. The practice case is the half that matters: a player who
        /// drove in from the hub's track button finishes and is paid nothing, and a finish
        /// that said nothing about it would read as the payout having gone missing - which,
        /// for anybody who played this build before today, it has.
        /// </summary>
        public static string FinishNotice(int paid) =>
            paid > 0
                ? "CIRCUIT PURSE  +" + paid + " CR"
                : "PRACTICE RUN - NO PURSE. ENTER AT CIRCUIT FOR A KNOWN PAYOUT.";

        /// <summary>
        /// Pays the entry and puts the player on that grid. Returns true only when credits
        /// actually moved.
        ///
        /// <para>Entering a second event while an entry is open overwrites it, and the first
        /// entry fee is gone: a player who pays into one event and walks to another has
        /// chosen to, and refunding it would make the card a free lobby to browse from. Only
        /// one grid at a time, so no finish can ever satisfy two entries.</para>
        /// </summary>
        public static bool TryEnter(int index)
        {
            if (!CanEnter(index)) return false;

            Event race = events[index];
            if (race.EntryFee > 0 && !ClassifiedsMarket.TrySpend(race.EntryFee)) return false;

            Store.SetString(EntryEventKey, race.Id);
            Store.SetInt(EntryDayKey, SimulationClock.Day);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Pays the purse for a course just finished, and returns what it paid - nought when
        /// there was nothing to pay, which is every practice lap and every lap after the
        /// first of an entered event.
        ///
        /// <para><paramref name="sceneName"/> is the course the player actually finished. The
        /// purse is paid only when it is the course the open entry named, which is what stops
        /// an entry into the long coast event being collected on the four-gate district.</para>
        ///
        /// <para>The purse goes in before the record is written, so a refused
        /// <see cref="ClassifiedsMarket.Receive"/> leaves the entry open and the player still
        /// able to collect, and the counter can only ever under-report a payout that half
        /// happened rather than claim one that did not.</para>
        /// </summary>
        public static int Settle(string sceneName)
        {
            int index = OpenEntryIndex;
            if (index < 0) return 0;

            Event race = events[index];
            if (string.IsNullOrEmpty(sceneName) || race.SceneName != sceneName) return 0;
            if (race.Purse <= 0) return 0;
            if (Earned > int.MaxValue - race.Purse) return 0;
            if (!ClassifiedsMarket.Receive(race.Purse)) return 0;

            Store.SetInt(WonKey(race.Id), SimulationClock.Day);
            Store.SetInt(EarnedKey, Earned + race.Purse);
            ClearEntry();

            // The course was driven, so the miles go on the odometer from inside the verb
            // that settles it rather than from the scene that called it. Only a settled
            // finish earns them: a practice lap pays nothing and teaches nothing, which keeps
            // the odometer a record of races run rather than of laps left running.
            MechanicSkill.Drive(race.Miles);
            return race.Purse;
        }

        /// <summary>
        /// Gives up the open entry without collecting. The fee is not refunded: it bought a
        /// place on a grid, and the place was taken.
        /// </summary>
        public static void ClearEntry()
        {
            Store.DeleteKey(EntryEventKey);
            Store.DeleteKey(EntryDayKey);
            Store.Save();
        }

        /// <summary>Forgets what this save has entered and won. For a test wanting a clean card.</summary>
        public static void ClearRecord()
        {
            for (int i = 0; i < events.Length; i++)
                Store.DeleteKey(WonKey(events[i].Id));
            Store.DeleteKey(EarnedKey);
            Store.DeleteKey(EntryEventKey);
            Store.DeleteKey(EntryDayKey);
            Store.Save();
        }

        /// <summary>
        /// Every key this card writes, for a suite that has to put a real save back. The
        /// clock learned this lesson two runs ago: four suites named its one key as a literal
        /// and would each have left the second one behind when it gained a phase.
        /// </summary>
        public static string[] Keys()
        {
            var keys = new string[events.Length + 3];
            for (int i = 0; i < events.Length; i++) keys[i] = WonKey(events[i].Id);
            keys[events.Length] = EarnedKey;
            keys[events.Length + 1] = EntryEventKey;
            keys[events.Length + 2] = EntryDayKey;
            return keys;
        }

        private static bool IsValid(int index) => index >= 0 && index < events.Length;

        private static string WonKey(string id) => Prefix + "Won." + id;
    }
}
