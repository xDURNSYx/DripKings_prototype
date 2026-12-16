using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// In-game day counter for the NPC customer demand simulation.
    ///
    /// Advanced only by an explicit method call. There is no real-time clock, no coroutine,
    /// no Update and no scene object, so a batch run or an editor test can step a hundred
    /// days without waiting a hundred frames, and a run is reproducible. Lives apart from
    /// <see cref="ClassifiedsMarket"/> on purpose: the market holds prices, stock and the
    /// credit balance, while the day is simulation time that later items (arrivals per day,
    /// revenue per day, payback days) read without the market owning it.
    ///
    /// Writes go through <see cref="SimulationStore"/>, which is the player's PlayerPrefs save
    /// in the game and a run's own in-memory store inside a tuning run. PlayerPrefs is a
    /// prototype store, matching the rest of the MVP ledger, and is not suitable for a real
    /// multiplayer economy.
    /// </summary>
    public static class SimulationClock
    {
        /// <summary>Where the date is kept. Public so a test can put the player's save back.</summary>
        public const string DayKey = "DripKings.Simulation.Day";

        /// <summary>
        /// Where inside the day the clock stands. Its own key, because the day counter's
        /// meaning must not change: the 180-day demand sweep reads <see cref="Day"/>, and
        /// folding the phase into that number would have turned the sweep into a different
        /// table and taken the demand finding with it.
        /// </summary>
        public const string PhaseKey = "DripKings.Simulation.Phase";

        /// <summary>
        /// Every key this clock writes. The suites that run against the player's own save
        /// snapshot and restore these before touching the clock, and they ask for the list
        /// rather than spelling the names, which is the point of it being here.
        ///
        /// <para>The phase was added to a clock that had one key, and four suites named that
        /// key as a literal. Each of them would have left the new key behind in a real save -
        /// harmless while nothing keeps hours, and a gate run quietly putting a player back to
        /// morning the day something does. A list the suites read is the fix for the class of
        /// it; the next key added here is covered without any of them being edited again.</para>
        /// </summary>
        public static readonly string[] Keys = { DayKey, PhaseKey };

        /// <summary>
        /// The store in force. Read through a property rather than held in a field, so a run
        /// that isolates the simulation takes effect on the next call instead of on the next
        /// domain reload.
        /// </summary>
        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>The day a fresh simulation starts on. Days are 1-based so a logged row reads naturally.</summary>
        public const int FirstDay = 1;

        /// <summary>
        /// The half of the day a fresh save opens in. Daytime, because the beta one spec puts
        /// the kind half of the game there - work off the paper and legal circuit racing - and
        /// because a save that opened at night would open on the half with the police in it.
        ///
        /// <para>Four suites that never mention the phase depend on this default: the
        /// classifieds, fitment, ownership and selling suites all buy and fit parts against an
        /// unwritten clock. Nothing they do keeps hours today, but if a lane ever shuts at
        /// night, this is the constant holding them up.</para>
        /// </summary>
        public const DayPhase FirstPhase = DayPhase.Daytime;

        /// <summary>The current in-game day. Never below <see cref="FirstDay"/>.</summary>
        public static int Day => Mathf.Max(FirstDay, Store.GetInt(DayKey, FirstDay));

        /// <summary>
        /// Which half of the day it is. A value outside the enum - an unwritten key, a corrupt
        /// save, one written when the enum was longer - reads as <see cref="FirstPhase"/>
        /// rather than as <see cref="DayPhase.Unknown"/>, so no caller ever has to handle a
        /// phase that is neither. Mirrors <c>TrackCatalog.SelectedIndex</c>, which reads a bad
        /// saved index as the default instead of throwing on the way into a race.
        /// </summary>
        public static DayPhase Phase
        {
            get
            {
                int saved = Store.GetInt(PhaseKey, (int)FirstPhase);
                return saved == (int)DayPhase.Daytime || saved == (int)DayPhase.Night
                    ? (DayPhase)saved
                    : FirstPhase;
            }
        }

        /// <summary>
        /// Puts the clock in a given half of the day, leaving the date alone. Refuses
        /// <see cref="DayPhase.Unknown"/> and anything outside the enum, and writes nothing
        /// when refused, following the market's verbs rather than clamping: a caller asking
        /// for a phase that does not exist has a bug, and quietly picking daytime would hide it.
        /// </summary>
        public static bool SetPhase(DayPhase phase)
        {
            if (phase != DayPhase.Daytime && phase != DayPhase.Night) return false;
            Store.SetInt(PhaseKey, (int)phase);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Moves the clock on to the next half of the day: daytime becomes that same night,
        /// and night becomes the next day's daytime. This is the only verb that rolls the
        /// date as a consequence of time passing, which is what keeps the phase and the day
        /// one clock rather than two that can drift apart.
        ///
        /// <para>All or nothing at the rollover. The day is advanced first and the phase is
        /// written only if that succeeded, so a counter that refuses to move - the overflow
        /// case - leaves a save at the end of its last night rather than at the start of a
        /// morning that never came.</para>
        /// </summary>
        public static bool AdvanceToNextPhase()
        {
            if (Phase == DayPhase.Night)
            {
                if (!AdvanceDay()) return false;
                return SetPhase(DayPhase.Daytime);
            }

            return SetPhase(DayPhase.Night);
        }

        /// <summary>
        /// Advances the clock by one day. Returns false only if the counter cannot move.
        ///
        /// <para>Leaves the phase exactly where it is, on purpose. The demand simulation steps
        /// whole days and reads nothing but <see cref="Day"/>; a day step that also flipped the
        /// phase would be a second clock inside the first. The gate pins this, because it is
        /// the property that keeps the 180-day sweep's table identical to the one the demand
        /// finding was read off.</para>
        /// </summary>
        public static bool AdvanceDay() => AdvanceDays(1);

        /// <summary>
        /// Advances several days at once, all or nothing. Rejects a non-positive count, or one
        /// that would overflow the counter, rather than clamping it, so a caller's bad argument
        /// surfaces instead of being silently absorbed. Mirrors the market's verbs, which refuse
        /// rather than saturate, and writes nothing when refused.
        /// </summary>
        public static bool AdvanceDays(int count)
        {
            if (count <= 0) return false;
            int day = Day;
            if (count > int.MaxValue - day) return false;
            Store.SetInt(DayKey, day + count);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Returns the clock to the first morning of day one. For a fresh simulation run or a
        /// test. The phase goes back with the date rather than being left where it was: a
        /// reset that returned the date and kept the hour would be half a reset, and the one
        /// place that would show up is a sweep whose first day started at dusk.
        /// </summary>
        public static void Reset()
        {
            Store.SetInt(DayKey, FirstDay);
            Store.SetInt(PhaseKey, (int)FirstPhase);
            Store.Save();
        }
    }
}
