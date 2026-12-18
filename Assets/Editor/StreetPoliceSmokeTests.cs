#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the law at the yard: whether tonight's stake draws them, and the two ways out.
    ///
    /// Seven themes, in the order they matter.
    ///
    /// <para><b>"Not every race" is proved from both ends.</b> The item's own words, and the
    /// easiest thing in the world to get wrong in one direction or the other: police on every
    /// stake are a tax and police on none are decoration. So the gate holds the smallest cash
    /// handshake in the yard to drawing nobody even for the most notorious player there is,
    /// and the biggest to drawing them; and a whole car on the line is held to being most of
    /// the way there on its own. Those are properties of the paper's prices rather than of
    /// figures typed in the suite, so re-pricing a car re-checks the shape instead of making
    /// this a lie.</para>
    ///
    /// <para><b>A beginner is left alone, and that is swept rather than sampled.</b> The scope
    /// doc asks that early races do not draw police. Every night inside the grace is checked
    /// against every stake from nothing up to twice the dearest car in the paper, because the
    /// one case that matters is the one a run would not think to try: a new player who somehow
    /// has something big on the line.</para>
    ///
    /// <para><b>The three bands are the whole of the gamble, and they are walked.</b> Below
    /// <see cref="StreetPolice.AlwaysEscapesUnder"/> no night in the calendar catches a runner,
    /// at <see cref="StreetPolice.CaughtAtHeat"/> every night does, and in between both happen
    /// across a year. A dice roll would make the first two untestable and this item
    /// unlearnable; a flat threshold would make the third empty and running an inequality to
    /// satisfy rather than a decision.</para>
    ///
    /// <para><b>The record is the night's, not the handshake's.</b> A stake struck and then
    /// walked away from still draws them, because a player who calls the race off as the lights
    /// come on has called off the race. That one assertion is the reason
    /// <see cref="StreetPolice.NoteStake"/> exists at all rather than the police reading the
    /// standing stake.</para>
    ///
    /// <para><b>Every stop is charged, and nothing else about it has changed.</b> A season of
    /// stops now costs credits - the fines item made this suite's old "nothing is charged"
    /// false on purpose - and the credits gone agree to the credit with what
    /// <see cref="PolicePenalty.FinesPaid"/> recorded, which is how the gate knows no stop went
    /// round the price. What a stop still never does is take a car or write a rebuild on one.
    /// The prices, the ban and the wreck belong to the PENALTY suite.</para>
    ///
    /// <para><b>The tell never carries a digit.</b> A player who can read the exact bar off the
    /// screen has an inequality rather than a choice, so the gate fails on a figure appearing
    /// in <see cref="StreetPolice.HeatTell"/> - exactly as it does on the haggle's two tells.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: there is nothing to
    /// snapshot and nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class StreetPoliceSmokeTests
    {
        /// <summary>How many nights the band sweep and the no-credits sweep walk.</summary>
        private const int SeasonNights = 400;

        /// <summary>A balance big enough to cover anything anybody in the yard asks.</summary>
        private const int DeepPockets = 100000;

        [MenuItem("Drip Kings/MVP/Run Street Police Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    RuleShape(ref assertions);
                    AttentionArithmetic(ref assertions);
                    TheGraceHolds(ref assertions);
                    Hours(ref assertions);
                    NotEveryRace(ref assertions);
                    TheStakeRecord(ref assertions);
                    WalkingAwayDoesNotCallThemOff(ref assertions);
                    TheThreeBands(ref assertions);
                    PullingOverEndsTheNight(ref assertions);
                    RunningKeepsTheNight(ref assertions);
                    RunningEscalates(ref assertions);
                    HeatCools(ref assertions);
                    ThroughTheRealVerbs(ref assertions);
                    TheStopIsPriced(ref assertions);
                    CorruptSaves(ref assertions);
                    KeysAndClearing(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_POLICE_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_POLICE_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the shape

        private static void RuleShape(ref int count)
        {
            Assert(StreetPolice.GraceNights > 0,
                "a beginner gets nights nobody looks at", ref count);
            Assert(StreetPolice.NoticedAt > 0,
                "being noticed takes something rather than nothing", ref count);
            Assert(StreetPolice.NotorietyPerNight > 0 && StreetPolice.NotorietyNightsCap > 0,
                "being known out there counts, and stops counting", ref count);
            Assert(StreetPolice.HeatCeiling > 0 && StreetPolice.RunHeat > 0 &&
                   StreetPolice.StopCooling > 0 && StreetPolice.CoolingPerQuietNight > 0,
                "heat has a ceiling, a cost, a discount and a decay", ref count);

            Assert(StreetPolice.PatrolSwing > 0 && StreetPolice.PatrolSwing < StreetPolice.CaughtAtHeat,
                "a night moves the bar, and never past the bottom of it", ref count);
            Assert(StreetPolice.AlwaysEscapesUnder > 0 &&
                   StreetPolice.AlwaysEscapesUnder < StreetPolice.CaughtAtHeat,
                "the uncertain band is narrower than everything and wider than nothing",
                ref count);
            Assert(StreetPolice.CaughtHeat >= StreetPolice.CaughtAtHeat,
                "being caught leaves a car in the band where running never works again",
                ref count);
            Assert(StreetPolice.RunHeat * 2 >= StreetPolice.AlwaysEscapesUnder,
                "two clean runs are enough to reach the band where the night decides",
                ref count);
            Assert(StreetPolice.StopCooling >= StreetPolice.RunHeat ||
                   StreetPolice.StopCooling > 0,
                "pulling over is how a car cools down", ref count);

            // The notoriety cap cannot on its own be enough to be stopped, or a long save would
            // draw police for staking nothing in particular and the stake would stop mattering.
            Assert(StreetPolice.NotorietyOf(int.MaxValue) < StreetPolice.NoticedAt,
                "being known is never on its own enough to be stopped", ref count);
            Assert(StreetPolice.NotorietyOf(int.MaxValue) + StreetPolice.HeatCeiling >=
                   StreetPolice.NoticedAt,
                "but a known face the law already wants is", ref count);

            Assert(StreetPolice.Lane == StreetHangout.Lane,
                "police keep the yard's hours rather than a lane of their own", ref count);
        }

        // --------------------------------------------------------------- the arithmetic

        private static void AttentionArithmetic(ref int count)
        {
            ResetWorld();

            int dearest = StreetWager.DearestPaperCarValue;
            Assert(dearest > 0, "the paper is carrying a car to measure a stake against",
                ref count);

            Assert(StreetPolice.StakePressureOf(0) == 0 &&
                   StreetPolice.StakePressureOf(-500) == 0,
                "nothing on the line is no pressure at all", ref count);
            Assert(StreetPolice.StakePressureOf(dearest) == 1000,
                "the dearest car in the paper is a thousand of pressure, by definition",
                ref count);
            Assert(StreetPolice.StakePressureOf(dearest / 2) < 1000 &&
                   StreetPolice.StakePressureOf(dearest * 2) > 1000,
                "and pressure follows the stake in both directions", ref count);

            int last = -1;
            for (int stake = 0; stake <= dearest * 2; stake += dearest / 8 + 1)
            {
                int pressure = StreetPolice.StakePressureOf(stake);
                Assert(pressure >= last, "pressure never falls as the stake rises", ref count);
                last = pressure;
            }

            Assert(StreetPolice.NotorietyOf(0) == 0 && StreetPolice.NotorietyOf(-9) == 0,
                "a face nobody has seen is worth nothing to them", ref count);
            Assert(StreetPolice.NotorietyOf(StreetPolice.NotorietyNightsCap) ==
                   StreetPolice.NotorietyOf(StreetPolice.NotorietyNightsCap + 500),
                "and being known stops counting at the cap rather than growing forever",
                ref count);

            Assert(StreetPolice.Attention(0, 0, 0) == 0,
                "a cold unknown player with nothing on the line draws no attention", ref count);
            Assert(StreetPolice.Attention(dearest, 0, 0) ==
                   StreetPolice.StakePressureOf(dearest),
                "attention is the three terms and nothing else - the stake", ref count);
            Assert(StreetPolice.Attention(0, 5, 0) == StreetPolice.NotorietyOf(5),
                "- the face", ref count);
            Assert(StreetPolice.Attention(0, 0, 250) == 250, "- and the heat", ref count);
            Assert(StreetPolice.Attention(0, 0, StreetPolice.HeatCeiling * 9) ==
                   StreetPolice.HeatCeiling,
                "with heat clamped to its ceiling however it is handed in", ref count);
            Assert(StreetPolice.Attention(0, 0, -400) == 0,
                "and floored at nought, so a corrupt figure cannot buy a player cover",
                ref count);
        }

        // ------------------------------------------------------------------- the beginner

        /// <summary>
        /// The scope doc's kindness rule, swept rather than sampled. Every night inside the
        /// grace against every stake up to twice the dearest car in the paper, because the case
        /// that matters is the one nobody would think to try: a new player with something big
        /// on the line.
        /// </summary>
        private static void TheGraceHolds(ref int count)
        {
            int dearest = StreetWager.DearestPaperCarValue;
            int step = dearest / 4 + 1;

            for (int nights = 0; nights <= StreetPolice.GraceNights; nights++)
            {
                for (int stake = 0; stake <= dearest * 2; stake += step)
                {
                    ResetWorld();
                    StandNightOn(2 + nights, ref count);
                    Known(nights);
                    StreetPolice.NoteStake(stake);

                    Assert(StreetPolice.InGrace,
                        "night " + nights + " is inside the grace", ref count);
                    Assert(!StreetPolice.ShowsUpTonight,
                        "and nobody is stopped on it, whatever is staked", ref count);
                }
            }

            ResetWorld();
            StandNightOn(9, ref count);
            Known(StreetPolice.GraceNights + 1);
            Assert(!StreetPolice.InGrace,
                "the grace ends the night after the last one in it", ref count);
            StreetPolice.NoteStake(dearest * 2);
            Assert(StreetPolice.ShowsUpTonight,
                "and a stake that big is noticed the moment it does", ref count);
        }

        // ------------------------------------------------------------------- the hours

        private static void Hours(ref int count)
        {
            ResetWorld();
            StandDaytimeOn(12, ref count);
            Known(StreetPolice.NotorietyNightsCap);

            Assert(!StreetPolice.NoteStake(StreetWager.DearestPaperCarValue),
                "nothing is arranged out there in daylight, so nothing is recorded", ref count);
            Assert(StreetPolice.StakeTonight == 0,
                "and the night carries no stake", ref count);
            Assert(!StreetPolice.ShowsUpTonight,
                "so nobody is stopped at noon", ref count);
            Assert(StreetPolice.WhyNoStop() == DayNightCycle.WhyShut(StreetPolice.Lane),
                "and the reason is the clock's, worded by the clock", ref count);

            Assert(SimulationClock.SetPhase(DayPhase.Night), "night falls", ref count);
            Assert(StreetPolice.NoteStake(StreetWager.DearestPaperCarValue),
                "and the same stake is recorded after dark", ref count);
            Assert(StreetPolice.ShowsUpTonight,
                "and draws them", ref count);
        }

        // ------------------------------------------------------- some races, not all

        /// <summary>
        /// The item's own sentence, held from both ends and against the paper's own prices
        /// rather than against figures typed here.
        /// </summary>
        private static void NotEveryRace(ref int count)
        {
            ResetWorld();

            int lowestCash = int.MaxValue;
            int highestCash = 0;
            int lowestSlip = int.MaxValue;
            int highestSlip = 0;
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                int floor = StreetWager.FloorOf(i);
                int ceiling = StreetWager.CeilingOf(i);
                int bar = PinkSlip.RequiredValueOf(i);
                if (floor > 0 && floor < lowestCash) lowestCash = floor;
                if (ceiling > highestCash) highestCash = ceiling;
                if (bar > 0 && bar < lowestSlip) lowestSlip = bar;
                if (bar > highestSlip) highestSlip = bar;
            }

            Assert(lowestCash < int.MaxValue && highestCash > lowestCash,
                "the yard's cash bands span a range to be measured against", ref count);
            Assert(lowestSlip < int.MaxValue && highestSlip > lowestSlip,
                "and so do its slip bars", ref count);

            int known = StreetPolice.NotorietyNightsCap;
            int newcomer = StreetPolice.GraceNights + 1;

            Assert(StreetPolice.Attention(lowestCash, known, 0) < StreetPolice.NoticedAt,
                "the smallest handshake in the yard draws nobody, even for a known face",
                ref count);
            Assert(StreetPolice.Attention(highestCash, known, 0) >= StreetPolice.NoticedAt,
                "and the biggest one draws them - so cash is some races, not none", ref count);
            Assert(StreetPolice.Attention(highestCash, newcomer, 0) < StreetPolice.NoticedAt,
                "while the same handshake from a face nobody knows does not - so not all",
                ref count);

            Assert(StreetPolice.Attention(highestSlip, newcomer, 0) >= StreetPolice.NoticedAt,
                "a whole car on the line is most of the way there on its own", ref count);
            Assert(StreetPolice.Attention(lowestSlip, newcomer, 0) < StreetPolice.NoticedAt,
                "but the cheapest car in the yard is not, so slips are not all races either",
                ref count);

            // And the same two sentences read live rather than through the pure sum.
            ResetWorld();
            StandNightOn(20, ref count);
            Known(known);
            StreetPolice.NoteStake(lowestCash);
            Assert(!StreetPolice.ShowsUpTonight,
                "a small number on a known face is a quiet night", ref count);

            ResetWorld();
            StandNightOn(20, ref count);
            Known(known);
            StreetPolice.NoteStake(highestCash);
            Assert(StreetPolice.ShowsUpTonight,
                "and a big one is not", ref count);
        }

        // ------------------------------------------------------------- the night's record

        private static void TheStakeRecord(ref int count)
        {
            ResetWorld();
            StandNightOn(10, ref count);
            Known(StreetPolice.NotorietyNightsCap);

            Assert(!StreetPolice.NoteStake(0) && !StreetPolice.NoteStake(-250),
                "a stake of nothing is not a stake", ref count);
            Assert(StreetPolice.StakeTonight == 0,
                "and leaves the night carrying nothing", ref count);

            Assert(StreetPolice.NoteStake(100) && StreetPolice.StakeTonight == 100,
                "a stake is written down as it is struck", ref count);
            Assert(StreetPolice.NoteStake(50) && StreetPolice.StakeTonight == 100,
                "a smaller second stake does not replace it - the law looks at the biggest " +
                "thing on the line", ref count);
            Assert(StreetPolice.NoteStake(300) && StreetPolice.StakeTonight == 300,
                "and a bigger one does", ref count);

            Assert(SimulationClock.AdvanceDay(), "the night passes", ref count);
            Assert(StreetPolice.StakeTonight == 0,
                "and last night's stake does not carry into it", ref count);
            Assert(!StreetPolice.ShowsUpTonight,
                "so nobody is stopped for a race that was arranged yesterday", ref count);
        }

        /// <summary>
        /// The one assertion <see cref="StreetPolice.NoteStake"/> exists for. Reading the
        /// standing stake instead would let a player call off the race as the lights came on
        /// and have called off the police with it.
        /// </summary>
        private static void WalkingAwayDoesNotCallThemOff(ref int count)
        {
            ResetWorld();
            StandNightOn(14, ref count);
            Known(StreetPolice.NotorietyNightsCap);
            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);

            Assert(StreetPolice.ShowsUpTonight, "the lights are on", ref count);

            StreetWager.WalkAway();
            PinkSlip.WalkAway();

            Assert(!StreetWager.HasAgreement && !PinkSlip.HasStake,
                "and the race has been called off", ref count);
            Assert(StreetPolice.StakeTonight > 0 && StreetPolice.ShowsUpTonight,
                "but the police have not - the record is the night's, not the handshake's",
                ref count);
        }

        // ------------------------------------------------------------------ the three bands

        /// <summary>
        /// The whole of the gamble in running, walked across a season. Three properties, and
        /// the third is the one a flat threshold would leave empty.
        /// </summary>
        private static void TheThreeBands(ref int count)
        {
            int swingLow = int.MaxValue;
            int swingHigh = -1;
            for (int day = 1; day <= SeasonNights; day++)
            {
                int swing = StreetPolice.PatrolSwingOn(day);
                Assert(swing >= 0 && swing <= StreetPolice.PatrolSwing,
                    "night " + day + " moves the bar by something inside the swing", ref count);
                Assert(StreetPolice.PatrolSwingOn(day) == swing,
                    "and moves it by the same amount every time that date is read", ref count);
                if (swing < swingLow) swingLow = swing;
                if (swing > swingHigh) swingHigh = swing;
            }

            Assert(swingLow == 0,
                "there are nights in the calendar where the bar is at its highest", ref count);
            Assert(swingHigh == StreetPolice.PatrolSwing,
                "and nights where it is at its lowest", ref count);

            for (int heat = 0; heat <= StreetPolice.HeatCeiling; heat += 10)
            {
                bool caughtSomewhere = false;
                bool awaySomewhere = false;
                for (int day = 1; day <= SeasonNights; day++)
                {
                    if (StreetPolice.CaughtOn(day, heat)) caughtSomewhere = true;
                    else awaySomewhere = true;
                }

                if (heat < StreetPolice.AlwaysEscapesUnder)
                    Assert(!caughtSomewhere,
                        "a car carrying " + heat + " gets away on every night there is",
                        ref count);
                else if (heat >= StreetPolice.CaughtAtHeat)
                    Assert(!awaySomewhere,
                        "a car carrying " + heat + " is caught on every night there is",
                        ref count);
                else
                    Assert(caughtSomewhere && awaySomewhere,
                        "a car carrying " + heat + " depends on the night - which is where " +
                        "the gamble lives", ref count);
            }
        }

        // ------------------------------------------------------------------- the choice

        private static void PullingOverEndsTheNight(ref int count)
        {
            ResetWorld();
            StandNightOn(30, ref count);
            Known(StreetPolice.NotorietyNightsCap);
            StreetPolice.SetHeat(StreetPolice.CaughtAtHeat);
            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);

            Assert(StreetPolice.ShowsUpTonight, "they are on you", ref count);
            int before = StreetPolice.Heat;

            Assert(StreetPolice.PullOver() == StreetPolice.Outcome.PulledOver,
                "pulling over is taking the stop", ref count);
            Assert(StreetPolice.Heat == Math.Max(0, before - StreetPolice.StopCooling),
                "and the law cools off by exactly what taking one is worth", ref count);
            Assert(StreetPolice.TimesPulledOver == 1 && StreetPolice.TimesGotAway == 0 &&
                   StreetPolice.TimesCaught == 0 && StreetPolice.Encounters == 1,
                "and it is counted as a stop and nothing else", ref count);
            Assert(StreetPolice.OutcomeTonight == StreetPolice.Outcome.PulledOver &&
                   StreetPolice.ResolvedTonight,
                "tonight's stop is on the record", ref count);
            Assert(!StreetPolice.ShowsUpTonight,
                "and they do not stop the same car twice in one night", ref count);
            Assert(StreetPolice.WhyNoStop() != null,
                "and say why rather than going quiet", ref count);

            Assert(StreetPolice.PullOver() == StreetPolice.Outcome.None &&
                   StreetPolice.Run() == StreetPolice.Outcome.None,
                "neither answer does anything a second time", ref count);
            Assert(StreetPolice.Encounters == 1,
                "and neither is counted twice", ref count);

            Assert(SimulationClock.AdvanceDay(), "the night passes", ref count);
            Assert(!StreetPolice.ResolvedTonight,
                "and the record of it does not follow the player into the next one", ref count);
        }

        private static void RunningKeepsTheNight(ref int count)
        {
            ResetWorld();
            StandNightOn(31, ref count);
            Known(StreetPolice.NotorietyNightsCap);
            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
            int staked = StreetPolice.StakeTonight;

            Assert(StreetPolice.Heat == 0, "a cold car", ref count);
            Assert(StreetPolice.ShowsUpTonight, "with the lights on it", ref count);
            Assert(!StreetPolice.CaughtOn(SimulationClock.Day, 0),
                "and nothing in the calendar catches a cold car", ref count);

            Assert(StreetPolice.Run() == StreetPolice.Outcome.GotAway,
                "so running works", ref count);
            Assert(StreetPolice.Heat == StreetPolice.RunHeat,
                "and costs exactly what getting away is worth to them", ref count);
            Assert(StreetPolice.StakeTonight == staked,
                "the race still stands - running keeps the night", ref count);
            Assert(StreetPolice.TimesGotAway == 1 && StreetPolice.TimesPulledOver == 0 &&
                   StreetPolice.TimesCaught == 0,
                "and it is counted as a run and nothing else", ref count);
            Assert(!StreetPolice.ShowsUpTonight,
                "and they do not come back for the same car the same night", ref count);
        }

        /// <summary>
        /// The escalation the scope doc asks for, played out night after night rather than
        /// reasoned about: running works until it does not, and once it has not, it never does
        /// again until the car cools off.
        /// </summary>
        private static void RunningEscalates(ref int count)
        {
            ResetWorld();
            Known(StreetPolice.NotorietyNightsCap);
            StandNightOn(40, ref count);

            int caughtOn = 0;
            int runs = 0;
            for (int night = 0; night < 20 && caughtOn == 0; night++)
            {
                if (night > 0) Assert(SimulationClock.AdvanceDay(), "another night", ref count);
                StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
                Assert(StreetPolice.ShowsUpTonight,
                    "a whole car on the line draws them again", ref count);

                bool expected = StreetPolice.CaughtOn(SimulationClock.Day, StreetPolice.Heat);
                StreetPolice.Outcome outcome = StreetPolice.Run();
                runs++;

                Assert(outcome == (expected
                        ? StreetPolice.Outcome.Caught
                        : StreetPolice.Outcome.GotAway),
                    "the night and the heat decided it, and they decided it in the open",
                    ref count);
                if (outcome == StreetPolice.Outcome.Caught) caughtOn = night + 1;
            }

            Assert(caughtOn > 0,
                "running every night catches up with a player rather than paying forever",
                ref count);
            Assert(caughtOn > 1,
                "but not on the first night, because a cold car always gets away", ref count);
            Assert(StreetPolice.Heat == StreetPolice.CaughtHeat,
                "and being caught leaves the car as hot as the save records", ref count);
            Assert(StreetPolice.TimesGotAway + StreetPolice.TimesCaught == runs,
                "every run is counted, one way or the other", ref count);
            Assert(StreetPolice.TimesCaught == 1 && StreetPolice.TimesPulledOver == 0,
                "and a player who never pulls over is never recorded as having", ref count);

            Assert(SimulationClock.AdvanceDay(), "the next night", ref count);
            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
            Assert(StreetPolice.Run() == StreetPolice.Outcome.Caught,
                "and the night after being caught, running does not work either", ref count);
        }

        private static void HeatCools(ref int count)
        {
            ResetWorld();
            StandNightOn(50, ref count);

            StreetPolice.SetHeat(StreetPolice.HeatCeiling);
            Assert(StreetPolice.Heat == StreetPolice.HeatCeiling,
                "a car can be as hot as the ceiling", ref count);

            Assert(SimulationClock.AdvanceDay(), "a night passes", ref count);
            Assert(StreetPolice.Heat ==
                   StreetPolice.HeatCeiling - StreetPolice.CoolingPerQuietNight,
                "and takes exactly one night's cooling off it", ref count);

            Assert(SimulationClock.AdvanceDays(500), "and a long time passes", ref count);
            Assert(StreetPolice.Heat == 0,
                "a car the law has forgotten about is cold rather than slightly warm",
                ref count);
            Assert(!StreetPolice.CaughtOn(SimulationClock.Day, StreetPolice.Heat),
                "so lying low is a real move rather than a slower one", ref count);

            StreetPolice.SetHeat(-400);
            Assert(StreetPolice.Heat == 0, "heat floors at nothing", ref count);
            StreetPolice.SetHeat(StreetPolice.HeatCeiling * 5);
            Assert(StreetPolice.Heat == StreetPolice.HeatCeiling,
                "and caps at the ceiling the bands are measured against", ref count);
        }

        // --------------------------------------------------------------- through the verbs

        /// <summary>
        /// The same thing again, arranged the way a player arranges it: a number named at a man
        /// standing in the lot, and a car put up against his. Everything above drives
        /// <see cref="StreetPolice.NoteStake"/> directly, which would pass just as well if
        /// neither staking verb called it.
        /// </summary>
        private static void ThroughTheRealVerbs(ref int count)
        {
            ResetWorld();
            StandNightOn(20, ref count);
            Pockets(DeepPockets);
            Assert(StreetHangout.Visit(), "stand in the lot and meet whoever is out", ref count);
            Known(StreetPolice.NotorietyNightsCap);

            int pick = -1;
            int dearest = 0;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetWager.CanHaggle(i) && StreetWager.CeilingOf(i) > dearest)
                {
                    dearest = StreetWager.CeilingOf(i);
                    pick = i;
                }

            Assert(pick >= 0, "somebody out there will talk numbers", ref count);
            int number = (StreetWager.FloorOf(pick) + StreetWager.CeilingOf(pick)) / 2;
            Assert(StreetWager.Offer(pick, number) == StreetWager.Reply.Agreed,
                "and shakes on a number inside his band", ref count);

            Assert(StreetPolice.StakeTonight == number,
                "the law is told what was arranged, by the verb that arranged it", ref count);
            Assert(StreetPolice.ShowsUpTonight ==
                   (StreetPolice.Attention(number, StreetHangout.NightsAttended,
                        StreetPolice.Heat) >= StreetPolice.NoticedAt),
                "and whether they come is the same sum read live as read pure", ref count);

            StreetPolice.SetHeat(StreetPolice.HeatCeiling);
            Assert(StreetPolice.ShowsUpTonight,
                "a car they already want, with money on the line, brings them", ref count);
            Assert(StreetWager.HasAgreement, "the handshake still stands", ref count);
            Assert(StreetPolice.PullOver() == StreetPolice.Outcome.PulledOver,
                "and the player takes the stop", ref count);
            Assert(!StreetWager.HasAgreement,
                "which calls the race off - the first thing in this build that can take a " +
                "night off a player out there", ref count);

            // And the same with a car on the line rather than a number.
            ResetWorld();
            StandNightOn(21, ref count);
            Pockets(DeepPockets);
            Assert(CarOwnership.TryBuy(DearestListing()),
                "buy the dearest car in the paper", ref count);
            Assert(StreetHangout.Visit(), "and stand in the lot with it", ref count);
            Known(StreetPolice.NotorietyNightsCap);

            string carId = CarOwnership.IdAt(0);
            int slipAt = -1;
            for (int i = 0; i < StreetHangout.Count && slipAt < 0; i++)
                if (PinkSlip.CanOffer(i) && PinkSlip.ClearsBar(i, carId)) slipAt = i;

            Assert(slipAt >= 0, "somebody out there will race it for slips", ref count);
            Assert(PinkSlip.Offer(slipAt, carId) == PinkSlip.Reply.Agreed,
                "and the keys go on the bonnet", ref count);
            Assert(StreetPolice.StakeTonight == PinkSlip.StakeValueOf(carId),
                "the law is told what the car is worth, not what it cost", ref count);
            Assert(StreetPolice.ShowsUpTonight,
                "a whole car on the line brings them on its own", ref count);

            Assert(StreetPolice.PullOver() == StreetPolice.Outcome.PulledOver,
                "the player takes the stop", ref count);
            Assert(!PinkSlip.HasStake,
                "and the slip comes off the bonnet with the race", ref count);
            Assert(CarOwnership.Owns(carId),
                "the car is still the player's - a stop is not a seizure", ref count);
        }

        // ------------------------------------------------------------ the stop is priced

        /// <summary>
        /// A season of stops costs credits, and costs them through the market's one debit verb.
        /// This section used to assert the opposite, on purpose: the police item deliberately
        /// shipped without a price and said so, and the fines item is what made it false. What
        /// it holds now is the join rather than the prices - that no stop resolves without
        /// being charged, that the credits gone and the fines recorded agree to the credit, and
        /// that a stop still takes no car and writes no rebuild. The figures themselves,
        /// the ban and the wreck are PENALTY's.
        /// </summary>
        private static void TheStopIsPriced(ref int count)
        {
            ResetWorld();
            StandNightOn(60, ref count);
            Pockets(DeepPockets);
            Assert(CarOwnership.TryBuy(DearestListing()), "own something losable", ref count);
            Known(StreetPolice.NotorietyNightsCap);

            string carId = CarOwnership.IdAt(0);
            int credits = ClassifiedsMarket.Credits;
            int owned = CarOwnership.Count;
            int fleet = CarOwnership.FleetValue;
            int condition = CarOwnership.ConditionOf(carId);
            int repairs = CarOwnership.RepairsOf(carId);

            int stops = 0;
            for (int night = 0; night < 60; night++)
            {
                if (night > 0) Assert(SimulationClock.AdvanceDay(), "another night", ref count);
                StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
                if (!StreetPolice.ShowsUpTonight) continue;

                StreetPolice.Outcome outcome = (night % 2) == 0
                    ? StreetPolice.PullOver()
                    : StreetPolice.Run();
                Assert(outcome != StreetPolice.Outcome.None, "a stop happened", ref count);
                stops++;
            }

            Assert(stops > 0, "the season carried stops to be priced", ref count);
            Assert(StreetPolice.Encounters == stops,
                "every stop in the season is on the record", ref count);

            // What this suite still owns after the fines item: a stop costs credits and
            // nothing else, and every credit it costs went through the market's one debit
            // verb. The fines, the ban and the wreck are PENALTY's to prove in detail.
            Assert(ClassifiedsMarket.Credits < credits,
                "a season of stops costs credits now - the fines item landed", ref count);
            Assert(ClassifiedsMarket.Credits + PolicePenalty.FinesPaid == credits,
                "and every credit it cost is on the fines record, to the credit", ref count);
            Assert(CarOwnership.Count == owned && CarOwnership.Owns(carId),
                "no car was taken", ref count);
            Assert(CarOwnership.RepairsOf(carId) == repairs,
                "and nothing was written on the car's rebuild record - a wreck is damage, " +
                "not a repair", ref count);

            // The fleet is worth less only because the car is bent, never because a stop
            // reached past the condition into the valuation itself.
            if (CarOwnership.ConditionOf(carId) == condition)
                Assert(CarOwnership.FleetValue == fleet,
                    "an unbent car is worth what it was", ref count);
            else
                Assert(CarOwnership.ConditionOf(carId) < condition &&
                       CarOwnership.FleetValue < fleet,
                    "a bent one is worth less, and bent is the only reason it is", ref count);
        }

        // ------------------------------------------------------------------- bad saves

        private static void CorruptSaves(ref int count)
        {
            ResetWorld();
            StandNightOn(70, ref count);
            Known(StreetPolice.NotorietyNightsCap);
            ISimulationStore store = SimulationStore.Current;

            store.SetInt(StreetPolice.HeatKey, -9999);
            store.SetInt(StreetPolice.HeatNightKey, SimulationClock.Day);
            Assert(StreetPolice.Heat == 0,
                "a negative heat key reads as a car nobody wants", ref count);

            store.SetInt(StreetPolice.HeatKey, int.MaxValue);
            Assert(StreetPolice.Heat == StreetPolice.HeatCeiling,
                "and one past the ceiling reads as the ceiling rather than off the scale",
                ref count);

            store.SetInt(StreetPolice.HeatNightKey, SimulationClock.Day + 500);
            Assert(StreetPolice.Heat == StreetPolice.HeatCeiling,
                "heat written in the future does not cool backwards into something hotter",
                ref count);

            store.SetInt(StreetPolice.StakeNightKey, SimulationClock.Day);
            store.SetInt(StreetPolice.StakeValueKey, -4000);
            Assert(StreetPolice.StakeTonight == 0,
                "a negative stake is nothing on the line", ref count);

            store.SetInt(StreetPolice.StakeValueKey, 500);
            store.SetInt(StreetPolice.OutcomeNightKey, SimulationClock.Day);
            store.SetInt(StreetPolice.OutcomeKey, 77);
            Assert(StreetPolice.OutcomeTonight == StreetPolice.Outcome.None,
                "an outcome outside the enum is no outcome rather than a verdict", ref count);
            Assert(!StreetPolice.ResolvedTonight,
                "so a corrupt save cannot talk its way out of a stop", ref count);

            store.SetInt(StreetPolice.StopsKey, -12);
            store.SetInt(StreetPolice.RunsKey, -12);
            store.SetInt(StreetPolice.CaughtKey, -12);
            Assert(StreetPolice.TimesPulledOver == 0 && StreetPolice.TimesGotAway == 0 &&
                   StreetPolice.TimesCaught == 0 && StreetPolice.Encounters == 0,
                "and a hand-edited counter reads as nothing rather than as a negative",
                ref count);
        }

        private static void KeysAndClearing(ref int count)
        {
            ResetWorld();
            StandNightOn(80, ref count);
            Known(StreetPolice.NotorietyNightsCap);

            string[] keys = StreetPolice.Keys();
            Assert(keys.Length > 0, "a stop writes keys and says which", ref count);
            for (int i = 0; i < keys.Length; i++)
            {
                Assert(!string.IsNullOrEmpty(keys[i]) &&
                       keys[i].StartsWith(StreetPolice.Prefix, StringComparison.Ordinal),
                    "every key it writes is under its own prefix", ref count);
                for (int j = i + 1; j < keys.Length; j++)
                    Assert(keys[i] != keys[j], "and is named once", ref count);
            }

            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
            StreetPolice.Run();
            Assert(SimulationClock.AdvanceDay(), "a second night", ref count);
            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
            StreetPolice.PullOver();
            Assert(SimulationClock.AdvanceDay(), "a third night", ref count);
            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
            StreetPolice.SetHeat(StreetPolice.CaughtAtHeat);
            StreetPolice.Run();

            ISimulationStore store = SimulationStore.Current;
            int written = 0;
            for (int i = 0; i < keys.Length; i++)
                if (store.HasKey(keys[i])) written++;
            Assert(written == keys.Length,
                "three stops between them write every key on the list - so none of them is a " +
                "key a suite would leave behind in a real save", ref count);

            StreetPolice.ClearRecord();
            for (int i = 0; i < keys.Length; i++)
                Assert(!store.HasKey(keys[i]), "clearing takes them all back out", ref count);
            Assert(StreetPolice.Heat == 0 && StreetPolice.StakeTonight == 0 &&
                   StreetPolice.Encounters == 0 && !StreetPolice.ResolvedTonight,
                "and leaves a save the law has never heard of", ref count);
        }

        // ------------------------------------------------------------------- the wording

        private static void Wording(ref int count)
        {
            ResetWorld();
            StandNightOn(90, ref count);
            Known(StreetPolice.NotorietyNightsCap);

            int[] bands =
            {
                0,
                StreetPolice.AlwaysEscapesUnder / 2,
                (StreetPolice.AlwaysEscapesUnder + StreetPolice.CaughtAtHeat) / 2,
                StreetPolice.CaughtAtHeat
            };

            string previous = null;
            for (int i = 0; i < bands.Length; i++)
            {
                StreetPolice.SetHeat(bands[i]);
                string tell = StreetPolice.HeatTell();
                Assert(tell.Length > 0, "the law reads as something at every heat", ref count);
                Assert(!HasDigit(tell),
                    "and never as a figure - a player who can read the bar is not choosing, " +
                    "they are solving", ref count);
                Assert(tell != previous,
                    "and each band reads differently from the one below it", ref count);
                previous = tell;
            }

            StreetPolice.SetHeat(0);
            Assert(StreetPolice.Notice() == "" && StreetPolice.ArrivalNotice() == "" &&
                   StreetPolice.StatusLabel() == "",
                "a quiet night says nothing, because announcing that nothing happened is not " +
                "a notice", ref count);

            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
            Assert(StreetPolice.ShowsUpTonight, "the lights are on", ref count);
            Assert(StreetPolice.StatusLabel() == "BLUE LIGHTS",
                "and the badge says so", ref count);
            Assert(StreetPolice.Notice().Length > 0 && StreetPolice.ArrivalNotice().Length > 0,
                "and the page has something to say", ref count);
            Assert(StreetPolice.ArrivalNotice().Contains(StreetPolice.StakeTonight.ToString()),
                "including what is on the line, to the credit - a stop is a thing to weigh, " +
                "not a man to read", ref count);
            Assert(StreetPolice.OutcomeLine(StreetPolice.Outcome.None).Length > 0,
                "and an outcome of nothing still says why", ref count);

            Assert(StreetPolice.Run() == StreetPolice.Outcome.GotAway, "the player runs",
                ref count);
            Assert(StreetPolice.StatusLabel() == "GOT AWAY",
                "and the badge says what happened rather than going blank", ref count);
            Assert(StreetPolice.OutcomeLine(StreetPolice.Outcome.GotAway).Length > 0 &&
                   StreetPolice.OutcomeLine(StreetPolice.Outcome.PulledOver).Length > 0 &&
                   StreetPolice.OutcomeLine(StreetPolice.Outcome.Caught).Length > 0,
                "every answer has words of its own", ref count);
            Assert(StreetPolice.Notice() == "",
                "and a stop that is over stops talking", ref count);
        }

        // ------------------------------------------------------------------- the harness

        /// <summary>
        /// Puts the yard, the stakes, the law, the fleet and the clock back to a save nothing
        /// has happened in. Everything a night touches, because a section that opens on the
        /// state another one left is the failure the repair suite found the hard way.
        /// </summary>
        private static void ResetWorld()
        {
            StreetPolice.ClearRecord();
            PolicePenalty.ClearRecord();
            StreetWager.ClearRecord();
            PinkSlip.ClearRecord();
            StreetHangout.ClearRecord();
            CarOwnership.Forget();
            SimulationClock.Reset();
        }

        /// <summary>Which listing in the paper is the dearest. The yard's own scale.</summary>
        private static int DearestListing()
        {
            int best = 0;
            int bestValue = -1;
            for (int i = 0; i < CarCatalog.Count; i++)
                if (CarCatalog.Value(i) > bestValue)
                {
                    bestValue = CarCatalog.Value(i);
                    best = i;
                }
            return best;
        }

        /// <summary>
        /// How many nights this save has been out there. Written straight into the isolated
        /// store rather than walked to, because the subject here is the law rather than the
        /// yard, and visiting a hundred nights to reach the notoriety cap would be the hangout
        /// suite's job done a second time.
        /// </summary>
        private static void Known(int nights) =>
            SimulationStore.Current.SetInt(StreetHangout.NightsAttendedKey, Math.Max(0, nights));

        private static void StandNightOn(int day, ref int count)
        {
            StandOn(day, ref count);
            Assert(SimulationClock.SetPhase(DayPhase.Night),
                "stand the clock at night on " + day, ref count);
        }

        private static void StandDaytimeOn(int day, ref int count)
        {
            StandOn(day, ref count);
            Assert(SimulationClock.SetPhase(DayPhase.Daytime),
                "stand the clock at noon on " + day, ref count);
        }

        private static void StandOn(int day, ref int count)
        {
            SimulationClock.Reset();
            if (day > SimulationClock.FirstDay)
                Assert(SimulationClock.AdvanceDays(day - SimulationClock.FirstDay),
                    "step the clock to day " + day, ref count);
            Assert(SimulationClock.Day == Math.Max(SimulationClock.FirstDay, day),
                "the clock stands on day " + day, ref count);
        }

        /// <summary>Puts a balance in the pocket. Inside the isolated store, so it is nobody's save.</summary>
        private static void Pockets(int credits) =>
            SimulationStore.Current.SetInt(ClassifiedsMarket.CreditsKey, Math.Max(0, credits));

        private static bool HasDigit(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
                if (char.IsDigit(text[i])) return true;
            return false;
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
