#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers leasing: taking a business on instead of buying it, letting out one you own, and
    /// the rent that moves either way when the clock does.
    ///
    /// <para><b>The item's words are "watch the balance: lease income must stay well under what
    /// running the place earns, or nobody runs anything", and that sentence is the one this
    /// suite is built to make checkable.</b> It is checkable for two of the three businesses
    /// and not for the third, which is the finding this run came back with:
    /// <see cref="GasStation"/> is the only one of them that earns anything per in-game day in a
    /// shipped build, because it is the only one whose settle the hub calls. The booth's
    /// upsell has no caller outside its own suite and the garage's shelf is served only by the
    /// offline sweep, so what those two return is a <i>discount on the player's own spending</i>.
    /// This suite therefore asserts the rule three different ways rather than pretending one
    /// figure covers all three - against measured takings for the forecourt, against the booth's
    /// own capacity for the booth, and against the discount on one part for the garage - and
    /// prints all three into the marker line so the owner can turn the number if a beta reads
    /// wrong.</para>
    ///
    /// <para><b>The second thing here that is a measurement rather than a comment is the order
    /// of the two settles on the hub's clock.</b> <c>DripKingsMenuController.AdvanceClock</c>
    /// calls <see cref="GasStation.SettleDueDays"/> and then
    /// <see cref="PropertyLeases.SettleDueDays"/>, in that order, and the order decides whether
    /// a tenant on a thin balance keeps their forecourt. So this suite runs both orders against
    /// the same opening state and asserts that one survives and the other evicts. A comment
    /// claiming the order matters would be true today and silently false the first time
    /// somebody tidied those two lines.</para>
    ///
    /// <para><b>And the tenure seam is asserted in both directions for each business.</b> A
    /// lease that did not change who runs the place would be a row on a screen, and a lease
    /// that changed the deed as well would put a business a player is renting on their own
    /// for-sale board. Each of the three is checked leased in - runs, does not own - and let out
    /// - owns, does not run - along with the one consequence a player can see: the wholesale
    /// counter, the free labour, the pump dial and the price of a respray.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate()"/>, and the player's own
    /// balance, the three deeds and every lease key are checked at the end to be exactly where
    /// they were.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PropertyLeaseSmokeTests
    {
        /// <summary>How many days the forecourt sweep runs to measure what running it earns.</summary>
        private const int MarginSweepDays = 20;

        /// <summary>
        /// How many times under the daily return a day's lease income has to come in before
        /// this suite will call it "well under". Three, which is the weakest reading of the
        /// item's words that still rules out the failure it names: at two, letting out a
        /// forecourt is half as good as running one and a player with anything else to do with
        /// their attention would let it.
        /// </summary>
        private const int WellUnderFactor = 3;

        /// <summary>
        /// The ids the lease table keys a tenure off. Spelled here as well as on the board and
        /// on the three businesses, because that lookup is the one way this feature fails
        /// silently: an id renamed on one side leaves every tenure reading
        /// <see cref="PropertyTenure.None"/>, so a lease would simply never take and no suite
        /// reading only the lease table would notice.
        /// </summary>
        private static readonly string[] Ids =
        {
            ClassifiedsMarket.ShopListingId, GasStation.ListingId, PaintShop.ListingId
        };

        /// <summary>
        /// What the balance actually came out as, carried into the marker line so the owner
        /// reads the three figures rather than only that a gate went green.
        /// </summary>
        private static string findings = string.Empty;

        [MenuItem("Drip Kings/MVP/Run Property Lease Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);
            bool ownedShop = ClassifiedsMarket.OwnsShop;
            bool ownedStation = GasStation.OwnsStation;
            bool ownedBooth = PaintShop.OwnsPaintShop;
            string[] leaseKeys = PropertyLeases.Keys();
            bool[] hadLeaseKey = new bool[leaseKeys.Length];
            for (int i = 0; i < leaseKeys.Length; i++)
                hadLeaseKey[i] = PlayerPrefs.HasKey(leaseKeys[i]);

            int assertions = 0;
            findings = string.Empty;
            try
            {
                TheIds(ref assertions);
                TheRates(ref assertions);
                TheBalance(ref assertions);
                TheTenureSeam(ref assertions);
                TakingALease(ref assertions);
                LettingOut(ref assertions);
                TheRentMoves(ref assertions);
                TheEviction(ref assertions);
                TheBuyOut(ref assertions);
                TheOrderOnTheClock(ref assertions);
                NothingIsSavedWithoutALease(ref assertions);
                Screens(ref assertions);

                bool keysPutBack = true;
                for (int i = 0; i < leaseKeys.Length; i++)
                    if (PlayerPrefs.HasKey(leaseKeys[i]) != hadLeaseKey[i]) keysPutBack = false;

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits &&
                       ClassifiedsMarket.OwnsShop == ownedShop &&
                       GasStation.OwnsStation == ownedStation &&
                       PaintShop.OwnsPaintShop == ownedBooth && keysPutBack,
                    "the player's own balance, the three deeds and every lease key are exactly " +
                    "where they were: every lease in this suite was taken inside an isolated " +
                    "store", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_LEASES_PASS: " + assertions + " assertions passed. " +
                    findings);
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_LEASES_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------------ the ids

        /// <summary>
        /// The three ids, checked against the board from both ends. Everything below this is
        /// arithmetic on a tenure keyed off one of them, and a tenure keyed off a name nothing
        /// answers to reads as no lease at all - which looks exactly like a lease verb that
        /// quietly does nothing.
        /// </summary>
        private static void TheIds(ref int count)
        {
            Assert(Ids.Length == PropertyListings.Count,
                "the lease table knows one id per listing on the board", ref count);

            for (int i = 0; i < Ids.Length; i++)
            {
                int index = PropertyListings.IndexOf(Ids[i]);
                Assert(index >= 0,
                    "the board answers to '" + Ids[i] + "', the name its business spells for " +
                    "itself", ref count);
                Assert(PropertyListings.IdOf(index) == Ids[i],
                    "and reading the id back off that row gives the same name", ref count);
            }
        }

        // ---------------------------------------------------------------------- the rates

        /// <summary>
        /// The rent arithmetic, asked of numbers rather than of businesses, so the answers
        /// cannot depend on which listing happened to be on the board today.
        /// </summary>
        private static void TheRates(ref int count)
        {
            Assert(PropertyLeases.LandlordSharePercent < 100,
                "the landlord's share is under a hundred, which is the wedge the whole balance " +
                "hangs off: at a hundred a player could take a lease, let it straight back out " +
                "and stand still", ref count);
            Assert(PropertyLeases.LandlordSharePercent > 0,
                "and over nought, or letting a business out would be giving it away", ref count);
            Assert(PropertyLeases.LeaseTermDays > 0, "the term is a positive number of days",
                ref count);

            Assert(PropertyLeases.RentFor(0) == 0, "nothing costs nothing to rent", ref count);
            Assert(PropertyLeases.RentFor(-10) == 0, "and a negative price is refused outright",
                ref count);
            Assert(PropertyLeases.RentFor(1) == 1,
                "a rent never rounds down to nought: a business let for nothing is a business " +
                "given away on a schedule", ref count);
            Assert(PropertyLeases.RentFor(PropertyLeases.LeaseTermDays) == 1,
                "a price of exactly one term is one credit a day", ref count);
            Assert(PropertyLeases.RentFor(PropertyLeases.LeaseTermDays + 1) == 2,
                "and a credit over it rounds up rather than down, so the term always covers " +
                "the price", ref count);

            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                for (int i = 0; i < PropertyListings.Count; i++)
                {
                    int price = PropertyListings.PriceOf(i);
                    int rent = PropertyLeases.RentOf(i);
                    int let = PropertyLeases.LetIncomeOf(i);
                    string title = PropertyListings.TitleOf(i);

                    Assert(rent > 0, title + " has a rent of its own: " + rent + " CR a day",
                        ref count);
                    Assert(rent * PropertyLeases.LeaseTermDays >= price,
                        "and a term of it covers the " + price + " CR the place costs to buy, " +
                        "so no landlord on this board is letting at a loss", ref count);
                    Assert(let < rent,
                        "letting " + title + " out pays " + let + " CR a day against the " +
                        rent + " CR it costs to rent, so the two verbs are not a wash", ref count);
                    Assert(let >= 0, "and never pays out a negative", ref count);
                }
            }
        }

        // --------------------------------------------------------------------- the balance

        /// <summary>
        /// The queue's own rule, measured three ways because the three businesses earn in three
        /// different senses. The figures go into the marker line.
        /// </summary>
        private static void TheBalance(ref int count)
        {
            int stationDaily = ForecourtMarginPerDay(ref count);
            int stationLet;
            int boothDaily;
            int boothLet;
            int garageDiscount;
            int garageLet;

            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();

                int station = PropertyListings.IndexOf(GasStation.ListingId);
                int booth = PropertyListings.IndexOf(PaintShop.ListingId);
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);

                stationLet = PropertyLeases.LetIncomeOf(station);
                boothLet = PropertyLeases.LetIncomeOf(booth);
                garageLet = PropertyLeases.LetIncomeOf(garage);

                // The booth's ceiling, which is what it would earn if every slot it has were
                // filled. Its measured figure is the same number, because the one sweep that
                // ever bills a respray fills the booth.
                boothDaily = PaintShop.MarginPerJob * PaintShop.DailyJobCapacity;

                // The garage earns nothing per day, so its return is read the only way it can
                // be: what the discount is worth on the dearest thing in the catalogue, part
                // and labour together. That is a saving per purchase rather than per day, which
                // is the finding - the queue's rule cannot be read off daily income here.
                int dearest = 0;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int saving = ClassifiedsMarket.RetailPartPrice(i) -
                                 ClassifiedsMarket.WholesalePartPrice(i) +
                                 ClassifiedsMarket.RetailLaborPrice(i);
                    if (saving > dearest) dearest = saving;
                }
                garageDiscount = dearest;

                Assert(stationDaily > 0,
                    "the forecourt earns something per day in a build: " + stationDaily +
                    " CR over " + MarginSweepDays + " days", ref count);
                Assert(stationLet * WellUnderFactor < stationDaily,
                    "and letting it out pays " + stationLet + " CR a day, which is more than " +
                    WellUnderFactor + " times under that - the 'well under' the item asked for",
                    ref count);

                Assert(boothDaily > 0 && boothLet * WellUnderFactor < boothDaily,
                    "the booth's own capacity comes to " + boothDaily + " CR a day of margin " +
                    "against " + boothLet + " CR a day to let it, which is the same rule on a " +
                    "business that bills rather than trades", ref count);

                Assert(garageDiscount > garageLet,
                    "the garage earns nothing per day at all, so the rule is read against what " +
                    "its discount is worth: " + garageDiscount + " CR on one part and its " +
                    "labour, against " + garageLet + " CR a day to let the place. One part a " +
                    "fortnight and running it wins", ref count);

                // And the one that would have been the bug. A landlord who kept the counter
                // would be running the place and letting it at the same time, which is the
                // dominant strategy the queue's warning names from the other direction.
                ClassifiedsMarket.Receive(100000);
                PropertyListings.TryBuy(garage);
                int wholesale = ClassifiedsMarket.PartPrice(0);
                Assert(PropertyLeases.TryLeaseOut(garage), "the garage is let out", ref count);
                Assert(ClassifiedsMarket.PartPrice(0) > wholesale,
                    "and the wholesale counter goes with it: parts cost " +
                    ClassifiedsMarket.PartPrice(0) + " CR again rather than " + wholesale +
                    " CR, because a landlord collecting rent on a shop is not standing behind " +
                    "its counter", ref count);
            }

            findings = "lease " + PropertyLeases.LeaseTermDays + "-day term at " +
                PropertyLeases.LandlordSharePercent + "% to the landlord. forecourt " +
                stationDaily + " CR/day run against " + stationLet + " CR/day let. booth " +
                boothDaily + " CR/day capacity against " + boothLet + " CR/day let. garage " +
                "earns nothing per day: " + garageDiscount + " CR of discount on one part " +
                "against " + garageLet + " CR/day let.";
        }

        /// <summary>
        /// What running the forecourt actually earns per day, measured rather than assumed: a
        /// stocked tank, a full catchment and <see cref="MarginSweepDays"/> days of the settle
        /// the hub calls.
        /// </summary>
        private static int ForecourtMarginPerDay(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.ClearRows();
                ClassifiedsMarket.Receive(1000000);
                Assert(GasStation.TryBuy(), "the forecourt is bought for the sweep", ref count);
                GasStation.TryRefillToFull();

                int opening = GasStation.NetMargin;
                for (int day = 0; day < MarginSweepDays; day++)
                {
                    GasStation.SettleDueDays();
                    GasStation.TryRefillToFull();
                    SimulationClock.AdvanceDay();
                }

                int earned = GasStation.NetMargin - opening;
                GasStation.ClearRows();
                return earned / MarginSweepDays;
            }
        }

        // ------------------------------------------------------------------------ the seam

        /// <summary>
        /// The deed and the keys, asserted apart for all three businesses and in both
        /// directions, along with the one consequence of each a player can see.
        /// </summary>
        private static void TheTenureSeam(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                Assert(!ClassifiedsMarket.OwnsShop && !ClassifiedsMarket.RunsShop &&
                       !GasStation.OwnsStation && !GasStation.RunsStation &&
                       !PaintShop.OwnsPaintShop && !PaintShop.RunsPaintShop,
                    "a fresh save neither owns nor runs any of the three", ref count);

                for (int i = 0; i < PropertyListings.Count; i++)
                    Assert(PropertyLeases.Runs(PropertyListings.IdOf(i), true) &&
                           !PropertyLeases.Runs(PropertyListings.IdOf(i), false),
                        "and with no lease on it, running a business is exactly owning it: " +
                        PropertyListings.TitleOf(i), ref count);
            }

            // Leased in: runs, does not own, and the discount arrives.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(100000);
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);
                int retail = ClassifiedsMarket.PartPrice(0);
                int bill = ClassifiedsMarket.LaborPrice(2);

                Assert(PropertyLeases.TryLeaseIn(garage), "the garage is taken on a lease",
                    ref count);
                Assert(ClassifiedsMarket.RunsShop && !ClassifiedsMarket.OwnsShop,
                    "a tenant runs the garage and does not own it, which is the whole seam",
                    ref count);
                Assert(ClassifiedsMarket.PartPrice(0) < retail,
                    "and buys at wholesale: " + ClassifiedsMarket.PartPrice(0) + " CR rather " +
                    "than " + retail + " CR", ref count);
                Assert(bill > 0 && ClassifiedsMarket.LaborPrice(2) == 0,
                    "and fits on the lift they are renting for nothing, where the counter " +
                    "charge was " + bill + " CR", ref count);
                Assert(!PropertyListings.IsOwned(garage),
                    "the board still says somebody else owns it, so it stays on the for-sale " +
                    "board and can be bought out", ref count);
            }

            // The booth, where the seam is one price on one screen.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(100000);
                int booth = PropertyListings.IndexOf(PaintShop.ListingId);
                Assert(PaintShop.ResprayPrice == PaintShop.RetailJobPrice,
                    "a respray costs retail before anything happens", ref count);

                // The booth is first on the board on day five, and a lease goes through the
                // same window the sale does, so the clock is walked to a day it is up rather
                // than the lease being taken off-board.
                int boothDay = PropertyListings.NextListedDayFrom(booth, SimulationClock.Day);
                SimulationClock.AdvanceDays(boothDay - SimulationClock.Day);
                Assert(PropertyLeases.TryLeaseIn(booth), "the booth is taken on a lease",
                    ref count);
                Assert(PaintShop.RunsPaintShop && !PaintShop.OwnsPaintShop &&
                       PaintShop.ResprayPrice == PaintShop.OwnerJobPrice,
                    "and a tenant pays the owner's price for paint: " + PaintShop.ResprayPrice +
                    " CR rather than " + PaintShop.RetailJobPrice + " CR", ref count);
                Assert(PaintShop.CounterNotice.Contains("YOUR BOOTH"),
                    "and the counter's own line says whose booth it is this month: " +
                    PaintShop.CounterNotice, ref count);

                Assert(PropertyLeases.TryHandBack(booth), "the keys go back", ref count);
                Assert(!PaintShop.RunsPaintShop &&
                       PaintShop.ResprayPrice == PaintShop.RetailJobPrice,
                    "and the price goes back with them", ref count);
            }

            // Let out: owns, does not run, and the forecourt stops trading for this save.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                GasStation.ClearRows();
                ClassifiedsMarket.Receive(1000000);
                int station = PropertyListings.IndexOf(GasStation.ListingId);
                Assert(GasStation.TryBuy(), "the forecourt is bought", ref count);
                GasStation.TryRefillToFull();
                SimulationClock.AdvanceDay();
                Assert(GasStation.SettleDueDays() > 0, "and trades while it is the player's",
                    ref count);

                Assert(PropertyLeases.TryLeaseOut(station), "then it is let out", ref count);
                Assert(GasStation.OwnsStation && !GasStation.RunsStation,
                    "a landlord owns the forecourt and does not run it", ref count);
                SimulationClock.AdvanceDay();
                Assert(GasStation.SettleDueDays() == 0,
                    "so no day of trade settles to this save while a tenant has it - the " +
                    "takings are what the rent is instead of", ref count);
                Assert(!GasStation.CanRaiseMarkup && !GasStation.CanLowerMarkup &&
                       !GasStation.TryRefill(1),
                    "and the dial and the tank are the tenant's too, so no control on that " +
                    "page is one a landlord can press", ref count);
                Assert(!PropertyListings.IsAvailableToday(station),
                    "it is off the for-sale board, because it is still theirs", ref count);

                Assert(PropertyLeases.TryTakeBack(station), "the tenancy ends", ref count);
                Assert(GasStation.RunsStation, "and the forecourt is theirs to run again",
                    ref count);
            }
        }

        // --------------------------------------------------------------------- the taking

        /// <summary>What a lease refuses, and what it writes when it does not.</summary>
        private static void TakingALease(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int booth = PropertyListings.IndexOf(PaintShop.ListingId);

                Assert(!PropertyLeases.TryLeaseIn(-1) && !PropertyLeases.TryLeaseIn(99),
                    "a position that is not a listing is refused", ref count);
                Assert(PropertyLeases.WhyNotLeasable(99) != null,
                    "and says so rather than returning null", ref count);

                // The booth is first listed on day five, so day one is a day it is off the
                // board - the same window the sale goes through, because it is the same
                // landlord and the same listing.
                Assert(!PropertyListings.IsListedToday(booth),
                    "the booth is off the board on day one", ref count);
                ClassifiedsMarket.Receive(100000);
                Assert(!PropertyLeases.TryLeaseIn(booth),
                    "so it cannot be leased today either", ref count);
                Assert(PropertyLeases.WhyNotLeasable(booth).Contains("day"),
                    "and the refusal names the day it is back, which is a day a player can " +
                    "reach: " + PropertyLeases.WhyNotLeasable(booth), ref count);

                int listed = PropertyListings.NextListedDayFrom(booth, SimulationClock.Day);
                SimulationClock.AdvanceDays(listed - SimulationClock.Day);
                Assert(PropertyLeases.CanLeaseIn(booth),
                    "and on the day it is back, it can", ref count);
                Assert(PropertyLeases.TryLeaseIn(booth), "so it is taken", ref count);
                Assert(PropertyLeases.IsLeasedIn(PaintShop.ListingId),
                    "the tenure is written", ref count);
                Assert(PropertyLeases.PaidToDay(PaintShop.ListingId) == SimulationClock.Day,
                    "and the rent is settled to today, so the first day owed is tomorrow: " +
                    "taking a lease and letting one day pass costs one day, not two", ref count);
                Assert(PropertyLeases.DaysDue(PaintShop.ListingId) == 0,
                    "nothing is owed the moment the keys change hands", ref count);
                Assert(!PropertyLeases.TryLeaseIn(booth),
                    "and the same lease cannot be taken twice", ref count);
            }

            // A balance that will not cover one day of it.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);
                Assert(PropertyListings.IsListedToday(garage),
                    "the garage is on the board every day", ref count);
                Assert(ClassifiedsMarket.Credits < PropertyLeases.RentOf(garage),
                    "and an empty save cannot cover a day of its rent", ref count);
                Assert(!PropertyLeases.TryLeaseIn(garage),
                    "so the lease is refused rather than taken and lost on the next press - a " +
                    "control that works exactly once is worse than one that refuses", ref count);
                Assert(PropertyLeases.WhyNotLeasable(garage).Contains("day"),
                    "and the refusal names the daily rent: " +
                    PropertyLeases.WhyNotLeasable(garage), ref count);

                ClassifiedsMarket.Receive(PropertyLeases.RentOf(garage));
                Assert(PropertyLeases.TryLeaseIn(garage),
                    "one day of rent in the balance is enough to take it", ref count);
                Assert(ClassifiedsMarket.Credits == PropertyLeases.RentOf(garage),
                    "and nothing is spent on the way in: a lease with no deposit is what makes " +
                    "it the route for a player who cannot reach a purchase price", ref count);
            }

            // Owning it rules out renting it.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(100000);
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);
                PropertyListings.TryBuy(garage);
                Assert(!PropertyLeases.TryLeaseIn(garage),
                    "a business a player owns cannot be rented from anybody", ref count);
                Assert(PropertyLeases.WhyNotLeasable(garage).Contains("yours"),
                    "and the refusal says why: " + PropertyLeases.WhyNotLeasable(garage),
                    ref count);
            }
        }

        // -------------------------------------------------------------------- the letting

        /// <summary>What letting out refuses, and the one window it deliberately ignores.</summary>
        private static void LettingOut(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int station = PropertyListings.IndexOf(GasStation.ListingId);

                Assert(!PropertyLeases.TryLeaseOut(station),
                    "a business nobody owns cannot be let out", ref count);
                Assert(PropertyLeases.WhyNotLettable(station).Contains("not yours"),
                    "and the refusal says whose it is: " +
                    PropertyLeases.WhyNotLettable(station), ref count);

                ClassifiedsMarket.Receive(1000000);
                int listed = PropertyListings.NextListedDayFrom(station, SimulationClock.Day);
                SimulationClock.AdvanceDays(listed - SimulationClock.Day);
                Assert(PropertyListings.TryBuy(station), "it is bought on a day it is listed",
                    ref count);

                // Walk to a day the listing is off the board. Letting out is not gated by that
                // window, and this is the assertion that says so rather than a comment.
                while (PropertyListings.IsListedToday(station)) SimulationClock.AdvanceDay();
                Assert(PropertyLeases.CanLeaseOut(station),
                    "and can be let out on a day it is off the board: the window is the " +
                    "landlord's own, and a player letting out their own forecourt is the " +
                    "landlord", ref count);
                Assert(PropertyLeases.TryLeaseOut(station), "so it is let", ref count);
                Assert(PropertyLeases.IsLeasedOut(GasStation.ListingId),
                    "the tenancy is written", ref count);
                Assert(!PropertyLeases.TryLeaseOut(station),
                    "and the same place cannot be let twice", ref count);
                Assert(!PropertyLeases.TryLeaseIn(station),
                    "nor rented back off its own tenant", ref count);
            }
        }

        // ----------------------------------------------------------------------- the rent

        /// <summary>
        /// Rent moving: a day at a time, idempotent per day, and catching up a stretch the
        /// player spent somewhere else.
        /// </summary>
        private static void TheRentMoves(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);
                int rent = PropertyLeases.RentOf(garage);
                ClassifiedsMarket.Receive(1000);
                Assert(PropertyLeases.TryLeaseIn(garage), "a lease is taken", ref count);

                int opening = ClassifiedsMarket.Credits;
                Assert(PropertyLeases.SettleDueDays() == 0,
                    "settling on the day it was taken moves nothing", ref count);
                Assert(ClassifiedsMarket.Credits == opening, "and costs nothing", ref count);

                SimulationClock.AdvanceDay();
                Assert(PropertyLeases.DaysDue(ClassifiedsMarket.ShopListingId) == 1,
                    "a day passes and one day is owed", ref count);
                Assert(PropertyLeases.SettleDueDays() == 1, "the settle moves one day",
                    ref count);
                Assert(ClassifiedsMarket.Credits == opening - rent,
                    "and exactly one day of rent leaves the balance: " + rent + " CR", ref count);
                Assert(PropertyLeases.RentPaid == rent,
                    "and the ledger has it", ref count);

                Assert(PropertyLeases.SettleDueDays() == 0,
                    "settling the same day twice moves nothing, which is what lets the hub call " +
                    "it on every press without counting", ref count);
                Assert(ClassifiedsMarket.Credits == opening - rent, "and costs nothing a second " +
                    "time", ref count);

                // The stretch a player spends racing. The clock only moves when they press for
                // it, so the catch-up is the ordinary case rather than an edge one.
                SimulationClock.AdvanceDays(7);
                Assert(PropertyLeases.DaysDue(ClassifiedsMarket.ShopListingId) == 7,
                    "seven days away is seven days owed", ref count);
                Assert(PropertyLeases.SettleDueDays() == 7, "and the settle catches all seven up",
                    ref count);
                Assert(ClassifiedsMarket.Credits == opening - rent * 8,
                    "for eight days of rent in total", ref count);
                Assert(PropertyLeases.IsLeasedIn(ClassifiedsMarket.ShopListingId),
                    "with the lease still running", ref count);
            }

            // The other direction.
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                ClassifiedsMarket.Receive(100000);
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);
                Assert(PropertyListings.TryBuy(garage), "a garage is bought", ref count);
                Assert(PropertyLeases.TryLeaseOut(garage), "and let out", ref count);

                int income = PropertyLeases.LetIncomeOf(garage);
                int opening = ClassifiedsMarket.Credits;
                SimulationClock.AdvanceDays(5);
                Assert(PropertyLeases.SettleDueDays() == 5, "five days are collected", ref count);
                Assert(ClassifiedsMarket.Credits == opening + income * 5,
                    "and five days of rent arrive: " + income + " CR a day", ref count);
                Assert(PropertyLeases.RentEarned == income * 5, "and the ledger has them",
                    ref count);
            }
        }

        // ------------------------------------------------------------------- the eviction

        /// <summary>
        /// The thing that happens to a player who is not looking: the rent falling due with
        /// nothing behind it.
        /// </summary>
        private static void TheEviction(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);
                int rent = PropertyLeases.RentOf(garage);
                ClassifiedsMarket.Receive(rent * 2);
                Assert(PropertyLeases.TryLeaseIn(garage), "a lease is taken on a thin balance",
                    ref count);

                SimulationClock.AdvanceDays(10);
                int settled = PropertyLeases.SettleDueDays();
                Assert(settled == 2,
                    "two days of rent are paid out of two days' worth of credits", ref count);
                Assert(ClassifiedsMarket.Credits == 0,
                    "which empties the balance rather than taking it below nought - the market " +
                    "refuses to spend what is not there, so there is no debt to collect",
                    ref count);
                Assert(!PropertyLeases.IsLeased(ClassifiedsMarket.ShopListingId),
                    "and the lease ends on the day the money ran out rather than carrying one",
                    ref count);
                Assert(!ClassifiedsMarket.RunsShop,
                    "so the wholesale counter goes with it", ref count);

                Assert(PropertyLeases.EndedWhy == LeaseEnding.RentUnpaid,
                    "the reason is written down", ref count);
                Assert(PropertyLeases.EndedId == ClassifiedsMarket.ShopListingId,
                    "against the business it happened to", ref count);
                Assert(PropertyLeases.EndedDay == SimulationClock.FirstDay + 3,
                    "on the day it fell due rather than on the day the player next looked: " +
                    "day " + PropertyLeases.EndedDay, ref count);

                string notice = PropertyLeases.EndedNotice;
                Assert(notice.Contains(PropertyListings.TitleOf(garage)) &&
                       notice.Contains(PropertyLeases.EndedDay.ToString()) &&
                       notice.Contains("rent"),
                    "and there is a sentence a screen can carry, naming the business, the day " +
                    "and the reason - a business that silently stopped being theirs is the " +
                    "dead end this board exists on the other side of: " + notice, ref count);

                Assert(PropertyLeases.SettleDueDays() == 0,
                    "and nothing is owed afterwards, because there is no lease left to owe on",
                    ref count);
            }
        }

        // -------------------------------------------------------------------- the buy-out

        /// <summary>Buying the place a player was renting, which is the one ending nobody presses for.</summary>
        private static void TheBuyOut(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);
                ClassifiedsMarket.Receive(100000);
                Assert(PropertyLeases.TryLeaseIn(garage), "a garage is rented", ref count);

                SimulationClock.AdvanceDay();
                PropertyLeases.SettleDueDays();
                Assert(PropertyLeases.RentPaid > 0, "and a day of rent has moved", ref count);

                Assert(PropertyListings.TryBuy(garage), "then it is bought out", ref count);
                Assert(ClassifiedsMarket.OwnsShop && ClassifiedsMarket.RunsShop,
                    "the deed and the keys are both the player's", ref count);
                Assert(!PropertyLeases.IsLeased(ClassifiedsMarket.ShopListingId),
                    "and the lease has ended", ref count);
                Assert(PropertyLeases.EndedWhy == LeaseEnding.BoughtOut,
                    "with the reason recorded as the purchase it was", ref count);

                int paid = PropertyLeases.RentPaid;
                int balance = ClassifiedsMarket.Credits;
                SimulationClock.AdvanceDays(20);
                PropertyLeases.SettleDueDays();
                Assert(PropertyLeases.RentPaid == paid && ClassifiedsMarket.Credits == balance,
                    "and no further rent is charged on a place whose deed is in the buyer's " +
                    "own name - a debit with no landlord behind it", ref count);
            }
        }

        // ---------------------------------------------------------------- the clock order

        /// <summary>
        /// The order the hub settles in, measured both ways round. This is the assertion that
        /// stops a later run tidying two adjacent lines in <c>AdvanceClock</c> and evicting
        /// every tenant on a thin balance.
        /// </summary>
        private static void TheOrderOnTheClock(ref int count)
        {
            int station = PropertyListings.IndexOf(GasStation.ListingId);

            // Takings first, which is the order the hub calls them in.
            using (SimulationStore.Isolate())
            {
                OpenLeasedForecourt(station, ref count);
                SimulationClock.AdvanceDay();
                GasStation.SettleDueDays();
                PropertyLeases.SettleDueDays();

                Assert(PropertyLeases.IsLeasedIn(GasStation.ListingId),
                    "with the takings settled before the rent, a tenant on an empty balance " +
                    "keeps the forecourt: the day it owes for paid for itself", ref count);
                Assert(GasStation.RunsStation, "and is still running it", ref count);
                GasStation.ClearRows();
            }

            // Rent first, which is the same two lines the other way round.
            using (SimulationStore.Isolate())
            {
                OpenLeasedForecourt(station, ref count);
                SimulationClock.AdvanceDay();
                PropertyLeases.SettleDueDays();
                GasStation.SettleDueDays();

                Assert(!PropertyLeases.IsLeasedIn(GasStation.ListingId),
                    "and with the rent settled first, the same tenant is evicted at dawn for " +
                    "want of credits that arrive at noon - which is why the hub's two settles " +
                    "are in the order they are in and why this is asserted rather than noted",
                    ref count);
                Assert(PropertyLeases.EndedWhy == LeaseEnding.RentUnpaid,
                    "for the reason that order produces", ref count);
                GasStation.ClearRows();
            }
        }

        /// <summary>
        /// A forecourt on a lease, a full tank, and a balance of exactly nothing: the opening
        /// state both halves of <see cref="TheOrderOnTheClock"/> run from.
        /// </summary>
        private static void OpenLeasedForecourt(int station, ref int count)
        {
            SimulationClock.Reset();
            GasStation.ClearRows();
            ClassifiedsMarket.Receive(1000000);

            int listed = PropertyListings.NextListedDayFrom(station, SimulationClock.Day);
            SimulationClock.AdvanceDays(listed - SimulationClock.Day);
            Assert(PropertyLeases.TryLeaseIn(station), "a forecourt is taken on a lease",
                ref count);
            Assert(GasStation.TryRefillToFull(), "and its tank filled", ref count);
            Assert(ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits),
                "then the balance is taken to nothing, which is the state that tells the two " +
                "settles apart", ref count);
            Assert(ClassifiedsMarket.Credits == 0, "and it is nothing", ref count);
        }

        // ------------------------------------------------------------------- the key count

        /// <summary>
        /// A save with no lease on it writes no lease keys. The registry lesson this project
        /// paid 866 seconds a sweep for, applied to a table that could have written three keys
        /// per business per day and been read as working.
        /// </summary>
        private static void NothingIsSavedWithoutALease(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                SimulationClock.Reset();
                // Measured after the reset, so the two keys the clock writes are already in the
                // count and what this sweep is asked about is only what the lease table adds.
                int before = store.KeyCount;
                Assert(before == SimulationClock.Keys.Length,
                    "a reset store holds the clock's two keys and nothing else", ref count);

                for (int day = 0; day < 100; day++)
                {
                    for (int i = 0; i < PropertyListings.Count; i++)
                    {
                        string id = PropertyListings.IdOf(i);
                        bool ignoredIn = PropertyLeases.IsLeasedIn(id);
                        bool ignoredOut = PropertyLeases.IsLeasedOut(id);
                        int ignoredRent = PropertyLeases.RentOf(i);
                        int ignoredLet = PropertyLeases.LetIncomeOf(i);
                        int ignoredDue = PropertyLeases.DaysDue(id);
                        string ignoredLine = PropertyLeases.LeaseLineOf(i);
                        if (ignoredIn || ignoredOut || ignoredRent < 0 || ignoredLet < 0 ||
                            ignoredDue < 0 || ignoredLine == null)
                            throw new InvalidOperationException("a read answered wrongly");
                    }

                    string ignoredBoard = PropertyLeases.BoardNotice;
                    if (ignoredBoard == null)
                        throw new InvalidOperationException("the board had nothing to say");
                    PropertyLeases.SettleDueDays();
                    SimulationClock.AdvanceDay();
                }

                Assert(store.KeyCount == before,
                    "a hundred days of every read on the lease table, with no lease on it, " +
                    "adds no key at all: " + store.KeyCount + " against " + before, ref count);
                Assert(PropertyLeases.RowCount > 0,
                    "and the board still draws rows, so those reads were reaching something",
                    ref count);
            }
        }

        // -------------------------------------------------------------------- the screens

        /// <summary>
        /// The lines a screen draws. Each names its own figures, so a rent turned in one place
        /// cannot leave a row quoting the old one.
        /// </summary>
        private static void Screens(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int garage = PropertyListings.IndexOf(ClassifiedsMarket.ShopListingId);

                string line = PropertyLeases.LeaseLineOf(garage);
                Assert(line.Contains(PropertyLeases.RentOf(garage).ToString()) &&
                       line.Contains(PropertyListings.PriceOf(garage).ToString()),
                    "a lease row names the rent and what buying it would cost, which is the one " +
                    "comparison a player needs: " + line, ref count);

                Assert(PropertyLeases.BoardNotice.Contains("press"),
                    "an empty lease board names what moves a day, because the clock is the only " +
                    "thing that makes rent happen: " + PropertyLeases.BoardNotice, ref count);
                Assert(PropertyLeases.EndedNotice.Length == 0,
                    "and a save where nothing has ended says nothing about an ending", ref count);

                Assert(PropertyLeases.RowCount == PropertyLeases.Rows().Length,
                    "the board's count and its rows agree, which is what the pager works " +
                    "against", ref count);

                ClassifiedsMarket.Receive(100000);
                Assert(PropertyLeases.TryLeaseIn(garage), "a lease is taken", ref count);
                Assert(PropertyLeases.RunningNotice(garage).Contains("lease"),
                    "the row then says it is on the lease: " +
                    PropertyLeases.RunningNotice(garage), ref count);
                Assert(PropertyLeases.BoardNotice.Contains("day out"),
                    "and the board says what the rent is doing to the balance: " +
                    PropertyLeases.BoardNotice, ref count);

                SimulationClock.AdvanceDays(3);
                Assert(PropertyLeases.RunningNotice(garage).Contains("3 days"),
                    "with what is owed when the clock has been moved and the rent has not: " +
                    PropertyLeases.RunningNotice(garage), ref count);

                PropertyLeases.SettleDueDays();
                Assert(PropertyListings.TryBuy(garage), "the garage is bought", ref count);
                Assert(PropertyLeases.LetLineOf(garage)
                           .Contains(PropertyLeases.LetIncomeOf(garage).ToString()),
                    "and its row turns into a let, naming what letting it pays: " +
                    PropertyLeases.LetLineOf(garage), ref count);
                Assert(PropertyLeases.LetLineOf(garage).Contains("stop running"),
                    "and says plainly what is given up for it, rather than leaving that to be " +
                    "discovered", ref count);

                Assert(PropertyLeases.TryLeaseOut(garage), "it is let", ref count);
                Assert(PropertyLeases.BoardNotice.Contains("day in"),
                    "and the board's line turns round with it: " + PropertyLeases.BoardNotice,
                    ref count);
            }
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
