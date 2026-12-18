using System;

namespace DripKings.MVP
{
    /// <summary>
    /// Car against car: what a racer in the yard will put his own car up against, which of the
    /// player's cars may be on the other side of it, and what happens to a player who stakes
    /// the only car they own.
    ///
    /// <para><b>The dead-end rule the item asks for is already answered, and not by this
    /// class.</b> The scope doc gives two ways out - "either refuse the stake when it's the
    /// player's last car, or guarantee a way back in" - and the second was built three runs ago
    /// without being called that. The starter car sits outside <see cref="CarOwnership"/>, is
    /// not property, cannot be sold, and is what a player lands in when their fleet empties;
    /// <see cref="DayWork"/> is relief work that opens below the price of the cheapest car in
    /// the paper and pays in the morning whatever the balance is. So a player who stakes their
    /// last car and loses is carless in the sense of owning nothing and is not stranded: they
    /// have a car to drive and a board that pays. That is why the stake is <b>allowed</b> on a
    /// last car rather than refused. Refusing it would have made the whole item unreachable for
    /// most of the beta, since a player owns exactly one car for a long time, and would have
    /// bought nothing: the hatch it was protecting is already open.</para>
    ///
    /// <para><b>What is refused is staking the starter car itself.</b> That is the car the rule
    /// above leans on, so putting it on the line is the one move that produces the dead end the
    /// doc is worried about - and it is also not the player's to lose.
    /// <see cref="CarOwnership.CanSell"/> already refuses it for the weaker reason that selling
    /// it would be free money; here the reason is the strong one.</para>
    ///
    /// <para><b>A pink slip is one-ended where a cash wager is closed at both ends, and that is
    /// a real difference rather than half a band.</b> <see cref="StreetWager"/> refuses a number
    /// that is too high because he would have to cover it - "two hundred, and he thinks you're
    /// dreaming" - and what is on his side of a slip is not a number he chooses but the one car
    /// he turned up in. He cannot be asked for more than he has, so there is nothing for him to
    /// refuse at the top: too little car is a refusal, too much car is a gift. The other end is
    /// closed by the player instead, and it is closed by arithmetic they can see.</para>
    ///
    /// <para><b>Which is why this page shows its numbers and the haggle hides its own.</b> The
    /// wager item's whole content is reading an opponent, so a figure on that screen would be
    /// the answer; the gate fails on a digit appearing in either tell. A slip's content is
    /// weighing a trade - this car of mine against that car of his - and a trade whose two
    /// sides are not priced is a coin flip played with the player's property. So both
    /// valuations are printed, to the credit, and the gate insists on it from both directions.
    /// The man is still read rather than looked up: how much car he demands comes off the same
    /// <see cref="StreetHangout.Racer.Nerve"/> the cash band uses, so the tells a player has
    /// already learned read true here too.</para>
    ///
    /// <para><b>No offer budget, deliberately, unlike the haggle.</b> Three offers a night
    /// exists to stop a hidden band being binary-searched. Nothing is hidden here: what he
    /// wants is on the screen, and the player's side of it is a car from a fleet they can
    /// count. A budget would be a rule with nothing to protect.</para>
    ///
    /// <para><b>One stake a night, across both kinds.</b> A cash handshake and a pink slip with
    /// the same man on the same night would be two stakes on one race, so each refuses while
    /// the other stands - see <see cref="StreetWager.WhyNoHaggle"/> for the other half of that
    /// guard.</para>
    ///
    /// <para><b>Nothing changes hands, and that matters more here than it did for cash.</b> A
    /// slip is settled by racing and no course in this build carries an opponent who can beat
    /// you, which the wager item found and the circuit item's closed money printer explains.
    /// Handing a car over on a handshake would be worse than paying a purse for merely
    /// finishing: it would move property. So a stake is recorded, is good for the night it was
    /// struck in, and settles nothing, and the gate asserts that a season of staking moves no
    /// car and no credit in either direction.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/>, so a suite can stake through a year of
    /// nights without the player's save being in the blast radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PinkSlip
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.PinkSlip.";

        /// <summary>Which racer the standing slip is with, by id. Empty when none.</summary>
        public const string StakedRacerKey = Prefix + "Staked.Racer";

        /// <summary>Which of the player's cars is on the line, by its own id.</summary>
        public const string StakedCarKey = Prefix + "Staked.Car";

        /// <summary>The night it was struck. A slip is good for its own night only.</summary>
        public const string StakedDayKey = Prefix + "Staked.Day";

        /// <summary>
        /// Which lane of the day/night table a slip belongs to: the yard's, by reference rather
        /// than named again. The cycle table's own row has said "wagers and pink slips" since
        /// the cycle item wrote it, so this item opens no lane and no second door.
        /// </summary>
        public const DayNightCycle.Activity Lane = StreetHangout.Lane;

        /// <summary>
        /// What share of his own car the most timid man in the yard wants to see on the other
        /// side, per mille. Under a thousand on purpose: a man who does not rate himself will
        /// put his car up against something worth less than it.
        /// </summary>
        public const int MinAcceptPerMille = 700;

        /// <summary>
        /// What the most confident one demands. Over a thousand, so somebody out there will not
        /// race you for an even trade and has to be out-carred. Nerve reads the same way it does
        /// for cash - more nerve, more wanted - which is what keeps one tell true of both stakes.
        /// </summary>
        public const int MaxAcceptPerMille = 1100;

        /// <summary>What a racer says back to a car.</summary>
        public enum Reply
        {
            /// <summary>
            /// He is not talking slips at all: the yard is shut, he is not out tonight, you have
            /// not met him, something is already staked, or you own no car. The zero value, so
            /// anything defaulted or unset reads as no deal rather than as a deal.
            /// </summary>
            NoDeal = 0,

            /// <summary>That is not a car you own. Nothing was said.</summary>
            NoCar = 1,

            /// <summary>
            /// The starter car. Not yours to lose, and the thing that catches a player who
            /// loses everything else - see the class note.
            /// </summary>
            LoanerCar = 2,

            /// <summary>Not enough car. He wants more on the line than that.</summary>
            TooLittleCar = 3,

            /// <summary>Slips are up. You are racing him tonight, car against car.</summary>
            Agreed = 4
        }

        private static ISimulationStore Store => SimulationStore.Current;

        // ------------------------------------------------------------------- the two cars

        /// <summary>
        /// What the car he turned up in is worth, in whole credits. Read from
        /// <see cref="StreetWager.RideValue"/> rather than worked out again, because a car
        /// cannot be worth one number when it is being bet against and another when it is being
        /// bet for - which is exactly why the valuation takes a whole car description and reads
        /// nothing.
        /// </summary>
        public static int OpponentCarValue(int index) => StreetWager.RideValue(index);

        /// <summary>
        /// What share of his own car he wants to see on the other side, per mille. Nerve off the
        /// cast row, exactly as <see cref="StreetWager.AskPerMilleOf"/> reads it, so a player who
        /// has learned that COLTON carries himself like he is owed more does not learn it twice.
        /// </summary>
        public static int AcceptPerMilleOf(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return 0;
            int nerve = Clamp(racer.Nerve, 0, 1000);
            return MinAcceptPerMille +
                   (MaxAcceptPerMille - MinAcceptPerMille) * nerve / 1000;
        }

        /// <summary>
        /// The least car he will race, in whole credits. Floors at one credit for a racer whose
        /// car prices out at nothing, so a bar is never an open-ended "anything will do".
        /// </summary>
        public static int RequiredValueOf(int index)
        {
            int his = OpponentCarValue(index);
            if (his <= 0) return 0;
            int wanted = (int)((long)his * AcceptPerMilleOf(index) / 1000L);
            return Math.Max(1, wanted);
        }

        /// <summary>
        /// What one of the player's cars is worth on the line: the one valuation every system
        /// shares, at full value rather than at <see cref="CarValuation.SellBackPrice"/>. There
        /// is no dealer in a dark yard, so there is no dealer's margin to take out - the 30%
        /// spread exists to stop the escape hatch being an income and has nothing to say about
        /// two men swapping cars.
        ///
        /// <para>A car being driven carries its fitted parts, because
        /// <see cref="CarOwnership.Describe"/> counts them against whichever car that is. So
        /// staking the car you are sitting in puts more on the line than staking the same car
        /// while sitting in another - which is correct, and is the arithmetic selling one back
        /// already uses.</para>
        /// </summary>
        public static int StakeValueOf(string carId) =>
            string.IsNullOrEmpty(carId) ? 0 : CarOwnership.ValueOf(carId);

        /// <summary>Whether this is a car the player could put up at all.</summary>
        public static bool CanStakeCar(string carId) =>
            !string.IsNullOrEmpty(carId) && CarOwnership.Owns(carId);

        /// <summary>Whether this car clears that racer's bar.</summary>
        public static bool ClearsBar(int index, string carId) =>
            CanStakeCar(carId) && OpponentCarValue(index) > 0 &&
            StakeValueOf(carId) >= RequiredValueOf(index);

        /// <summary>
        /// Whether putting this car up means putting up everything the player owns. The one fact
        /// <see cref="WarningLine"/> is written from, and the case the scope doc asks to have an
        /// answer for before anything else about this item is built.
        /// </summary>
        public static bool IsLastOwnedCar(string carId) =>
            CanStakeCar(carId) && CarOwnership.Count == 1;

        /// <summary>
        /// Which car the slip page should open on, as a place in the roster, or -1 when the
        /// player owns none. The cheapest car that clears his bar, because a player who puts up
        /// more car than he asked for has given away the difference for nothing; the dearest car
        /// they own when nothing clears it, so the page opens on how short they are rather than
        /// on whichever row happens to be first.
        /// </summary>
        public static int SuggestedCarIndex(int index)
        {
            int best = -1;
            int bestValue = int.MaxValue;
            int dearest = -1;
            int dearestValue = -1;

            for (int i = 0; i < CarOwnership.Count; i++)
            {
                string id = CarOwnership.IdAt(i);
                int worth = StakeValueOf(id);
                if (worth > dearestValue)
                {
                    dearestValue = worth;
                    dearest = i;
                }
                if (ClearsBar(index, id) && worth < bestValue)
                {
                    bestValue = worth;
                    best = i;
                }
            }

            return best >= 0 ? best : dearest;
        }

        // --------------------------------------------------------------- the standing stake

        /// <summary>
        /// The racer a standing slip is with, or -1. A slip counts only while it names somebody
        /// in the cast, was struck tonight, and the car it put up is still the player's: a night
        /// ending cancels it the way a circuit entry expires with its day, and a car sold out
        /// from under a stake cancels it rather than leaving a save pointing at property that
        /// has gone.
        /// </summary>
        public static int StakedRacerIndex
        {
            get
            {
                int index = StreetHangout.IndexOf(Store.GetString(StakedRacerKey, ""));
                if (index < 0) return -1;
                if (Store.GetInt(StakedDayKey, 0) != SimulationClock.Day) return -1;
                return CanStakeCar(Store.GetString(StakedCarKey, "")) ? index : -1;
            }
        }

        /// <summary>Which car is on the line, or empty when no slip stands.</summary>
        public static string StakedCarId =>
            StakedRacerIndex >= 0 ? Store.GetString(StakedCarKey, "") : "";

        /// <summary>Whether a slip stands tonight.</summary>
        public static bool HasStake => StakedRacerIndex >= 0;

        /// <summary>What the car on the line is worth.</summary>
        public static int StakedValue => StakeValueOf(StakedCarId);

        // ------------------------------------------------------------------- the rules

        /// <summary>Whether this racer will talk slips at all right now.</summary>
        public static bool CanOffer(int index) => WhyNoSlip(index) == null;

        /// <summary>
        /// Why he will not talk slips, or null when he will. One line in the cue register: what
        /// is true, not what to do about it. The clock's half comes from
        /// <see cref="DayNightCycle.WhyShut"/> rather than being worded again here.
        /// </summary>
        public static string WhyNoSlip(int index)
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

            int standing = StakedRacerIndex;
            if (standing == index)
                return CarOwnership.NameOf(StakedCarId) + " is already up against " +
                       racer.Name + " tonight.";
            if (standing >= 0)
                return "Your car is already on the line against " +
                       StreetHangout.At(standing).Name + " tonight.";

            if (StreetWager.HasAgreement)
                return "You have already shaken on money tonight. One stake a night.";

            if (!CarOwnership.OwnsAnyCar)
                return "You own no car to put up. The one you drive is not yours to lose.";

            if (OpponentCarValue(index) <= 0)
                return racer.Name + " has nothing worth racing for.";

            return null;
        }

        /// <summary>
        /// Puts one of the player's cars up against his, and returns what he says back.
        ///
        /// <para>Nothing is spent, nothing is learned and no budget is touched, whatever the
        /// answer. See the class note: there is no hidden band to be searched out here, so there
        /// is nothing for a limit to protect.</para>
        ///
        /// <para>No car moves, in either direction. A slip is settled by racing and nobody on
        /// any course in this build can beat you.</para>
        /// </summary>
        public static Reply Offer(int index, string carId)
        {
            if (!CanOffer(index)) return Reply.NoDeal;
            if (string.IsNullOrEmpty(carId)) return Reply.LoanerCar;
            if (!CarOwnership.Owns(carId)) return Reply.NoCar;
            if (StakeValueOf(carId) < RequiredValueOf(index)) return Reply.TooLittleCar;

            Store.SetString(StakedRacerKey, StreetHangout.At(index).Id);
            Store.SetString(StakedCarKey, carId);
            Store.SetInt(StakedDayKey, SimulationClock.Day);
            Store.Save();

            // The law is told what is on the line, for the reason StreetWager.Offer gives, and
            // a whole car is most of what it takes to be noticed: the biggest stake in the game
            // is the one that brings the police, which is the shape this is meant to have.
            StreetPolice.NoteStake(StakeValueOf(carId));
            return Reply.Agreed;
        }

        /// <summary>
        /// Takes the car back off the line. Costs nothing, because nothing is settled by it:
        /// there is no race to be a no-show for yet. A control rather than a trap, exactly as
        /// <see cref="StreetWager.WalkAway"/> is.
        /// </summary>
        public static void WalkAway()
        {
            Store.DeleteKey(StakedRacerKey);
            Store.DeleteKey(StakedCarKey);
            Store.DeleteKey(StakedDayKey);
            Store.Save();
        }

        // --------------------------------------------------------- what the screens say

        /// <summary>
        /// What he is putting up, to the credit. Digits on purpose, and the gate insists on
        /// them: a trade priced on one side only is the coin flip this item exists to replace.
        /// </summary>
        public static string HisSideLine(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return "";
            return racer.Ride + " - valued at " + OpponentCarValue(index) + " CR.";
        }

        /// <summary>What he demands to see against it, to the credit.</summary>
        public static string AskLine(int index)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            if (racer == null) return "";
            return racer.Name + " wants " + RequiredValueOf(index) +
                   " CR of car on the other side.";
        }

        /// <summary>
        /// The trade in one line: both cars, both prices, and whether it clears. The one place a
        /// player can see what they are giving up against what they are playing for.
        /// </summary>
        public static string TradeLine(int index, string carId)
        {
            if (StreetHangout.At(index) == null) return "";
            if (!CanStakeCar(carId)) return "You have nothing of your own to put up.";

            string head = CarOwnership.NameOf(carId) + " at " + StakeValueOf(carId) +
                          " CR against his at " + OpponentCarValue(index) + " CR.";
            return ClearsBar(index, carId)
                ? head + " He will race that."
                : head + " He wants " + RequiredValueOf(index) + " CR before he will.";
        }

        /// <summary>
        /// What losing this car would actually cost, which is the rule the scope doc asks to
        /// have settled. Said before the stake rather than discovered after it, and said as a
        /// fact about the save rather than as a warning not to: a player is allowed to put their
        /// last car up, and is told what is on the other side of that.
        /// </summary>
        public static string WarningLine(string carId)
        {
            if (!CanStakeCar(carId)) return "";
            if (!IsLastOwnedCar(carId))
                return "Lose it and you keep the other " + (CarOwnership.Count - 1) +
                       " you own.";
            return "It is the only car you own. Lose it and you are back in the " +
                   CarOwnership.StarterCarName + ", which nobody can take off you, with the " +
                   "day-work board still paying in the morning.";
        }

        /// <summary>
        /// What the slip page says about itself: how it is priced, and what is still missing.
        /// Stated rather than left to be discovered, because a stake that leads to no race would
        /// otherwise read as a bug - the same call the haggle's notice makes.
        /// </summary>
        public static string Notice(int index)
        {
            if (StreetHangout.At(index) == null) return "";
            return "Slips are compared, not guessed: both cars are priced above. No car changes " +
                   "hands yet - the race that settles a slip needs an opponent on the course, " +
                   "and there is not one in this build.";
        }

        /// <summary>The badge beside the slip route, in two or three words.</summary>
        public static string StatusLabel(int index)
        {
            if (StreetHangout.At(index) == null) return "";
            if (StakedRacerIndex == index) return "SLIPS UP";
            return CanOffer(index) ? "SLIPS OPEN" : "";
        }

        /// <summary>What he says back, in his own words, for the notice slot.</summary>
        public static string ReplyLine(int index, Reply reply, string carId)
        {
            StreetHangout.Racer racer = StreetHangout.At(index);
            string who = racer == null ? "He" : racer.Name;
            switch (reply)
            {
                case Reply.Agreed:
                    return who + " looks it over and nods. " + CarOwnership.NameOf(carId) +
                           " is on the line against his, tonight.";
                case Reply.TooLittleCar:
                    return who + " looks at " + CarOwnership.NameOf(carId) +
                           " and shakes his head. He wants " + RequiredValueOf(index) +
                           " CR of car, not " + StakeValueOf(carId) + ".";
                case Reply.LoanerCar:
                    return "The " + CarOwnership.StarterCarName + " is not yours to lose, and " +
                           "it is what catches you when everything else is gone.";
                case Reply.NoCar:
                    return "That is not a car you own.";
                default:
                    return WhyNoSlip(index) ?? (who + " is not talking slips.");
            }
        }

        // ------------------------------------------------------------------- housekeeping

        /// <summary>Forgets any standing slip. For a test wanting a clean yard.</summary>
        public static void ClearRecord() => WalkAway();

        /// <summary>Every key a slip writes, for a suite that has to put a real save back.</summary>
        public static string[] Keys() =>
            new[] { StakedRacerKey, StakedCarKey, StakedDayKey };

        private static int Clamp(int value, int low, int high) =>
            value < low ? low : value > high ? high : value;
    }
}
