using System;

namespace DripKings.MVP
{
    /// <summary>
    /// Haggling over a street race: what a racer in the yard will take to line up after dark,
    /// and the two different ways of naming the wrong number.
    ///
    /// <para><b>Both ends fail, and that is the whole item.</b> The beta one spec is explicit
    /// about it - "ask too much and he refuses flat; two hundred, and he thinks you're
    /// dreaming. Ask too little and he laughs at you; a hundred isn't worth his night." A
    /// single minimum bet would let a player always lowball and a maximum alone would let them
    /// always shove, so the band is closed at both ends and <see cref="Offer"/> answers each
    /// side with its own reply. Those two figures are not decoration either: the gate holds the
    /// cast to carrying somebody for whom a hundred is too little and two hundred too much, so
    /// the spec's own illustration stays true of the build rather than drifting off it.</para>
    ///
    /// <para><b>The profile is the car he turned up in.</b> The spec asks for "a profile per
    /// opponent that sets the band - roughly, how flush he is and how confident", and names the
    /// ride as the clue. So the band is derived, never typed: the worth of the car on
    /// <see cref="StreetHangout.Racer.RideSharePerMille"/> sets the scale and
    /// <see cref="StreetHangout.Racer.Nerve"/> sets what share of it the man reckons a night is
    /// worth. Those two live on the cast row rather than in a table of their own here, for the
    /// reason the fitment field was put on the part rather than defaulted by a constructor: a
    /// racer added later cannot say nothing about his car and be read as wanting the one figure
    /// nobody checked. The scale itself is a share of the dearest car in the paper, so the yard
    /// cannot float away from the economy the player is actually in.</para>
    ///
    /// <para><b>Nerve is what makes the tell worth reading rather than worth looking up.</b> A
    /// beater driver and a built car want very different numbers, which the ride alone would
    /// give. Nerve is the half that can mislead: a cheap car under a man who rates himself asks
    /// more than it is worth, and a quiet one in a stock-looking sedan asks more than it looks.
    /// Reading the car on its own is not enough, which is the difference between a tell and a
    /// price tag.</para>
    ///
    /// <para><b>A refusal is information, and it is written down.</b> Without that, naming a
    /// number is the coin flip the queue item warns about. Every "you're dreaming" fixes a
    /// ceiling below what was said and every "not worth my night" fixes a floor above it, and
    /// both are kept per racer in the save, keyed by id. So a player's own history is the sharp
    /// half of the tell: the coarse read narrows the first guess and the refusals close in on
    /// the band, and what is learned about ORTIZ survives the night it was learned in.</para>
    ///
    /// <para><b>Offers are bounded, because a readable tell on its own would not stop the
    /// spamming.</b> The spec's worry is that "players will just spam until something sticks",
    /// and a tell makes a first guess good without making a tenth guess expensive. Three offers
    /// a racer a night does: a player who read the car lands it tonight, a player guessing
    /// blindly spends several nights closing in, and nobody binary-searches a band in one
    /// standing. The night is the token, exactly as it is for a day-work round and a circuit
    /// entry.</para>
    ///
    /// <para><b>No credits move in this class, and that is a finding rather than an
    /// omission.</b> A wager is settled by racing, and a race needs somebody who can beat you.
    /// There is no opponent car on any course in this build - the yard's cars are parked
    /// blocks - and the circuit item ruled out the other way of losing, a par time, on the
    /// grounds that a payout hanging off a lap time no batch gate can drive is a number nobody
    /// believes. So paying a purse for merely finishing would rebuild the exact money printer
    /// the circuit item closed: fifty credits a lap for driving round alone. What this class
    /// delivers is the handshake - the band, the tell, the two refusals and the agreed stake,
    /// written down and good for the night it was struck in - and the gate asserts that a
    /// hundred nights of haggling move no credits in either direction. The race that settles it
    /// is not on the queue at all; see the log entry for this run.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/>, so a suite can haggle through a year
    /// of nights without the player's save being in the blast radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class StreetWager
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.Wager.";

        /// <summary>Which racer the standing handshake is with, by id. Empty when none.</summary>
        public const string AgreedRacerKey = Prefix + "Agreed.Racer";

        /// <summary>What was agreed, in whole credits.</summary>
        public const string AgreedStakeKey = Prefix + "Agreed.Stake";

        /// <summary>The night it was struck. A handshake is good for its own night only.</summary>
        public const string AgreedDayKey = Prefix + "Agreed.Day";

        /// <summary>
        /// Which lane of the day/night table a wager belongs to: the yard's, by reference
        /// rather than named again, because a wager is something done at the hangout rather
        /// than a second venue with hours of its own. The cycle table's own row says as much -
        /// "where NPC racers turn up after dark; wagers and pink slips" - so this item adds no
        /// lane and opens no second door.
        /// </summary>
        public const DayNightCycle.Activity Lane = StreetHangout.Lane;

        /// <summary>
        /// How many numbers a player may name at one racer in one night. The answer to the
        /// spec's "players will just spam until something sticks": a tell makes the first guess
        /// good, a budget makes the tenth guess impossible.
        /// </summary>
        public const int OffersPerNight = 3;

        /// <summary>
        /// What one press of the stepper moves the number by. Coarse on purpose: a step of one
        /// credit would make the budget above meaningless by letting a player walk the band's
        /// edge, and nobody haggles in single credits in a dark yard.
        /// </summary>
        public const int Step = 10;

        /// <summary>
        /// What the most timid man in the yard reckons a night is worth, as a share of his own
        /// car, per mille. Fractions per mille and whole credits rounded down, no floats, the
        /// same arithmetic the valuation uses.
        /// </summary>
        public const int MinAskPerMille = 200;

        /// <summary>What the most confident one reckons it is worth, as a share of his car.</summary>
        public const int MaxAskPerMille = 350;

        /// <summary>
        /// How far either side of his asking figure he will still shake on, per mille. A band
        /// narrow enough that the spec's two example numbers can sit outside it on both sides
        /// at once: a quarter either way puts the ceiling at roughly one and two-thirds of the
        /// floor, where a band several times as wide would make landing inside it an accident
        /// rather than a read.
        /// </summary>
        public const int SpreadPerMille = 250;

        /// <summary>
        /// Where the stepper opens, as a share of his car, per mille. Deliberately below
        /// <see cref="MinAskPerMille"/>, so the number a player is handed is never inside
        /// anybody's band: the game does not open the haggle by telling them the answer.
        /// </summary>
        public const int OpeningPerMille = 150;

        /// <summary>What a racer says back to a number.</summary>
        public enum Reply
        {
            /// <summary>
            /// He is not talking to you at all: the yard is shut, he is not out tonight, you
            /// have not met him, you are out of offers, or a handshake already stands. The zero
            /// value, so anything defaulted or unset reads as no deal rather than as a deal.
            /// </summary>
            NoDeal = 0,

            /// <summary>You named more than you are holding. Nothing was said and nothing spent.</summary>
            Broke = 1,

            /// <summary>Laughed at. Not worth his night.</summary>
            TooLow = 2,

            /// <summary>Refused flat. He thinks you are dreaming.</summary>
            TooHigh = 3,

            /// <summary>Inside the band. You are racing, for that number.</summary>
            Agreed = 4
        }

        private static ISimulationStore Store => SimulationStore.Current;

        // ------------------------------------------------------------------- the profile

        /// <summary>
        /// What the dearest car in the paper is worth. The yard's scale, so an opponent's ride
        /// is stated as a share of something a player can go and look at rather than as a
        /// figure of its own that drifts the first time the paper is re-priced.
        /// </summary>
        public static int DearestPaperCarValue
        {
            get
            {
                int dearest = 0;
                for (int i = 0; i < CarCatalog.Count; i++)
                {
                    int value = CarCatalog.Value(i);
                    if (value > dearest) dearest = value;
                }
                return dearest;
            }
        }

        /// <summary>What the cheapest car in the paper is worth. The other end of the scale.</summary>
        public static int CheapestPaperCarValue
        {
            get
            {
                int cheapest = int.MaxValue;
                for (int i = 0; i < CarCatalog.Count; i++)
                {
                    int value = CarCatalog.Value(i);
                    if (value < cheapest) cheapest = value;
                }
                return CarCatalog.Count == 0 ? 0 : cheapest;
            }
        }

        /// <summary>
        /// What the car this racer turned up in is worth, in whole credits. A share of the
        /// dearest car in the paper, so the yard is priced against the economy rather than
        /// beside it. This is also the number the pink-slip item needs: a stake of car against
        /// car is meaningless until both cars are priced, and the opponent's half is here.
        /// </summary>
        public static int RideValue(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return 0;
            return (int)((long)DearestPaperCarValue * racer.RideSharePerMille / 1000L);
        }

        /// <summary>
        /// What share of his car's worth this man reckons a night is worth, per mille. Nerve
        /// read straight off the cast row: the timid end asks <see cref="MinAskPerMille"/> and
        /// the brash end <see cref="MaxAskPerMille"/>.
        /// </summary>
        public static int AskPerMilleOf(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return 0;
            int nerve = Clamp(racer.Nerve, 0, 1000);
            return MinAskPerMille + (MaxAskPerMille - MinAskPerMille) * nerve / 1000;
        }

        /// <summary>What he is privately after, in whole credits. Never shown to the player.</summary>
        public static int AskOf(int index)
        {
            int ask = (int)((long)RideValue(index) * AskPerMilleOf(index) / 1000L);
            return ask;
        }

        /// <summary>
        /// The least he will shake on. Below this he laughs at you. Floors at one credit for a
        /// racer whose car prices out at nothing, so a band can never be an open-ended "any
        /// number at all is fine".
        /// </summary>
        public static int FloorOf(int index)
        {
            int ask = AskOf(index);
            if (ask <= 0) return 0;
            int floor = (int)((long)ask * (1000L - SpreadPerMille) / 1000L);
            return Math.Max(1, floor);
        }

        /// <summary>The most he will shake on. Above this he refuses flat.</summary>
        public static int CeilingOf(int index)
        {
            int ask = AskOf(index);
            if (ask <= 0) return 0;
            int ceiling = (int)((long)ask * (1000L + SpreadPerMille) / 1000L);
            return Math.Max(FloorOf(index), ceiling);
        }

        /// <summary>Whether a number lands inside his band. The one comparison, written once.</summary>
        public static bool InsideBand(int index, int credits) =>
            credits > 0 && credits >= FloorOf(index) && credits <= CeilingOf(index);

        /// <summary>
        /// Where the stepper opens for this racer. A coarse read of his car rather than of his
        /// band, and always under the floor, so a player is handed a place to start rather than
        /// the answer. Once something is known it opens from what is known instead, because
        /// re-walking a band the player already closed in on would spend the night's offers on
        /// ground they have covered.
        /// </summary>
        public static int SuggestedOpening(int index)
        {
            if (StreetHangout.At(index) == null) return 0;
            int low = KnownTooLow(index);
            int high = KnownTooHigh(index);

            if (low > 0 && high > low) return RoundToStep((low + high) / 2);
            if (low > 0) return RoundToStep(low + Step);
            if (high > Step) return RoundToStep(high - Step);

            int opening = RoundToStep((int)((long)RideValue(index) * OpeningPerMille / 1000L));
            return Math.Max(Step, opening);
        }

        /// <summary>A number stepped to the nearest <see cref="Step"/> at or below it.</summary>
        public static int RoundToStep(int credits) =>
            credits <= 0 ? 0 : credits - credits % Step;

        // ------------------------------------------------------------------- what is known

        /// <summary>
        /// The most this player has had laughed at, or nought. His floor is above this number,
        /// which is the half of the tell a player earns rather than reads.
        /// </summary>
        public static int KnownTooLow(int index) => ReadRecord(index, "Low");

        /// <summary>
        /// The least this player has been called dreaming for, or nought. His ceiling is below
        /// this number.
        /// </summary>
        public static int KnownTooHigh(int index) => ReadRecord(index, "High");

        /// <summary>How many numbers this player has named at him tonight.</summary>
        public static int OffersMadeTonight(int index)
        {
            if (StreetHangout.At(index) == null) return 0;
            if (ReadRecord(index, "OffersDay") != SimulationClock.Day) return 0;
            return Clamp(ReadRecord(index, "Offers"), 0, OffersPerNight);
        }

        /// <summary>How many he will still listen to tonight.</summary>
        public static int OffersLeftTonight(int index) =>
            StreetHangout.At(index) == null
                ? 0
                : OffersPerNight - OffersMadeTonight(index);

        // ------------------------------------------------------------------- the handshake

        /// <summary>
        /// The racer a standing handshake is with, or -1. A handshake counts only while it
        /// names somebody in the cast and was struck tonight: a night ending cancels it, the
        /// way a circuit entry expires with its day, so nothing is ever owed across a night
        /// nobody raced.
        /// </summary>
        public static int AgreedRacerIndex
        {
            get
            {
                int index = StreetHangout.IndexOf(Store.GetString(AgreedRacerKey, ""));
                if (index < 0) return -1;
                if (Store.GetInt(AgreedDayKey, 0) != SimulationClock.Day) return -1;
                return AgreedStake > 0 ? index : -1;
            }
        }

        /// <summary>What was shaken on, in whole credits. Floors at nought for a corrupt save.</summary>
        public static int AgreedStake => Math.Max(0, Store.GetInt(AgreedStakeKey, 0));

        /// <summary>Whether a wager stands tonight.</summary>
        public static bool HasAgreement => AgreedRacerIndex >= 0;

        // ------------------------------------------------------------------- the rules

        /// <summary>Whether this racer will talk numbers at all right now.</summary>
        public static bool CanHaggle(int index) => WhyNoHaggle(index) == null;

        /// <summary>
        /// Why he will not talk numbers, or null when he will. One line in the cue register:
        /// what is true, not what to do about it. The clock's half comes from
        /// <see cref="DayNightCycle.WhyShut"/> rather than being worded again here.
        /// </summary>
        public static string WhyNoHaggle(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return "There is nobody by that name out here.";

            string shut = DayNightCycle.WhyShut(Lane);
            if (shut != null) return shut;

            if (!StreetHangout.IsHereTonight(index))
                return StreetHangout.HasMet(index)
                    ? racer.Name + " is not out tonight."
                    : "Nobody you have met is standing there.";

            if (!StreetHangout.HasMet(index))
                return "You have not met him. Drive out and stand in the lot first.";

            int standing = AgreedRacerIndex;
            if (standing == index)
                return "You have already shaken on " + AgreedStake + " CR with " + racer.Name + ".";
            if (standing >= 0)
                return "You are already racing " + StreetHangout.At(standing).Name +
                       " tonight for " + AgreedStake + " CR.";

            // One stake a night, across both kinds. A cash handshake and a pink slip on the
            // same night would be two stakes on one race, and the race is the thing neither of
            // them has yet; see PinkSlip.WhyNoSlip for the other half of this guard.
            if (PinkSlip.HasStake)
                return "Your car is already on the line tonight. One stake a night.";

            if (OffersLeftTonight(index) <= 0)
                return racer.Name + " is done talking to you tonight.";

            if (RideValue(index) <= 0 || FloorOf(index) <= 0)
                return racer.Name + " has nothing worth racing for.";

            return null;
        }

        /// <summary>
        /// Names a number at him, and returns what he says back.
        ///
        /// <para>A number the player cannot cover is <see cref="Reply.Broke"/> and is not an
        /// offer: no night's offer is spent on it and nothing is learned from it. You cannot
        /// stake money you are not holding, so the words were never said.</para>
        ///
        /// <para>Everything else spends one of the night's offers, including a refusal, which
        /// is what makes the budget bite. A refusal also writes down which side of the band it
        /// fell on, so the next number is a read rather than another guess.</para>
        ///
        /// <para>No credits move, in either direction. See the class note: a wager is settled by
        /// racing, and there is nobody on any course in this build who can beat you.</para>
        /// </summary>
        public static Reply Offer(int index, int credits)
        {
            if (!CanHaggle(index)) return Reply.NoDeal;
            if (credits <= 0) return Reply.NoDeal;
            if (credits > ClassifiedsMarket.Credits) return Reply.Broke;

            SpendOffer(index);

            if (credits < FloorOf(index))
            {
                if (credits > KnownTooLow(index)) WriteRecord(index, "Low", credits);
                Store.Save();
                return Reply.TooLow;
            }

            if (credits > CeilingOf(index))
            {
                int known = KnownTooHigh(index);
                if (known <= 0 || credits < known) WriteRecord(index, "High", credits);
                Store.Save();
                return Reply.TooHigh;
            }

            Store.SetString(AgreedRacerKey, StreetHangout.At(index).Id);
            Store.SetInt(AgreedStakeKey, credits);
            Store.SetInt(AgreedDayKey, SimulationClock.Day);
            Store.Save();

            // The law is told what was arranged, and is told here rather than left to read the
            // handshake above. A handshake can be walked away from and the police record must
            // not be: a player who calls the race off as the lights come on has called off the
            // race, not the police. See StreetPolice.NoteStake.
            StreetPolice.NoteStake(credits);
            return Reply.Agreed;
        }

        /// <summary>
        /// Walks away from a standing handshake. Costs nothing, because nothing was staked:
        /// there is no race to be a no-show for yet. A control rather than a trap, so a player
        /// who shook on a number they regret is not locked out of the yard until morning.
        /// </summary>
        public static void WalkAway()
        {
            Store.DeleteKey(AgreedRacerKey);
            Store.DeleteKey(AgreedStakeKey);
            Store.DeleteKey(AgreedDayKey);
            Store.Save();
        }

        // ------------------------------------------------------------------- what the screens say

        /// <summary>
        /// The coarse read of the car he turned up in, which is the clue the spec asks the ride
        /// to be. Stated against the paper's own cars rather than against figures typed here, so
        /// a re-priced catalogue re-words the tell instead of making it a lie.
        /// </summary>
        public static string RideTell(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return "";

            int value = RideValue(index);
            int cheapest = CheapestPaperCarValue;
            int dearest = DearestPaperCarValue;

            if (value <= cheapest)
                return "Worth less than anything in the paper.";
            if (value <= cheapest + (dearest - cheapest) / 3)
                return "A beater. Worth about what the cheap end of the paper asks.";
            if (value <= cheapest + (dearest - cheapest) * 2 / 3)
                return "A tidy street car. Mid-paper money.";
            return "Real money parked up. Top of the paper or better.";
        }

        /// <summary>
        /// The coarse read of the man, which is the half the car cannot give. Without it a
        /// player reads a price tag rather than an opponent, and the spec's "read the man and
        /// the car" is one word short.
        /// </summary>
        public static string NerveTell(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return "";

            int nerve = Clamp(racer.Nerve, 0, 1000);
            if (nerve < 300) return "Does not rate himself. Will take less than the car deserves.";
            if (nerve < 600) return "Knows what he has and asks about that.";
            if (nerve < 850) return "Carries himself like he is owed more than the car is worth.";
            return "Reckons he cannot be beaten. Wants paying like it.";
        }

        /// <summary>Both halves of the tell, as the page prints them.</summary>
        public static string Tell(int index) =>
            StreetHangout.At(index) == null
                ? ""
                : RideTell(index) + "  " + NerveTell(index);

        /// <summary>
        /// What this player has learned by being refused, or a line saying they have not asked
        /// yet. The sharp half of the tell, and the reason naming a number stops being a coin
        /// flip after the first standing.
        /// </summary>
        public static string KnownLine(int index)
        {
            if (StreetHangout.At(index) == null) return "";

            int low = KnownTooLow(index);
            int high = KnownTooHigh(index);
            if (low <= 0 && high <= 0) return "You have never named a number at him.";
            if (low > 0 && high > 0)
                return "He has laughed at " + low + " CR and called " + high +
                       " CR dreaming. It is somewhere between.";
            if (low > 0) return "He has laughed at " + low + " CR. It is more than that.";
            return "He has called " + high + " CR dreaming. It is less than that.";
        }

        /// <summary>What he says back, in his own words, for the notice slot.</summary>
        public static string ReplyLine(int index, Reply reply, int credits)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            string who = racer == null ? "He" : racer.Name;
            switch (reply)
            {
                case Reply.Agreed:
                    return who + " shakes on " + credits + " CR. You are racing him tonight.";
                case Reply.TooLow:
                    return who + " laughs at " + credits + " CR. Not worth his night.";
                case Reply.TooHigh:
                    return who + " refuses " + credits + " CR flat. He thinks you are dreaming.";
                case Reply.Broke:
                    return "You are holding " + ClassifiedsMarket.Credits + " CR. You cannot " +
                           "stake " + credits + " CR you have not got.";
                default:
                    return WhyNoHaggle(index) ?? (who + " is not talking numbers.");
            }
        }

        /// <summary>
        /// What the haggle says about itself under the rows: what a wager is here, what is
        /// still missing, and what the night's budget is. Stated rather than left to be
        /// discovered, because a handshake that leads to no race would otherwise read as a bug.
        /// </summary>
        public static string Notice(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return "";
            return "Name a number and he takes it or he does not. " + OffersLeftTonight(index) +
                   " of " + OffersPerNight + " offers left with him tonight. Nothing is staked " +
                   "yet: the race that settles a wager needs an opponent on the course, and " +
                   "there is not one in this build.";
        }

        /// <summary>The badge on the row in the yard, in two or three words.</summary>
        public static string StatusLabel(int index)
        {
            if (StreetHangout.At(index) == null) return "";
            if (AgreedRacerIndex == index) return "SHOOK ON IT";
            if (CanHaggle(index)) return "TALKING";
            if (StreetHangout.OpenNow && StreetHangout.IsHereTonight(index) &&
                StreetHangout.HasMet(index) && OffersLeftTonight(index) <= 0)
                return "DONE TALKING";
            return "";
        }

        // ------------------------------------------------------------------- housekeeping

        /// <summary>Forgets every haggle this save has had. For a test wanting a clean yard.</summary>
        public static void ClearRecord()
        {
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                Store.DeleteKey(RecordKey(i, "Low"));
                Store.DeleteKey(RecordKey(i, "High"));
                Store.DeleteKey(RecordKey(i, "Offers"));
                Store.DeleteKey(RecordKey(i, "OffersDay"));
            }
            WalkAway();
        }

        /// <summary>
        /// Every key a haggle writes, for a suite that has to put a real save back. Derived
        /// from the cast rather than listed, so a racer added to the yard cannot leave a key
        /// behind - the lesson the clock taught three runs ago, when four suites named its one
        /// key as a literal and would each have missed the second.
        /// </summary>
        public static string[] Keys()
        {
            var keys = new string[StreetHangout.Count * 4 + 3];
            int next = 0;
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                keys[next++] = RecordKey(i, "Low");
                keys[next++] = RecordKey(i, "High");
                keys[next++] = RecordKey(i, "Offers");
                keys[next++] = RecordKey(i, "OffersDay");
            }
            keys[next++] = AgreedRacerKey;
            keys[next++] = AgreedStakeKey;
            keys[next] = AgreedDayKey;
            return keys;
        }

        private static void SpendOffer(int index)
        {
            int made = OffersMadeTonight(index);
            WriteRecord(index, "Offers", made + 1);
            WriteRecord(index, "OffersDay", SimulationClock.Day);
        }

        private static int ReadRecord(int index, string field) =>
            StreetHangout.At(index) == null
                ? 0
                : Math.Max(0, Store.GetInt(RecordKey(index, field), 0));

        private static void WriteRecord(int index, string field, int value) =>
            Store.SetInt(RecordKey(index, field), value);

        // Keyed by the racer's id and never by his position in the cast, which is the exposure
        // nine runs have now flagged on part ownership: a cast is content, content gets
        // reordered, and a band learned about ORTIZ must not become a band learned about RAE.
        private static string RecordKey(int index, string field)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            return racer == null ? Prefix + field + ".nobody" : Prefix + field + "." + racer.Id;
        }

        private static int Clamp(int value, int low, int high) =>
            value < low ? low : value > high ? high : value;
    }
}
