#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the haggle: the band, the tell, the two refusals, and the handshake.
    ///
    /// Seven themes, in the order they matter.
    ///
    /// <para><b>Both ends fail, and they are probed rather than reasoned about.</b> Every racer
    /// is offered a credit under his floor, his floor exactly, his asking figure, his ceiling
    /// exactly and a credit over it, each on a night of its own, and each answer is checked. An
    /// off-by-one at either edge is the difference between a band and a minimum bet, which the
    /// spec is explicit about not wanting.</para>
    ///
    /// <para><b>The spec's own two numbers stay true of the build.</b> "Two hundred, and he
    /// thinks you're dreaming. A hundred isn't worth his night" is an illustration of a narrow
    /// band, so the gate holds the cast to carrying somebody for whom both are true at once. A
    /// band four times as wide as it is deep cannot do that, which is how a spread tuned for
    /// comfort would be caught.</para>
    ///
    /// <para><b>The car is not the whole tell.</b> A yard where the dearest car always wants the
    /// most money is a price list, not an opponent to read. So the gate requires a pair where
    /// the cheaper car asks the higher number, and requires that no single figure lands inside
    /// every band - a master number would make one night's learning open the whole yard.</para>
    ///
    /// <para><b>A refusal is information and it is kept.</b> What was laughed at and what was
    /// called dreaming are written down per racer, keyed by id, narrowed rather than
    /// overwritten, and survive the night they were learned in. Without that the item's own
    /// warning comes true: naming a number stays a coin flip.</para>
    ///
    /// <para><b>The night's budget bites, and a number nobody can cover is not an offer.</b>
    /// Three offers a man a night, refusals included, so no band can be binary-searched in one
    /// standing. An offer above the balance is refused before anything is spent or learned,
    /// because you cannot stake money you are not holding.</para>
    ///
    /// <para><b>Nothing is staked.</b> A hundred nights of haggling move no credits in either
    /// direction and take nothing off the shop's shelf. A wager is settled by racing and no
    /// course in this build carries an opponent who can beat you, so paying out on a handshake
    /// would rebuild the unbounded finish reward the circuit item closed.</para>
    ///
    /// <para><b>The page never leaks the band.</b> Neither tell carries a digit, so no screen
    /// can print the answer the whole item exists to make a player read.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate"/>: there is nothing to
    /// snapshot and nothing to put back, and a gate run cannot reach the player's save.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class StreetWagerSmokeTests
    {
        /// <summary>How many nights the no-credits-move sweep haggles through.</summary>
        private const int NightRun = 100;

        /// <summary>A balance big enough to cover anything anybody in the yard asks.</summary>
        private const int DeepPockets = 100000;

        [MenuItem("Drip Kings/MVP/Run Street Wager Tests")]
        public static void Run()
        {
            int assertions = 0;
            try
            {
                using (SimulationStore.Isolate())
                {
                    ProfileShape(ref assertions);
                    ScaleComesFromThePaper(ref assertions);
                    TheSpecsOwnExample(ref assertions);
                    TheCarIsNotTheWholeTell(ref assertions);
                    NoMasterNumber(ref assertions);
                    ReachableFromTheOpeningBalance(ref assertions);
                    Hours(ref assertions);
                    BothEndsFail(ref assertions);
                    TheBudgetBites(ref assertions);
                    RefusalsAreWrittenDown(ref assertions);
                    BrokeNamesNothing(ref assertions);
                    OneHandshakeAtATime(ref assertions);
                    NothingIsStaked(ref assertions);
                    CorruptSaves(ref assertions);
                    KeysAndClearing(ref assertions);
                    Wording(ref assertions);

                    Assert(SimulationStore.IsIsolated,
                        "the suite ran against its own store, not the player's save",
                        ref assertions);
                }

                Assert(!SimulationStore.IsIsolated,
                    "the isolation was handed back at the end of the suite", ref assertions);

                Debug.Log("DRIP_KINGS_WAGER_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_WAGER_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the profile

        private static void ProfileShape(ref int count)
        {
            Assert(StreetWager.OffersPerNight > 0, "a player gets offers to make", ref count);
            Assert(StreetWager.Step > 1,
                "the stepper is coarse enough that a budget means something", ref count);
            Assert(StreetWager.MinAskPerMille > 0 &&
                   StreetWager.MaxAskPerMille > StreetWager.MinAskPerMille,
                "nerve spans a range rather than one figure", ref count);
            Assert(StreetWager.SpreadPerMille > 0 && StreetWager.SpreadPerMille < 1000,
                "a band is narrower than everything and wider than nothing", ref count);
            Assert(StreetWager.OpeningPerMille < StreetWager.MinAskPerMille,
                "the stepper opens below what the most timid man in the yard asks", ref count);

            Assert(StreetWager.RideValue(-1) == 0 &&
                   StreetWager.RideValue(StreetHangout.Count) == 0,
                "nobody outside the cast drives anything", ref count);
            Assert(StreetWager.AskOf(-1) == 0 && StreetWager.FloorOf(-1) == 0 &&
                   StreetWager.CeilingOf(-1) == 0,
                "and nobody outside the cast asks for anything", ref count);
            Assert(StreetWager.Tell(-1) == "" && StreetWager.RideTell(-1) == "" &&
                   StreetWager.NerveTell(-1) == "" && StreetWager.KnownLine(-1) == "" &&
                   StreetWager.Notice(-1) == "" && StreetWager.StatusLabel(-1) == "",
                "and says nothing on a page that has nobody on it", ref count);
            Assert(StreetWager.Offer(-1, 50) == StreetWager.Reply.NoDeal &&
                   StreetWager.Offer(StreetHangout.Count, 50) == StreetWager.Reply.NoDeal,
                "a number named at nobody is no deal", ref count);
            Assert(StreetWager.WhyNoHaggle(-1) != null,
                "and says why rather than refusing silently", ref count);

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);
                Assert(racer.RideSharePerMille > 0 && racer.RideSharePerMille <= 1000,
                    racer.Name + " turned up in a car worth something", ref count);
                Assert(racer.Nerve >= 0 && racer.Nerve <= 1000,
                    racer.Name + "'s nerve is stated in range", ref count);

                int ride = StreetWager.RideValue(i);
                int ask = StreetWager.AskOf(i);
                int floor = StreetWager.FloorOf(i);
                int ceiling = StreetWager.CeilingOf(i);

                Assert(ride > 0, racer.Name + "'s car prices out above nothing", ref count);
                Assert(StreetWager.AskPerMilleOf(i) >= StreetWager.MinAskPerMille &&
                       StreetWager.AskPerMilleOf(i) <= StreetWager.MaxAskPerMille,
                    racer.Name + " asks a share inside the range nerve can reach", ref count);
                Assert(ask > 0, racer.Name + " wants paying for his night", ref count);
                Assert(ask < ride,
                    racer.Name + " wants a night's money rather than the price of his car",
                    ref count);
                Assert(floor > 0 && floor <= ask && ask <= ceiling,
                    racer.Name + "'s band brackets what he is after", ref count);
                Assert(floor < ceiling, racer.Name + "'s band has room in it", ref count);

                // A band four times as wide as its floor would make landing inside it an
                // accident rather than a read, and would make the spec's two-sided example
                // impossible to satisfy for anybody.
                Assert(ceiling < floor * 2,
                    racer.Name + "'s band is narrow enough to have to be read", ref count);

                Assert(StreetWager.InsideBand(i, floor) && StreetWager.InsideBand(i, ceiling) &&
                       StreetWager.InsideBand(i, ask),
                    racer.Name + " shakes on either edge and on his own figure", ref count);
                Assert(!StreetWager.InsideBand(i, floor - 1) &&
                       !StreetWager.InsideBand(i, ceiling + 1),
                    "and on neither credit outside it", ref count);
                Assert(!StreetWager.InsideBand(i, 0) && !StreetWager.InsideBand(i, -50),
                    "and nought is not a number you can name at " + racer.Name, ref count);

                int opening = StreetWager.SuggestedOpening(i);
                Assert(opening > 0 && opening < floor,
                    "the stepper opens under " + racer.Name + "'s floor rather than inside it",
                    ref count);
                Assert(opening % StreetWager.Step == 0,
                    "and opens on a step the player can move from", ref count);
            }
        }

        private static void ScaleComesFromThePaper(ref int count)
        {
            int dearest = StreetWager.DearestPaperCarValue;
            int cheapest = StreetWager.CheapestPaperCarValue;
            Assert(dearest > 0 && cheapest > 0 && cheapest <= dearest,
                "the paper gives the yard a scale to be priced against", ref count);

            for (int i = 0; i < CarCatalog.Count; i++)
            {
                Assert(CarCatalog.Value(i) <= dearest,
                    "no car in the paper is worth more than the dearest one", ref count);
                Assert(CarCatalog.Value(i) >= cheapest,
                    "and none is worth less than the cheapest", ref count);
            }

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);
                Assert(StreetWager.RideValue(i) ==
                       (int)((long)dearest * racer.RideSharePerMille / 1000L),
                    racer.Name + "'s car is a share of the paper's dearest, not a figure of " +
                    "its own", ref count);
                Assert(StreetWager.RideValue(i) <= dearest,
                    "so nobody in the lot is driving something the paper could not list",
                    ref count);
            }
        }

        private static void TheSpecsOwnExample(ref int count)
        {
            // From the beta one scope doc, word for word: "Ask too much and he refuses flat.
            // Two hundred, and he thinks you're dreaming. Ask too little and he laughs at you.
            // A hundred isn't worth his night." Those two figures are an illustration of a
            // narrow band, and the illustration has to stay true of somebody in the yard or
            // the doc and the build have quietly parted company.
            const int tooLittle = 100;
            const int tooMuch = 200;

            bool somebody = false;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetWager.FloorOf(i) > tooLittle && StreetWager.CeilingOf(i) < tooMuch)
                    somebody = true;

            Assert(somebody,
                "somebody out there laughs at a hundred and calls two hundred dreaming",
                ref count);
        }

        private static void TheCarIsNotTheWholeTell(ref int count)
        {
            // A yard where the dearest car always wants the most money is a price list. Nerve
            // is the half that makes it a read, so at least one cheaper car has to ask more.
            bool inverted = false;
            for (int i = 0; i < StreetHangout.Count; i++)
                for (int j = 0; j < StreetHangout.Count; j++)
                    if (StreetWager.RideValue(i) < StreetWager.RideValue(j) &&
                        StreetWager.AskOf(i) > StreetWager.AskOf(j))
                        inverted = true;

            Assert(inverted,
                "somebody in a cheaper car wants more than somebody in a better one",
                ref count);

            var asks = new HashSet<int>();
            for (int i = 0; i < StreetHangout.Count; i++) asks.Add(StreetWager.AskOf(i));
            Assert(asks.Count > 1, "they do not all want the same number", ref count);
        }

        private static void NoMasterNumber(ref int count)
        {
            int highest = 0;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetWager.CeilingOf(i) > highest) highest = StreetWager.CeilingOf(i);

            for (int credits = 1; credits <= highest; credits++)
            {
                int takers = 0;
                for (int i = 0; i < StreetHangout.Count; i++)
                    if (StreetWager.InsideBand(i, credits)) takers++;
                Assert(takers < StreetHangout.Count,
                    credits + " CR is not a number the whole yard shakes on", ref count);
            }
        }

        private static void ReachableFromTheOpeningBalance(ref int count)
        {
            // The spec's kindness rule cuts both ways here: a yard whose cheapest man wants
            // more than a new save is holding would be a lane that opens at night and refuses
            // everybody until they have raced elsewhere first.
            int allowance = LocalGarage.StartingAllowance;
            bool affordable = false;
            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetWager.FloorOf(i) <= allowance) affordable = true;

            Assert(affordable,
                "somebody out there will shake on a number the opening allowance covers",
                ref count);
        }

        // ------------------------------------------------------------------- the rules

        private static void Hours(ref int count)
        {
            // Nobody talks numbers in daylight, and the reason given is the hour rather than
            // the build. This is the night side of the same table the circuit is the day side
            // of, so a lane that moved should read here as the wrong reason, not as silence.
            StandDaytimeOn(1, ref count);
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                Assert(!StreetWager.CanHaggle(i), "nobody haggles at noon", ref count);
                Assert(StreetWager.WhyNoHaggle(i) == DayNightCycle.WhyShut(StreetWager.Lane),
                    "and the hour is what is blamed, in the clock's own words", ref count);
                Assert(StreetWager.Offer(i, 50) == StreetWager.Reply.NoDeal,
                    "a number named in daylight is no deal", ref count);
            }

            // At night only somebody standing there, and known, will discuss anything.
            StandNightOn(1, ref count);
            StreetWager.ClearRecord();
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                if (StreetHangout.IsHereTonight(i)) continue;
                Assert(!StreetWager.CanHaggle(i),
                    StreetHangout.At(i).Name + " is not out, so there is nobody to ask",
                    ref count);
                Assert(StreetWager.WhyNoHaggle(i) != null, "and the page says so", ref count);
            }

            // The met-record is what the haggle is gated on: a private band belongs to somebody
            // the player has stood in a lot with, which is the identity the yard item put in
            // the save for exactly this item to read.
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                if (!StreetHangout.IsHereTonight(i) || StreetHangout.HasMet(i)) continue;
                Assert(!StreetWager.CanHaggle(i),
                    "a face in the lot the player has never met will not talk money", ref count);
                Assert(StreetWager.Offer(i, 50) == StreetWager.Reply.NoDeal,
                    "and a number named at a stranger is no deal", ref count);
            }

            Assert(StreetHangout.Visit(), "stand in the lot and meet whoever is out", ref count);
            Pockets(DeepPockets);
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                if (!StreetHangout.IsHereTonight(i)) continue;
                Assert(StreetHangout.HasMet(i), "standing there is how a face becomes known",
                    ref count);
                Assert(StreetWager.CanHaggle(i),
                    StreetHangout.At(i).Name + " talks numbers once he has been met", ref count);
                Assert(StreetWager.WhyNoHaggle(i) == null, "with no reason left to refuse",
                    ref count);
            }
        }

        private static void BothEndsFail(ref int count)
        {
            // Each probe on a night of its own, because three offers a night is the rule and
            // the point of the rule is that a band cannot be walked in one standing.
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                string who = StreetHangout.At(i).Name;
                int floor = StreetWager.FloorOf(i);
                int ceiling = StreetWager.CeilingOf(i);
                int ask = StreetWager.AskOf(i);

                Assert(Probe(i, 0, floor - 1, ref count) == StreetWager.Reply.TooLow,
                    who + " laughs at a credit under his floor", ref count);
                Assert(Probe(i, 1, floor, ref count) == StreetWager.Reply.Agreed,
                    "and shakes on the floor itself", ref count);
                Assert(Probe(i, 2, ask, ref count) == StreetWager.Reply.Agreed,
                    "and on what he was privately after", ref count);
                Assert(Probe(i, 3, ceiling, ref count) == StreetWager.Reply.Agreed,
                    "and on his ceiling to the credit", ref count);
                Assert(Probe(i, 4, ceiling + 1, ref count) == StreetWager.Reply.TooHigh,
                    "and calls one credit over it dreaming", ref count);

                // Both failures have to be reachable for everybody, or somebody in the yard is
                // a one-sided minimum bet dressed up as a band.
                Assert(floor - 1 > 0,
                    who + " has a number below his floor that can actually be named", ref count);
            }
        }

        private static void TheBudgetBites(ref int count)
        {
            int i = TalkativeRacer(ref count);
            string who = StreetHangout.At(i).Name;
            int floor = StreetWager.FloorOf(i);

            StreetWager.ClearRecord();
            Pockets(DeepPockets);
            Assert(StreetWager.OffersLeftTonight(i) == StreetWager.OffersPerNight,
                "a fresh night opens with the whole budget", ref count);

            for (int spent = 1; spent <= StreetWager.OffersPerNight; spent++)
            {
                Assert(StreetWager.Offer(i, 1) == StreetWager.Reply.TooLow,
                    "offer " + spent + " of the night is heard", ref count);
                Assert(StreetWager.OffersMadeTonight(i) == spent,
                    "and counted against the budget", ref count);
                Assert(StreetWager.OffersLeftTonight(i) == StreetWager.OffersPerNight - spent,
                    "and the page says how many are left", ref count);
            }

            Assert(StreetWager.Offer(i, floor) == StreetWager.Reply.NoDeal,
                who + " is done talking once the budget is gone - even to a number he " +
                "would have taken", ref count);
            Assert(!StreetWager.HasAgreement,
                "and a refusal past the budget strikes no deal", ref count);
            Assert(StreetWager.WhyNoHaggle(i) != null, "and the page says why", ref count);
            Assert(StreetWager.StatusLabel(i) == "DONE TALKING",
                "and the badge in the lot says it in two words", ref count);

            // A new night is a new budget, which is the clock doing work the yard can feel.
            StandNightOn(NthPresentNight(i, 1), ref count);
            Assert(StreetWager.OffersMadeTonight(i) == 0,
                "the morning clears what was said last night", ref count);
            Assert(StreetWager.OffersLeftTonight(i) == StreetWager.OffersPerNight,
                "and hands back the whole budget", ref count);
            Assert(StreetWager.CanHaggle(i), who + " is talking again", ref count);
        }

        private static void RefusalsAreWrittenDown(ref int count)
        {
            int i = TalkativeRacer(ref count);
            int floor = StreetWager.FloorOf(i);
            int ceiling = StreetWager.CeilingOf(i);

            StreetWager.ClearRecord();
            Pockets(DeepPockets);
            Assert(StreetWager.KnownTooLow(i) == 0 && StreetWager.KnownTooHigh(i) == 0,
                "a player who has never asked knows nothing", ref count);
            Assert(StreetWager.KnownLine(i).Contains("never"),
                "and the page says as much rather than printing an empty bracket", ref count);

            Assert(StreetWager.Offer(i, floor - 1) == StreetWager.Reply.TooLow,
                "a number under the floor is laughed at", ref count);
            Assert(StreetWager.KnownTooLow(i) == floor - 1,
                "and what was laughed at is written down", ref count);

            Assert(StreetWager.Offer(i, 1) == StreetWager.Reply.TooLow,
                "a smaller number is laughed at too", ref count);
            Assert(StreetWager.KnownTooLow(i) == floor - 1,
                "and does not unlearn the closer refusal", ref count);

            // A fresh night, because the budget is spent and the knowledge is not.
            StandNightOn(NthPresentNight(i, 1), ref count);
            Assert(StreetWager.KnownTooLow(i) == floor - 1,
                "what was learned last night survives the night", ref count);

            Assert(StreetWager.Offer(i, ceiling + 50) == StreetWager.Reply.TooHigh,
                "a number over the ceiling is refused flat", ref count);
            Assert(StreetWager.KnownTooHigh(i) == ceiling + 50,
                "and that refusal is written down as well", ref count);
            Assert(StreetWager.Offer(i, ceiling + 100) == StreetWager.Reply.TooHigh,
                "a wilder number is refused too", ref count);
            Assert(StreetWager.KnownTooHigh(i) == ceiling + 50,
                "and does not widen what the player knows", ref count);
            Assert(StreetWager.Offer(i, ceiling + 1) == StreetWager.Reply.TooHigh,
                "a closer number is still refused", ref count);
            Assert(StreetWager.KnownTooHigh(i) == ceiling + 1,
                "and narrows the ceiling the player can see", ref count);

            string line = StreetWager.KnownLine(i);
            Assert(line.Contains((floor - 1).ToString()) && line.Contains((ceiling + 1).ToString()),
                "and the page prints both ends back at the player", ref count);

            // The opening the stepper offers now comes from what was learned rather than from
            // the car, which is what stops a second night re-walking the first night's ground.
            int opening = StreetWager.SuggestedOpening(i);
            Assert(opening >= floor - 1 && opening <= ceiling + 1,
                "and the stepper opens inside what is known rather than back at the bottom",
                ref count);

            // Keyed by the man rather than by his place in the cast.
            string[] keys = StreetWager.Keys();
            bool keyed = false;
            for (int k = 0; k < keys.Length; k++)
                if (keys[k].EndsWith("." + StreetHangout.At(i).Id)) keyed = true;
            Assert(keyed, "what is known about him is filed under his id, never his position",
                ref count);
        }

        private static void BrokeNamesNothing(ref int count)
        {
            int i = TalkativeRacer(ref count);
            int floor = StreetWager.FloorOf(i);

            StreetWager.ClearRecord();
            Pockets(floor - 1);

            StreetWager.Reply reply = StreetWager.Offer(i, floor);
            Assert(reply == StreetWager.Reply.Broke,
                "a number over the balance is not a number you can name", ref count);
            Assert(StreetWager.OffersMadeTonight(i) == 0,
                "and costs none of the night's offers, because it was never said", ref count);
            Assert(StreetWager.KnownTooLow(i) == 0 && StreetWager.KnownTooHigh(i) == 0,
                "and teaches the player nothing about the band", ref count);
            Assert(!StreetWager.HasAgreement, "and strikes no deal", ref count);
            Assert(StreetWager.ReplyLine(i, reply, floor).Contains(
                       ClassifiedsMarket.Credits.ToString()),
                "and the page says what is actually in the pocket", ref count);

            Pockets(floor);
            Assert(StreetWager.Offer(i, floor) == StreetWager.Reply.Agreed,
                "the same number is a deal the moment it is covered", ref count);
            Assert(ClassifiedsMarket.Credits == floor,
                "and shaking on it spends nothing", ref count);
            StreetWager.WalkAway();
        }

        private static void OneHandshakeAtATime(ref int count)
        {
            StandNightOn(1, ref count);
            StreetHangout.Visit();
            StreetWager.ClearRecord();
            Pockets(DeepPockets);

            int first = -1;
            for (int i = 0; i < StreetHangout.Count && first < 0; i++)
                if (StreetWager.CanHaggle(i)) first = i;
            Assert(first >= 0, "somebody is out on the first night to shake with", ref count);

            Assert(StreetWager.Offer(first, StreetWager.AskOf(first)) ==
                   StreetWager.Reply.Agreed, "and he shakes on his own figure", ref count);
            Assert(StreetWager.HasAgreement && StreetWager.AgreedRacerIndex == first,
                "the handshake names him", ref count);
            Assert(StreetWager.AgreedStake == StreetWager.AskOf(first),
                "and the number shaken on", ref count);
            Assert(StreetWager.StatusLabel(first) == "SHOOK ON IT",
                "and his row says so", ref count);

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                Assert(!StreetWager.CanHaggle(i),
                    "nobody else talks while a wager stands tonight", ref count);
                Assert(StreetWager.Offer(i, 50) == StreetWager.Reply.NoDeal,
                    "and a second number is no deal", ref count);
            }

            Assert(StreetWager.WhyNoHaggle(first).Contains(StreetWager.AgreedStake.ToString()),
                "and the reason names what was already agreed", ref count);

            StreetWager.WalkAway();
            Assert(!StreetWager.HasAgreement, "walking away ends it", ref count);
            Assert(StreetWager.AgreedRacerIndex < 0 && StreetWager.AgreedStake == 0,
                "and leaves nobody and nothing on the hook", ref count);
            Assert(StreetWager.CanHaggle(first) || StreetWager.OffersLeftTonight(first) == 0,
                "and the yard is open for business again", ref count);

            // A handshake is good for its own night, like a circuit entry: nothing is owed
            // across a night nobody raced, because nothing settles it.
            StreetWager.ClearRecord();
            Pockets(DeepPockets);
            Assert(StreetWager.Offer(first, StreetWager.AskOf(first)) ==
                   StreetWager.Reply.Agreed, "shake on it again", ref count);
            Assert(SimulationClock.AdvanceDay(), "and let the night end", ref count);
            Assert(!StreetWager.HasAgreement,
                "a handshake does not survive the night it was struck in", ref count);
            Assert(StreetWager.AgreedRacerIndex < 0,
                "and names nobody once its night is over", ref count);
            StreetWager.ClearRecord();
        }

        private static void NothingIsStaked(ref int count)
        {
            StandNightOn(1, ref count);
            StreetWager.ClearRecord();
            Pockets(DeepPockets);
            ClassifiedsMarket.ClearShopStock();
            ClassifiedsMarket.Restock(0, 3);

            int opened = ClassifiedsMarket.Credits;
            int shelf = ClassifiedsMarket.ShopStock(0);

            for (int night = 0; night < NightRun; night++)
            {
                StreetHangout.Visit();
                for (int i = 0; i < StreetHangout.Count; i++)
                {
                    if (!StreetWager.CanHaggle(i)) continue;
                    StreetWager.Offer(i, StreetWager.FloorOf(i) - 1);
                    StreetWager.Offer(i, StreetWager.CeilingOf(i) + 1);
                    StreetWager.Offer(i, StreetWager.AskOf(i));
                    StreetWager.WalkAway();
                }

                Assert(ClassifiedsMarket.Credits == opened,
                    "night " + night + " of haggling moved no credits", ref count);
                Assert(SimulationClock.AdvanceDay(), "on to the next day", ref count);
                Assert(SimulationClock.SetPhase(DayPhase.Night), "and the next night", ref count);
            }

            Assert(ClassifiedsMarket.Credits == opened,
                "a hundred nights of haggling are worth nothing either way", ref count);
            Assert(ClassifiedsMarket.ShopStock(0) == shelf,
                "and take nothing off the shop's shelf", ref count);
        }

        private static void CorruptSaves(ref int count)
        {
            StandNightOn(1, ref count);
            StreetHangout.Visit();
            StreetWager.ClearRecord();
            Pockets(DeepPockets);

            int i = TalkativeRacer(ref count);
            ISimulationStore store = SimulationStore.Current;

            store.SetInt(StreetWager.Prefix + "Low." + StreetHangout.At(i).Id, -500);
            store.SetInt(StreetWager.Prefix + "High." + StreetHangout.At(i).Id, -500);
            Assert(StreetWager.KnownTooLow(i) == 0 && StreetWager.KnownTooHigh(i) == 0,
                "a negative refusal reads as nothing learned rather than as a negative band",
                ref count);

            store.SetInt(StreetWager.Prefix + "Offers." + StreetHangout.At(i).Id, 9999);
            store.SetInt(StreetWager.Prefix + "OffersDay." + StreetHangout.At(i).Id,
                SimulationClock.Day);
            Assert(StreetWager.OffersMadeTonight(i) == StreetWager.OffersPerNight,
                "a hand-edited offer count cannot exceed the night's budget", ref count);
            Assert(StreetWager.OffersLeftTonight(i) == 0,
                "and leaves nothing left rather than a negative", ref count);

            store.SetInt(StreetWager.Prefix + "Offers." + StreetHangout.At(i).Id, -40);
            Assert(StreetWager.OffersMadeTonight(i) == 0 &&
                   StreetWager.OffersLeftTonight(i) == StreetWager.OffersPerNight,
                "and a negative one reads as none made", ref count);

            StreetWager.ClearRecord();
            store.SetString(StreetWager.AgreedRacerKey, "nobody-at-all");
            store.SetInt(StreetWager.AgreedStakeKey, 500);
            store.SetInt(StreetWager.AgreedDayKey, SimulationClock.Day);
            Assert(!StreetWager.HasAgreement && StreetWager.AgreedRacerIndex < 0,
                "a handshake with somebody who is not in the cast is no handshake", ref count);

            store.SetString(StreetWager.AgreedRacerKey, StreetHangout.At(i).Id);
            store.SetInt(StreetWager.AgreedStakeKey, 0);
            Assert(!StreetWager.HasAgreement,
                "and a handshake on nothing is no handshake either", ref count);

            store.SetInt(StreetWager.AgreedStakeKey, -300);
            Assert(StreetWager.AgreedStake == 0 && !StreetWager.HasAgreement,
                "and a negative stake reads as nought rather than as money owed", ref count);

            store.SetInt(StreetWager.AgreedStakeKey, 120);
            store.SetInt(StreetWager.AgreedDayKey, SimulationClock.Day + 40);
            Assert(!StreetWager.HasAgreement,
                "a handshake dated ahead of the clock is not tonight's", ref count);
            StreetWager.ClearRecord();
        }

        private static void KeysAndClearing(ref int count)
        {
            string[] keys = StreetWager.Keys();
            var unique = new HashSet<string>();
            for (int k = 0; k < keys.Length; k++)
            {
                Assert(!string.IsNullOrEmpty(keys[k]), "key " + k + " is a key", ref count);
                Assert(keys[k].StartsWith(StreetWager.Prefix),
                    keys[k] + " is filed under the haggle's own prefix", ref count);
                Assert(unique.Add(keys[k]), keys[k] + " is listed once", ref count);
            }
            Assert(keys.Length >= StreetHangout.Count,
                "the list grows with the cast rather than being typed out", ref count);

            StandNightOn(1, ref count);
            StreetHangout.Visit();
            StreetWager.ClearRecord();
            Pockets(DeepPockets);

            int i = TalkativeRacer(ref count);
            StreetWager.Offer(i, 1);
            StreetWager.Offer(i, StreetWager.CeilingOf(i) + 1);
            StreetWager.Offer(i, StreetWager.AskOf(i));

            ISimulationStore store = SimulationStore.Current;
            int written = 0;
            for (int k = 0; k < keys.Length; k++)
                if (store.GetInt(keys[k], 0) != 0 || store.GetString(keys[k], "") != "")
                    written++;
            Assert(written > 0, "a night of haggling writes something down", ref count);

            StreetWager.ClearRecord();
            for (int k = 0; k < keys.Length; k++)
                Assert(store.GetInt(keys[k], 0) == 0 && store.GetString(keys[k], "") == "",
                    keys[k] + " is gone once the record is cleared", ref count);
            Assert(!StreetWager.HasAgreement && StreetWager.KnownTooLow(i) == 0 &&
                   StreetWager.OffersMadeTonight(i) == 0,
                "and the yard has forgotten the whole night", ref count);
        }

        private static void Wording(ref int count)
        {
            StandNightOn(1, ref count);
            StreetHangout.Visit();
            StreetWager.ClearRecord();
            Pockets(DeepPockets);

            for (int i = 0; i < StreetHangout.Count; i++)
            {
                string ride = StreetWager.RideTell(i);
                string nerve = StreetWager.NerveTell(i);
                Assert(ride.Length > 0 && nerve.Length > 0,
                    StreetHangout.At(i).Name + " has both halves of a tell", ref count);

                // The page prints what can be read and never what is true. A digit anywhere in
                // a tell is the band leaking onto the screen, which would make the whole item
                // a lookup instead of a read.
                Assert(!HasDigit(ride) && !HasDigit(nerve),
                    "and neither half carries a number", ref count);
                Assert(!HasDigit(StreetWager.Tell(i)),
                    "so the tell as a whole never prints his band", ref count);

                string notice = StreetWager.Notice(i);
                Assert(notice.Contains("staked"),
                    "the haggle says plainly that nothing is staked yet", ref count);
                Assert(notice.Contains(StreetWager.OffersPerNight.ToString()),
                    "and what the night's budget is", ref count);
            }

            int racer = TalkativeRacer(ref count);
            int floor = StreetWager.FloorOf(racer);
            string name = StreetHangout.At(racer).Name;

            Assert(StreetWager.ReplyLine(racer, StreetWager.Reply.TooLow, floor - 1)
                       .Contains((floor - 1).ToString()),
                "a refusal names the number it refused", ref count);
            Assert(StreetWager.ReplyLine(racer, StreetWager.Reply.TooLow, floor - 1)
                       .Contains(name), "and who refused it", ref count);
            Assert(StreetWager.ReplyLine(racer, StreetWager.Reply.TooHigh, 9999)
                       .Contains("dreaming"),
                "and the two ends are worded differently, as the spec has them", ref count);
            Assert(StreetWager.ReplyLine(racer, StreetWager.Reply.TooLow, 1)
                       .Contains("laughs"), "one laughed at and one refused flat", ref count);
            Assert(StreetWager.ReplyLine(racer, StreetWager.Reply.Agreed, floor)
                       .Contains(floor.ToString()),
                "and a handshake names what was shaken on", ref count);
            Assert(StreetWager.ReplyLine(racer, StreetWager.Reply.NoDeal, floor).Length > 0,
                "and no deal still says something", ref count);

            Assert(StreetHangout.VenueNotice.Contains("money"),
                "the yard still says plainly where money stands out there", ref count);
        }

        // ------------------------------------------------------------------- helpers

        /// <summary>
        /// Stands the clock on a night this racer is out, meets him, and clears what was said
        /// before, then names one number. One probe per night, because the night's budget is
        /// the rule being honoured rather than worked around.
        /// </summary>
        private static StreetWager.Reply Probe(int index, int nth, int credits, ref int count)
        {
            StandNightOn(NthPresentNight(index, nth), ref count);
            Assert(StreetHangout.IsHereTonight(index),
                StreetHangout.At(index).Name + " is out on the night he is due", ref count);
            StreetHangout.Visit();
            StreetWager.ClearRecord();
            Pockets(DeepPockets);
            StreetWager.Reply reply = StreetWager.Offer(index, credits);
            StreetWager.WalkAway();
            return reply;
        }

        /// <summary>A night this racer is out: his first, or that plus whole cadences.</summary>
        private static int NthPresentNight(int index, int nth)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            return racer.FirstNight + racer.ShowsEveryNights * nth;
        }

        /// <summary>
        /// Somebody who is out on the first night and will talk, so a theme that needs one
        /// opponent does not have to care which. The host keeps a cadence of one night, which
        /// is the row the yard's own floor rests on.
        /// </summary>
        private static int TalkativeRacer(ref int count)
        {
            StandNightOn(1, ref count);
            StreetHangout.Visit();
            StreetWager.ClearRecord();
            Pockets(DeepPockets);

            for (int i = 0; i < StreetHangout.Count; i++)
                if (StreetWager.CanHaggle(i)) return i;

            Assert(false, "somebody is out in the lot on the first night", ref count);
            return -1;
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
