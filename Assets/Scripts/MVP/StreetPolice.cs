using System;

namespace DripKings.MVP
{
    /// <summary>
    /// The law turning up at a street race: whether tonight's stake draws them, and the one
    /// choice a player gets when it does.
    ///
    /// <para><b>"Not every race" is the whole of this item, and it is a rule rather than a
    /// dice roll.</b> The scope doc says police "show up during some street races, not all",
    /// and offers a cheap first pass of "a heat timer and a visible pursuer that catches you
    /// on a dice roll". The heat timer is taken and the dice roll is not, for the reason this
    /// project has now given twice: the demand model decayed to nothing because a returning
    /// customer was drawn uniformly, and the yard's crowd is a cadence per racer rather than a
    /// lottery because a player cannot learn that ORTIZ is a regular if ORTIZ is a coin flip.
    /// Police a player cannot read are police a player cannot avoid, and a risk nobody can
    /// manage is a tax.</para>
    ///
    /// <para><b>Three things decide it, and the player controls two of them.</b> What is on
    /// the line tonight, read as a share of the dearest car in the paper so the yard is
    /// measured against the economy rather than against figures typed here; how well known
    /// the player is out there, which is <see cref="StreetHangout.NightsAttended"/> and needs
    /// no counter of its own; and <see cref="Heat"/>, which is what the law already has on
    /// this car. A cash handshake on a quiet record draws nobody. A pink slip - a whole car on
    /// the line - is most of the way to being noticed on its own, which is the right shape:
    /// the biggest stake in the game is the one that brings the law.</para>
    ///
    /// <para><b>Heat decays on its own, so lying low is a real move.</b> It is read rather
    /// than ticked - what was written, less <see cref="CoolingPerQuietNight"/> for every night
    /// since - so nothing has to be stepped and a suite can walk a year without a tick verb.
    /// Being stopped cools it, because you took the stop; running heats it hard.</para>
    ///
    /// <para><b>Running is a gamble, and the gamble is in the night rather than in a random
    /// number.</b> How much heat it takes to be caught moves with <see cref="PatrolSwingOn"/>,
    /// a per-night figure that is fixed for a given date and unreadable across dates - the
    /// cadence trick the yard already uses. So there are three bands and they are honest: cold
    /// enough and you always get away, hot enough and you never do, and in between it depends
    /// on the night. <see cref="HeatTell"/> says which band without a digit in it, the way the
    /// haggle's tells do, because the alternative is a threshold a player reads off the screen
    /// and then simply never crosses - a choice with an arithmetic answer is not a choice.</para>
    ///
    /// <para><b>What a pick costs is priced next door.</b> The queue splits police in two:
    /// this class is whether they turn up and what the player picks, and
    /// <see cref="PolicePenalty"/> is what each pick costs - the fine, the licence and the
    /// wreck. Both verbs here call it, as their last act before the night is called off, so
    /// that a stop cannot be resolved without being priced; no screen may price one itself.
    /// What the two picks differ by before any credit moves is still the night and the heat:
    /// pull over and the stake is off and the law cools, run and you keep your night and they
    /// want you more.</para>
    ///
    /// <para><b>What this cannot do is settle the race, because there is no race.</b> Four
    /// runs have now said it: the yard's cars are parked blocks, nothing on any course can beat
    /// you, and the queue carries no item for the street race itself. So a stop interrupts a
    /// stake rather than a race, and "keep the winnings if you get away" keeps a night that
    /// pays nothing. This is the first thing in the build that can take a night away from a
    /// player out there, which is worth something; it is not the item the scope doc imagines,
    /// and it cannot be until somebody decides who builds the street race.</para>
    ///
    /// <para><b>A beginner is left alone.</b> The scope doc's own worry - "a beginner losing
    /// their first car and their licence in one night is precisely the opening the section
    /// above says not to build" - is answered by <see cref="GraceNights"/>: the first nights
    /// out there draw nobody at all, whatever is staked.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/>, so a suite can walk a year of nights
    /// without the player's save being in the blast radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class StreetPolice
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.Police.";

        /// <summary>The night a stake was struck out there. A stop needs a race to interrupt.</summary>
        public const string StakeNightKey = Prefix + "Stake.Night";

        /// <summary>What was on the line that night, in whole credits.</summary>
        public const string StakeValueKey = Prefix + "Stake.Value";

        /// <summary>What the law had on this car when it was last written.</summary>
        public const string HeatKey = Prefix + "Heat";

        /// <summary>The night that figure was written, which is what the decay is measured from.</summary>
        public const string HeatNightKey = Prefix + "Heat.Night";

        /// <summary>How tonight's stop ended, as an <see cref="Outcome"/>.</summary>
        public const string OutcomeKey = Prefix + "Outcome";

        /// <summary>The night it ended that way. One stop a night, whatever else is arranged.</summary>
        public const string OutcomeNightKey = Prefix + "Outcome.Night";

        /// <summary>How many times this save has pulled over. For the fines item to price.</summary>
        public const string StopsKey = Prefix + "Count.Stopped";

        /// <summary>How many times it has run and got away.</summary>
        public const string RunsKey = Prefix + "Count.GotAway";

        /// <summary>How many times it has run and been caught. The dearest row in the next item.</summary>
        public const string CaughtKey = Prefix + "Count.Caught";

        /// <summary>
        /// Which lane of the day/night table a stop belongs to: the yard's, by reference rather
        /// than named again. Police are not a place a player goes, so this item adds no lane
        /// and opens no second door - the same call <see cref="StreetWager"/> and
        /// <see cref="PinkSlip"/> both made, and the cycle table's own row has said "wagers and
        /// pink slips" since the cycle item wrote it.
        /// </summary>
        public const DayNightCycle.Activity Lane = StreetHangout.Lane;

        /// <summary>
        /// How many nights out at the yard are left alone, whatever is staked on them. The
        /// kindness rule, held as a fact about the save rather than as a comment: the scope doc
        /// asks that early races do not draw police, and the queue files that sentence under
        /// the fines item, but it is a rule about whether they turn up and so it is here.
        /// </summary>
        public const int GraceNights = 3;

        /// <summary>
        /// What it takes to be noticed, in the same per-mille units
        /// <see cref="Attention"/> is counted in. A thousand is the dearest car in the paper
        /// sitting on the line, so this bar is deliberately under it: a whole car draws them
        /// before anything else has to.
        /// </summary>
        public const int NoticedAt = 700;

        /// <summary>What one night out at the yard adds to how well known a player is.</summary>
        public const int NotorietyPerNight = 20;

        /// <summary>
        /// Where being known stops counting. Capped so a long save cannot drift into a state
        /// where every stake draws police no matter how small - which would make the stake
        /// stop mattering, and the stake is the half of this a player actually steers.
        /// </summary>
        public const int NotorietyNightsCap = 25;

        /// <summary>The most heat a car can carry.</summary>
        public const int HeatCeiling = 1000;

        /// <summary>What getting away adds. Two clean runs put a car in the uncertain band.</summary>
        public const int RunHeat = 350;

        /// <summary>What being caught leaves behind: everything there is.</summary>
        public const int CaughtHeat = HeatCeiling;

        /// <summary>What taking the stop takes off. Pulling over is how a car cools down.</summary>
        public const int StopCooling = 300;

        /// <summary>
        /// What a night takes off by itself. Measured from the night heat was last written
        /// rather than ticked, so there is nothing to step and nothing to forget to step.
        /// </summary>
        public const int CoolingPerQuietNight = 50;

        /// <summary>
        /// The heat at which a car is always caught, on the worst night. The night's own
        /// <see cref="PatrolSwingOn"/> takes this down, never up, so this is the ceiling of the
        /// uncertain band rather than a single line.
        /// </summary>
        public const int CaughtAtHeat = 700;

        /// <summary>
        /// How far a night can move the bar. The uncertain band is exactly this wide: below
        /// <see cref="AlwaysEscapesUnder"/> nothing catches you and at
        /// <see cref="CaughtAtHeat"/> everything does.
        /// </summary>
        public const int PatrolSwing = 250;

        /// <summary>The heat under which no night in the calendar can catch a runner.</summary>
        public const int AlwaysEscapesUnder = CaughtAtHeat - PatrolSwing;

        /// <summary>How a stop ended.</summary>
        public enum Outcome
        {
            /// <summary>
            /// Nothing happened: nobody turned up, or the night's stop is already behind you.
            /// The zero value, so a defaulted or unset read is "no stop" rather than a verdict.
            /// </summary>
            None = 0,

            /// <summary>Pulled over. The stake is off and the night ends there.</summary>
            PulledOver = 1,

            /// <summary>Ran, and got away. The night is still yours and they want you more.</summary>
            GotAway = 2,

            /// <summary>Ran, and did not. The stake is off and the car is as hot as it gets.</summary>
            Caught = 3
        }

        private static ISimulationStore Store => SimulationStore.Current;

        // --------------------------------------------------------------- what was arranged

        /// <summary>
        /// Records that a stake was struck out there tonight, and what it was worth. Called by
        /// the two verbs that strike one - <see cref="StreetWager.Offer"/> and
        /// <see cref="PinkSlip.Offer"/> - rather than inferred from the standing stake, for a
        /// reason the alternative makes plain: a stake can be walked away from, and a player
        /// who calls off the race as the lights come on has not called off the police. The
        /// record is the night's, not the handshake's.
        ///
        /// <para>Refused outside the yard's hours and for a worthless stake, and writes nothing
        /// when refused, following the market's verbs rather than clamping. The dearer of two
        /// stakes on one night is the one that counts, because the law is interested in the
        /// biggest thing on the line.</para>
        /// </summary>
        public static bool NoteStake(int value)
        {
            if (value <= 0) return false;
            if (!DayNightCycle.OpenNow(Lane)) return false;

            int tonight = StakeTonight;
            Store.SetInt(StakeNightKey, SimulationClock.Day);
            Store.SetInt(StakeValueKey, Math.Max(tonight, value));
            Store.Save();
            return true;
        }

        /// <summary>
        /// What was put on the line tonight, in whole credits, or nought when nothing was. A
        /// record from another night reads as nought rather than carrying forward, the way a
        /// circuit entry expires with its day.
        /// </summary>
        public static int StakeTonight =>
            Store.GetInt(StakeNightKey, 0) == SimulationClock.Day
                ? Math.Max(0, Store.GetInt(StakeValueKey, 0))
                : 0;

        // ------------------------------------------------------------------- the attention

        /// <summary>
        /// What a stake is worth as a share of the dearest car in the paper, per mille. Stated
        /// against a car a player can go and look at rather than against a figure of its own,
        /// so re-pricing the paper moves the law with it instead of making this a lie - the
        /// same call <see cref="StreetWager.RideValue"/> makes about the yard's own cars.
        /// </summary>
        public static int StakePressureOf(int stakeValue)
        {
            int dearest = StreetWager.DearestPaperCarValue;
            if (stakeValue <= 0 || dearest <= 0) return 0;
            return (int)((long)stakeValue * 1000L / dearest);
        }

        /// <summary>
        /// How well known a player is out there, from nights spent in the yard. Capped: see
        /// <see cref="NotorietyNightsCap"/> for why a save cannot grow its way into being
        /// stopped for everything.
        /// </summary>
        public static int NotorietyOf(int nightsAttended)
        {
            int nights = nightsAttended < 0 ? 0 : nightsAttended;
            if (nights > NotorietyNightsCap) nights = NotorietyNightsCap;
            return nights * NotorietyPerNight;
        }

        /// <summary>
        /// The whole sum, pure, so the gate can sweep every combination without a save. Three
        /// terms: what is on the line, how known the face is, and what the law already has.
        /// </summary>
        public static int Attention(int stakeValue, int nightsAttended, int heat) =>
            StakePressureOf(stakeValue) + NotorietyOf(nightsAttended) +
            Clamp(heat, 0, HeatCeiling);

        /// <summary>What the law is paying this player tonight.</summary>
        public static int AttentionTonight =>
            Attention(StakeTonight, StreetHangout.NightsAttended, Heat);

        // ---------------------------------------------------------------------- the heat

        /// <summary>
        /// What the law has on this car, now. Read rather than ticked: what was written, less
        /// <see cref="CoolingPerQuietNight"/> for every night since it was written. So nothing
        /// has to step it, no verb can forget to, and a save left alone for a month comes back
        /// cold without anybody having played those nights.
        ///
        /// <para>Floors at nought and caps at <see cref="HeatCeiling"/>, so a corrupt or
        /// hand-edited key reads as a car the law has nothing on rather than as a negative or
        /// as something past the ceiling the bands are measured against.</para>
        /// </summary>
        public static int Heat
        {
            get
            {
                int written = Clamp(Store.GetInt(HeatKey, 0), 0, HeatCeiling);
                if (written <= 0) return 0;

                int since = SimulationClock.Day - Store.GetInt(HeatNightKey, SimulationClock.Day);
                if (since <= 0) return written;

                long cooled = written - (long)since * CoolingPerQuietNight;
                return cooled <= 0 ? 0 : (int)cooled;
            }
        }

        /// <summary>
        /// Writes the heat and stamps tonight on it, which is what the decay above is measured
        /// from. The one writer, public because the fines item will raise heat when it writes a
        /// fine and because a suite has to be able to put a car in the uncertain band without
        /// playing its way there. Clamped rather than refused: every caller here is already
        /// inside the range, and a clamp keeps the ceiling true of the save as well as of the
        /// arithmetic.
        /// </summary>
        public static void SetHeat(int heat)
        {
            Store.SetInt(HeatKey, Clamp(heat, 0, HeatCeiling));
            Store.SetInt(HeatNightKey, SimulationClock.Day);
            Store.Save();
        }

        /// <summary>
        /// How much heat it takes to be caught on that date. The night's own figure, fixed for
        /// a given date and not readable across dates, which is where the gamble in running
        /// lives: a cadence rather than a dice roll, the same answer the yard gives to who
        /// turns up. Never above <see cref="CaughtAtHeat"/> and never below
        /// <see cref="AlwaysEscapesUnder"/>, so the three bands hold for every date there is.
        /// </summary>
        public static int CaughtAtHeatOn(int day) => CaughtAtHeat - PatrolSwingOn(day);

        /// <summary>
        /// How much the night moves the bar, from nought to <see cref="PatrolSwing"/>. Pure
        /// arithmetic on the date, so a suite can sweep a year of it and a player can be stopped
        /// on the same night twice in two runs of the same save.
        /// </summary>
        public static int PatrolSwingOn(int day)
        {
            int span = PatrolSwing + 1;
            long spun = (long)(day < 0 ? -day : day) * 7L % span;
            return (int)spun;
        }

        /// <summary>Whether a car carrying that much heat is caught on that night.</summary>
        public static bool CaughtOn(int day, int heat) =>
            Clamp(heat, 0, HeatCeiling) >= CaughtAtHeatOn(day);

        // ---------------------------------------------------------------------- the rules

        /// <summary>
        /// Whether the player is still inside the opening the scope doc asks to be left alone.
        /// Counted in nights out at the yard rather than in races, because a night out is what
        /// the save already records and because a beginner who has been out three times has
        /// had their first races whether or not anything was staked on them.
        /// </summary>
        public static bool InGrace => StreetHangout.NightsAttended <= GraceNights;

        /// <summary>How tonight's stop ended, or <see cref="Outcome.None"/> while it has not.</summary>
        public static Outcome OutcomeTonight
        {
            get
            {
                if (Store.GetInt(OutcomeNightKey, 0) != SimulationClock.Day) return Outcome.None;
                int saved = Store.GetInt(OutcomeKey, (int)Outcome.None);
                return saved == (int)Outcome.PulledOver || saved == (int)Outcome.GotAway ||
                       saved == (int)Outcome.Caught
                    ? (Outcome)saved
                    : Outcome.None;
            }
        }

        /// <summary>Whether tonight's stop is already behind the player. One stop a night.</summary>
        public static bool ResolvedTonight => OutcomeTonight != Outcome.None;

        /// <summary>
        /// Whether the law is on the player right now. The one condition, written once, so no
        /// screen forms a second opinion about whether there are lights in the lot.
        /// </summary>
        public static bool ShowsUpTonight => WhyNoStop() == null;

        /// <summary>
        /// Why nobody is on the player, or null when somebody is. One line in the cue style:
        /// what is true, not what to do about it. The clock's half comes from
        /// <see cref="DayNightCycle.WhyShut"/> rather than being worded again here.
        ///
        /// <para>Mostly read by the gate rather than by a screen: a page that is not showing
        /// the two buttons has nothing to explain, because a quiet night is the normal case
        /// and announcing it would be announcing that nothing happened.</para>
        /// </summary>
        public static string WhyNoStop()
        {
            string shut = DayNightCycle.WhyShut(Lane);
            if (shut != null) return shut;
            if (ResolvedTonight) return "They have already had their word with you tonight.";
            if (InGrace) return "Nobody out here knows your face yet.";
            if (StakeTonight <= 0) return "Nothing is on the line tonight.";
            if (AttentionTonight < NoticedAt) return "Nobody is paying you any attention.";
            return null;
        }

        // ---------------------------------------------------------------------- the choice

        /// <summary>
        /// Takes the stop. The stake is off, the night out there ends, and the law cools by
        /// <see cref="StopCooling"/> because a car that pulls over is a car they have had their
        /// word with.
        ///
        /// <para>A roadside fine is charged, and that is all: no licence is touched and the car
        /// is not harmed. <see cref="PolicePenalty"/> prices it off what was on the line and
        /// caps it at what the player is holding, so pulling over can never leave a debt. The
        /// other thing it costs is the night, which is the first thing in this build that can
        /// take one off a player.</para>
        /// </summary>
        public static Outcome PullOver()
        {
            if (!ShowsUpTonight) return Outcome.None;

            int staked = StakeTonight;
            SetHeat(Heat - StopCooling);
            Count(StopsKey);
            Record(Outcome.PulledOver);
            PolicePenalty.Settle(Outcome.PulledOver, staked);
            CallOffTheNight();
            return Outcome.PulledOver;
        }

        /// <summary>
        /// Drives off. Whether that works is <see cref="CaughtOn"/> read against tonight's own
        /// bar, so a cold car always gets away, a hot one never does, and a car in between
        /// depends on the night - which is the gamble the scope doc asks for, kept out of a
        /// random number so that a gate can prove the three bands and a player can learn them.
        ///
        /// <para>Getting away keeps the night: the stake still stands, and the only thing that
        /// changed is that they want this car more. Being caught ends it the way pulling over
        /// does, and leaves the car as hot as the save can record - which is what makes the
        /// third run in a bad week a different proposition from the first.</para>
        ///
        /// <para>Getting away costs nothing but the heat above: they did not get you, so there
        /// is nobody to fine. Being caught is where the scope doc's "heavier fines, a suspended
        /// licence, and a worse wreck" all land at once - <see cref="PolicePenalty"/> prices all
        /// three, and it is called from in here rather than by a screen so that no stop can go
        /// round it.</para>
        /// </summary>
        public static Outcome Run()
        {
            if (!ShowsUpTonight) return Outcome.None;

            int staked = StakeTonight;
            if (CaughtOn(SimulationClock.Day, Heat))
            {
                SetHeat(CaughtHeat);
                Count(CaughtKey);
                Record(Outcome.Caught);
                PolicePenalty.Settle(Outcome.Caught, staked);
                CallOffTheNight();
                return Outcome.Caught;
            }

            SetHeat(Heat + RunHeat);
            Count(RunsKey);
            Record(Outcome.GotAway);
            PolicePenalty.Settle(Outcome.GotAway, staked);
            return Outcome.GotAway;
        }

        /// <summary>How many times this save has pulled over.</summary>
        public static int TimesPulledOver => Math.Max(0, Store.GetInt(StopsKey, 0));

        /// <summary>How many times it has run and got away.</summary>
        public static int TimesGotAway => Math.Max(0, Store.GetInt(RunsKey, 0));

        /// <summary>How many times it has run and been caught.</summary>
        public static int TimesCaught => Math.Max(0, Store.GetInt(CaughtKey, 0));

        /// <summary>Every stop this save has had, however it ended.</summary>
        public static int Encounters => TimesPulledOver + TimesGotAway + TimesCaught;

        // --------------------------------------------------------------- what the screens say

        /// <summary>
        /// What the law has on this car, in words and never in a figure. The gate fails on a
        /// digit appearing in it, for the reason the haggle's tells carry none: a player who
        /// can read the exact bar off the screen does not have a choice to make, they have an
        /// inequality to satisfy, and running stops being a gamble the moment the answer is
        /// printed. Three bands, matching the three the arithmetic actually has.
        /// </summary>
        public static string HeatTell()
        {
            int heat = Heat;
            if (heat <= 0) return "They have nothing on this car.";
            if (heat < AlwaysEscapesUnder) return "They have seen this car about. Not often.";
            if (heat < CaughtAtHeat)
                return "They know this car. Some nights there are more of them than others.";
            return "They have had their fill of this car. There is no out-running them now.";
        }

        /// <summary>
        /// What the page says when the lights come on: what is happening, and - said before the
        /// pick rather than discovered after it - what each answer costs.
        /// </summary>
        public static string Notice()
        {
            if (!ShowsUpTonight) return "";
            return HeatTell() + "  Pull over and the race is off, they lose interest, and you " +
                   "pay a fine out of what is on you. Run and the race still stands and they " +
                   "want you more - but if they have you it is a heavier fine, your licence " +
                   "for " + PolicePenalty.SuspensionNights + " nights, and a bent car.";
        }

        /// <summary>The badge beside the choice, in two or three words.</summary>
        public static string StatusLabel()
        {
            if (ShowsUpTonight) return "BLUE LIGHTS";
            switch (OutcomeTonight)
            {
                case Outcome.PulledOver: return "PULLED OVER";
                case Outcome.GotAway: return "GOT AWAY";
                case Outcome.Caught: return "CAUGHT";
                default: return "";
            }
        }

        /// <summary>What the stop turned out to be, in the notice slot, in his own words.</summary>
        public static string OutcomeLine(Outcome outcome)
        {
            switch (outcome)
            {
                case Outcome.PulledOver:
                    return ("You pull over and take the talking-to. The race is off and the " +
                            "night out here is over. " + PolicePenalty.ChargeLine()).TrimEnd();
                case Outcome.GotAway:
                    return "You get away. The race still stands and nothing was taken - but " +
                           "they have your car now, and the next time out they will be looking " +
                           "harder.";
                case Outcome.Caught:
                    return ("They have you. The race is off and this car is as known as it " +
                            "gets. " + PolicePenalty.ChargeLine()).TrimEnd();
                default:
                    return WhyNoStop() ?? "Nobody is on you.";
            }
        }

        /// <summary>The line the yard prints the moment they turn up.</summary>
        public static string ArrivalNotice() =>
            ShowsUpTonight
                ? "Blue lights across the lot. " + StakeTonight + " CR of racing on the line " +
                  "and somebody has called it in. Pull over or run."
                : "";

        // ------------------------------------------------------------------- housekeeping

        /// <summary>Forgets everything the law has on this save. For a test wanting a clean car.</summary>
        public static void ClearRecord()
        {
            foreach (string key in Keys()) Store.DeleteKey(key);
            Store.Save();
        }

        /// <summary>
        /// Every key a stop writes, for a suite that has to put a real save back. Listed here
        /// rather than in the suites, which is the lesson the clock taught three runs ago: four
        /// suites named its one key as a literal and would each have left the second behind.
        /// </summary>
        public static string[] Keys() =>
            new[]
            {
                StakeNightKey, StakeValueKey, HeatKey, HeatNightKey,
                OutcomeKey, OutcomeNightKey, StopsKey, RunsKey, CaughtKey
            };

        /// <summary>
        /// Takes whatever was arranged off the table. Both kinds, because a night ends for the
        /// cash handshake and the pink slip alike, and the two already refuse while the other
        /// stands so at most one of these does anything.
        /// </summary>
        private static void CallOffTheNight()
        {
            StreetWager.WalkAway();
            PinkSlip.WalkAway();
        }

        private static void Record(Outcome outcome)
        {
            Store.SetInt(OutcomeKey, (int)outcome);
            Store.SetInt(OutcomeNightKey, SimulationClock.Day);
            Store.Save();
        }

        private static void Count(string key)
        {
            int had = Math.Max(0, Store.GetInt(key, 0));
            if (had == int.MaxValue) return;
            Store.SetInt(key, had + 1);
        }

        private static int Clamp(int value, int low, int high) =>
            value < low ? low : value > high ? high : value;
    }
}
