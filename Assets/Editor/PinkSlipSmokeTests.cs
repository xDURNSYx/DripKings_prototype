#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers car against car: the bar, the two priced sides, the last-car rule and the way
    /// back in.
    ///
    /// <para><b>The last-car rule is tested rather than asserted in a comment.</b> The scope doc
    /// asks for one of two things - refuse the stake when it is the player's last car, or
    /// guarantee a way back in - and this build already has the second. So the guarantee is
    /// checked as the property it is: a save holding no car and no credits still has a car to
    /// drive and a day-work board that pays in the morning. That is the assertion the decision
    /// to allow a last-car stake rests on, and if either half of it ever stops being true this
    /// suite fails rather than the beta discovering it.</para>
    ///
    /// <para><b>The loaner's refusal is load-bearing, not decoration.</b> The starter car is
    /// worth more than the cheapest bar in the yard, so a player with no property could stake
    /// the very thing that catches them. The gate checks both at once: that its valuation would
    /// clear somebody, and that the offer is refused anyway.</para>
    ///
    /// <para><b>The bar is not decoration either.</b> Every car in the paper is offered to every
    /// racer in the yard, and the sweep insists the answers differ: the cheapest car is refused
    /// by somebody and the dearest is raced by everybody. A bar that everything clears is a
    /// screen pretending to be a rule.</para>
    ///
    /// <para><b>Both sides carry digits, and the haggle's tells still carry none.</b> That
    /// asymmetry is the whole difference between weighing a trade and reading an opponent, so it
    /// is checked from both directions in one place: a figure appearing on a wager tell and a
    /// figure going missing from a slip line are the same bug seen from either end.</para>
    ///
    /// <para><b>One stake a night, across both kinds</b> - a cash handshake refuses while a slip
    /// stands and a slip refuses while a handshake does - and <b>nothing changes hands</b>: a
    /// season of staking moves no credit, no car and nothing off the shop's shelf.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: there is nothing to
    /// snapshot and nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PinkSlipSmokeTests
    {
        /// <summary>A balance big enough to buy anything in the paper.</summary>
        private const int DeepPockets = 100000;

        /// <summary>How many nights the nothing-changes-hands sweep stakes through.</summary>
        private const int NightRun = 120;

        [MenuItem("Drip Kings/MVP/Run Pink Slip Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    ShapeOfTheBar(ref assertions);
                    TheBarComesFromHisCar(ref assertions);
                    TheBarIsNotDecoration(ref assertions);
                    OneEndedByDesign(ref assertions);
                    BothSidesArePriced(ref assertions);
                    TheLoanerIsNotYoursToLose(ref assertions);
                    TheLastCarMayBeStaked(ref assertions);
                    TheWayBackIn(ref assertions);
                    OneStakeANight(ref assertions);
                    AStakeIsGoodForItsNight(ref assertions);
                    AStakeDiesWithItsCar(ref assertions);
                    Hours(ref assertions);
                    NothingChangesHands(ref assertions);
                    CorruptSaves(ref assertions);
                    KeysAndClearing(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_SLIPS_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_SLIPS_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the world

        /// <summary>
        /// A clean save: no cars, no credits, no stake, nothing learned in the yard, and the
        /// clock back at its first day. Called at the head of each section rather than once at
        /// the top, so a section cannot pass on state a section above it happened to leave.
        /// </summary>
        private static void ResetWorld()
        {
            PinkSlip.ClearRecord();
            StreetWager.ClearRecord();
            StreetHangout.ClearRecord();
            CarOwnership.Forget();
            ClassifiedsMarket.ReleaseFittedParts();
            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            DayWork.ClearRecord();
            SimulationClock.Reset();
        }

        /// <summary>
        /// Puts the clock on the next night this racer is out and stands the player in the yard,
        /// so they have met him. A night rather than a day, because the yard keeps night hours.
        /// </summary>
        private static void NightWith(int racerIndex)
        {
            SimulationClock.SetPhase(DayPhase.Night);
            for (int guard = 0; guard < 400 &&
                 !StreetHangout.IsPresentOn(racerIndex, SimulationClock.Day); guard++)
                SimulationClock.AdvanceDay();
            StreetHangout.Visit();
        }

        /// <summary>Buys that listing outright and hands back the car's id.</summary>
        private static string GiveCar(int listingIndex)
        {
            ClassifiedsMarket.Receive(DeepPockets);
            if (!CarOwnership.TryBuy(listingIndex))
                throw new InvalidOperationException(
                    "the suite could not buy listing " + listingIndex);
            return CarCatalog.Get(listingIndex).Id;
        }

        /// <summary>Which listing is worth the most. The yard is priced against it.</summary>
        private static int DearestListingIndex()
        {
            int best = 0;
            for (int i = 1; i < CarCatalog.Count; i++)
                if (CarCatalog.Value(i) > CarCatalog.Value(best)) best = i;
            return best;
        }

        // ------------------------------------------------------------------- the bar

        private static void ShapeOfTheBar(ref int count)
        {
            ResetWorld();

            Assert(PinkSlip.MinAcceptPerMille > 0 &&
                   PinkSlip.MaxAcceptPerMille > PinkSlip.MinAcceptPerMille,
                "how much car he wants spans a range rather than one figure", ref count);
            Assert(PinkSlip.MinAcceptPerMille < CarValuation.Permille,
                "somebody out there will race a car worth less than his own", ref count);
            Assert(PinkSlip.MaxAcceptPerMille > CarValuation.Permille,
                "and somebody out there will not race an even trade", ref count);
            Assert(PinkSlip.Lane == StreetHangout.Lane,
                "a slip happens in the yard rather than in a venue of its own", ref count);
            Assert((int)PinkSlip.Reply.NoDeal == 0,
                "anything defaulted or unset reads as no deal rather than as a deal", ref count);

            Assert(PinkSlip.OpponentCarValue(-1) == 0 &&
                   PinkSlip.OpponentCarValue(StreetHangout.Count) == 0,
                "nobody outside the cast drives anything", ref count);
            Assert(PinkSlip.AcceptPerMilleOf(-1) == 0 && PinkSlip.RequiredValueOf(-1) == 0,
                "and nobody outside the cast wants anything", ref count);
            Assert(PinkSlip.HisSideLine(-1) == "" && PinkSlip.AskLine(-1) == "" &&
                   PinkSlip.TradeLine(-1, "beater-coupe") == "" && PinkSlip.Notice(-1) == "" &&
                   PinkSlip.StatusLabel(-1) == "",
                "and says nothing on a page that has nobody on it", ref count);
            Assert(PinkSlip.Offer(-1, "beater-coupe") == PinkSlip.Reply.NoDeal &&
                   PinkSlip.Offer(StreetHangout.Count, "beater-coupe") == PinkSlip.Reply.NoDeal,
                "a car offered to nobody is no deal", ref count);
            Assert(PinkSlip.WhyNoSlip(-1) != null,
                "and says why rather than refusing silently", ref count);

            Assert(!PinkSlip.HasStake && PinkSlip.StakedRacerIndex == -1 &&
                   PinkSlip.StakedCarId == "" && PinkSlip.StakedValue == 0,
                "a clean save has nothing on the line", ref count);
            Assert(PinkSlip.StakeValueOf("") == 0 && PinkSlip.StakeValueOf("no-such-car") == 0,
                "a car nobody owns is worth nothing on the line", ref count);
            Assert(!PinkSlip.CanStakeCar("") && !PinkSlip.CanStakeCar("no-such-car"),
                "and cannot be put up", ref count);
            Assert(PinkSlip.WarningLine("no-such-car") == "",
                "and is not warned about", ref count);
            Assert(PinkSlip.SuggestedCarIndex(0) < 0,
                "a page opened by a player who owns nothing selects nothing", ref count);
        }

        private static void TheBarComesFromHisCar(ref int count)
        {
            ResetWorld();

            Assert(StreetWager.DearestPaperCarValue > 0,
                "the paper carries a car to price the yard against", ref count);

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);

                Assert(PinkSlip.OpponentCarValue(i) == StreetWager.RideValue(i),
                    "his car is worth the same bet for as bet against: " + racer.Name,
                    ref count);
                Assert(PinkSlip.OpponentCarValue(i) > 0,
                    "everybody in the yard turned up in something: " + racer.Name, ref count);

                int accept = PinkSlip.AcceptPerMilleOf(i);
                Assert(accept >= PinkSlip.MinAcceptPerMille &&
                       accept <= PinkSlip.MaxAcceptPerMille,
                    "what he wants sits inside the range: " + racer.Name, ref count);

                int expected = PinkSlip.MinAcceptPerMille +
                               (PinkSlip.MaxAcceptPerMille - PinkSlip.MinAcceptPerMille) *
                               Mathf.Clamp(racer.Nerve, 0, 1000) / 1000;
                Assert(accept == expected,
                    "and is read off his nerve rather than typed beside him: " + racer.Name,
                    ref count);

                int bar = PinkSlip.RequiredValueOf(i);
                Assert(bar >= 1,
                    "his bar is a real number rather than an open door: " + racer.Name,
                    ref count);
                Assert(bar == Math.Max(1,
                           (int)((long)PinkSlip.OpponentCarValue(i) * accept / 1000L)),
                    "and is his own car scaled by what he thinks of himself: " + racer.Name,
                    ref count);
            }

            // Nerve orders the bars, which is what keeps one tell true of both stakes: a man who
            // wants paying like he cannot be beaten wants more car for the same reason.
            for (int i = 0; i < StreetHangout.Count; i++)
                for (int j = 0; j < StreetHangout.Count; j++)
                {
                    StreetHangout.Racer a = StreetHangout.At(i);
                    StreetHangout.Racer b = StreetHangout.At(j);
                    if (a.Nerve <= b.Nerve) continue;
                    Assert(PinkSlip.AcceptPerMilleOf(i) >= PinkSlip.AcceptPerMilleOf(j),
                        "more nerve never wants less car: " + a.Name + " over " + b.Name,
                        ref count);
                }
        }

        private static void TheBarIsNotDecoration(ref int count)
        {
            bool somethingCleared = false;
            bool somethingRefused = false;

            for (int listing = 0; listing < CarCatalog.Count; listing++)
            {
                ResetWorld();
                string car = GiveCar(listing);
                int worth = PinkSlip.StakeValueOf(car);
                Assert(worth > 0, "a bought car is worth something on the line", ref count);

                for (int i = 0; i < StreetHangout.Count; i++)
                {
                    bool clears = worth >= PinkSlip.RequiredValueOf(i);
                    Assert(PinkSlip.ClearsBar(i, car) == clears,
                        "clearing a bar is the one comparison, written once: " +
                        CarCatalog.Get(listing).Name + " at " + StreetHangout.At(i).Name,
                        ref count);

                    if (clears) somethingCleared = true;
                    else somethingRefused = true;
                }
            }

            Assert(somethingCleared,
                "some car in the paper is worth racing to somebody in the yard", ref count);
            Assert(somethingRefused,
                "and some car is not, or the bar is a screen pretending to be a rule",
                ref count);

            // The two ends of it, named: the cheapest car in the paper is turned away by
            // somebody out there, and the dearest is raced by all of them.
            ResetWorld();
            string cheap = GiveCar(CarCatalog.CheapestIndex);
            int refusals = 0;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (!PinkSlip.ClearsBar(i, cheap)) refusals++;
            Assert(refusals > 0,
                "the cheapest car in the paper does not open the whole yard", ref count);

            ResetWorld();
            string dear = GiveCar(DearestListingIndex());
            for (int i = 0; i < StreetHangout.Count; i++)
                Assert(PinkSlip.ClearsBar(i, dear),
                    "the dearest car in the paper is worth racing to " +
                    StreetHangout.At(i).Name, ref count);
        }

        // --------------------------------------------------------- one end, and two prices

        private static void OneEndedByDesign(ref int count)
        {
            int overByMiles = 0;

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                ResetWorld();
                string dear = GiveCar(DearestListingIndex());
                NightWith(i);

                int bar = PinkSlip.RequiredValueOf(i);
                int worth = PinkSlip.StakeValueOf(dear);
                Assert(worth >= bar,
                    "the dearest car in the paper clears " + StreetHangout.At(i).Name,
                    ref count);

                Assert(PinkSlip.Offer(i, dear) == PinkSlip.Reply.Agreed,
                    "too much car is never a refusal: " + StreetHangout.At(i).Name, ref count);
                Assert(PinkSlip.HasStake && PinkSlip.StakedRacerIndex == i,
                    "and the stake is written down: " + StreetHangout.At(i).Name, ref count);
                Assert(PinkSlip.StakedCarId == dear,
                    "against the car that was actually offered: " + StreetHangout.At(i).Name,
                    ref count);

                if (worth >= bar * 2) overByMiles++;
            }

            Assert(overByMiles > 0,
                "somebody out there takes a car worth twice what he asked for: that is the " +
                "end a cash wager closes and a slip has nothing to close it with", ref count);

            // The contrast, checked in the same place so the two cannot drift apart: a cash
            // wager refuses a number that is too high, because he would have to cover it. There
            // is nothing for him to cover in a slip - his side of it is the one car he came in.
            ResetWorld();
            NightWith(0);
            ClassifiedsMarket.Receive(DeepPockets);
            Assert(StreetWager.Offer(0, StreetWager.CeilingOf(0) + 1) ==
                   StreetWager.Reply.TooHigh,
                "a cash wager is still closed at the top", ref count);
        }

        private static void BothSidesArePriced(ref int count)
        {
            ResetWorld();
            string car = GiveCar(DearestListingIndex());

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);

                Assert(HasDigit(PinkSlip.HisSideLine(i)),
                    "his side of a slip is priced on the page: " + racer.Name, ref count);
                Assert(HasDigit(PinkSlip.AskLine(i)),
                    "and so is his bar: " + racer.Name, ref count);
                Assert(HasDigit(PinkSlip.TradeLine(i, car)),
                    "and so is the trade: " + racer.Name, ref count);
                Assert(PinkSlip.TradeLine(i, car)
                           .Contains(PinkSlip.OpponentCarValue(i).ToString()),
                    "with his own car's worth in it: " + racer.Name, ref count);
                Assert(PinkSlip.TradeLine(i, car)
                           .Contains(PinkSlip.StakeValueOf(car).ToString()),
                    "and the player's beside it: " + racer.Name, ref count);
                Assert(PinkSlip.AskLine(i).Contains(PinkSlip.RequiredValueOf(i).ToString()),
                    "and the bar is the figure printed rather than a rounded one: " +
                    racer.Name, ref count);

                // The other half of the same rule, checked here so the two cannot drift: the
                // haggle's tells carry no figure, because that band is the thing to be read.
                Assert(!HasDigit(StreetWager.RideTell(i)),
                    "a cash ride tell still carries no figure: " + racer.Name, ref count);
                Assert(!HasDigit(StreetWager.NerveTell(i)),
                    "and neither does a nerve tell: " + racer.Name, ref count);
            }
        }

        private static bool HasDigit(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
                if (char.IsDigit(text[i])) return true;
            return false;
        }

        /// <summary>Who in the yard will race for the least car. The cheapest way in.</summary>
        private static int LowestBarIndex()
        {
            int lowest = int.MaxValue;
            int at = -1;
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                int bar = PinkSlip.RequiredValueOf(i);
                if (bar < lowest)
                {
                    lowest = bar;
                    at = i;
                }
            }
            return at;
        }

        // ------------------------------------------------------- the last car, and the floor

        private static void TheLoanerIsNotYoursToLose(ref int count)
        {
            ResetWorld();

            Assert(CarOwnership.DrivingStarterCar,
                "a save that has bought nothing is in the starter car", ref count);
            Assert(PinkSlip.StakeValueOf(CarOwnership.StarterCar) == 0,
                "which is worth nothing on the line, because it is not property", ref count);
            Assert(!PinkSlip.CanStakeCar(CarOwnership.StarterCar),
                "and cannot be put up", ref count);

            // The refusal is load-bearing rather than decorative: the loaner is worth more than
            // the lowest bar in the yard, so without it a player with no property could stake
            // the one car that catches them when everything else is gone.
            int target = LowestBarIndex();
            Assert(target >= 0, "somebody in the yard has the lowest bar", ref count);
            Assert(CarValuation.PrototypeCarValue >= PinkSlip.RequiredValueOf(target),
                "the starter car would clear it, which is what makes refusing it matter",
                ref count);

            NightWith(target);
            Assert(PinkSlip.Offer(target, CarOwnership.StarterCar) == PinkSlip.Reply.NoDeal,
                "a player who owns nothing has nothing to put up", ref count);
            Assert(!PinkSlip.HasStake, "with nothing written down", ref count);
            Assert(PinkSlip.WhyNoSlip(target) != null,
                "and is told so rather than refused silently", ref count);

            // And an owner cannot stake it either, where the refusal is about the car rather
            // than about having none.
            GiveCar(CarCatalog.CheapestIndex);
            Assert(PinkSlip.Offer(target, CarOwnership.StarterCar) == PinkSlip.Reply.LoanerCar,
                "and somebody who owns a car as well still cannot put the loaner up", ref count);
            Assert(!PinkSlip.HasStake, "still with nothing written down", ref count);
            Assert(PinkSlip.ReplyLine(target, PinkSlip.Reply.LoanerCar, CarOwnership.StarterCar)
                       .Contains(CarOwnership.StarterCarName),
                "and it says which car it will not take", ref count);
        }

        private static void TheLastCarMayBeStaked(ref int count)
        {
            // The racer with the lowest bar, so one cheap car can clear it - which is the state
            // a real beta player is in: one car, and it is everything they own.
            int target = LowestBarIndex();

            ResetWorld();
            string only = GiveCar(CarCatalog.CheapestIndex);
            NightWith(target);

            Assert(CarOwnership.Count == 1, "the player owns exactly one car", ref count);
            Assert(PinkSlip.IsLastOwnedCar(only), "and the slip knows it", ref count);
            Assert(PinkSlip.ClearsBar(target, only),
                "and it clears the lowest bar in the yard", ref count);

            string warning = PinkSlip.WarningLine(only);
            Assert(warning.Length > 0, "a last car is warned about before it is staked",
                ref count);
            Assert(warning.Contains(CarOwnership.StarterCarName),
                "and the warning names what catches them", ref count);

            Assert(PinkSlip.Offer(target, only) == PinkSlip.Reply.Agreed,
                "staking the only car you own is allowed, because the way back in is " +
                "guaranteed rather than the stake refused", ref count);
            Assert(PinkSlip.StakedCarId == only && PinkSlip.StakedValue > 0,
                "and it is the car on the line", ref count);
            Assert(CarOwnership.Owns(only),
                "and it is still theirs, because nothing settles a slip yet", ref count);

            // A player with two cars is told the other way round: what they keep.
            ResetWorld();
            string first = GiveCar(CarCatalog.CheapestIndex);
            GiveCar(DearestListingIndex());
            Assert(CarOwnership.Count == 2, "a player can own two cars", ref count);
            Assert(!PinkSlip.IsLastOwnedCar(first), "so neither of them is the last one",
                ref count);
            Assert(PinkSlip.WarningLine(first).Length > 0 &&
                   !PinkSlip.WarningLine(first).Contains(CarOwnership.StarterCarName),
                "and the warning counts what is left rather than reaching for the loaner",
                ref count);
        }

        private static void TheWayBackIn(ref int count)
        {
            ResetWorld();

            // The state a player is in the morning after losing everything they own. The scope
            // doc offers two ways to settle this item - refuse the last-car stake, or guarantee
            // a way back in - and this build already had the second before this item existed.
            // It is what the decision above rests on, so it is checked rather than assumed.
            Assert(CarOwnership.Count == 0, "the player owns no car", ref count);
            Assert(ClassifiedsMarket.Credits == 0, "and holds no credits", ref count);

            Assert(CarOwnership.DrivingStarterCar, "there is still a car to drive", ref count);
            Assert(CarValuation.CurrentCarValue > 0,
                "and it is a real car rather than a placeholder worth nothing", ref count);
            Assert(!CarOwnership.CanSell(CarOwnership.StarterCar),
                "nobody can buy it off them", ref count);
            Assert(!PinkSlip.CanStakeCar(CarOwnership.StarterCar),
                "and nobody can win it off them", ref count);

            // And an income, which is the other half of a way back in: a car with no fuel money
            // is the same dead end reached slowly.
            SimulationClock.SetPhase(DayPhase.Daytime);
            Assert(DayWork.OpenNow, "the day-work board opens in the morning", ref count);

            int paid = 0;
            for (int i = 0; i < DayWork.Count; i++)
            {
                if (!DayWork.CanTake(i)) continue;
                int before = ClassifiedsMarket.Credits;
                if (!DayWork.Take(i)) continue;
                Assert(ClassifiedsMarket.Credits > before,
                    "and a round of it pays a player holding nothing", ref count);
                paid++;
            }

            Assert(paid > 0, "with at least one round open to them", ref count);
            Assert(ClassifiedsMarket.Credits > 0,
                "so a player who loses everything is poor rather than stuck", ref count);
        }

        // ------------------------------------------------------- one stake, and it expires

        private static void OneStakeANight(ref int count)
        {
            int target = LowestBarIndex();

            // A slip standing shuts the haggle: two stakes on one race would be two races, and
            // the race is the thing neither of them has.
            ResetWorld();
            string car = GiveCar(DearestListingIndex());
            NightWith(target);
            Assert(PinkSlip.Offer(target, car) == PinkSlip.Reply.Agreed, "a slip goes up",
                ref count);

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                if (!StreetHangout.IsHereTonight(i)) continue;
                Assert(!StreetWager.CanHaggle(i),
                    "and nobody out there will talk money over it: " +
                    StreetHangout.At(i).Name, ref count);
                Assert(StreetWager.WhyNoHaggle(i) != null,
                    "and says why: " + StreetHangout.At(i).Name, ref count);
                Assert(StreetWager.Offer(i, StreetWager.AskOf(i)) == StreetWager.Reply.NoDeal,
                    "and turns down a number inside his own band: " + StreetHangout.At(i).Name,
                    ref count);
            }

            Assert(!StreetWager.HasAgreement,
                "so no money was shaken on over a car already on the line", ref count);

            // And a handshake shuts the slips, from the other side.
            ResetWorld();
            car = GiveCar(DearestListingIndex());
            NightWith(target);
            Assert(StreetWager.Offer(target, StreetWager.AskOf(target)) ==
                   StreetWager.Reply.Agreed, "a number is shaken on", ref count);

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                if (!StreetHangout.IsHereTonight(i)) continue;
                Assert(!PinkSlip.CanOffer(i),
                    "and no car goes up over it: " + StreetHangout.At(i).Name, ref count);
                Assert(PinkSlip.Offer(i, car) == PinkSlip.Reply.NoDeal,
                    "whatever is put in front of him: " + StreetHangout.At(i).Name, ref count);
            }

            Assert(!PinkSlip.HasStake, "so nothing is on the line twice", ref count);

            // One slip at a time as well: a second man gets the reason, not a second stake.
            ResetWorld();
            car = GiveCar(DearestListingIndex());
            NightWith(target);
            PinkSlip.Offer(target, car);

            int other = -1;
            for (int i = 0; i < StreetHangout.Count && other < 0; i++)
                if (i != target && StreetHangout.IsHereTonight(i) && StreetHangout.HasMet(i))
                    other = i;

            Assert(other >= 0, "somebody else is in the yard the same night", ref count);
            Assert(PinkSlip.Offer(other, car) == PinkSlip.Reply.NoDeal,
                "and gets no second slip out of the same car", ref count);
            Assert(PinkSlip.StakedRacerIndex == target,
                "while the first one still stands", ref count);
        }

        private static void AStakeIsGoodForItsNight(ref int count)
        {
            int target = LowestBarIndex();
            ResetWorld();
            string car = GiveCar(DearestListingIndex());
            NightWith(target);

            Assert(PinkSlip.Offer(target, car) == PinkSlip.Reply.Agreed, "a slip goes up",
                ref count);
            Assert(PinkSlip.HasStake, "and stands tonight", ref count);

            SimulationClock.AdvanceDay();
            Assert(!PinkSlip.HasStake,
                "and is gone by the next night, the way a circuit entry expires with its day",
                ref count);
            Assert(PinkSlip.StakedCarId == "" && PinkSlip.StakedValue == 0,
                "with nothing left pointing at the car", ref count);
            Assert(CarOwnership.Owns(car), "which the player still owns", ref count);
        }

        private static void AStakeDiesWithItsCar(ref int count)
        {
            int target = LowestBarIndex();
            ResetWorld();
            string car = GiveCar(DearestListingIndex());
            NightWith(target);
            PinkSlip.Offer(target, car);
            Assert(PinkSlip.HasStake, "a slip stands", ref count);

            Assert(CarOwnership.TrySell(car),
                "and then the car on the line is sold out from under it", ref count);
            Assert(!PinkSlip.HasStake,
                "the stake goes with it rather than pointing at property that has gone",
                ref count);
            Assert(PinkSlip.StakedCarId == "", "with nothing named", ref count);

            // Cleared, not merely unreadable. A listing sells once while it is owned, so selling
            // a car puts it back in the paper and buying it again the same night produces a
            // second car under the first one's id - a car id is not unique over time. A stake
            // left to read as void would come back to life against a car he never looked at.
            ISimulationStore store = SimulationStore.Current;
            for (int i = 0; i < PinkSlip.Keys().Length; i++)
                Assert(!store.HasKey(PinkSlip.Keys()[i]),
                    "and the sale cleared the stake rather than leaving it to be read as void: " +
                    PinkSlip.Keys()[i], ref count);

            string second = GiveCar(DearestListingIndex());
            Assert(second == car,
                "the same listing is back in the paper under the same id", ref count);
            Assert(PinkSlip.Offer(target, second) == PinkSlip.Reply.Agreed,
                "and he will take a new slip rather than being held by one that is gone",
                ref count);
            Assert(PinkSlip.StakedCarId == second,
                "which names the car actually in front of him", ref count);
        }

        private static void Hours(ref int count)
        {
            int target = LowestBarIndex();
            ResetWorld();
            string car = GiveCar(DearestListingIndex());
            NightWith(target);
            Assert(PinkSlip.CanOffer(target), "the yard talks slips after dark", ref count);

            SimulationClock.SetPhase(DayPhase.Daytime);
            Assert(!PinkSlip.CanOffer(target), "and not in the afternoon", ref count);
            Assert(PinkSlip.WhyNoSlip(target) == DayNightCycle.WhyShut(PinkSlip.Lane),
                "and the hours are worded in one place rather than twice", ref count);
            Assert(PinkSlip.Offer(target, car) == PinkSlip.Reply.NoDeal,
                "a car offered at noon goes nowhere", ref count);
            Assert(!PinkSlip.HasStake, "and nothing is written down", ref count);

            // Somebody who is not out tonight is not somebody to stake against.
            SimulationClock.SetPhase(DayPhase.Night);
            int away = 0;
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                if (StreetHangout.IsHereTonight(i)) continue;
                Assert(!PinkSlip.CanOffer(i),
                    "a man who is not out tonight takes no slip: " + StreetHangout.At(i).Name,
                    ref count);
                Assert(PinkSlip.Offer(i, car) == PinkSlip.Reply.NoDeal,
                    "and says so rather than taking the car: " + StreetHangout.At(i).Name,
                    ref count);
                away++;
            }

            Assert(away > 0, "and the yard is not everybody every night", ref count);
            Assert(!PinkSlip.HasStake, "none of which staked anything", ref count);

            // And neither is somebody the player has never stood in a yard with.
            ResetWorld();
            GiveCar(DearestListingIndex());
            SimulationClock.SetPhase(DayPhase.Night);
            for (int i = 0; i < StreetHangout.Count; i++)
                Assert(!PinkSlip.CanOffer(i),
                    "nobody talks slips with a player who has never been out there: " +
                    StreetHangout.At(i).Name, ref count);
        }

        // ------------------------------------------------------- nothing changes hands

        private static void NothingChangesHands(ref int count)
        {
            ResetWorld();
            string car = GiveCar(DearestListingIndex());
            int credits = ClassifiedsMarket.Credits;
            int fleet = CarOwnership.FleetValue;
            int owned = CarOwnership.Count;
            int stock = TotalShopStock();

            SimulationClock.SetPhase(DayPhase.Night);
            int stakes = 0;
            for (int night = 0; night < NightRun; night++)
            {
                StreetHangout.Visit();
                for (int i = 0; i < StreetHangout.Count; i++)
                {
                    if (PinkSlip.Offer(i, car) == PinkSlip.Reply.Agreed) stakes++;
                    PinkSlip.Offer(i, CarOwnership.StarterCar);
                    PinkSlip.Offer(i, "no-such-car");
                }
                PinkSlip.WalkAway();
                SimulationClock.AdvanceDay();
            }

            Assert(stakes > 0, "a season of nights put cars on the line", ref count);
            Assert(ClassifiedsMarket.Credits == credits,
                "and moved no credits in either direction", ref count);
            Assert(CarOwnership.Count == owned, "and no car changed hands", ref count);
            Assert(CarOwnership.FleetValue == fleet,
                "and nothing was worth more or less for it", ref count);
            Assert(CarOwnership.Owns(car),
                "and the car that was staked is still the player's", ref count);
            Assert(TotalShopStock() == stock,
                "and nothing came off the shop's shelf", ref count);
        }

        private static int TotalShopStock()
        {
            int total = 0;
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                total += ClassifiedsMarket.ShopStock(i);
            return total;
        }

        // ------------------------------------------------------- saves, keys and wording

        private static void CorruptSaves(ref int count)
        {
            ResetWorld();
            string car = GiveCar(DearestListingIndex());
            ISimulationStore store = SimulationStore.Current;

            store.SetString(PinkSlip.StakedRacerKey, "nobody-out-here");
            store.SetString(PinkSlip.StakedCarKey, car);
            store.SetInt(PinkSlip.StakedDayKey, SimulationClock.Day);
            Assert(!PinkSlip.HasStake,
                "a stake naming nobody in the cast reads as no stake", ref count);

            store.SetString(PinkSlip.StakedRacerKey, StreetHangout.At(0).Id);
            store.SetString(PinkSlip.StakedCarKey, "no-such-car");
            Assert(!PinkSlip.HasStake,
                "and one naming a car nobody owns reads as no stake", ref count);

            store.SetString(PinkSlip.StakedCarKey, car);
            store.SetInt(PinkSlip.StakedDayKey, SimulationClock.Day - 1);
            Assert(!PinkSlip.HasStake, "and one struck on another night has expired", ref count);

            store.SetInt(PinkSlip.StakedDayKey, SimulationClock.Day);
            Assert(PinkSlip.HasStake && PinkSlip.StakedCarId == car,
                "while a stake that names all three reads back", ref count);

            PinkSlip.WalkAway();
            Assert(!PinkSlip.HasStake, "and can be taken back off", ref count);
        }

        private static void KeysAndClearing(ref int count)
        {
            ResetWorld();
            string[] keys = PinkSlip.Keys();
            Assert(keys.Length == 3, "a slip writes three keys", ref count);
            for (int i = 0; i < keys.Length; i++)
            {
                Assert(!string.IsNullOrEmpty(keys[i]), "each of them is named", ref count);
                Assert(keys[i].StartsWith(PinkSlip.Prefix),
                    "and sits under the slip's own prefix: " + keys[i], ref count);
            }

            int target = LowestBarIndex();
            string car = GiveCar(DearestListingIndex());
            NightWith(target);
            PinkSlip.Offer(target, car);
            Assert(PinkSlip.HasStake, "a stake is written", ref count);

            ISimulationStore store = SimulationStore.Current;
            for (int i = 0; i < keys.Length; i++)
                Assert(store.HasKey(keys[i]),
                    "and every key it writes is one it declares: " + keys[i], ref count);

            PinkSlip.ClearRecord();
            for (int i = 0; i < keys.Length; i++)
                Assert(!store.HasKey(keys[i]),
                    "and clearing the record leaves none of them behind: " + keys[i], ref count);
        }

        private static void Wording(ref int count)
        {
            ResetWorld();
            string car = GiveCar(DearestListingIndex());
            int target = LowestBarIndex();
            NightWith(target);

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);
                Assert(PinkSlip.HisSideLine(i).Length > 0,
                    "every man's car is described: " + racer.Name, ref count);
                Assert(PinkSlip.AskLine(i).Length > 0,
                    "and his bar is stated: " + racer.Name, ref count);
                Assert(PinkSlip.Notice(i).Length > 0,
                    "and the card says what it is: " + racer.Name, ref count);
                Assert(PinkSlip.TradeLine(i, car).Length > 0,
                    "and the trade is spelled out: " + racer.Name, ref count);
            }

            Assert(PinkSlip.Notice(target).Contains("No car changes"),
                "and says plainly that nothing settles yet", ref count);
            Assert(PinkSlip.StatusLabel(target).Length > 0,
                "a man who will talk slips carries a badge saying so", ref count);

            PinkSlip.Offer(target, car);
            Assert(PinkSlip.StatusLabel(target) == "SLIPS UP",
                "which changes once the keys are on the bonnet", ref count);

            foreach (PinkSlip.Reply reply in Enum.GetValues(typeof(PinkSlip.Reply)))
                Assert(PinkSlip.ReplyLine(target, reply, car).Length > 0,
                    "every answer he can give has words for it: " + reply, ref count);
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
