#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the second business a player can own: the forecourt, and the trade that passes it.
    ///
    /// <para><b>The item's two words are held as two separate properties.</b> "Purchasable" is
    /// a price and a refusal, and the way it breaks is quietly - a business bought for nothing,
    /// bought twice, or bought and then unusable. "With its own demand" is a loop, and the way
    /// it breaks is by looking like one: a revenue line with no customers behind it, which is
    /// precisely the false success the demand doc warns about and which this project has
    /// already produced once from a uniform draw.</para>
    ///
    /// <para><b>So the payback is run rather than computed.</b> The long section buys the
    /// station on an isolated store and then lives with it - day after day, refilling out of
    /// takings - until cumulative margin covers what it cost. Two figures multiplied would
    /// pass on a build where no motorist ever pulled in; this fails unless trade actually
    /// happened.</para>
    ///
    /// <para><b>And the honest half is checked against the dishonest one.</b> The demand doc
    /// calls the capture rate the honesty check: a forecourt with one fill left in the ground
    /// and a fat margin shows a beautiful curve while turning nine motorists away in ten. So a
    /// station kept stocked is run beside one left dry for the same span, and the stocked one
    /// has to capture more trade and lose fewer regulars. A suite that only read the payback
    /// would pass both.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate()"/>, and the player's own
    /// balance and forecourt keys are checked at the end to be exactly where they were.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class GasStationSmokeTests
    {
        /// <summary>
        /// How many days the forecourt is given to pay for itself before it is called a
        /// business that does not. Far past the span the defaults need, which is the point:
        /// the bound rules out a station that never pays back, not one that is slow.
        /// </summary>
        private const int PaybackDayBound = 150;

        /// <summary>The span the stocked and the dry forecourt are each run for.</summary>
        private const int ComparisonDays = 60;

        /// <summary>
        /// The figures the two long runs actually produced, carried into the marker line.
        /// A suite that only asserted properties would leave the owner reading a green gate
        /// and still not knowing what the forecourt earns, which is the question the item was
        /// put on the queue to answer.
        /// </summary>
        private static string findings = string.Empty;

        [MenuItem("Drip Kings/MVP/Run Gas Station Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);
            string[] stationKeys = GasStation.Keys();
            var hadKey = new bool[stationKeys.Length];
            var savedKey = new int[stationKeys.Length];
            for (int i = 0; i < stationKeys.Length; i++)
            {
                hadKey[i] = PlayerPrefs.HasKey(stationKeys[i]);
                savedKey[i] = PlayerPrefs.GetInt(stationKeys[i], -1);
            }

            int assertions = 0;
            findings = string.Empty;
            try
            {
                TheForecourt(ref assertions);
                BuyingIt(ref assertions);
                TheTank(ref assertions);
                OneFill(ref assertions);
                TheGates(ref assertions);
                ADayOfTrade(ref assertions);
                TheClockSettles(ref assertions);
                ItPaysForItself(ref assertions);
                StockedAgainstDry(ref assertions);
                TheCatchment(ref assertions);
                Screens(ref assertions);

                bool keysIntact = true;
                for (int i = 0; i < stationKeys.Length; i++)
                    keysIntact &= PlayerPrefs.HasKey(stationKeys[i]) == hadKey[i] &&
                                  PlayerPrefs.GetInt(stationKeys[i], -1) == savedKey[i];
                Assert(keysIntact &&
                       PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance and forecourt keys are exactly where they were: " +
                    "every credit in this suite moved inside an isolated store", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_STATION_PASS: " + assertions + " assertions passed. " +
                    findings);
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_STATION_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // --------------------------------------------------------------------- the place

        /// <summary>
        /// The forecourt's own arithmetic, before any save state is involved: what it holds,
        /// what it pays, what it asks, and what it costs to take on.
        /// </summary>
        private static void TheForecourt(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                Assert(GasStation.TankCapacityLitres ==
                       GasStation.TankFills * GasStation.LitresPerFill,
                    "the tank's litres and its fills are one figure, not two", ref count);
                Assert(GasStation.TankFills > 1,
                    "a tank holds more than one fill, or there is no stock to run down",
                    ref count);

                int wholesale = GasStation.WholesaleCostPerFill;
                int price = GasStation.PricePerFill;
                Assert(wholesale > 0, "fuel costs the forecourt something", ref count);
                Assert(price > wholesale,
                    "the forecourt asks more than it pays, or there is no business here at all",
                    ref count);
                Assert(GasStation.MarginPerFill == price - wholesale,
                    "the margin is the difference and nothing else", ref count);

                Assert(GasStation.FullTankCost == wholesale * GasStation.TankFills,
                    "a tank of fuel is priced a fill at a time", ref count);
                Assert(GasStation.PurchasePrice ==
                       ClassifiedsMarket.MechanicShopPrice + GasStation.FullTankCost,
                    "the station is priced as the garage plus the fuel in the ground, so it " +
                    "moves if either does", ref count);
                Assert(GasStation.PurchasePrice > ClassifiedsMarket.MechanicShopPrice,
                    "the second business costs more than the first", ref count);

                // A fill is small money beside the cheapest thing in the paper. Asserted
                // against the catalogue rather than stated as a comment, so re-pricing the
                // paper is told what it broke.
                int cheapestPart = int.MaxValue;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int retail = ClassifiedsMarket.RetailPartPrice(i);
                    if (retail < cheapestPart) cheapestPart = retail;
                }
                Assert(GasStation.PumpPricePerFill < cheapestPart,
                    "a tankful is small money beside the cheapest listing in the paper",
                    ref count);

                Assert(GasStation.DailyFillCapacity > 0,
                    "the pumps can put something through in a day", ref count);
                Assert(GasStation.ExpectedArrivalsPerDay > 0,
                    "somebody passes this site", ref count);
                Assert(GasStation.ExpectedArrivalsPerDay <= GasStation.DailyFillCapacity,
                    "a settled day's trade fits through the pumps, or the forecourt turns " +
                    "away its own catchment for ever", ref count);

                // The board is the floor under the economy and is deliberately not a route to
                // property. Read before anything is bought, as the skill item learned to do.
                Assert(DayWork.HighestReachableBalance < GasStation.PurchasePrice,
                    "relief work alone can never buy the station, as it can never buy the shop",
                    ref count);

                Assert(GasStation.LossNoFuel != GasStation.LossForecourtBusy &&
                       GasStation.LossNoFuel != GasStation.LossPriceTooHigh &&
                       GasStation.LossNoFuel != GasStation.LossLowInterest &&
                       GasStation.LossNoFuel != GasStation.LossTillFull &&
                       GasStation.LossForecourtBusy != GasStation.LossPriceTooHigh &&
                       GasStation.LossForecourtBusy != GasStation.LossLowInterest &&
                       GasStation.LossForecourtBusy != GasStation.LossTillFull &&
                       GasStation.LossPriceTooHigh != GasStation.LossLowInterest &&
                       GasStation.LossPriceTooHigh != GasStation.LossTillFull &&
                       GasStation.LossLowInterest != GasStation.LossTillFull,
                    "every reason a fill is lost names itself, so the capture rate can be read " +
                    "apart from the reasons behind it", ref count);
            }
        }

        // ------------------------------------------------------------------- the purchase

        /// <summary>
        /// Taking it on: what it costs, what arrives with it, and what it refuses. The
        /// "purchasable" half of the item.
        /// </summary>
        private static void BuyingIt(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();

                Assert(!GasStation.OwnsStation, "a fresh save owns no forecourt", ref count);
                Assert(!GasStation.TryBuy(),
                    "a station cannot be bought on an empty balance", ref count);
                Assert(!GasStation.OwnsStation, "and a refused purchase changes nothing",
                    ref count);

                int price = GasStation.PurchasePrice;
                ClassifiedsMarket.Receive(price - 1);
                Assert(!GasStation.TryBuy(),
                    "nor one credit short of the asking price", ref count);
                Assert(ClassifiedsMarket.Credits == price - 1,
                    "and that refusal spent nothing", ref count);

                ClassifiedsMarket.Receive(1);
                Assert(GasStation.TryBuy(), "the station is bought at its asking price",
                    ref count);
                Assert(GasStation.OwnsStation, "and the save says so afterwards", ref count);
                Assert(ClassifiedsMarket.Credits == 0,
                    "the purchase took exactly the asking price", ref count);
                Assert(GasStation.FillsInTank == GasStation.TankFills,
                    "a bought station arrives with the tank the price paid for; an owner who " +
                    "could not afford to fill it would be standing in a dead end", ref count);

                ClassifiedsMarket.Receive(price);
                Assert(!GasStation.TryBuy(), "it cannot be bought twice", ref count);
                Assert(ClassifiedsMarket.Credits == price,
                    "and the second attempt spent nothing", ref count);

                Assert(GasStation.LastTradedDay == SimulationClock.Day,
                    "its trading record starts today, so the days before it changed hands are " +
                    "never settled", ref count);
                Assert(GasStation.SettleDueDays() == 0,
                    "and nothing is owed on the day it was bought", ref count);
            }
        }

        // ----------------------------------------------------------------------- the tank

        /// <summary>Buying fuel into the ground: the cost, the refusals, and the part tank.</summary>
        private static void TheTank(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();

                Assert(!GasStation.TryRefill(1),
                    "a forecourt nobody owns takes no delivery", ref count);

                Own();
                Assert(GasStation.FillsMissing == 0, "a new station's tank is full", ref count);
                Assert(!GasStation.TryRefill(1),
                    "a full tank has no room for another fill", ref count);
                Assert(GasStation.RefillLabel.Length == 0,
                    "and no button offers one", ref count);

                DrainTank();
                Assert(GasStation.FillsInTank == 0, "the tank can be run dry", ref count);
                Assert(GasStation.FillsMissing == GasStation.TankFills,
                    "and a dry tank has room for all of it", ref count);

                Assert(!GasStation.TryRefill(0) && !GasStation.TryRefill(-1),
                    "a delivery of nothing is refused rather than quietly ignored", ref count);
                Assert(!GasStation.TryRefill(GasStation.TankFills + 1),
                    "and one the tank cannot hold is refused rather than clamped", ref count);

                int wholesale = GasStation.WholesaleCostPerFill;
                SetBalance(wholesale * 3);
                Assert(!GasStation.TryRefill(GasStation.TankFills),
                    "a full delivery the balance will not cover is refused", ref count);
                Assert(ClassifiedsMarket.Credits == wholesale * 3,
                    "and spends nothing when it is", ref count);

                Assert(GasStation.AffordableRefillFills == 3,
                    "a thin balance offers the fills it can actually buy", ref count);
                Assert(GasStation.TryRefillToFull(),
                    "a part tank is bought rather than refused; an owner whose takings are " +
                    "under a tankful has to have a way back", ref count);
                Assert(GasStation.FillsInTank == 3 && ClassifiedsMarket.Credits == 0,
                    "and the part delivery is exactly what was paid for", ref count);

                SetBalance(GasStation.RefillCostFor(GasStation.FillsMissing));
                Assert(GasStation.TryRefillToFull() && GasStation.FillsInTank ==
                       GasStation.TankFills && ClassifiedsMarket.Credits == 0,
                    "and a balance that covers the rest fills it to the top", ref count);
            }
        }

        // ----------------------------------------------------------------------- one fill

        /// <summary>One motorist, one fill: the money, the fuel, the row and the opinion.</summary>
        private static void OneFill(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();
                SetBalance(0);

                int day = SimulationClock.Day;
                GasStation.Row row;
                Assert(!GasStation.TryServe(0, day, out row),
                    "an id below the catchment is not a motorist", ref count);
                Assert(!GasStation.TryServe(GasStation.FleetSize + GasStation.FirstMotoristId,
                        day, out row),
                    "nor one above it", ref count);
                Assert(!GasStation.TryServe(GasStation.FirstMotoristId,
                        SimulationClock.FirstDay - 1, out row),
                    "nor is a day before the first day a day of trade", ref count);
                Assert(GasStation.RowCount == 0,
                    "and none of those refusals wrote a row", ref count);

                int id = GasStation.FirstMotoristId;
                int fillsBefore = GasStation.FillsInTank;
                int price = GasStation.PricePerFill;
                int wholesale = GasStation.WholesaleCostPerFill;

                Assert(GasStation.TryServe(id, day, out row), "a motorist is served", ref count);
                Assert(row.Sold && row.Event == GasStation.EventFill,
                    "and the row says it bought", ref count);
                Assert(row.Litres == GasStation.LitresPerFill,
                    "a fill is a tankful of litres, not a litre", ref count);
                Assert(row.Price == price && row.Cost == wholesale &&
                       row.Margin == price - wholesale,
                    "the row carries what was charged, what it cost and the difference",
                    ref count);
                Assert(row.LossReason.Length == 0, "and no reason, because nothing was lost",
                    ref count);
                Assert(row.MotoristLabel == GasStation.LabelFor(id),
                    "the row names the motorist, which is what makes a repeat visit readable",
                    ref count);

                Assert(ClassifiedsMarket.Credits == price,
                    "the forecourt was paid the asking price", ref count);
                Assert(GasStation.FillsInTank == fillsBefore - 1,
                    "and handed over exactly one fill", ref count);
                Assert(GasStation.ServedOn(day) == 1, "one pump-full went through today",
                    ref count);
                Assert(GasStation.FillsFor(id) == 1, "the motorist has filled up here once",
                    ref count);
                Assert(GasStation.ReputationFor(id) > GasStation.Settings.StartingReputation,
                    "and thinks better of the place than a stranger would", ref count);
                Assert(GasStation.NextVisitDayFor(id) == day + GasStation.RefuelIntervalFor(id),
                    "its next visit is booked on its own interval, because a tank empties on " +
                    "its own; the return edge here is structural, not a lottery", ref count);
                Assert(GasStation.NetMargin == row.Margin && GasStation.FillCount == 1 &&
                       GasStation.LostFillCount == 0,
                    "and the log reads back as one fill and nothing lost", ref count);
            }
        }


        // ---------------------------------------------------------------------- the gates

        /// <summary>
        /// Each way a fill is lost, got through the real verbs and named in the row. The
        /// lost-sale row is the most useful event in the system - demand you failed to capture
        /// is invisible unless you record it - so every gate is reached rather than assumed.
        /// </summary>
        private static void TheGates(ref int count)
        {
            DryGround(ref count);
            BusyForecourt(ref count);
            DearFuel(ref count);
            NoAppeal(ref count);
        }

        private static void DryGround(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();
                DrainTank();
                SetBalance(0);

                GasStation.Row row;
                int id = GasStation.FirstMotoristId;
                int before = GasStation.ReputationFor(id);
                Assert(GasStation.TryServe(id, SimulationClock.Day, out row),
                    "a motorist still pulls in at a dry forecourt; the visit happened",
                    ref count);
                Assert(!row.Sold && row.Event == GasStation.EventLostFill &&
                       row.LossReason == GasStation.LossNoFuel,
                    "and the row records what was not sold and why", ref count);
                Assert(row.Price == 0 && row.Cost == 0 && row.Margin == 0 && row.Litres == 0,
                    "no money and no litres on a lost fill", ref count);
                Assert(ClassifiedsMarket.Credits == 0, "and nothing reached the till", ref count);
                Assert(GasStation.ReputationFor(id) < before,
                    "the motorist thinks less of the place for it", ref count);
            }
        }

        private static void BusyForecourt(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();

                DemandSettings tuned = GasStation.Settings;
                tuned.StationPumpCount = 1;
                Assert(ShopDemand.SaveSettings(tuned),
                    "one pump is a valid forecourt", ref count);

                int capacity = GasStation.DailyFillCapacity;
                Assert(capacity > 0 && capacity < GasStation.TankFills,
                    "a day's capacity is smaller than the tank, or the pumps can never bind",
                    ref count);

                int day = SimulationClock.Day;
                GasStation.Row row;
                for (int i = 0; i < capacity; i++)
                {
                    int id = GasStation.FirstMotoristId + i % GasStation.FleetSize;
                    Assert(GasStation.TryServe(id, day, out row) && row.Sold,
                        "fill " + (i + 1) + " of the day goes through", ref count);
                }

                Assert(GasStation.ServedOn(day) == capacity,
                    "the day's pumps are spoken for", ref count);
                int credits = ClassifiedsMarket.Credits;
                int fuel = GasStation.FuelLitres;
                Assert(GasStation.TryServe(GasStation.FirstMotoristId, day, out row) &&
                       row.LossReason == GasStation.LossForecourtBusy,
                    "and the next motorist is turned away by the forecourt rather than by the " +
                    "tank, which still has fuel in it", ref count);
                Assert(ClassifiedsMarket.Credits == credits && GasStation.FuelLitres == fuel,
                    "a motorist turned away costs the forecourt no fuel and earns it nothing",
                    ref count);
                Assert(GasStation.FillsInTank > 0,
                    "the ground was not dry, so this was the pumps and not the stock", ref count);

                ShopDemand.ResetSettings();
            }
        }

        private static void DearFuel(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();

                DemandSettings tuned = GasStation.Settings;
                tuned.StationPricePercentOfPump = tuned.StationMaxPricePercentOfPump + 50;
                Assert(ShopDemand.SaveSettings(tuned),
                    "a forecourt may ask whatever it likes; whether anyone pays is the model's " +
                    "business", ref count);
                Assert(GasStation.PricePerFill > GasStation.WholesaleCostPerFill,
                    "and the greedy price is still above cost, so this is appetite and not " +
                    "arithmetic", ref count);

                GasStation.Row row;
                Assert(GasStation.TryServe(GasStation.FirstMotoristId, SimulationClock.Day,
                           out row) && row.LossReason == GasStation.LossPriceTooHigh,
                    "a motorist drives past a forecourt asking over the odds", ref count);
                Assert(GasStation.FillsInTank == GasStation.TankFills &&
                       ClassifiedsMarket.Credits == 0,
                    "and a full tank earns nothing while it is priced that way", ref count);

                ShopDemand.ResetSettings();
            }
        }

        private static void NoAppeal(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();

                DemandSettings tuned = GasStation.Settings;
                tuned.BuyThreshold = 100;
                Assert(ShopDemand.SaveSettings(tuned),
                    "a threshold nothing clears is a valid setting", ref count);

                int score = GasStation.ScoreFor(GasStation.FirstMotoristId, SimulationClock.Day);
                Assert(score >= 0 && score < 100,
                    "a stocked forecourt at the asking price scores somewhere short of perfect",
                    ref count);

                GasStation.Row row;
                Assert(GasStation.TryServe(GasStation.FirstMotoristId, SimulationClock.Day,
                           out row) && row.LossReason == GasStation.LossLowInterest,
                    "and a motorist with nothing single against the place still drives on",
                    ref count);
                Assert(row.Score == score,
                    "the row carries the score the decision was made on", ref count);
                Assert(GasStation.ScoreFor(0, SimulationClock.Day) == -1,
                    "and an id outside the catchment has no score at all", ref count);

                ShopDemand.ResetSettings();
            }
        }

        // ------------------------------------------------------------------- a day's trade

        /// <summary>One settled day: who is due, what it refuses, and that it happens once.</summary>
        private static void ADayOfTrade(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();

                GasStation.Row[] rows;
                Assert(!GasStation.TryTrade(SimulationClock.Day, out rows),
                    "a forecourt nobody owns does no trade", ref count);

                Own();
                SetBalance(0);
                SimulationClock.AdvanceDay();
                int day = SimulationClock.Day;

                Assert(!GasStation.TryTrade(SimulationClock.FirstDay - 1, out rows),
                    "nor is a day before the first day settled", ref count);
                Assert(GasStation.TryTradeToday(out rows), "the day trades", ref count);
                Assert(rows.Length > 0,
                    "and somebody pulled in, or there is no demand here to measure", ref count);
                Assert(rows.Length == GasStation.RowCount,
                    "every visit in the day is in the log, bought or not", ref count);
                Assert(GasStation.ServedOn(day) <= GasStation.DailyFillCapacity,
                    "no more fills went through than the pumps can manage", ref count);
                Assert(GasStation.LastTradedDay == day, "and the day is marked settled",
                    ref count);

                int credits = ClassifiedsMarket.Credits;
                int logged = GasStation.RowCount;
                Assert(!GasStation.TryTrade(day, out rows),
                    "the same day cannot be traded twice, so a second press cannot double a " +
                    "day's takings", ref count);
                Assert(ClassifiedsMarket.Credits == credits && GasStation.RowCount == logged,
                    "and the refused day moved nothing and logged nothing", ref count);

                Assert(GasStation.CaptureRatePercent >= 0 &&
                       GasStation.CaptureRatePercent <= 100,
                    "the capture rate is readable from the first day of trade", ref count);
            }
        }

        /// <summary>
        /// The clock's own route into trade. The hub calls this when a player lets the day
        /// run on, and it is deliberately the only route: a screen that settled a day when it
        /// was drawn would make takings depend on which page was open.
        /// </summary>
        private static void TheClockSettles(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();

                Assert(GasStation.SettleDueDays() == 0,
                    "an unowned forecourt owes nothing however long the clock runs", ref count);

                Own();
                SetBalance(0);
                Assert(SimulationClock.AdvanceDays(5), "five days pass", ref count);
                Assert(GasStation.SettleDueDays() == 5,
                    "and all five are settled, not just the last one: a forecourt trades " +
                    "whether or not its owner was standing on it", ref count);
                Assert(GasStation.LastTradedDay == SimulationClock.Day,
                    "the record is caught up to today", ref count);
                Assert(GasStation.SettleDueDays() == 0,
                    "and settling again settles nothing, so the hub may call it as often as " +
                    "it likes", ref count);
                Assert(GasStation.RowCount > 0 && ClassifiedsMarket.Credits > 0,
                    "five days of trade left rows and money behind", ref count);
            }
        }

        // -------------------------------------------------------------------- the payback

        /// <summary>
        /// The demand doc's first metric, asked of this business: does the forecourt earn back
        /// what it cost, within a span a player would sit through?
        ///
        /// <para>Run rather than computed. The station is bought on an empty balance and lived
        /// with - a day at a time, refilled out of its own takings - which is also the proof
        /// that a forecourt can fund itself: the only money that ever reaches this tank after
        /// the purchase is money the tank earned.</para>
        /// </summary>
        private static void ItPaysForItself(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();
                SetBalance(0);

                int price = GasStation.PurchasePrice;
                int dryDays = 0;
                for (int i = 0; i < PaybackDayBound; i++)
                {
                    if (!SimulationClock.AdvanceDay()) break;
                    GasStation.SettleDueDays();
                    if (GasStation.FillsInTank == 0) dryDays++;
                    GasStation.TryRefillToFull();
                }

                int payback = GasStation.PaybackDay(price);
                Assert(payback > 0,
                    "the forecourt earns back what it cost, from trade and nothing else",
                    ref count);
                Assert(payback <= SimulationClock.Day,
                    "and does it inside the span that was actually run", ref count);
                Assert(GasStation.FillCount > 0,
                    "there were fills behind that figure rather than arithmetic", ref count);
                Assert(GasStation.NetMargin >= price,
                    "cumulative margin covers the purchase price", ref count);
                Assert(dryDays < PaybackDayBound,
                    "an owner refilling out of takings is not left standing on a dry forecourt",
                    ref count);

                // The metric the demand doc says is most likely to disappoint. Here it is
                // structural: a tank empties on its own, so a motorist is a returning customer
                // by construction rather than by a lottery it has to win.
                Assert(GasStation.RepeatMotoristCount > 0,
                    "motorists come back; a revenue line with no returning customer behind it " +
                    "is the false success this project already produced once", ref count);
                Assert(GasStation.CaptureRatePercent > 0,
                    "and the capture rate reads as something other than nothing", ref count);

                findings += "payback day " + payback + " on " + price + " CR at " +
                    GasStation.MarginPerFill + " CR a fill (" + GasStation.FillCount +
                    " fills, " + GasStation.LostFillCount + " lost, " +
                    GasStation.CaptureRatePercent + "% captured, " +
                    GasStation.RepeatMotoristCount + " of " + GasStation.FleetSize +
                    " motorists repeat, " + GasStation.LapseCount + " lapsed). ";
            }
        }

        /// <summary>
        /// The honesty check, run as a comparison rather than as a threshold. A forecourt kept
        /// stocked and one left dry are run for the same span over the same catchment, and the
        /// stocked one has to capture more of its trade and lose fewer of its regulars. A
        /// suite that only read the payback curve would pass both of them.
        /// </summary>
        private static void StockedAgainstDry(ref int count)
        {
            int stockedCapture;
            int stockedLapses;
            int stockedFills;
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();
                for (int i = 0; i < ComparisonDays; i++)
                {
                    if (!SimulationClock.AdvanceDay()) break;
                    GasStation.SettleDueDays();
                    GasStation.TryRefillToFull();
                }
                stockedCapture = GasStation.CaptureRatePercent;
                stockedLapses = GasStation.LapseCount;
                stockedFills = GasStation.FillCount;
            }

            int dryCapture;
            int dryLapses;
            int dryFills;
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();
                for (int i = 0; i < ComparisonDays; i++)
                {
                    if (!SimulationClock.AdvanceDay()) break;
                    GasStation.SettleDueDays();
                }
                dryCapture = GasStation.CaptureRatePercent;
                dryLapses = GasStation.LapseCount;
                dryFills = GasStation.FillCount;
            }

            Assert(stockedCapture > dryCapture,
                "a forecourt kept stocked captures more of its trade than one left dry (" +
                stockedCapture + "% against " + dryCapture + "%)", ref count);
            Assert(stockedFills > dryFills,
                "and sells more fuel over the same span", ref count);
            Assert(stockedLapses < dryLapses,
                "a forecourt left dry loses more of its regulars (" + dryLapses +
                " against " + stockedLapses + "), which is what reputation is for", ref count);
            Assert(dryCapture < 100,
                "and the dry run turned somebody away, or there was nothing to compare",
                ref count);

            findings += ComparisonDays + " days stocked against dry: " + stockedCapture +
                "% captured and " + stockedLapses + " lapsed, against " + dryCapture +
                "% and " + dryLapses + ". ";
        }

        /// <summary>
        /// What bounds the clientele. The shop needed a ring and an eviction cursor for this;
        /// a forecourt gets it from the catchment being a population rather than a list of
        /// friends - and the other half of that, which is the half worth asserting, is that
        /// the population does not only shrink.
        /// </summary>
        private static void TheCatchment(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();
                Own();

                int fleet = GasStation.FleetSize;
                Assert(fleet > 0, "the catchment holds somebody", ref count);

                for (int i = 0; i < ComparisonDays; i++)
                {
                    if (!SimulationClock.AdvanceDay()) break;
                    GasStation.SettleDueDays();
                }

                Assert(GasStation.FleetSize == fleet,
                    "trade does not change how many motorists pass the site", ref count);
                Assert(GasStation.LapseCount > 0,
                    "a forecourt left dry for two months does lose regulars, or the loyalty " +
                    "floor is doing nothing at all", ref count);

                int latest = 0;
                bool allBooked = true;
                for (int i = 0; i < fleet; i++)
                {
                    int id = GasStation.FirstMotoristId + i;
                    int next = GasStation.NextVisitDayFor(id);
                    allBooked &= next >= SimulationClock.FirstDay && next < int.MaxValue;
                    if (next > latest) latest = next;
                }
                Assert(allBooked,
                    "every address in the catchment is let again rather than left empty for " +
                    "good; a catchment that could only shrink would decay however the weights " +
                    "moved, which is the false finding the shop's uniform draw produced",
                    ref count);
                Assert(latest < SimulationClock.Day + GasStation.MaxCatchUpDays,
                    "and nobody is booked so far out that they are gone in all but name",
                    ref count);
            }
        }

        // -------------------------------------------------------------------------- screens

        /// <summary>
        /// What a player reads and can press. The forecourt's front door is the tablet, which
        /// keeps no hours - which matters more here than anywhere else, because this is the
        /// one business an owner has to come back to.
        /// </summary>
        private static void Screens(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.Reset();

                DayNightCycle.Lane tablet = DayNightCycle.For(DayNightCycle.Activity.Tablet);
                Assert(tablet != null && tablet.Reach == DayNightCycle.Reach.Open,
                    "the tablet the forecourt is listed on is in this build", ref count);
                Assert(tablet.Window == PhaseWindow.AnyHour,
                    "and never shuts, so a tank can be refilled at any hour", ref count);

                string forSale = GasStation.ForSaleNotice;
                Assert(forSale.Length > 0 &&
                       forSale.Contains(GasStation.PurchasePrice.ToString()),
                    "the listing states what the station costs, before a credit moves",
                    ref count);
                Assert(forSale.Contains(GasStation.TankFills.ToString()),
                    "and what is in the ground, since the fuel is most of the price", ref count);
                Assert(GasStation.ForecourtNotice == forSale,
                    "an unowned forecourt reads as the listing and nothing else", ref count);
                Assert(GasStation.RefillLabel.Length == 0,
                    "and offers no delivery to somebody who does not own it", ref count);

                Own();
                Assert(GasStation.ForecourtNotice != forSale,
                    "once it is owned the row stops advertising and starts reporting", ref count);
                Assert(GasStation.ForecourtNotice.Length > 0 &&
                       GasStation.RefillLabel.Length == 0,
                    "a full tank says so and asks for nothing", ref count);

                DrainTank();
                SetBalance(GasStation.WholesaleCostPerFill);
                Assert(GasStation.RefillLabel.Length > 0,
                    "a dry tank and a credit to spare offers a delivery", ref count);
                Assert(GasStation.TankLine.Contains(GasStation.TankFills.ToString()),
                    "the tank line reads against the tank's own capacity", ref count);

                SetBalance(0);
                Assert(GasStation.RefillLabel.Length == 0,
                    "and a balance that covers nothing offers no button that would refuse",
                    ref count);
                Assert(GasStation.ForecourtNotice.Length > 0,
                    "while the line still says what is true, which is the cue style", ref count);
            }
        }

        // ------------------------------------------------------------------------ fixtures

        /// <summary>Puts the forecourt in the player's hands on an isolated store.</summary>
        private static void Own()
        {
            SetBalance(GasStation.PurchasePrice);
            if (!GasStation.TryBuy())
                throw new InvalidOperationException("the forecourt could not be bought");
        }

        /// <summary>
        /// Sets the balance through the market's own two verbs rather than by writing the key,
        /// so a suite cannot create credits by a route the game does not have.
        /// </summary>
        private static void SetBalance(int credits)
        {
            ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
            if (credits > 0) ClassifiedsMarket.Receive(credits);
        }

        /// <summary>
        /// Empties the tank through real fills rather than by writing the litres away, so a
        /// dry forecourt in this suite is one that sold its stock.
        /// </summary>
        private static void DrainTank()
        {
            int guard = 0;
            while (GasStation.FillsInTank > 0 && guard++ < GasStation.TankFills + 10)
            {
                int day = SimulationClock.Day;
                int capacity = GasStation.DailyFillCapacity;
                for (int i = 0; i < capacity && GasStation.FillsInTank > 0; i++)
                {
                    GasStation.Row row;
                    GasStation.TryServe(
                        GasStation.FirstMotoristId + i % GasStation.FleetSize, day, out row);
                }
                if (!SimulationClock.AdvanceDay()) break;
            }
            if (GasStation.FillsInTank > 0)
                throw new InvalidOperationException("the tank would not run dry");
            GasStation.ClearRows();
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
