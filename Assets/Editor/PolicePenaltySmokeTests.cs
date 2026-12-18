#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers what a stop costs: the fine, the licence and the wreck.
    ///
    /// <para><b>The two picks are held apart, which is the item's own sentence.</b> "Running
    /// and getting caught costs more than pulling over" is checked as three separate
    /// escalations rather than as one bigger number: for every stake in the paper a catch is
    /// fined at least what a pull-over is, a pull-over never touches the licence, and a
    /// pull-over never bends the car. A suite that only compared the two fines would pass on a
    /// build where pulling over also cost you your licence.</para>
    ///
    /// <para><b>A pull-over can never leave a debt, and that is swept rather than sampled.</b>
    /// Every stake in the paper against every balance from empty upward, because the case that
    /// matters is the one nobody would think to try: a broke player stopped over a car. Debt
    /// from a pull-over would leak a suspension out of the pick that is not supposed to carry
    /// one, since the licence is held while anything is owed.</para>
    ///
    /// <para><b>What suspension blocks is asserted from both ends, and that is the section that
    /// matters most.</b> The sanctioned card refuses a banned player at every event, on every
    /// daytime hour, for the whole length of the ban - and the day-work board, the tablet's
    /// sell-back and the yard do not, because a ban that closed those would be a save nobody
    /// gets out of. The two halves are one claim: a suspension must have teeth and must not be
    /// a softlock.</para>
    ///
    /// <para><b>The way out is walked, not asserted.</b> A caught, broke, banned player is put
    /// on the day-work board and the days are played until the fines are paid and the licence
    /// comes back, inside a bounded number of days. That is the only honest way to show the
    /// fine ceiling does what it was built for; a figure compared against another figure would
    /// pass on a build where the board could not actually reach it.</para>
    ///
    /// <para><b>The ban is a date rather than a counter.</b> Nights are not ticked anywhere, so
    /// the gate steps the clock and reads, and checks that a save left alone for a month comes
    /// back legal without those nights having been played.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: there is nothing to
    /// snapshot and nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PolicePenaltySmokeTests
    {
        /// <summary>A balance big enough to cover any fine this item can write.</summary>
        private const int DeepPockets = 1000000;

        /// <summary>
        /// The most days of relief work the way out of a ban is allowed to take. Not a figure
        /// the build holds: a bound this suite imposes on it, so a fine ceiling that drifted
        /// upward fails here rather than becoming a save nobody finishes.
        /// </summary>
        private const int WorstCaseDaysBack = 40;

        [MenuItem("Drip Kings/MVP/Run Police Penalty Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    PriceShape(ref assertions);
                    FinesAreCapped(ref assertions);
                    PullingOverNeverOwes(ref assertions);
                    GettingAwayCostsNothing(ref assertions);
                    BeingCaughtCostsThreeThings(ref assertions);
                    TheBanIsADateNotACounter(ref assertions);
                    BansDoNotStack(ref assertions);
                    DebtHoldsTheLicence(ref assertions);
                    WhatSuspensionBlocks(ref assertions);
                    WhatSuspensionLeavesOpen(ref assertions);
                    ABanCannotEatAPaidEntry(ref assertions);
                    PayingOff(ref assertions);
                    TheWreckIsDamageNotARebuild(ref assertions);
                    TheWayOutIsWalked(ref assertions);
                    CorruptSaves(ref assertions);
                    KeysAndClearing(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_PENALTY_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_PENALTY_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the shape

        private static void PriceShape(ref int count)
        {
            ResetWorld();

            Assert(PolicePenalty.CaughtFinePermille > PolicePenalty.StoppedFinePermille,
                "a catch is fined a heavier share of the stake than a pull-over", ref count);
            Assert(PolicePenalty.CaughtFineDaysCap > PolicePenalty.StoppedFineDaysCap,
                "and is allowed to reach further up the board", ref count);
            Assert(PolicePenalty.StoppedFineDaysCap > 0 && PolicePenalty.StoppedFinePermille > 0,
                "a pull-over is still a fine rather than a warning", ref count);
            Assert(PolicePenalty.SuspensionNights > 0,
                "a ban lasts nights rather than nothing", ref count);
            Assert(PolicePenalty.WreckDamage > CarRepair.WorstImpactDamage,
                "the worse wreck is worse than the worst thing a course can do", ref count);

            Assert(DayWork.FullBoardPay > 0,
                "the board pays, which is what every fine ceiling is measured in", ref count);
            Assert(PolicePenalty.FineCeilingFor(StreetPolice.Outcome.PulledOver) ==
                   DayWork.FullBoardPay * PolicePenalty.StoppedFineDaysCap,
                "a roadside fine tops out at a day of the board, derived rather than typed",
                ref count);
            Assert(PolicePenalty.FineCeilingFor(StreetPolice.Outcome.Caught) ==
                   DayWork.FullBoardPay * PolicePenalty.CaughtFineDaysCap,
                "and a catch at a week of it", ref count);
            Assert(PolicePenalty.FineCeilingFor(StreetPolice.Outcome.GotAway) == 0 &&
                   PolicePenalty.FineCeilingFor(StreetPolice.Outcome.None) == 0,
                "there is nothing to fine a player they did not catch", ref count);

            Assert(PolicePenalty.CanLeaveDebt(StreetPolice.Outcome.Caught),
                "a catch can leave credits owed", ref count);
            Assert(!PolicePenalty.CanLeaveDebt(StreetPolice.Outcome.PulledOver) &&
                   !PolicePenalty.CanLeaveDebt(StreetPolice.Outcome.GotAway) &&
                   !PolicePenalty.CanLeaveDebt(StreetPolice.Outcome.None),
                "and nothing else can - which is what keeps a ban out of a pull-over",
                ref count);

            Assert(!PolicePenalty.Suspended && !PolicePenalty.InDebt &&
                   !PolicePenalty.EverSuspended,
                "a fresh save carries a clean licence", ref count);
        }

        // ------------------------------------------------------------------ the ceiling

        /// <summary>
        /// Every stake the paper can produce, priced both ways. The stakes are the catalogue's
        /// own values rather than figures typed here, so re-pricing a car re-checks the shape
        /// instead of leaving this suite asserting something that stopped being true.
        /// </summary>
        private static void FinesAreCapped(ref int count)
        {
            ResetWorld();

            int stopCeiling = PolicePenalty.FineCeilingFor(StreetPolice.Outcome.PulledOver);
            int caughtCeiling = PolicePenalty.FineCeilingFor(StreetPolice.Outcome.Caught);
            bool caughtEverDearer = false;

            foreach (int stake in Stakes())
            {
                int stopped = PolicePenalty.FineOf(StreetPolice.Outcome.PulledOver, stake);
                int caught = PolicePenalty.FineOf(StreetPolice.Outcome.Caught, stake);

                Assert(stopped >= 1 && caught >= 1,
                    "a stop over " + stake + " CR is never free", ref count);
                Assert(stopped <= stopCeiling && caught <= caughtCeiling,
                    "and never reaches past the days of work it is capped at", ref count);
                Assert(caught >= stopped,
                    "being caught over " + stake + " CR is never the cheaper outcome",
                    ref count);
                if (caught > stopped) caughtEverDearer = true;

                Assert(PolicePenalty.FineOf(StreetPolice.Outcome.GotAway, stake) == 0 &&
                       PolicePenalty.FineOf(StreetPolice.Outcome.None, stake) == 0,
                    "and getting away over it costs nothing", ref count);
            }

            Assert(caughtEverDearer,
                "somewhere in the paper's prices a catch actually costs more - the escalation " +
                "is real and not two ceilings sitting on top of each other", ref count);

            Assert(PolicePenalty.FineOf(StreetPolice.Outcome.Caught, 0) == 0 &&
                   PolicePenalty.FineOf(StreetPolice.Outcome.Caught, -5000) == 0,
                "a stake of nothing is fined nothing", ref count);
            Assert(PolicePenalty.FineOf(StreetPolice.Outcome.Caught, int.MaxValue) ==
                   caughtCeiling,
                "and an absurd one is still only a week of the board", ref count);
        }

        // -------------------------------------------------------------- the two picks

        /// <summary>
        /// A roadside fine takes what is on you and never a credit more, for every stake in the
        /// paper against a pocket from empty upward. The sweep is the point: debt out of a
        /// pull-over would hold the licence, which is the one thing this pick must never do.
        /// </summary>
        private static void PullingOverNeverOwes(ref int count)
        {
            foreach (int stake in Stakes())
            {
                int fine = PolicePenalty.FineOf(StreetPolice.Outcome.PulledOver, stake);
                int[] pockets = { 0, 1, fine / 2, fine - 1, fine, fine + 1, DeepPockets };

                foreach (int pocket in pockets)
                {
                    if (pocket < 0) continue;

                    ResetWorld();
                    StandNightOn(40, ref count);
                    Known(StreetPolice.NotorietyNightsCap);
                    Pockets(pocket);
                    Assert(StreetPolice.NoteStake(stake), "a stake of " + stake, ref count);

                    // The cheapest car in the paper draws nobody on its stake alone - that is
                    // the police item's own rule and the gate below it proves it. The subject
                    // here is the price rather than the turning up, so the heat is written to
                    // the ceiling to bring them out over any stake there is.
                    StreetPolice.SetHeat(StreetPolice.HeatCeiling);
                    Assert(StreetPolice.ShowsUpTonight, "the lights are on", ref count);

                    Assert(StreetPolice.PullOver() == StreetPolice.Outcome.PulledOver,
                        "the player takes the stop", ref count);

                    int expected = Math.Min(fine, pocket);
                    Assert(ClassifiedsMarket.Credits == pocket - expected,
                        "fined what was on them and no more", ref count);
                    Assert(PolicePenalty.ChargedTonight == expected,
                        "and the night's record says so", ref count);
                    Assert(!PolicePenalty.InDebt,
                        "a pull-over leaves nothing owed, whatever the pocket held", ref count);
                    Assert(!PolicePenalty.Suspended && !PolicePenalty.EverSuspended,
                        "and never touches the licence", ref count);
                    Assert(PolicePenalty.WreckedTonight == 0,
                        "and never bends the car", ref count);
                }
            }
        }

        /// <summary>Getting away costs nothing. The price of running is the heat, not a fine.</summary>
        private static void GettingAwayCostsNothing(ref int count)
        {
            ResetWorld();
            StandNightOn(41, ref count);
            Known(StreetPolice.NotorietyNightsCap);
            Pockets(DeepPockets);
            Assert(CarOwnership.TryBuy(DearestListing()), "own a car to bend", ref count);
            string carId = CarOwnership.IdAt(0);
            int credits = ClassifiedsMarket.Credits;
            int condition = CarOwnership.ConditionOf(carId);

            StreetPolice.NoteStake(StreetWager.DearestPaperCarValue);
            Assert(StreetPolice.Heat == 0 && StreetPolice.ShowsUpTonight,
                "a cold car with the lights on it", ref count);
            Assert(StreetPolice.Run() == StreetPolice.Outcome.GotAway,
                "and it gets away", ref count);

            Assert(ClassifiedsMarket.Credits == credits,
                "nothing is charged to a player they did not catch", ref count);
            Assert(!PolicePenalty.Suspended && !PolicePenalty.InDebt,
                "no licence is taken either", ref count);
            Assert(CarOwnership.ConditionOf(carId) == condition,
                "and the car is as it was", ref count);
            Assert(PolicePenalty.ChargedTonight == 0 && PolicePenalty.WreckedTonight == 0,
                "the night's record carries the nothing, so the notice can say it", ref count);
            Assert(StreetPolice.Heat > 0,
                "what running cost is the heat, which the police item already owned", ref count);
        }

        /// <summary>
        /// A catch is three things at once, asserted as three. A build that charged the heavier
        /// fine and forgot the licence would pass a suite that only read the balance.
        /// </summary>
        private static void BeingCaughtCostsThreeThings(ref int count)
        {
            ResetWorld();
            StandNightOn(42, ref count);
            Known(StreetPolice.NotorietyNightsCap);
            Pockets(DeepPockets);
            Assert(CarOwnership.TryBuy(DearestListing()), "own a car to bend", ref count);
            string carId = CarOwnership.IdAt(0);

            int credits = ClassifiedsMarket.Credits;
            int condition = CarOwnership.ConditionOf(carId);
            int owned = CarOwnership.Count;
            int repairs = CarOwnership.RepairsOf(carId);

            int stake = StreetWager.DearestPaperCarValue;
            StreetPolice.NoteStake(stake);
            StreetPolice.SetHeat(StreetPolice.CaughtAtHeat);
            Assert(StreetPolice.ShowsUpTonight, "the lights are on", ref count);
            Assert(StreetPolice.Run() == StreetPolice.Outcome.Caught,
                "and at the top of the band they have you", ref count);

            int fine = PolicePenalty.FineOf(StreetPolice.Outcome.Caught, stake);
            Assert(fine > PolicePenalty.FineOf(StreetPolice.Outcome.PulledOver, stake),
                "over a whole car, a catch is dearer than a pull-over", ref count);
            Assert(ClassifiedsMarket.Credits == credits - fine,
                "one: the heavier fine came out of the balance", ref count);
            Assert(PolicePenalty.FinesPaid == fine,
                "and is on the fines record", ref count);

            Assert(PolicePenalty.Suspended && PolicePenalty.TimesSuspended == 1,
                "two: the licence is gone", ref count);
            Assert(PolicePenalty.SuspensionNightsLeft == PolicePenalty.SuspensionNights,
                "for the stated number of nights, from tonight", ref count);

            Assert(CarOwnership.ConditionOf(carId) == condition - PolicePenalty.WreckDamage,
                "three: the car came off badly", ref count);
            Assert(PolicePenalty.WreckedTonight == PolicePenalty.WreckDamage,
                "and the night's record carries how badly", ref count);

            Assert(CarOwnership.Count == owned && CarOwnership.Owns(carId),
                "but the car is still theirs - a catch is not a seizure", ref count);
            Assert(CarOwnership.RepairsOf(carId) == repairs,
                "and nobody rebuilt anything, so the rebuild record is untouched", ref count);
            Assert(!PolicePenalty.InDebt,
                "a player who could pay owes nothing afterwards", ref count);
        }

        // ---------------------------------------------------------------- the licence

        /// <summary>
        /// The ban is a date read against the clock rather than a counter something has to
        /// step. So the nights come off on their own, a save left alone for a month comes back
        /// legal without those nights being played, and no verb can forget to count one down.
        /// </summary>
        private static void TheBanIsADateNotACounter(ref int count)
        {
            ResetWorld();
            StandNightOn(50, ref count);
            Catch(ref count);

            int banned = SimulationClock.Day;
            Assert(PolicePenalty.SuspendedUntilDay == banned + PolicePenalty.SuspensionNights,
                "the licence comes back on a stated date", ref count);

            for (int night = 1; night <= PolicePenalty.SuspensionNights; night++)
            {
                Assert(SimulationClock.AdvanceDay(), "another night", ref count);
                bool served = night >= PolicePenalty.SuspensionNights;
                Assert(PolicePenalty.Suspended != served,
                    "night " + night + " of the ban reads the way the date says", ref count);
                Assert(PolicePenalty.SuspensionNightsLeft ==
                       Math.Max(0, PolicePenalty.SuspensionNights - night),
                    "and the nights left come off one at a time without being ticked",
                    ref count);
            }

            Assert(!PolicePenalty.Suspended,
                "the licence is back once the nights are served", ref count);
            Assert(PolicePenalty.EverSuspended,
                "and the save still remembers it was taken", ref count);

            // A month skipped in one step, which is the thing a counter could not do.
            ResetWorld();
            StandNightOn(51, ref count);
            Catch(ref count);
            Assert(PolicePenalty.Suspended, "banned", ref count);
            Assert(SimulationClock.AdvanceDays(30), "a month passes untouched", ref count);
            Assert(!PolicePenalty.Suspended,
                "and the licence is good again without those nights being played", ref count);
        }

        /// <summary>
        /// Two bad nights in a row extend the ban from tonight rather than stacking into a save
        /// nobody waits out. The escalation this item carries is the fine and the wreck; a
        /// compounding ban would be a third nobody asked for.
        /// </summary>
        private static void BansDoNotStack(ref int count)
        {
            ResetWorld();
            StandNightOn(52, ref count);
            Catch(ref count);
            int first = PolicePenalty.SuspendedUntilDay;

            Assert(SimulationClock.AdvanceDay(), "the next night", ref count);
            Assert(SimulationClock.SetPhase(DayPhase.Night), "after dark", ref count);
            Catch(ref count);

            Assert(PolicePenalty.SuspendedUntilDay ==
                   SimulationClock.Day + PolicePenalty.SuspensionNights,
                "a second ban runs from tonight", ref count);
            Assert(PolicePenalty.SuspendedUntilDay == first + 1,
                "which is one night longer than the first, not two bans end to end", ref count);
            Assert(PolicePenalty.TimesSuspended == 2,
                "both are on the record even though they did not stack", ref count);
        }

        /// <summary>
        /// A player who cannot pay owes the rest, and the licence is held until they do - past
        /// the nights, which is what gives a fine teeth against a player with nothing to take.
        /// </summary>
        private static void DebtHoldsTheLicence(ref int count)
        {
            ResetWorld();
            StandNightOn(53, ref count);
            Pockets(0);
            int stake = StreetWager.DearestPaperCarValue;
            int fine = PolicePenalty.FineOf(StreetPolice.Outcome.Caught, stake);
            Assert(fine > 0, "there is a fine to be short of", ref count);

            CatchOver(stake, ref count);

            Assert(ClassifiedsMarket.Credits == 0,
                "an empty pocket is emptied no further", ref count);
            Assert(PolicePenalty.Owed == fine,
                "and the whole fine is owed", ref count);
            Assert(PolicePenalty.FinesPaid == 0,
                "with nothing yet paid", ref count);

            Assert(SimulationClock.AdvanceDays(PolicePenalty.SuspensionNights + 20),
                "well past the nights", ref count);
            Assert(PolicePenalty.SuspensionNightsLeft == 0,
                "the nights are long served", ref count);
            Assert(PolicePenalty.Suspended,
                "but the licence is still held, because the fine is not paid", ref count);
            Assert(PolicePenalty.WhyNoLicence() != null,
                "and the build says why", ref count);

            Pockets(fine);
            Assert(PolicePenalty.CanClearDebt, "the money is there now", ref count);
            Assert(PolicePenalty.PayOff() == fine, "and it is handed over", ref count);
            Assert(!PolicePenalty.InDebt && !PolicePenalty.Suspended,
                "which is what hands the licence back", ref count);
            Assert(ClassifiedsMarket.Credits == 0 && PolicePenalty.FinesPaid == fine,
                "paid to the credit, and recorded", ref count);
        }

        // ------------------------------------------------------- what a ban actually does

        /// <summary>
        /// The teeth. Every event on the sanctioned card refuses a banned player, on every
        /// daytime hour of the ban, and refuses without taking the entry fee. The card is the
        /// best legal income in the build, which is the whole reason it is the lane a ban
        /// closes.
        /// </summary>
        private static void WhatSuspensionBlocks(ref int count)
        {
            ResetWorld();
            StandNightOn(60, ref count);
            Catch(ref count);

            Assert(CircuitRacing.Count > 0, "there is a card to be shut out of", ref count);
            Assert(CircuitRacing.FullCardPurse > DayWork.FullBoardPay,
                "and it pays better than the board, which is why a ban is felt at all",
                ref count);

            string licence = PolicePenalty.WhyNoLicence();
            Assert(licence != null, "the licence is no good", ref count);

            for (int night = 0; night < PolicePenalty.SuspensionNights; night++)
            {
                Assert(SimulationClock.AdvanceDay(), "into the next day", ref count);
                Assert(SimulationClock.SetPhase(DayPhase.Daytime), "and the daylight",
                    ref count);
                if (!PolicePenalty.Suspended) break;

                Pockets(DeepPockets);
                int credits = ClassifiedsMarket.Credits;

                for (int i = 0; i < CircuitRacing.Count; i++)
                {
                    Assert(!CircuitRacing.CanEnter(i),
                        "no event on the card takes a banned player", ref count);
                    Assert(CircuitRacing.WhyUnavailable(i) == PolicePenalty.WhyNoLicence(),
                        "and the card gives the licence as the reason, in one wording",
                        ref count);
                    Assert(CircuitRacing.StatusLabel(i) == "NO LICENCE",
                        "with a badge that says so", ref count);
                    Assert(!CircuitRacing.TryEnter(i),
                        "the entry verb refuses as well, not only the card", ref count);
                }

                Assert(ClassifiedsMarket.Credits == credits,
                    "and no refused entry took a fee on the way out", ref count);
                Assert(!CircuitRacing.HasOpenEntry,
                    "nor left the player on a grid", ref count);
            }

            Assert(SimulationClock.SetPhase(DayPhase.Daytime), "the morning after", ref count);
            Assert(!PolicePenalty.Suspended, "the ban is served", ref count);
            Assert(CircuitRacing.AvailableCount > 0,
                "and the card is open again - a ban ends rather than ending the save",
                ref count);
        }

        /// <summary>
        /// The other half of the same claim, and the half a suite would forget. A ban closes
        /// the sanctioned card and nothing else: the day-work board still pays, the tablet
        /// still buys a car back, and the yard is still there after dark. A build that banned a
        /// player from all three would pass every assertion in the section above and be
        /// unplayable.
        /// </summary>
        private static void WhatSuspensionLeavesOpen(ref int count)
        {
            ResetWorld();
            StandNightOn(61, ref count);
            Pockets(DeepPockets);
            Assert(CarOwnership.TryBuy(DearestListing()), "own a car", ref count);
            string carId = CarOwnership.IdAt(0);
            Catch(ref count);
            Assert(PolicePenalty.Suspended, "banned", ref count);

            // The board, in the daylight, with an empty pocket so relief work is offered.
            Assert(SimulationClock.AdvanceDay(), "the next day", ref count);
            Assert(SimulationClock.SetPhase(DayPhase.Daytime), "in the daylight", ref count);
            Pockets(0);
            Assert(PolicePenalty.Suspended, "still banned", ref count);
            Assert(DayWork.AvailableCount > 0,
                "the board is still offering work to a banned player", ref count);

            int taken = 0;
            for (int i = 0; i < DayWork.Count; i++)
                if (DayWork.CanTake(i) && DayWork.Take(i)) taken++;
            Assert(taken > 0 && ClassifiedsMarket.Credits > 0,
                "and the work still pays - which is the way out of the fine", ref count);

            // The tablet, which keeps no hours, so the escape hatch never shuts.
            Assert(DayNightCycle.OpenNow(DayNightCycle.Activity.Tablet),
                "the tablet is open to a banned player", ref count);
            int before = ClassifiedsMarket.Credits;
            Assert(CarOwnership.TrySell(carId),
                "and a car can still be sold back out of it", ref count);
            Assert(ClassifiedsMarket.Credits > before,
                "for credits that reach the balance", ref count);

            // And the yard, after dark. A ban on street racing for street racing would remove
            // the tension rather than create it, and strand a player whose only asset is a stake.
            Assert(SimulationClock.SetPhase(DayPhase.Night), "after dark again", ref count);
            Assert(PolicePenalty.Suspended, "and still banned", ref count);
            Assert(StreetHangout.OpenNow && DayNightCycle.OpenNow(StreetPolice.Lane),
                "the yard is open to a banned player", ref count);
            Assert(StreetHangout.Visit(), "who can go out there tonight", ref count);
        }

        /// <summary>
        /// A ban laid down after an entry was paid for does not eat the fee. The card answers a
        /// paid grid before it reads the licence, which is why that branch comes first.
        /// </summary>
        private static void ABanCannotEatAPaidEntry(ref int count)
        {
            ResetWorld();
            StandDaytimeOn(62, ref count);
            Pockets(DeepPockets);

            int entered = -1;
            for (int i = 0; i < CircuitRacing.Count && entered < 0; i++)
                if (CircuitRacing.CanEnter(i) && CircuitRacing.TryEnter(i)) entered = i;
            Assert(entered >= 0, "an entry is paid for in the daylight", ref count);
            Assert(CircuitRacing.OpenEntryIndex == entered, "and the grid is held", ref count);

            Assert(SimulationClock.SetPhase(DayPhase.Night), "then night falls", ref count);
            Catch(ref count);
            Assert(PolicePenalty.Suspended, "and the licence goes", ref count);

            Assert(SimulationClock.SetPhase(DayPhase.Daytime), "back to the daylight",
                ref count);
            Assert(CircuitRacing.OpenEntryIndex == entered,
                "the entry paid for today is still good", ref count);
            Assert(CircuitRacing.WhyUnavailable(entered) != PolicePenalty.WhyNoLicence(),
                "and the card offers the way back to the grid rather than the ban", ref count);

            for (int i = 0; i < CircuitRacing.Count; i++)
                if (i != entered)
                    Assert(CircuitRacing.WhyUnavailable(i) == PolicePenalty.WhyNoLicence(),
                        "while every other event reads the ban", ref count);
        }

        // ---------------------------------------------------------------- paying it off

        /// <summary>
        /// The debt verb. Part payments are real, nothing is ever overpaid, and a refusal
        /// writes nothing - the market's habit, because a caller clearing a debt that is not
        /// there has a bug and quietly taking the credits would hide it.
        /// </summary>
        private static void PayingOff(ref int count)
        {
            ResetWorld();
            StandNightOn(63, ref count);
            Pockets(0);
            int stake = StreetWager.DearestPaperCarValue;
            int fine = PolicePenalty.FineOf(StreetPolice.Outcome.Caught, stake);
            CatchOver(stake, ref count);
            Assert(PolicePenalty.Owed == fine, "the whole fine is owed", ref count);

            Assert(PolicePenalty.PayOff(0) == 0 && PolicePenalty.PayOff(-500) == 0,
                "nothing and less than nothing pay nothing", ref count);
            Assert(PolicePenalty.Owed == fine, "and change nothing", ref count);
            Assert(PolicePenalty.PayOff() == 0,
                "an empty pocket cannot pay either", ref count);
            Assert(!PolicePenalty.CanClearDebt, "and knows it cannot", ref count);

            // A part payment, with more in the pocket than the instalment.
            Pockets(fine);
            int instalment = Math.Max(1, fine / 3);
            Assert(PolicePenalty.PayOff(instalment) == instalment,
                "a part payment is taken", ref count);
            Assert(PolicePenalty.Owed == fine - instalment,
                "and comes off what is owed", ref count);
            Assert(ClassifiedsMarket.Credits == fine - instalment,
                "and off the balance, once", ref count);
            Assert(PolicePenalty.Suspended,
                "a part-paid fine still holds the licence", ref count);

            // More than is owed takes only what is owed.
            Assert(PolicePenalty.PayOff(int.MaxValue) == fine - instalment,
                "the rest clears, and not a credit more", ref count);
            Assert(!PolicePenalty.InDebt && PolicePenalty.FinesPaid == fine,
                "the fine is paid in full across two payments", ref count);
            Assert(ClassifiedsMarket.Credits == 0,
                "out of the balance and nowhere else", ref count);
            Assert(PolicePenalty.PayOff() == 0,
                "and there is nothing left to pay", ref count);
        }

        // -------------------------------------------------------------------- the wreck

        /// <summary>
        /// The wreck writes condition down and nothing else. It arrives at the shop as a bill
        /// rather than as a second currency, and it leaves the rebuild record alone because
        /// nobody rebuilt anything - a wreck that aged the history would price the next repair
        /// twice over.
        /// </summary>
        private static void TheWreckIsDamageNotARebuild(ref int count)
        {
            ResetWorld();
            StandNightOn(64, ref count);
            Pockets(DeepPockets);
            Assert(CarOwnership.TryBuy(DearestListing()), "own a car", ref count);
            string carId = CarOwnership.IdAt(0);

            int history = CarOwnership.HistoryOf(carId);
            int repairs = CarOwnership.RepairsOf(carId);
            int billBefore = CarRepair.TotalBill(carId);

            // Read rather than assumed: a car off the paper arrives in the condition the
            // listing sold it in, not mint, which is CARS' business and not this item's.
            int condition = CarOwnership.ConditionOf(carId);
            Assert(condition > PolicePenalty.WreckDamage,
                "and it starts in a state there is room to bend", ref count);

            Catch(ref count);

            Assert(CarOwnership.ConditionOf(carId) == condition - PolicePenalty.WreckDamage,
                "the car is bent by exactly the stated damage", ref count);
            Assert(CarOwnership.RepairsOf(carId) == repairs &&
                   CarOwnership.HistoryOf(carId) == history,
                "and its rebuild record and history are untouched", ref count);
            Assert(CarRepair.NeedsRepair(carId) && CarRepair.WorthMending(carId),
                "a shop will take the job on", ref count);
            Assert(CarRepair.TotalBill(carId) > billBefore,
                "for a bill bigger than before the stop - which is how the wreck is felt",
                ref count);

            // Bent twice over, and still a car rather than a write-off.
            Assert(SimulationClock.AdvanceDay(), "the next night", ref count);
            Assert(SimulationClock.SetPhase(DayPhase.Night), "after dark", ref count);
            int bent = CarOwnership.ConditionOf(carId);
            Catch(ref count);
            Assert(CarOwnership.ConditionOf(carId) == Math.Max(0, bent - PolicePenalty.WreckDamage),
                "a second catch bends it further, flooring at nothing", ref count);
            Assert(CarOwnership.Owns(carId) && CarRepair.IsRepairable(carId),
                "and it is still a car a shop will look at", ref count);

            // The loaner takes it too, because it is a car a player drives and crashes.
            ResetWorld();
            StandNightOn(65, ref count);
            Pockets(DeepPockets);
            Assert(CarOwnership.DrivingStarterCar, "nothing is owned yet", ref count);
            Catch(ref count);
            Assert(CarRepair.ConditionOf(CarOwnership.StarterCar) <
                   CarValuation.MintCondition,
                "the loaner comes off badly as well", ref count);
        }

        /// <summary>
        /// The way out, walked rather than asserted. A caught, broke, banned player is put on
        /// the board and the days are played until the fines are paid and the licence is back.
        /// This is the only honest check on the fine ceiling: a figure compared with another
        /// figure would pass on a build where the board could not actually reach it.
        /// </summary>
        private static void TheWayOutIsWalked(ref int count)
        {
            ResetWorld();
            StandNightOn(66, ref count);
            Pockets(0);
            int stake = StreetWager.DearestPaperCarValue;
            CatchOver(stake, ref count);

            Assert(PolicePenalty.InDebt && PolicePenalty.Suspended,
                "broke, banned, and owing the lot - the worst state this item can leave",
                ref count);
            Assert(!CarOwnership.OwnsAnyCar,
                "with nothing to sell, so the board is the only way back", ref count);

            int days = 0;
            while (PolicePenalty.Suspended && days < WorstCaseDaysBack)
            {
                Assert(SimulationClock.AdvanceDay(), "another day", ref count);
                Assert(SimulationClock.SetPhase(DayPhase.Daytime), "in the daylight",
                    ref count);
                days++;

                for (int i = 0; i < DayWork.Count; i++)
                    if (DayWork.CanTake(i)) DayWork.Take(i);

                PolicePenalty.PayOff();
            }

            Assert(!PolicePenalty.Suspended,
                "the licence comes back inside " + WorstCaseDaysBack + " days of relief work",
                ref count);
            Assert(!PolicePenalty.InDebt, "with the fines paid off", ref count);
            Assert(days > 1,
                "and it took more than a day, so the punishment was felt", ref count);

            // What is being checked is that the ban no longer closes the card, not that the
            // player happens to be holding an entry fee the morning it lifts, so the pocket is
            // filled before the card is read.
            Pockets(DeepPockets);
            Assert(CircuitRacing.AvailableCount > 0,
                "and the sanctioned card is open to them again", ref count);
        }

        // ------------------------------------------------------------------- bad saves

        /// <summary>
        /// A hand-edited or corrupt save reads as a clean licence rather than as a ban nobody
        /// can end, which is the clock's habit of recovering forward.
        /// </summary>
        private static void CorruptSaves(ref int count)
        {
            ResetWorld();
            StandNightOn(70, ref count);
            ISimulationStore store = SimulationStore.Current;

            store.SetInt(PolicePenalty.OwedKey, -9999);
            Assert(PolicePenalty.Owed == 0 && !PolicePenalty.InDebt,
                "a negative debt reads as nothing owed", ref count);
            Assert(!PolicePenalty.Suspended,
                "and holds no licence", ref count);

            store.SetInt(PolicePenalty.SuspendedUntilKey, -500);
            Assert(PolicePenalty.SuspendedUntilDay == 0 &&
                   PolicePenalty.SuspensionNightsLeft == 0,
                "a negative ban date reads as served", ref count);
            Assert(!PolicePenalty.Suspended && PolicePenalty.WhyNoLicence() == null,
                "so the licence is good", ref count);

            store.SetInt(PolicePenalty.SuspendedUntilKey, SimulationClock.Day - 1);
            Assert(!PolicePenalty.Suspended,
                "a ban date behind the clock is a ban already served", ref count);

            store.SetInt(PolicePenalty.PaidKey, -40);
            store.SetInt(PolicePenalty.SuspensionsKey, -40);
            Assert(PolicePenalty.FinesPaid == 0 && PolicePenalty.TimesSuspended == 0,
                "and negative counters read as nothing having happened", ref count);

            store.SetInt(PolicePenalty.ChargeKey, -40);
            store.SetInt(PolicePenalty.WreckKey, -40);
            store.SetInt(PolicePenalty.ChargeNightKey, SimulationClock.Day);
            Assert(PolicePenalty.ChargedTonight == 0 && PolicePenalty.WreckedTonight == 0,
                "a negative charge reads as nothing charged", ref count);

            store.SetInt(PolicePenalty.ChargeKey, 500);
            store.SetInt(PolicePenalty.ChargeNightKey, SimulationClock.Day + 400);
            Assert(PolicePenalty.ChargedTonight == 0 && PolicePenalty.ChargeLine() == "",
                "and a charge stamped on another night is not tonight's", ref count);
        }

        // ------------------------------------------------------------- keys and clearing

        private static void KeysAndClearing(ref int count)
        {
            ResetWorld();
            StandNightOn(71, ref count);
            Pockets(DeepPockets);

            string[] keys = PolicePenalty.Keys();
            Assert(keys.Length > 0, "the penalty names its own keys", ref count);
            for (int i = 0; i < keys.Length; i++)
            {
                Assert(!string.IsNullOrEmpty(keys[i]) &&
                       keys[i].StartsWith(PolicePenalty.Prefix, StringComparison.Ordinal),
                    "every key it writes is under its own prefix", ref count);
                for (int j = i + 1; j < keys.Length; j++)
                    Assert(keys[i] != keys[j], "and is listed once", ref count);
            }

            // Nothing of the law's own record is in here, and nothing of this is in the law's:
            // two classes, two prefixes, so clearing one cannot silently clear the other.
            string[] policeKeys = StreetPolice.Keys();
            for (int i = 0; i < keys.Length; i++)
                for (int j = 0; j < policeKeys.Length; j++)
                    Assert(keys[i] != policeKeys[j],
                        "the penalty and the law share no key", ref count);

            Catch(ref count);
            Assert(PolicePenalty.EverSuspended && PolicePenalty.FinesPaid > 0,
                "there is a record to clear", ref count);

            PolicePenalty.ClearRecord();
            Assert(!PolicePenalty.Suspended && !PolicePenalty.InDebt &&
                   !PolicePenalty.EverSuspended && PolicePenalty.FinesPaid == 0 &&
                   PolicePenalty.TimesSuspended == 0 && PolicePenalty.ChargedTonight == 0,
                "and clearing it leaves a clean licence", ref count);
            Assert(StreetPolice.Encounters > 0,
                "without touching the law's own record of the stop", ref count);
        }

        // --------------------------------------------------------------------- wording

        /// <summary>
        /// What the screens say. A ban carries its figures, unlike the heat tell: how many
        /// nights and how many credits are facts a player is entitled to read exactly, where
        /// the heat is a gamble that stops being one the moment it is printed.
        /// </summary>
        private static void Wording(ref int count)
        {
            ResetWorld();
            StandNightOn(72, ref count);
            Pockets(DeepPockets);

            Assert(PolicePenalty.LicenceLine().Length > 0 &&
                   PolicePenalty.WhyNoLicence() == null,
                "a clean licence says so and gives no reason to the contrary", ref count);
            Assert(PolicePenalty.ChargeLine() == "",
                "and a night with no stop in it says nothing at all", ref count);

            // The notice before the pick, which has to name both prices while there is still a
            // pick to make - a stop the player has already answered shows nothing.
            Known(StreetPolice.NotorietyNightsCap);
            int stake = StreetWager.DearestPaperCarValue;
            Assert(StreetPolice.NoteStake(stake) && StreetPolice.ShowsUpTonight,
                "the lights are on", ref count);
            string notice = StreetPolice.Notice();
            Assert(notice.Length > 0 &&
                   notice.Contains(PolicePenalty.SuspensionNights.ToString()),
                "and the notice says what running costs before it is risked", ref count);

            CatchOver(stake, ref count);

            string charge = PolicePenalty.ChargeLine();
            Assert(charge.Length > 0 && HasDigit(charge),
                "the night's bill carries its figures", ref count);
            Assert(charge.Contains(PolicePenalty.ChargedTonight.ToString()),
                "including what was actually taken", ref count);
            Assert(charge.Contains(PolicePenalty.SuspensionNights.ToString()),
                "and how long the licence is gone for", ref count);

            string why = PolicePenalty.WhyNoLicence();
            Assert(why != null && HasDigit(why),
                "the reason the card gives carries the nights left", ref count);
            Assert(PolicePenalty.LicenceLine() == why,
                "and the licence line is the same answer, worded once", ref count);

            Assert(StreetPolice.OutcomeLine(StreetPolice.Outcome.Caught).Contains(charge),
                "the yard's own outcome line carries the bill rather than wording it again",
                ref count);

            // Paid off and served, the line turns over to the record rather than to silence.
            Assert(SimulationClock.AdvanceDays(PolicePenalty.SuspensionNights),
                "the nights are served", ref count);
            PolicePenalty.PayOff();
            Assert(!PolicePenalty.Suspended, "and the fine is paid", ref count);
            Assert(PolicePenalty.WhyNoLicence() == null &&
                   PolicePenalty.LicenceLine().Length > 0 &&
                   HasDigit(PolicePenalty.LicenceLine()),
                "so the licence line reports what it cost instead of why it was gone",
                ref count);
        }

        // ------------------------------------------------------------------- the harness

        /// <summary>
        /// Puts the licence, the law, the yard, the stakes, the fleet and the clock back to a
        /// save nothing has happened in. Everything a stop touches, because a section that
        /// opens on the state another one left is the failure the repair suite found the hard
        /// way.
        /// </summary>
        private static void ResetWorld()
        {
            PolicePenalty.ClearRecord();
            StreetPolice.ClearRecord();
            StreetWager.ClearRecord();
            PinkSlip.ClearRecord();
            StreetHangout.ClearRecord();
            CircuitRacing.ClearRecord();
            DayWork.ClearRecord();
            CarOwnership.Forget();
            CarValuation.ResetCondition();
            CarValuation.ResetRepairHistory();
            SimulationClock.Reset();
            Pockets(0);
        }

        /// <summary>
        /// Gets the player caught tonight, over the dearest car in the paper, with whatever is
        /// in the pocket. Through the real verbs rather than by writing the record, so a stop
        /// that stopped being priced fails here as well as in the sections that read the
        /// prices.
        /// </summary>
        private static void Catch(ref int count)
        {
            Pockets(DeepPockets);
            CatchOver(StreetWager.DearestPaperCarValue, ref count);
        }

        /// <summary>Gets the player caught tonight over a named stake, pocket untouched.</summary>
        private static void CatchOver(int stake, ref int count)
        {
            Known(StreetPolice.NotorietyNightsCap);
            Assert(StreetPolice.NoteStake(stake), "a stake of " + stake + " CR", ref count);
            StreetPolice.SetHeat(StreetPolice.CaughtAtHeat);
            Assert(StreetPolice.ShowsUpTonight, "the lights are on", ref count);
            Assert(StreetPolice.Run() == StreetPolice.Outcome.Caught,
                "and at the top of the band they have you", ref count);
        }

        /// <summary>Every stake the paper can produce, which is what a fine is priced off.</summary>
        private static int[] Stakes()
        {
            var stakes = new int[CarCatalog.Count];
            for (int i = 0; i < CarCatalog.Count; i++) stakes[i] = CarCatalog.Value(i);
            return stakes;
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
        /// store rather than walked to: the subject here is the price of a stop, and visiting
        /// a hundred nights would be the hangout suite's job done a second time.
        /// </summary>
        private static void Known(int nights) =>
            SimulationStore.Current.SetInt(StreetHangout.NightsAttendedKey, Math.Max(0, nights));

        private static void StandOn(int day, ref int count)
        {
            SimulationClock.Reset();
            if (day > SimulationClock.FirstDay)
                Assert(SimulationClock.AdvanceDays(day - SimulationClock.FirstDay),
                    "step the clock to day " + day, ref count);
            Assert(SimulationClock.Day == Math.Max(SimulationClock.FirstDay, day),
                "the clock stands on day " + day, ref count);
        }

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
                "stand the clock in the daylight on " + day, ref count);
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
