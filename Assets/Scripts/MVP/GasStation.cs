using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The second business a player can own: a forecourt, and the motorists who fill up at it.
    ///
    /// <para><b>What makes this a different business from the garage rather than a second
    /// copy of it.</b> The mechanic shop stocks its shelf for nothing - <see cref="ShopDemand"/>
    /// credits only the margin on a sale for exactly that reason - so it has no working
    /// capital and nothing to run out of but patience. A forecourt cannot open without fuel in
    /// the ground, and the fuel is bought before it is sold. So this is the first thing in the
    /// build whose <i>stock costs money</i>: a tank is bought at wholesale through
    /// <see cref="ClassifiedsMarket.TrySpend"/> and sold a fill at a time through
    /// <see cref="ClassifiedsMarket.Receive"/>, and the payback curve carries the dip of every
    /// refill. That is the whole reason the item is worth having: it asks the demand model's
    /// question of a business that has to be funded as well as bought.</para>
    ///
    /// <para><b>A fill is not a part, so nothing here draws a need.</b>
    /// <see cref="CustomerFlow.NeedFor"/> is a modulus over
    /// <see cref="ClassifiedsMarket.PartCount"/>, and five runs of this queue have now been
    /// warned that touching that count moves the 180-day table the demand finding was read
    /// off. A forecourt needs no such draw: every car that pulls in wants the one thing sold
    /// here. That is also why this class keeps its own motorists rather than borrowing the
    /// shop's clientele - a dry pump must not cost the garage a customer, and a prune driven
    /// by fuel service must not evict somebody who was buying brake kits.</para>
    ///
    /// <para><b>The return edge is structural here, where the shop had to engineer it.</b> The
    /// parts shop's hard problem was that a part is bought once, so a repeat visit had to be
    /// built; a tank empties on its own, so a motorist is a returning customer by
    /// construction. What that buys is a clientele bounded without a ring or an eviction
    /// cursor: the catchment is a fixed population of <see cref="FleetSize"/> motorists, each
    /// with its own refuel interval, each due back on its own date.</para>
    ///
    /// <para><b>And a lapsed motorist is replaced rather than lost for good.</b> A motorist
    /// whose opinion falls below the tuning set's loyalty floor stops using this station - and
    /// because the catchment is a fixed population rather than a list of friends, the address
    /// is re-let: after <see cref="LapsedRefuelIntervals"/> of its own intervals a fresh face
    /// is filling up there instead, with no history and the starting opinion. Without that,
    /// a catchment that can only shrink would make revenue decay monotonically however the
    /// weights moved, which is precisely the false finding the shop's uniform draw produced
    /// and which took two runs to unpick. The lapses are counted rather than silent, so a
    /// badly run forecourt can be told from a well run one.</para>
    ///
    /// <para>Nothing here keeps a real-time clock. Trade is settled by an explicit call for a
    /// given day, refuses a day already traded, and catches up untraded days through
    /// <see cref="SettleDueDays"/>, which the hub calls when a player lets the clock run on.
    /// A batch gate can therefore run two hundred days of trade in a moment, and a run
    /// replays identically on any machine.</para>
    ///
    /// Writes go through <see cref="SimulationStore"/>, which is the player's PlayerPrefs save
    /// in the game and a run's own in-memory store inside a tuning run, so simulated trade
    /// cannot reach a real balance. PlayerPrefs is a prototype store and is not suitable for a
    /// real economy.
    ///
    /// In-game credits only. A fill moves credits inside the simulation and nothing else:
    /// no token, no convertibility, no real-world value.
    /// </summary>
    public static class GasStation
    {
        /// <summary>Key prefix. Public so a suite can put the player's save back.</summary>
        public const string Prefix = "DripKings.GasStation.";

        /// <summary>Whether the forecourt has been bought.</summary>
        public const string OwnedKey = Prefix + "OwnedV1";

        /// <summary>Litres in the ground.</summary>
        public const string FuelKey = Prefix + "FuelLitresV1";

        /// <summary>The last day trade was settled for.</summary>
        public const string LastTradedDayKey = Prefix + "LastTradedDayV1";

        /// <summary>Which day the served counter below belongs to.</summary>
        public const string ServedDayKey = Prefix + "ServedDayV1";

        /// <summary>Fills put through the pumps on that day.</summary>
        public const string ServedCountKey = Prefix + "ServedCountV1";

        /// <summary>How many motorists have given up on this forecourt over its life.</summary>
        public const string LapseCountKey = Prefix + "LapsesV1";

        /// <summary>
        /// What the owner asks for a fill, as a share of <see cref="PumpPricePerFill"/>.
        ///
        /// <para>The owner's asking share lives in the save and not in
        /// <see cref="DemandSettings"/>, which is the one decision in this item worth stating.
        /// The tuning set is a run's <i>inputs</i> - what the designer is sweeping - and a
        /// player's price is their own state, like the fuel in the ground. Keeping them apart
        /// is what lets a tuning sweep go on reading the set it was handed while a player's
        /// forecourt reads the dial they set, and is why an unwritten key falls back to the
        /// set's own share rather than to a constant: standard is whatever the tuning says
        /// standard is, spelled once.</para>
        /// </summary>
        public const string MarkupKey = Prefix + "MarkupPercentV1";

        private const string MotoristPrefix = Prefix + "Motorist.";

        /// <summary>CSV <c>event</c> value for a motorist who filled up.</summary>
        public const string EventFill = "fill";

        /// <summary>CSV <c>event</c> value for a motorist who drove off without buying.</summary>
        public const string EventLostFill = "lost_fill";

        /// <summary>Loss reason: the ground was dry.</summary>
        public const string LossNoFuel = "no_fuel";

        /// <summary>Loss reason: every pump was spoken for today.</summary>
        public const string LossForecourtBusy = "forecourt_busy";

        /// <summary>Loss reason: the board price was above what a motorist would pay.</summary>
        public const string LossPriceTooHigh = "price_too_high";

        /// <summary>Loss reason: nothing single was wrong; the forecourt simply did not appeal.</summary>
        public const string LossLowInterest = "low_interest";

        /// <summary>
        /// Loss reason: the till would not take the money. Only reachable on an overflowing
        /// balance, which <see cref="ClassifiedsMarket.Receive"/> refuses rather than wrapping.
        /// It has a reason of its own rather than borrowing another because a row that blamed
        /// a dry tank or a busy forecourt for an arithmetic limit would be a lie in the one
        /// record the capture rate is read from.
        /// </summary>
        public const string LossTillFull = "till_full";

        /// <summary>
        /// Litres in one fill. The unit of stock is a litre and the unit of money is a whole
        /// credit, which is why a fill rather than a litre carries the price: this ledger has
        /// no fraction of a credit, and a per-litre price would have had to invent one.
        /// </summary>
        public const int LitresPerFill = 40;

        /// <summary>Fills a full tank holds.</summary>
        public const int TankFills = 50;

        /// <summary>What the tank holds, in litres.</summary>
        public const int TankCapacityLitres = TankFills * LitresPerFill;

        /// <summary>
        /// What a fill goes for at the pump before the owner's own asking share is applied.
        /// A judgement call: neither doc names a fuel price. What it is measured against is
        /// asserted in the suite rather than stated here - that a fill is small money beside
        /// the cheapest listing in the paper - because an assertion that moves with the
        /// catalogue is worth more than a comment that does not.
        /// </summary>
        public const int PumpPricePerFill = 12;

        /// <summary>
        /// Fills one pump can put through in an in-game day. A forecourt's queue is minutes
        /// rather than days, so the turnaround factor here is how much of the day's capacity
        /// has already gone rather than <see cref="ShopDemand.WaitDays"/>'s queue against bays.
        /// Also a judgement call, and sized so the factor is live: capacity sits near what a
        /// full catchment brings, so a busy morning is felt rather than being arithmetic
        /// nothing reaches.
        /// </summary>
        public const int FillsPerPumpPerDay = 8;

        /// <summary>
        /// How many of its own refuel intervals a lapsed address stays empty before a fresh
        /// motorist is filling up there. A judgement call; what it is holding is the property
        /// above - that a catchment does not only shrink - and the suite holds that rather
        /// than the number.
        /// </summary>
        public const int LapsedRefuelIntervals = 4;

        /// <summary>
        /// How far one press of the dial moves the asking share, in points of the baseline.
        /// A judgement call, and the only figure this item adds: the band it moves across is
        /// derived from the tuning set at both ends, so this is the one number here that
        /// nothing else already states.
        /// </summary>
        public const int MarkupStepPercent = 5;

        /// <summary>Motorists are 1-based, so an unwritten key is never a real motorist.</summary>
        public const int FirstMotoristId = 1;

        /// <summary>A score runs 0 to 100, as every factor in the demand model does.</summary>
        public const int MaxScore = 100;

        /// <summary>
        /// The most untraded days one catch-up will settle. A bound rather than a loop over
        /// whatever the clock says, so a save whose day counter was hand-edited cannot put a
        /// screen into a year of arithmetic.
        /// </summary>
        public const int MaxCatchUpDays = 365;

        private static readonly List<Row> Written = new List<Row>();
        private static readonly Row[] NoRows = new Row[0];

        /// <summary>
        /// The store in force. Read through a property rather than held in a field, so a run
        /// that isolates the simulation takes effect on the next call rather than on the next
        /// domain reload.
        /// </summary>
        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>
        /// One logged visit to the forecourt, in the shape <see cref="ShopDemand.Row"/> uses:
        /// a fill or a lost fill, with the money on it when there was any and the reason when
        /// there was not. The quantity is litres rather than units, which is the one column
        /// that reads differently.
        /// </summary>
        public struct Row
        {
            /// <summary>The in-game day the visit happened on.</summary>
            public readonly int Day;

            /// <summary>The motorist's id within the catchment.</summary>
            public readonly int MotoristId;

            /// <summary>The id as a log reads it, for example <c>m_0007</c>.</summary>
            public readonly string MotoristLabel;

            /// <summary><see cref="EventFill"/> or <see cref="EventLostFill"/>.</summary>
            public readonly string Event;

            /// <summary>Litres sold. Nought on a lost fill.</summary>
            public readonly int Litres;

            /// <summary>What the forecourt charged. Nought on a lost fill.</summary>
            public readonly int Price;

            /// <summary>What that fuel cost the forecourt. Nought on a lost fill.</summary>
            public readonly int Cost;

            /// <summary>Price less cost. Nought on a lost fill.</summary>
            public readonly int Margin;

            /// <summary>Why the fill was lost, or empty on a sale.</summary>
            public readonly string LossReason;

            /// <summary>The weighted score behind the decision.</summary>
            public readonly int Score;

            public Row(int day, int motoristId, string motoristLabel, string eventName,
                int litres, int price, int cost, string lossReason, int score)
            {
                Day = day;
                MotoristId = motoristId;
                MotoristLabel = motoristLabel;
                Event = eventName;
                Litres = litres;
                Price = price;
                Cost = cost;
                Margin = price - cost;
                LossReason = lossReason;
                Score = score;
            }

            /// <summary>Whether this visit bought anything.</summary>
            public bool Sold => Event == EventFill;
        }

        /// <summary>The tuning numbers in force, as a detached copy.</summary>
        public static DemandSettings Settings => ShopDemand.Settings;

        /// <summary>Whether the player owns the forecourt.</summary>
        public static bool OwnsStation => Store.GetInt(OwnedKey, 0) == 1;

        /// <summary>
        /// The id the property board and the lease table know the forecourt by. Spelled once,
        /// here, and read by both of them rather than typed into either.
        /// </summary>
        public const string ListingId = "gas-station";

        /// <summary>
        /// Whether the player <i>runs</i> the forecourt, as against whose name is on the deed.
        /// Every operational read below goes through this - the tank, the markup dial, a day's
        /// trade and the settle the hub calls - while <see cref="OwnsStation"/> stays what
        /// decides whether the forecourt is on the for-sale board and whether it can be let.
        ///
        /// <para>This is the one of the three businesses where the difference is money rather
        /// than a discount, because it is the only one that trades in a shipped build. A
        /// leaseholder's days are settled here and the takings are theirs; a landlord who has
        /// let it out settles nothing, which is what the rent is instead of.</para>
        /// </summary>
        public static bool RunsStation => PropertyLeases.Runs(ListingId, OwnsStation);

        /// <summary>Litres in the ground, never outside the tank's range.</summary>
        public static int FuelLitres =>
            Mathf.Clamp(Store.GetInt(FuelKey, 0), 0, TankCapacityLitres);

        /// <summary>Whole fills the tank can still hand over.</summary>
        public static int FillsInTank => FuelLitres / LitresPerFill;

        /// <summary>Fills the tank has room for.</summary>
        public static int FillsMissing => TankFills - FillsInTank;

        /// <summary>The last day trade was settled for. Below the first day when none has been.</summary>
        public static int LastTradedDay =>
            Mathf.Max(SimulationClock.FirstDay - 1,
                Store.GetInt(LastTradedDayKey, SimulationClock.FirstDay - 1));

        /// <summary>Motorists who have given up on this forecourt over its life.</summary>
        public static int LapseCount => Mathf.Max(0, Store.GetInt(LapseCountKey, 0));

        /// <summary>Fills put through the pumps on that day.</summary>
        public static int ServedOn(int day) =>
            Store.GetInt(ServedDayKey, SimulationClock.FirstDay - 1) == day
                ? Mathf.Max(0, Store.GetInt(ServedCountKey, 0))
                : 0;

        /// <summary>How many motorists the catchment holds.</summary>
        public static int FleetSize => FleetSizeOf(Settings);

        /// <summary>Fills the forecourt can put through in one day.</summary>
        public static int DailyFillCapacity => CapacityOf(Settings);

        /// <summary>
        /// Arrivals a day this site should see. The demand model's traffic factor reads this
        /// rather than counting who happens to be left on the forecourt, and the figure is
        /// derived from the catchment and the refuel band rather than being a dial of its own.
        /// </summary>
        public static int ExpectedArrivalsPerDay => ArrivalsOf(Settings);

        /// <summary>What the forecourt pays for one fill at wholesale.</summary>
        public static int WholesaleCostPerFill => WholesaleOf(Settings);

        /// <summary>What the forecourt asks for one fill.</summary>
        public static int PricePerFill => PriceOf(Settings);

        /// <summary>
        /// What the owner is asking, as a share of the pump baseline. Standard until the
        /// owner moves it, and standard is the tuning set's own share rather than a constant
        /// typed beside it.
        /// </summary>
        public static int MarkupPercent => MarkupOf(Settings);

        /// <summary>The share a forecourt ships at: what the tuning set calls standard.</summary>
        public static int StandardMarkupPercent => Settings.StationPricePercentOfPump;

        /// <summary>
        /// The least the dial will ask: what the fuel costs the forecourt.
        ///
        /// <para>Derived rather than chosen, and the derivation is the argument. Below cost
        /// every fill is a credit out of the owner's pocket, and nothing in this build gives
        /// a loss-leader anything to lead to - there is no second product and no catchment
        /// that grows when it is undercut - so the whole region below cost is a dial position
        /// that can only lose. At the floor itself a fill still happens and earns nothing,
        /// which is a statement a player can read rather than a refusal they cannot.</para>
        /// </summary>
        public static int MinMarkupPercent => MinMarkupOf(Settings);

        /// <summary>
        /// The most the dial will ask: the share above which nobody here fills up at all.
        ///
        /// <para>Also derived, from <see cref="DemandSettings.StationMaxPricePercentOfPump"/>.
        /// One point past it is not a dearer forecourt, it is a closed one -
        /// <see cref="LossPriceTooHigh"/> on every motorist, every day - so the dial stops
        /// where the slope does. The cliff is still reachable from a tuning set, which is
        /// where a designer asking what happens past it belongs.</para>
        /// </summary>
        public static int MaxMarkupPercent => MaxMarkupOf(Settings);

        /// <summary>Whether the owner is asking what the forecourt shipped at.</summary>
        public static bool MarkupIsStandard => MarkupPercent == StandardMarkupPercent;

        /// <summary>Whether the dial has anywhere left to go up.</summary>
        public static bool CanRaiseMarkup => RunsStation && MarkupPercent < MaxMarkupPercent;

        /// <summary>Whether the dial has anywhere left to go down.</summary>
        public static bool CanLowerMarkup => RunsStation && MarkupPercent > MinMarkupPercent;

        /// <summary>What the forecourt makes on one fill. Negative if it undercuts its own cost.</summary>
        public static int MarginPerFill => PricePerFill - WholesaleCostPerFill;

        /// <summary>What a tank of fuel costs at wholesale.</summary>
        public static int FullTankCost => WholesaleCostPerFill * TankFills;

        /// <summary>
        /// What the forecourt costs to take on: the garage's price plus a full tank at
        /// wholesale.
        ///
        /// <para>Derived rather than typed, and the derivation is the point. A forecourt is
        /// the first business that cannot open without stock in it, so the price says so: the
        /// business and the fuel in it, which is also why <see cref="TryBuy"/> hands over a
        /// full tank. A player who paid for a station and then could not afford to fill it
        /// would be standing in the dead end this project has now found from five directions.
        /// Pegging it to <see cref="ClassifiedsMarket.MechanicShopPrice"/> keeps the two
        /// businesses in proportion if either is ever re-priced.</para>
        /// </summary>
        public static int PurchasePrice => ClassifiedsMarket.MechanicShopPrice + FullTankCost;


        /// <summary>What a refill of this many fills costs at wholesale.</summary>
        public static int RefillCostFor(int fills) =>
            fills <= 0 ? 0 : WholesaleCostPerFill * fills;

        /// <summary>
        /// Fills the owner could actually buy right now: what the tank has room for, or what
        /// the balance covers, whichever is smaller. The figure a screen needs so a thin
        /// balance offers a part tank rather than a button that refuses.
        /// </summary>
        public static int AffordableRefillFills
        {
            get
            {
                int wholesale = WholesaleCostPerFill;
                if (wholesale <= 0) return FillsMissing;
                return Mathf.Min(FillsMissing, ClassifiedsMarket.Credits / wholesale);
            }
        }

        /// <summary>
        /// Takes the forecourt on. Refuses a second purchase or a balance that will not cover
        /// it, and writes nothing when refused, as every verb in this ledger does.
        ///
        /// <para>A bought station arrives with a full tank, because the price includes one.
        /// It also starts its trading record at today, so the days before it changed hands are
        /// never settled: a player who buys on day forty is not owed forty days of takings.</para>
        /// </summary>
        public static bool TryBuy()
        {
            if (OwnsStation) return false;
            if (!ClassifiedsMarket.TrySpend(PurchasePrice)) return false;
            Store.SetInt(OwnedKey, 1);
            Store.SetInt(FuelKey, TankCapacityLitres);
            Store.SetInt(LastTradedDayKey, SimulationClock.Day);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Buys fuel into the ground, all or nothing. Refuses a non-positive count, a count
        /// the tank has no room for, a forecourt nobody owns, and a balance that will not
        /// cover it.
        ///
        /// <para>Part tanks are allowed on purpose. A forecourt whose only refill was a full
        /// one would strand an owner whose takings were below a tankful - the tank would sit
        /// dry, trade would stop, and the balance would never grow again. A part tank is the
        /// way back, and the suite holds it.</para>
        /// </summary>
        public static bool TryRefill(int fills)
        {
            if (!RunsStation) return false;
            if (fills <= 0 || fills > FillsMissing) return false;
            if (!ClassifiedsMarket.TrySpend(RefillCostFor(fills))) return false;
            Store.SetInt(FuelKey, FuelLitres + fills * LitresPerFill);
            Store.Save();
            return true;
        }

        /// <summary>Fills the tank as far as the balance allows. False when it buys nothing.</summary>
        public static bool TryRefillToFull()
        {
            int fills = AffordableRefillFills;
            return fills > 0 && TryRefill(fills);
        }

        /// <summary>
        /// Sets what the forecourt asks, as a share of the pump baseline. Refuses a share
        /// outside the band and a forecourt nobody owns, and writes nothing when refused, as
        /// every verb in this ledger does.
        ///
        /// <para>Refused rather than clamped, the way <see cref="TryRefill"/> refuses a
        /// delivery the tank cannot hold: a caller asking for a share the dial does not have
        /// is a caller with a bug, and quietly charging something else would hide it. The
        /// screen asks <see cref="CanRaiseMarkup"/> and <see cref="CanLowerMarkup"/> first,
        /// so a player never meets a button that refuses.</para>
        /// </summary>
        public static bool TrySetMarkup(int percent)
        {
            if (!RunsStation) return false;
            DemandSettings settings = Settings;
            if (percent < MinMarkupOf(settings) || percent > MaxMarkupOf(settings)) return false;
            Store.SetInt(MarkupKey, percent);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Moves the dial by whole steps, stopping at the band's ends rather than running
        /// past them. False when it changes nothing - no forecourt, no steps, or the dial is
        /// already against the end it was pushed toward.
        /// </summary>
        public static bool TryNudgeMarkup(int steps)
        {
            if (!RunsStation || steps == 0) return false;
            DemandSettings settings = Settings;
            int current = MarkupOf(settings);
            int wanted = Mathf.Clamp(current + steps * MarkupStepPercent,
                MinMarkupOf(settings), MaxMarkupOf(settings));
            return wanted != current && TrySetMarkup(wanted);
        }

        /// <summary>Puts the asking price back to standard. False when it is already there.</summary>
        public static bool TryAskStandard() =>
            !MarkupIsStandard && TrySetMarkup(StandardMarkupPercent);

        /// <summary>This motorist's opinion of the forecourt, 0 to 100.</summary>
        public static int ReputationFor(int motoristId) =>
            ReputationFor(motoristId, Settings.StartingReputation);

        /// <summary>
        /// This motorist's opinion, or the caller's fallback when the forecourt has never
        /// served it. Kept here rather than in <see cref="CustomerFlow"/> deliberately: a
        /// motorist turned away at a dry pump must not cost the garage a parts customer.
        /// </summary>
        public static int ReputationFor(int motoristId, int fallback) =>
            Store.HasKey(ReputationKey(motoristId))
                ? Mathf.Clamp(Store.GetInt(ReputationKey(motoristId), fallback), 0, 100)
                : fallback;

        /// <summary>How many times this motorist has filled up here since it last lapsed.</summary>
        public static int FillsFor(int motoristId) =>
            motoristId < FirstMotoristId ? 0 : Mathf.Max(0, Store.GetInt(FillsKey(motoristId), 0));

        /// <summary>Whether this id names a motorist in the catchment at all.</summary>
        public static bool IsMotorist(int motoristId) =>
            motoristId >= FirstMotoristId && motoristId < FirstMotoristId + FleetSize;

        /// <summary>
        /// This motorist's own refuel interval in days, drawn once for it from the band in the
        /// tuning set. Derived from the id rather than stored, so it is stable for the life of
        /// the motorist without a key of its own and a run replays identically.
        /// </summary>
        public static int RefuelIntervalFor(int motoristId) =>
            RefuelIntervalFor(motoristId, Settings);

        /// <summary>
        /// The day this motorist is next expected. A motorist with no date recorded is
        /// staggered off its own id rather than all arriving on the first morning, which would
        /// put a catchment's whole year of trade into one day's capacity and read as a
        /// forecourt that cannot cope.
        /// </summary>
        public static int NextVisitDayFor(int motoristId) => NextVisitDayFor(motoristId, Settings);

        /// <summary>
        /// Motorists who have filled up here more than once since they joined. The repeat
        /// figure, which the demand doc names as the metric most likely to disappoint - and
        /// which here is structural rather than engineered, because a tank empties on its own.
        /// </summary>
        public static int RepeatMotoristCount
        {
            get
            {
                int repeats = 0;
                int fleet = FleetSize;
                for (int i = 0; i < fleet; i++)
                    if (FillsFor(FirstMotoristId + i) > 1) repeats++;
                return repeats;
            }
        }

        /// <summary>How many rows have been logged this run.</summary>
        public static int RowCount => Written.Count;

        /// <summary>One logged row, or a default row for an index outside the log.</summary>
        public static Row GetRow(int index) =>
            index >= 0 && index < Written.Count ? Written[index] : default;

        /// <summary>The whole log, oldest first, as a copy the caller can keep.</summary>
        public static Row[] CopyRows() => Written.Count > 0 ? Written.ToArray() : NoRows;

        /// <summary>Empties the log. Nothing here does it on its own.</summary>
        public static void ClearRows() => Written.Clear();

        /// <summary>Fills sold across the logged rows.</summary>
        public static int FillCount => CountRows(true);

        /// <summary>Visits that bought nothing across the logged rows.</summary>
        public static int LostFillCount => CountRows(false);

        /// <summary>
        /// Fills as a share of everyone who pulled in, as a percentage, or -1 when nobody has.
        /// The spec's honesty check: a forecourt with one fill left in the ground and a fat
        /// margin shows a beautiful payback curve while turning nine motorists away in ten.
        /// </summary>
        public static int CaptureRatePercent
        {
            get
            {
                int visits = Written.Count;
                if (visits <= 0) return -1;
                return FillCount * 100 / visits;
            }
        }

        /// <summary>Margin earned across the logged rows.</summary>
        public static int NetMargin
        {
            get
            {
                int margin = 0;
                for (int i = 0; i < Written.Count; i++) margin += Written[i].Margin;
                return margin;
            }
        }

        /// <summary>Margin earned on one in-game day.</summary>
        public static int MarginOn(int day)
        {
            int margin = 0;
            for (int i = 0; i < Written.Count; i++)
                if (Written[i].Day == day) margin += Written[i].Margin;
            return margin;
        }

        /// <summary>
        /// The in-game day cumulative margin first covered what the forecourt cost, or -1 if
        /// it has not. The demand doc's first metric, asked of this business.
        ///
        /// <para>Read off the logged rows rather than off the balance on purpose: a balance
        /// also carries the fuel still in the ground, which is stock rather than profit, and
        /// counting unsold fuel as payback is how a business that has merely been funded
        /// reads as one that has paid for itself.</para>
        /// </summary>
        public static int PaybackDay(int price)
        {
            if (price <= 0) return -1;
            int running = 0;
            for (int i = 0; i < Written.Count; i++)
            {
                running += Written[i].Margin;
                if (running >= price) return Written[i].Day;
            }
            return -1;
        }

        /// <summary>The payback day against what the forecourt actually costs.</summary>
        public static int PaybackDay() => PaybackDay(PurchasePrice);

        /// <summary>
        /// Serves one motorist on one day: scores the forecourt, sells or refuses, and logs
        /// the row either way. Returns false only when there was no visit to evaluate - an
        /// unowned forecourt, an id outside the catchment, or a day before the first day -
        /// and in that case nothing is written and nothing moves.
        ///
        /// <para>The gates run before the score, in the order the spec puts them in: you
        /// cannot sell what you do not have, then the wait, then the price, and only then
        /// whether the place appealed at all. Each refusal names itself in the row's reason,
        /// which is what makes the capture rate readable afterwards.</para>
        ///
        /// <para>The fuel is taken before the money arrives and put back if the money will
        /// not, which is the order <see cref="ClassifiedsMarket.SellPart"/> uses and for the
        /// same reason: a refused <see cref="ClassifiedsMarket.Receive"/> must leave the
        /// forecourt still holding its fuel rather than having given it away.</para>
        /// </summary>
        public static bool TryServe(int motoristId, int day, out Row row)
        {
            row = default;
            if (!RunsStation) return false;
            if (!IsMotorist(motoristId)) return false;
            if (day < SimulationClock.FirstDay) return false;

            DemandSettings settings = Settings;
            int served = ServedOn(day);
            int score = ScoreOf(settings, motoristId, day, served);

            string loss = LossFor(settings, FillsInTank, served, score);
            if (loss == null && !TryTakeFill())
                loss = LossNoFuel; // The ground emptied between the read and the take.

            if (loss != null)
            {
                MoveReputation(motoristId, settings, -settings.ReputationLossOnLostSale);
                Reschedule(motoristId, day, settings);
                row = Write(day, motoristId, EventLostFill, 0, 0, 0, loss, score);
                return true;
            }

            int price = PriceOf(settings);
            int cost = WholesaleOf(settings);
            if (price > 0 && !ClassifiedsMarket.Receive(price))
            {
                PutFillBack();
                MoveReputation(motoristId, settings, -settings.ReputationLossOnLostSale);
                Reschedule(motoristId, day, settings);
                row = Write(day, motoristId, EventLostFill, 0, 0, 0, LossTillFull, score);
                return true;
            }

            RecordServed(day);
            RecordFill(motoristId);
            MoveReputation(motoristId, settings, settings.ReputationGainOnSale);
            Reschedule(motoristId, day, settings);
            row = Write(day, motoristId, EventFill, LitresPerFill, price, cost, string.Empty, score);
            return true;
        }

        /// <summary>Settles trade for the clock's current day.</summary>
        public static bool TryTradeToday(out Row[] rows) => TryTrade(SimulationClock.Day, out rows);

        /// <summary>
        /// Settles one day of trade: every motorist due that day pulls in, in the order their
        /// dates fell, and is served or refused.
        ///
        /// <para>Refuses a day already settled, so pressing the same button twice cannot
        /// double a day's takings, and refuses a forecourt nobody owns. Soonest-due first with
        /// the oldest id breaking a tie, the ordering <see cref="CustomerFlow"/> settled on,
        /// so the longest-overdue motorist reaches a pump first when more are due than the
        /// forecourt can serve and the ordering is identical on every machine.</para>
        /// </summary>
        public static bool TryTrade(int day, out Row[] rows)
        {
            rows = NoRows;
            if (!RunsStation) return false;
            if (day < SimulationClock.FirstDay) return false;
            if (day <= LastTradedDay) return false;

            DemandSettings settings = Settings;
            List<int> due = DueOn(day, settings);
            var served = new List<Row>(due.Count);
            for (int i = 0; i < due.Count; i++)
            {
                Row row;
                if (TryServe(due[i], day, out row)) served.Add(row);
            }

            Store.SetInt(LastTradedDayKey, day);
            Store.Save();
            rows = served.Count > 0 ? served.ToArray() : NoRows;
            return true;
        }

        /// <summary>
        /// Settles every day that has passed without trade, up to and including today, and
        /// returns how many days it settled.
        ///
        /// <para>This is what the hub calls when a player lets the clock run on, and it is
        /// deliberately the <i>only</i> route into trade in the game. A screen that settled a
        /// day as a side effect of being drawn would make a player's takings depend on which
        /// page they happened to open, which is the trap the skill item named: income a caller
        /// has to remember to settle is income that goes missing. Settling is idempotent per
        /// day, so calling it twice costs nothing either way.</para>
        /// </summary>
        public static int SettleDueDays()
        {
            if (!RunsStation) return 0;

            int today = SimulationClock.Day;
            int settled = 0;
            for (int day = Mathf.Max(LastTradedDay + 1, SimulationClock.FirstDay);
                 day <= today && settled < MaxCatchUpDays;
                 day++)
            {
                Row[] rows;
                if (!TryTrade(day, out rows)) break;
                settled++;
            }
            return settled;
        }

        /// <summary>
        /// What this motorist thinks of the forecourt for a fill right now, 0 to 100, or -1
        /// for an id outside the catchment.
        /// </summary>
        public static int ScoreFor(int motoristId, int day)
        {
            if (!IsMotorist(motoristId)) return -1;
            DemandSettings settings = Settings;
            return ScoreOf(settings, motoristId, day, ServedOn(day));
        }

        // ------------------------------------------------------------------------ screens

        /// <summary>How the forecourt is listed while nobody owns it.</summary>
        public static string ForSaleNotice =>
            "Pumps, a " + TankFills + "-fill tank and the trade that passes it. " +
            PurchasePrice + " CR, fuel included.";

        /// <summary>What is in the ground, as a line for a screen.</summary>
        public static string TankLine => FillsInTank + " / " + TankFills + " FILLS IN THE TANK";

        /// <summary>
        /// What the forecourt is doing, in one line a player can act on: what a top-up costs,
        /// or that the tank is full. In the cue style - what is true, not what to do about it.
        /// </summary>
        public static string ForecourtNotice
        {
            get
            {
                if (!RunsStation) return ForSaleNotice;
                int missing = FillsMissing;
                if (missing <= 0)
                    return "Tank full. " + PricePerFill + " CR a fill, " + MarginPerFill +
                           " CR of it yours.";
                int affordable = AffordableRefillFills;
                if (affordable <= 0)
                    return TankLine + ". A fill of stock is " + WholesaleCostPerFill +
                           " CR and the balance will not cover one.";
                return TankLine + ". " + affordable + " fills for " +
                       RefillCostFor(affordable) + " CR.";
            }
        }

        /// <summary>
        /// What the forecourt is asking, as a share of the pump baseline, and what is left of
        /// it once the fuel is paid for. The cue the item asks for: the one number the demand
        /// model scores a forecourt on, stated in the terms the dial moves it in.
        ///
        /// <para>In the <see cref="PlayerCues"/> style, which here means the line says what is
        /// true and never which way to turn the dial. It names the share, and what the share
        /// is a share <i>of</i>, because a percentage with no baseline beside it reads as a
        /// comparison against a market - and there is no market, which
        /// <see cref="PumpBaselineNotice"/> says in as many words.</para>
        /// </summary>
        public static string PumpPriceNotice
        {
            get
            {
                int markup = MarkupPercent;
                int standard = StandardMarkupPercent;
                string against = markup == standard
                    ? ", which is standard"
                    : markup > standard
                        ? ", " + (markup - standard) + "% over standard"
                        : ", " + (standard - markup) + "% under standard";
                int margin = MarginPerFill;
                string yours = margin > 0
                    ? " " + margin + " CR of every fill is yours."
                    : margin == 0
                        ? " Every credit of it goes back on the fuel."
                        : " Every fill is " + (-margin) + " CR out of your own pocket.";
                return "Asking " + PricePerFill + " CR a fill: " + markup + "% of the " +
                       PumpPricePerFill + " CR pump baseline" + against + "." + yours;
            }
        }

        /// <summary>
        /// What the baseline is, said plainly, because the cue above is a share of it.
        ///
        /// <para>There is one forecourt in the district, so there is no average pump price to
        /// be above or below. The baseline is what a fill goes for before an owner marks it,
        /// and saying so is the difference between a true statement and one that implies a
        /// market the build has not got.</para>
        /// </summary>
        public static string PumpBaselineNotice =>
            "The baseline is what a fill goes for before your markup. This is the district's " +
            "only forecourt, so it is the only average there is.";

        /// <summary>
        /// What the dial is and is not, for beta one.
        ///
        /// <para>A fixed catchment and a fixed set of weights mean there is one best share,
        /// which a player finds once and never revisits - a lookup rather than a decision,
        /// and the opposite of what the wager haggle earns its keep by. The honest thing is
        /// to say so on the page rather than to dress a lookup up as a choice. What would
        /// move the right answer is a wholesale price that changes week to week, a catchment
        /// that grows when it is undercut, or a second forecourt to be dearer than.</para>
        /// </summary>
        public static string MarkupDialNotice =>
            "One catchment and one set of weights mean one best markup, so this is a dial you " +
            "set rather than watch. Fuel that costs more some weeks, or a second forecourt, " +
            "is what would make it a decision.";

        /// <summary>The label the raise button carries, or empty when the dial is at the top.</summary>
        public static string MarkupUpLabel =>
            CanRaiseMarkup
                ? "+" + MarkupStepPercent + "%  ASK " +
                  Mathf.Min(MaxMarkupPercent, MarkupPercent + MarkupStepPercent) + "%"
                : string.Empty;

        /// <summary>The label the lower button carries, or empty when the dial is at the bottom.</summary>
        public static string MarkupDownLabel =>
            CanLowerMarkup
                ? "-" + MarkupStepPercent + "%  ASK " +
                  Mathf.Max(MinMarkupPercent, MarkupPercent - MarkupStepPercent) + "%"
                : string.Empty;

        /// <summary>The label a refill button carries, or empty when there is nothing to buy.</summary>
        public static string RefillLabel
        {
            get
            {
                int affordable = AffordableRefillFills;
                if (!RunsStation || affordable <= 0) return string.Empty;
                return "REFILL  -" + RefillCostFor(affordable) + " CR";
            }
        }

        // ------------------------------------------------------------------------- resets

        /// <summary>
        /// Every fixed key this class writes, for a suite that has to put a real save back.
        /// The per-motorist keys are not here and cannot be: they are minted as the catchment
        /// turns over. A list rather than the constants, which is the habit the clock's second
        /// key taught four suites at once.
        /// </summary>
        public static string[] Keys() => new[]
        {
            OwnedKey, FuelKey, LastTradedDayKey, ServedDayKey, ServedCountKey, LapseCountKey,
            MarkupKey
        };

        /// <summary>
        /// Forgets the forecourt entirely - the purchase, the tank, the trading record and
        /// every motorist in the catchment - for a fresh run or a test. Leaves the tuning set
        /// alone, as <see cref="ShopDemand.Reset"/> does: those are a run's inputs, not its
        /// state.
        /// </summary>
        public static void Reset()
        {
            // The whole id range rather than the catchment in force, because a run that
            // shrank the fleet between passes would otherwise leave the motorists above the
            // new size behind, and a later run that grew it again would meet them already
            // carrying somebody else's opinion.
            for (int i = 0; i < DemandSettings.MaxStationFleetSize; i++)
            {
                int id = FirstMotoristId + i;
                Store.DeleteKey(ReputationKey(id));
                Store.DeleteKey(FillsKey(id));
                Store.DeleteKey(NextVisitKey(id));
            }
            string[] fixedKeys = Keys();
            for (int i = 0; i < fixedKeys.Length; i++) Store.DeleteKey(fixedKeys[i]);
            Store.Save();
            Written.Clear();
        }

        // ------------------------------------------------------------------- the internals

        /// <summary>Which gate refuses this visit, or null when the fill goes through.</summary>
        private static string LossFor(DemandSettings settings, int fills, int served, int score)
        {
            if (fills <= 0) return LossNoFuel;
            if (served >= CapacityOf(settings)) return LossForecourtBusy;
            if (MarkupOf(settings) > settings.StationMaxPricePercentOfPump)
                return LossPriceTooHigh;
            if (score < settings.BuyThreshold) return LossLowInterest;
            return null;
        }

        /// <summary>
        /// The weighted average of the demand model's five factors, each turned into 0 to 100
        /// first so a weight is a share of appeal rather than a unit conversion. The weights
        /// are the shop's own, from the one settings object the spec insists on; what differs
        /// is what two of the factors are made of.
        ///
        /// <para><b>Stock is read against the tank rather than per unit.</b> A shelf is deep
        /// or shallow relative to what one customer needs, so
        /// <see cref="DemandSettings.StockScorePerUnit"/> prices it a unit at a time. A tank is
        /// full or empty relative to its own capacity, and scoring fifty fills a unit at a
        /// time would saturate on the second fill and never move again.</para>
        ///
        /// <para><b>Turnaround is the day's capacity rather than a queue in days.</b> Nobody
        /// waits two days for a pump. What a motorist meets is a forecourt that has already
        /// had most of its day, so the factor falls as the day's fills are used up - which is
        /// what keeps the pump count a live number rather than arithmetic nothing reaches.</para>
        ///
        /// <para><b>Traffic is the site rather than the morning.</b> It reads
        /// <see cref="ExpectedArrivalsPerDay"/> - the catchment against its own refuel
        /// intervals - and not the count still due when this motorist pulled in. Counting
        /// who was left would have made the factor fall through the day as motorists were
        /// served, which is turnaround wearing traffic's name: two of the five factors
        /// measuring one thing is how a weight becomes inert, and inert weights are what the
        /// seventh item on this queue spent a run discovering.</para>
        /// </summary>
        private static int ScoreOf(DemandSettings settings, int motoristId, int day, int served)
        {
            int capacity = CapacityOf(settings);
            // Reads the share in force rather than the tuning set's, so the owner's own dial
            // is what a motorist weighs. This is the factor the item exists to put in a
            // player's hands: the one number the model scores a forecourt on that nobody
            // could touch.
            int priceScore = Mathf.Clamp(150 - MarkupOf(settings), 0, MaxScore);
            int stockScore = Mathf.Clamp(FillsInTank * MaxScore / TankFills, 0, MaxScore);
            int trafficScore = Mathf.Clamp(
                ArrivalsOf(settings) * settings.TrafficScorePerArrival, 0, MaxScore);
            int turnaroundScore = Mathf.Clamp(
                MaxScore - served * MaxScore / Mathf.Max(1, capacity), 0, MaxScore);
            int reputationScore = Mathf.Clamp(
                ReputationFor(motoristId, settings.StartingReputation), 0, MaxScore);

            int total = Mathf.Max(1, settings.WeightTotal);
            int weighted = priceScore * settings.PriceWeight +
                           stockScore * settings.StockWeight +
                           trafficScore * settings.TrafficWeight +
                           turnaroundScore * settings.TurnaroundWeight +
                           reputationScore * settings.ReputationWeight;
            return Mathf.Clamp(weighted / total, 0, MaxScore);
        }

        /// <summary>The motorists whose date has come, soonest-due first, oldest id on a tie.</summary>
        private static List<int> DueOn(int day, DemandSettings settings)
        {
            int fleet = FleetSizeOf(settings);
            var due = new List<DueVisit>(fleet);
            for (int i = 0; i < fleet; i++)
            {
                int id = FirstMotoristId + i;
                int next = NextVisitDayFor(id, settings);
                if (next <= day) due.Add(new DueVisit(next, id));
            }
            due.Sort(BySoonestDue);

            var ids = new List<int>(due.Count);
            for (int i = 0; i < due.Count; i++) ids.Add(due[i].Id);
            return ids;
        }

        /// <summary>
        /// Arrivals a day this site should see: the catchment divided by the average of the
        /// refuel band. The forecourt's standing traffic figure, derived rather than set,
        /// because a forecourt's traffic is not a dial - it is how many cars pass it and how
        /// fast they empty.
        /// </summary>
        private static int ArrivalsOf(DemandSettings settings)
        {
            int shortest = Mathf.Max(1, settings.StationMinRefuelDays);
            int longest = Mathf.Max(shortest, settings.StationMaxRefuelDays);
            return FleetSizeOf(settings) * 2 / (shortest + longest);
        }

        /// <summary>
        /// Books this motorist's next visit, or lets the address go.
        ///
        /// <para>A motorist whose opinion has fallen below the loyalty floor stops using this
        /// forecourt, and the lapse is counted. The address does not stay empty: after
        /// <see cref="LapsedRefuelIntervals"/> of its own intervals a fresh motorist is filling
        /// up there, with no history and the starting opinion, because a catchment is a
        /// population rather than a list of friends. A catchment that could only shrink would
        /// decay however the weights moved, which is the false finding the shop's uniform draw
        /// produced and which took two runs to unpick.</para>
        /// </summary>
        private static void Reschedule(int motoristId, int day, DemandSettings settings)
        {
            int interval = RefuelIntervalFor(motoristId, settings);
            bool lapsed = ReputationFor(motoristId, settings.StartingReputation) <
                          settings.LoyaltyReputationFloor;
            if (!lapsed)
            {
                Store.SetInt(NextVisitKey(motoristId), day + interval);
                Store.Save();
                return;
            }

            Store.SetInt(LapseCountKey, LapseCount + 1);
            Store.DeleteKey(ReputationKey(motoristId));
            Store.DeleteKey(FillsKey(motoristId));
            Store.SetInt(NextVisitKey(motoristId), day + interval * LapsedRefuelIntervals);
            Store.Save();
        }

        private static int RefuelIntervalFor(int motoristId, DemandSettings settings)
        {
            int shortest = Mathf.Max(1, settings.StationMinRefuelDays);
            int longest = Mathf.Max(shortest, settings.StationMaxRefuelDays);
            return shortest +
                   (int)(Roll(motoristId, 0, IntervalSalt) % (uint)(longest - shortest + 1));
        }

        private static int NextVisitDayFor(int motoristId, DemandSettings settings)
        {
            if (motoristId < FirstMotoristId) return int.MaxValue;
            int staggered = SimulationClock.FirstDay +
                            motoristId % Mathf.Max(1, RefuelIntervalFor(motoristId, settings));
            return Store.GetInt(NextVisitKey(motoristId), staggered);
        }

        private static int FleetSizeOf(DemandSettings settings) =>
            Mathf.Clamp(settings.StationFleetSize, 0, DemandSettings.MaxStationFleetSize);

        private static int CapacityOf(DemandSettings settings) =>
            Mathf.Max(1, settings.StationPumpCount) * FillsPerPumpPerDay;

        private static int WholesaleOf(DemandSettings settings) =>
            Percent(PumpPricePerFill, settings.CostPercentOfRetail);

        private static int PriceOf(DemandSettings settings) =>
            Percent(PumpPricePerFill, MarkupOf(settings));

        /// <summary>
        /// The share in force: the owner's dial, or the tuning set's own share while the dial
        /// has never been touched.
        ///
        /// <para>A saved share is clamped into the band and the fallback is not, which is the
        /// one asymmetry here and is deliberate. A player's dial can only hold a share the
        /// dial itself offers, so a save carried over from different tuning cannot price a
        /// forecourt somewhere the band no longer goes. A tuning set, on the other hand, is
        /// a designer's instrument and has to be able to ask what happens past the cliff -
        /// which is how <see cref="LossPriceTooHigh"/> is reached at all.</para>
        /// </summary>
        private static int MarkupOf(DemandSettings settings) =>
            Store.HasKey(MarkupKey)
                ? Mathf.Clamp(Store.GetInt(MarkupKey, settings.StationPricePercentOfPump),
                    MinMarkupOf(settings), MaxMarkupOf(settings))
                : settings.StationPricePercentOfPump;

        private static int MinMarkupOf(DemandSettings settings) =>
            Mathf.Clamp(settings.CostPercentOfRetail, 1, DemandSettings.MaxPercentOfRetail);

        private static int MaxMarkupOf(DemandSettings settings) =>
            Mathf.Max(MinMarkupOf(settings), settings.StationMaxPricePercentOfPump);

        /// <summary>A share of a baseline, rounded to the nearest credit.</summary>
        private static int Percent(int value, int percent) => (value * percent + 50) / 100;

        private static int CountRows(bool sold)
        {
            int found = 0;
            for (int i = 0; i < Written.Count; i++)
                if (Written[i].Sold == sold) found++;
            return found;
        }

        private static bool TryTakeFill()
        {
            int litres = FuelLitres;
            if (litres < LitresPerFill) return false;
            Store.SetInt(FuelKey, litres - LitresPerFill);
            Store.Save();
            return true;
        }

        private static void PutFillBack()
        {
            Store.SetInt(FuelKey, Mathf.Min(TankCapacityLitres, FuelLitres + LitresPerFill));
            Store.Save();
        }

        private static void RecordServed(int day)
        {
            int served = ServedOn(day);
            Store.SetInt(ServedDayKey, day);
            Store.SetInt(ServedCountKey, served + 1);
            Store.Save();
        }

        private static void RecordFill(int motoristId)
        {
            Store.SetInt(FillsKey(motoristId), FillsFor(motoristId) + 1);
            Store.Save();
        }

        /// <summary>
        /// Moves a motorist's opinion and saturates at the ends. Clamped rather than refused,
        /// as <see cref="ShopDemand"/> does it: an opinion walking past the ends is the model
        /// working, not a caller's bad argument.
        /// </summary>
        private static void MoveReputation(int motoristId, DemandSettings settings, int delta)
        {
            int current = ReputationFor(motoristId, settings.StartingReputation);
            Store.SetInt(ReputationKey(motoristId), Mathf.Clamp(current + delta, 0, 100));
            Store.Save();
        }

        private static Row Write(int day, int motoristId, string eventName, int litres,
            int price, int cost, string lossReason, int score)
        {
            var row = new Row(day, motoristId, LabelFor(motoristId), eventName, litres,
                price, cost, lossReason, score);
            Written.Add(row);
            return row;
        }

        /// <summary>The id as a log reads it, matching the demand model's own customer labels.</summary>
        public static string LabelFor(int motoristId) =>
            "m_" + motoristId.ToString("0000", CultureInfo.InvariantCulture);

        /// <summary>One motorist's booked return, for ordering a day's due list.</summary>
        private struct DueVisit
        {
            public readonly int Day;
            public readonly int Id;

            public DueVisit(int day, int id)
            {
                Day = day;
                Id = id;
            }
        }

        private static readonly Comparison<DueVisit> BySoonestDue = (first, second) =>
        {
            int byDay = first.Day.CompareTo(second.Day);
            return byDay != 0 ? byDay : first.Id.CompareTo(second.Id);
        };

        /// <summary>
        /// Salt for a motorist's own refuel interval. Mixed with the id rather than with a
        /// day, so one motorist keeps one interval however many days it is asked about - the
        /// shape <see cref="CustomerFlow"/> settled on for the same reason.
        /// </summary>
        private const uint IntervalSalt = 0xA24BAED4u;

        /// <summary>
        /// A small deterministic mixer over two numbers and a salt, the same one
        /// <see cref="CustomerFlow"/> uses and for the same reason: the same run must replay
        /// identically on any machine and in any order, and System.Random promises neither.
        /// </summary>
        private static uint Roll(int first, int second, uint salt)
        {
            unchecked
            {
                uint value = (uint)first * 0x27220A95u ^ (uint)second * 0x165667B1u ^ salt;
                value ^= value >> 16;
                value *= 0x7FEB352Du;
                value ^= value >> 15;
                value *= 0x846CA68Bu;
                value ^= value >> 16;
                return value;
            }
        }

        private static string ReputationKey(int id) => MotoristPrefix + id + ".Reputation";
        private static string FillsKey(int id) => MotoristPrefix + id + ".Fills";
        private static string NextVisitKey(int id) => MotoristPrefix + id + ".NextVisit";
    }
}
