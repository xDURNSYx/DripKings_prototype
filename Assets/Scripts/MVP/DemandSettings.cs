using System;

namespace DripKings.MVP
{
    /// <summary>
    /// Every number the NPC demand model is tuned with, in one serializable object.
    ///
    /// The spec is explicit about this: tuning a demand model means changing these numbers
    /// dozens of times, and a constant buried in the scoring code is a number nobody changes.
    /// So the weights, the shop's own prices, the gates and the reputation deltas all live
    /// here, as public fields on a <see cref="SerializableAttribute"/> class, which means the
    /// whole set round-trips through JSON and can later be an inspector object or a tuning
    /// sweep without the scoring code moving.
    ///
    /// Weights are relative, not percentages. A score is the weighted average over whatever
    /// they sum to, so one factor can be raised without rescaling the other four. The defaults
    /// happen to sum to 100, which makes them easy to read as shares.
    ///
    /// In-game credits only. These numbers price NPC trade inside the simulation; there is no
    /// exchange, no convertibility and no real-world value anywhere in it.
    /// </summary>
    [Serializable]
    public class DemandSettings
    {
        /// <summary>Upper bound on any one factor weight.</summary>
        public const int MaxWeight = 1000;

        /// <summary>Upper bound on a price or cost expressed as a share of retail.</summary>
        public const int MaxPercentOfRetail = 1000;

        /// <summary>Upper bound on the wait a customer will be asked to tolerate.</summary>
        public const int MaxWaitDaysLimit = 365;

        /// <summary>Upper bound on bays; one is the minimum, since no bays means no work done.</summary>
        public const int MaxBayCount = 99;

        /// <summary>Upper bound on how long a customer's own return interval may be.</summary>
        public const int MaxReturnIntervalLimit = 365;

        /// <summary>Upper bound on the forecourt's catchment.</summary>
        public const int MaxStationFleetSize = 999;

        /// <summary>Upper bound on pumps; one is the minimum, since no pump means no trade.</summary>
        public const int MaxStationPumpCount = 99;

        // The five factors from the spec's table. Reputation is weighted as heavily as price
        // because it is the only one that produces repeat business, which is the whole question.
        public int PriceWeight = 30;
        public int StockWeight = 20;
        public int TrafficWeight = 10;
        public int TurnaroundWeight = 10;
        public int ReputationWeight = 30;

        // The shop's own numbers, as a share of the catalog's retail baseline of 60 / 85 / 110.
        // 100 means the shop charges retail; 75 is what the shop pays for the part, matching the
        // wholesale discount the market already applies to a shop owner.
        public int ShopPricePercentOfRetail = 100;
        public int CostPercentOfRetail = 75;

        // Gates. A customer refused by one of these never reaches the weighted score, and the
        // refusal is what gets written as the lost-sale row's reason.
        public int MaxPricePercentOfRetail = 150;
        public int MaxWaitDays = 2;
        public int BuyThreshold = 40;

        /// <summary>Jobs the shop can finish in one in-game day. Queueing is jobs against bays.</summary>
        public int BayCount = 2;

        // Reputation is 0 to 100 per customer: where a customer the shop has never served
        // starts, and how a sale, a lost sale and a long wait move it.
        public int StartingReputation = 50;
        public int ReputationGainOnSale = 10;
        public int ReputationLossOnLostSale = 15;
        public int ReputationLossPerWaitDay = 5;

        // How a regular's return is timed, and when it stops being a regular at all. A
        // customer that has joined the clientele comes back every N days, N drawn once for
        // that customer inside this band, and leaves the clientele for good when its
        // reputation falls below the floor. These two numbers are what bound the active
        // clientele: without them a returning customer is a lottery ticket in a pool that
        // grows forever, and a growing pool dilutes the chance of seeing anyone twice until
        // the repeat-visit rate decays to nothing whatever the weights say.
        //
        // The floor sits above StartingReputation less ReputationLossOnLostSale on purpose:
        // at the defaults one refusal (50 to 35) is enough to lose a customer, while one sale
        // (50 to 60) keeps it. That churn is what replaces a saturated clientele with fresh
        // traffic, so the repeat-visit rate reads the shop's service rather than its age.
        public int MinReturnIntervalDays = 3;
        public int MaxReturnIntervalDays = 10;
        public int LoyaltyReputationFloor = 40;

        // How the three state factors turn shop state into a 0 to 100 sub-score. Stock four deep
        // scores full marks, ten arrivals a day reads as a prime site, and each day of waiting
        // costs thirty points of appeal.
        public int StockScorePerUnit = 25;
        public int TrafficScorePerArrival = 10;
        public int TurnaroundScorePerWaitDay = 30;

        // The forecourt's own numbers. They live here rather than in GasStation because the
        // spec's rule is one settings object for the whole demand model, and because the two
        // businesses share the five weights, the buy threshold, the reputation deltas and the
        // loyalty floor: those are the model, not the shop. What is here is only what a
        // forecourt has and a parts shop does not.
        //
        // Note which number is deliberately NOT here: the wholesale share. A forecourt buys
        // its fuel at CostPercentOfRetail of the pump price, the same share the shop pays for
        // a part, because it is the same question - what an owner pays for what they sell -
        // and two spellings of one share is one chance for a resale floor to drift above a
        // purchase price, which is the trap WholesalePartPrice was split out to avoid.
        //
        // The catchment is a population of motorists rather than arrivals a day: a tank
        // empties on its own, so arrivals are derived from the fleet and the refuel band
        // rather than set. See GasStation.ExpectedArrivalsPerDay.
        public int StationFleetSize = 60;
        public int StationPumpCount = 2;
        public int StationPricePercentOfPump = 100;
        public int StationMaxPricePercentOfPump = 150;
        public int StationMinRefuelDays = 3;
        public int StationMaxRefuelDays = 8;

        /// <summary>What the five weights sum to. A score is divided by this, never by 100.</summary>
        public int WeightTotal =>
            PriceWeight + StockWeight + TrafficWeight + TurnaroundWeight + ReputationWeight;

        /// <summary>
        /// Whether this set can be used as it stands. Checked on the way in and on the way out
        /// of the save, so a hand-edited or half-written settings blob is replaced by the
        /// defaults rather than quietly skewing a tuning run.
        /// </summary>
        public bool IsValid =>
            InRange(PriceWeight, 0, MaxWeight) &&
            InRange(StockWeight, 0, MaxWeight) &&
            InRange(TrafficWeight, 0, MaxWeight) &&
            InRange(TurnaroundWeight, 0, MaxWeight) &&
            InRange(ReputationWeight, 0, MaxWeight) &&
            WeightTotal >= 1 &&
            InRange(ShopPricePercentOfRetail, 1, MaxPercentOfRetail) &&
            InRange(CostPercentOfRetail, 0, MaxPercentOfRetail) &&
            InRange(MaxPricePercentOfRetail, 1, MaxPercentOfRetail) &&
            InRange(MaxWaitDays, 0, MaxWaitDaysLimit) &&
            InRange(BuyThreshold, 0, 100) &&
            InRange(BayCount, 1, MaxBayCount) &&
            InRange(StartingReputation, 0, 100) &&
            InRange(ReputationGainOnSale, 0, 100) &&
            InRange(ReputationLossOnLostSale, 0, 100) &&
            InRange(ReputationLossPerWaitDay, 0, 100) &&
            InRange(MinReturnIntervalDays, 1, MaxReturnIntervalLimit) &&
            InRange(MaxReturnIntervalDays, 1, MaxReturnIntervalLimit) &&
            MaxReturnIntervalDays >= MinReturnIntervalDays &&
            InRange(LoyaltyReputationFloor, 0, 100) &&
            InRange(StockScorePerUnit, 0, 100) &&
            InRange(TrafficScorePerArrival, 0, 100) &&
            InRange(TurnaroundScorePerWaitDay, 0, 100) &&
            InRange(StationFleetSize, 0, MaxStationFleetSize) &&
            InRange(StationPumpCount, 1, MaxStationPumpCount) &&
            InRange(StationPricePercentOfPump, 1, MaxPercentOfRetail) &&
            InRange(StationMaxPricePercentOfPump, 1, MaxPercentOfRetail) &&
            InRange(StationMinRefuelDays, 1, MaxReturnIntervalLimit) &&
            InRange(StationMaxRefuelDays, 1, MaxReturnIntervalLimit) &&
            StationMaxRefuelDays >= StationMinRefuelDays;

        /// <summary>A detached copy, so a caller tuning one number cannot alter live settings.</summary>
        public DemandSettings Copy() => (DemandSettings)MemberwiseClone();

        private static bool InRange(int value, int low, int high) => value >= low && value <= high;
    }
}
