using System;
using System.Collections.Generic;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The property board: which businesses are up for sale on a given day, and the one door a
    /// player buys one through.
    ///
    /// <para><b>What this item exists to replace.</b> Each of the three businesses has, until
    /// now, been a button that appears the moment the balance covers it -
    /// <see cref="ClassifiedsMarket.BuyMechanicShop"/> on DK JOBS / CAREERS,
    /// <see cref="GasStation.TryBuy"/> beside it, <see cref="PaintShop.TryBuy"/> on DEP BOYS /
    /// BOOTH. A business a player cannot miss is not property; it is a price tag on a ladder
    /// rung. The queue's word for what it should be instead is <i>watched for</i>, and that is
    /// what a window does: a listing is on the board for a run of days, comes off, and comes
    /// back.</para>
    ///
    /// <para><b>A window, not a lottery, and the precedent is in this repository.</b>
    /// <see cref="StreetHangout.IsPresentOn"/> decides who is in the yard tonight with
    /// <c>(day - first) % every == 0</c>, and the reason it is a cadence rather than a draw is
    /// written there: a lottery cannot be reasoned about, cannot be swept, and gives a player
    /// nothing to learn. A listing needs one number more than a racer does - how long it
    /// stays once it arrives - so the test is <c>(day - first) % every &lt; runs</c>, which is
    /// the same statement with a width. Everything a screen asks about the board, including
    /// when a thing comes back, is arithmetic on those three numbers.</para>
    ///
    /// <para><b>This class saves nothing, and that is a decision rather than an omission.</b>
    /// The board has no key, no per-listing key and no per-day key: <see cref="Keys"/> returns
    /// an empty array and a suite asserts it is empty rather than a comment claiming it. Two
    /// reasons. The registry one, which this project has paid for once already - a churning
    /// per-id collection put thousands of <c>PlayerPrefs</c> keys through the Windows registry
    /// and cost 866 seconds a sweep until the store seam landed - and a board that rolled
    /// itself nightly and wrote what it rolled would be that shape again, with one key per
    /// listing per cycle. The sharper one: a schedule that is pure arithmetic over
    /// <see cref="SimulationClock.Day"/> is the same board on every save, so what a player
    /// sees can be checked against what the suite computes, and a save restored from backup
    /// cannot disagree with the game about what is for sale. Ownership is still saved - by the
    /// three businesses themselves, where it already was. Nothing about ownership moves here.
    /// </para>
    ///
    /// <para><b>The one door, and what is deliberately left as two.</b>
    /// <see cref="TryBuy"/> refuses a listing that is not on the board today and then calls
    /// the business's own purchase verb. The three verbs themselves are untouched and still
    /// refuse exactly what they refused before. So the window is on the <i>route</i>, not on
    /// the mechanics: every screen a player can press goes through this class, while the
    /// simulation, the sweep and the suites that own those verbs keep calling them directly -
    /// the same arrangement <see cref="ShopDemand.TryServeToday"/> has, where the model's door
    /// and the player's door are not the same door. Gating the verbs themselves would have
    /// been the obvious move and the wrong one: it would have made every existing suite's
    /// setup depend on today's date, and
    /// <c>DripKings.EditorTools.TabletLayoutSmokeTests.StockUp</c> would have quietly bought
    /// nothing on day one and left the second sweep measuring the first sweep's slate.</para>
    ///
    /// <para><b>Why the garage is listed every day while the other two come and go.</b> The
    /// yard's own table keeps its host on a cadence of one night so the yard is never empty,
    /// and the reason given there holds twice over here: the garage is the first business, the
    /// one the day-work ceiling and the skill ladder are both measured against, and a board
    /// that could be empty on the day a player finally has 500 CR would be a stall dressed as
    /// a feature. So the floor is a row rather than an accident of three cadences. The
    /// forecourt and the booth are the ones worth watching for, and their cycles are 7 and 11
    /// so the board is not the same two weeks running.</para>
    ///
    /// <para><b>What a player has to do to see the board change, stated here rather than
    /// discovered.</b> <see cref="SimulationClock"/> has no tick - no coroutine, no
    /// <c>Update</c> - so the day turns only when something calls for it, and in a shipped
    /// build the only thing that does is the hub's own clock control, which moves a half-day a
    /// press. Two presses is a day. That is why every line this class writes for a screen
    /// names a day number rather than a wait: "listed on day 10" is something a player can act
    /// on with a control that exists, and "back in a few days" is not.</para>
    ///
    /// <para><b>The lease is next door rather than a kind field here.</b> The run that built
    /// this board left no kind on a listing, because a kind with one value is a constant
    /// dressed as a factor, and said the window arithmetic was what leasing would want from it.
    /// That is what happened: <see cref="PropertyLeases"/> reads this board - the same ids, the
    /// same prices, the same window - and holds the tenure, the rent and the two verbs. A
    /// listing is still one listing; what changed is that there are now two things a player can
    /// press on it. The one line that crosses back the other way is in <see cref="TryBuy"/>,
    /// which ends a lease a player has just bought out of.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PropertyListings
    {
        /// <summary>One business, and the days it can be bought on.</summary>
        public sealed class Listing
        {
            internal Listing(string id, string title, int firstDay, int everyDays,
                int runsForDays, Func<int> price, Func<string> line, Func<string> bought,
                Func<bool> owned, Func<bool> buy)
            {
                Id = id;
                Title = title;
                FirstDay = firstDay;
                EveryDays = everyDays;
                RunsForDays = runsForDays;
                price1 = price;
                line1 = line;
                bought1 = bought;
                owned1 = owned;
                buy1 = buy;
            }

            private readonly Func<int> price1;
            private readonly Func<string> line1;
            private readonly Func<string> bought1;
            private readonly Func<bool> owned1;
            private readonly Func<bool> buy1;

            /// <summary>
            /// What this listing is called in code, forever. Never the index, for the reason
            /// the yard's cast spells its own ids: a board is content, content gets reordered,
            /// and anything keyed off a position would point at the wrong business the first
            /// time a row moved. Nothing saves it today - this class saves nothing - and it is
            /// here so that the leasing item below this one on the queue has something to key
            /// a lease off that is not a row number.
            /// </summary>
            public string Id { get; }

            /// <summary>How the listing heads its own row.</summary>
            public string Title { get; }

            /// <summary>The first day it is ever on the board.</summary>
            public int FirstDay { get; }

            /// <summary>
            /// How often it comes round, in days. One means every day. Never nought: a cycle of
            /// nought is a listing that exists and never appears, which the suite refuses
            /// rather than dividing by - the same refusal the yard makes of a cadence of
            /// nought.
            /// </summary>
            public int EveryDays { get; }

            /// <summary>
            /// How many days it stays once it arrives. At least one, and never more than
            /// <see cref="EveryDays"/>: a run longer than its own cycle is a listing that never
            /// comes off, which is the balance-unlock button this item replaces, wearing a
            /// schedule.
            /// </summary>
            public int RunsForDays { get; }

            /// <summary>What it is asking, read off the business rather than written here.</summary>
            public int Price => price1 == null ? 0 : price1();

            /// <summary>
            /// The line under its title, read off the business too. No screen and no row in
            /// this table words a business its own way, so a re-priced forecourt cannot leave
            /// a board saying the old number.
            /// </summary>
            public string Line => line1 == null ? "" : line1();

            /// <summary>
            /// What this listing says back the moment it is bought, read after the purchase so
            /// it can name what has just changed rather than what was on offer.
            ///
            /// <para>Per listing rather than one sentence for the board, and that is the whole
            /// reason this field exists. Each of the three businesses had its own line on the
            /// screen that used to sell it, and two of them earned theirs: the forecourt's
            /// named the fuel that came with it, because the fuel is most of the price and a
            /// player reading only the number would think they had bought an empty hole in the
            /// ground, and the booth's named the price its owner now pays for a respray,
            /// because that is the one effect of the purchase a player can see and a row that
            /// said "BUY" is a poor place to learn it. Collapsing three doors into one must not
            /// cost three sentences.</para>
            /// </summary>
            public string Bought => bought1 == null ? "" : bought1();

            /// <summary>Whether this save already owns it.</summary>
            public bool Owned => owned1 != null && owned1();

            /// <summary>The business's own purchase verb. Called only by <see cref="TryBuy"/>.</summary>
            internal bool Buy() => buy1 != null && buy1();
        }

        // The board. The garage first and on a cycle of one, because the floor this class
        // promises - there is always something to buy - is this row and not an accident of the
        // two under it. The other two cycles are 7 and 11 so they drift against each other
        // rather than arriving together every fortnight: over a 77-day stretch the forecourt is
        // up 33 days, the booth 28, both together 12 and neither 28. Ids are spelled once, here.
        //
        // The run lengths are the part worth arguing about and they are set from the other end:
        // what a player has to do to catch one. The hub's clock moves a half-day a press, so a
        // three-day run is six presses of slack on a forecourt and a four-day run eight on a
        // booth - enough that a player who sees it and goes to earn the price can come back,
        // and short enough that it is a thing they came back for.
        private static readonly Listing[] board =
        {
            new Listing("mechanic-shop", "MECHANIC SHOP", SimulationClock.FirstDay, 1, 1,
                () => ClassifiedsMarket.MechanicShopPrice,
                () => ClassifiedsMarket.ShopForSaleNotice,
                () => "Mechanic shop bought. Wholesale parts and labour at cost from here on.",
                () => ClassifiedsMarket.OwnsShop,
                ClassifiedsMarket.BuyMechanicShop),
            new Listing("gas-station", "GAS STATION", SimulationClock.FirstDay + 2, 7, 3,
                () => GasStation.PurchasePrice,
                () => GasStation.ForSaleNotice,
                () => "Gas station bought, with " + GasStation.TankFills + " fills in the " +
                      "tank. It trades while the days pass.",
                () => GasStation.OwnsStation,
                GasStation.TryBuy),
            new Listing("spray-booth", "SPRAY BOOTH", SimulationClock.FirstDay + 4, 11, 4,
                () => PaintShop.PurchasePrice,
                () => PaintShop.ForSaleNotice,
                () => "Spray booth bought. A respray now costs you " + PaintShop.OwnerJobPrice +
                      " CR for the paint instead of " + PaintShop.RetailJobPrice + " CR.",
                () => PaintShop.OwnsPaintShop,
                PaintShop.TryBuy)
        };

        private static readonly int[] NoRows = new int[0];

        /// <summary>How many businesses the board knows at all, listed today or not.</summary>
        public static int Count => board.Length;

        /// <summary>The listing at that position, or null when out of range.</summary>
        public static Listing At(int index) => IsValid(index) ? board[index] : null;

        /// <summary>Position of the listing with that id, or -1. The only bridge back to an index.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < board.Length; i++)
                if (board[i].Id == id) return i;
            return -1;
        }

        /// <summary>Whether a position names a listing.</summary>
        public static bool IsValid(int index) => index >= 0 && index < board.Length;

        /// <summary>
        /// The id of the listing at that position, or an empty string. The other half of
        /// <see cref="IndexOf"/>, and it exists because <see cref="PropertyLeases"/> keys a
        /// lease off an id while every screen holds a row number: without it the lease verbs
        /// would each have spelled <c>At(index).Id</c> behind a null check, which is four
        /// places for a null reference to live rather than one.
        /// </summary>
        public static string IdOf(int index)
        {
            Listing listing = At(index);
            return listing == null ? string.Empty : listing.Id;
        }

        // ------------------------------------------------------------------ the window

        /// <summary>
        /// Whether this listing is on the board on that date. A pure read of the cycle, so a
        /// screen, a suite and a sweep all answer the same question the same way and none of
        /// them has to have been there on the day.
        /// </summary>
        public static bool IsListedOn(int index, int day)
        {
            Listing listing = At(index);
            if (listing == null) return false;
            if (day < listing.FirstDay) return false;
            return (day - listing.FirstDay) % listing.EveryDays < listing.RunsForDays;
        }

        /// <summary>Whether it is on the board today.</summary>
        public static bool IsListedToday(int index) =>
            IsListedOn(index, SimulationClock.Day);

        /// <summary>Whether this save already owns it.</summary>
        public static bool IsOwned(int index)
        {
            Listing listing = At(index);
            return listing != null && listing.Owned;
        }

        /// <summary>
        /// Whether it is on the board and still somebody else's. An owned business comes off
        /// the board rather than sitting there sold: the board is what is for sale, and a row
        /// that said "YOURS" beside a price would be a listing a player cannot act on.
        /// </summary>
        public static bool IsAvailableOn(int index, int day) =>
            IsListedOn(index, day) && !IsOwned(index);

        /// <summary>Whether it can be bought today.</summary>
        public static bool IsAvailableToday(int index) =>
            IsAvailableOn(index, SimulationClock.Day);

        /// <summary>
        /// The first day from <paramref name="day"/> onward that this listing is on the board,
        /// which is <paramref name="day"/> itself when it is up now. Never -1 for a real
        /// listing: every cycle repeats, so nothing on this board is ever gone for good, and
        /// the suite holds that rather than this comment claiming it.
        /// </summary>
        public static int NextListedDayFrom(int index, int day)
        {
            Listing listing = At(index);
            if (listing == null) return -1;
            if (day <= listing.FirstDay) return listing.FirstDay;

            int since = (day - listing.FirstDay) % listing.EveryDays;
            return since < listing.RunsForDays ? day : day + (listing.EveryDays - since);
        }

        /// <summary>How many days until it is next on the board; nought while it is up.</summary>
        public static int DaysUntilListed(int index, int day)
        {
            int next = NextListedDayFrom(index, day);
            return next < 0 ? -1 : Mathf.Max(0, next - day);
        }

        /// <summary>How many days until it is next on the board, counted from today.</summary>
        public static int DaysUntilListed(int index) =>
            DaysUntilListed(index, SimulationClock.Day);

        /// <summary>
        /// The last day of the run this listing is in, or -1 when it is not up on that date.
        /// What a screen needs to say how long a player has rather than only that they have
        /// some.
        /// </summary>
        public static int LastListedDayOfRun(int index, int day)
        {
            if (!IsListedOn(index, day)) return -1;
            Listing listing = At(index);
            int since = (day - listing.FirstDay) % listing.EveryDays;
            return day + (listing.RunsForDays - 1 - since);
        }

        /// <summary>
        /// How many days are left on this run, today included, or nought when it is not up.
        /// One means today is the last day.
        /// </summary>
        public static int DaysLeftListed(int index, int day)
        {
            int last = LastListedDayOfRun(index, day);
            return last < 0 ? 0 : last - day + 1;
        }

        /// <summary>How many days are left on this run, counted from today.</summary>
        public static int DaysLeftListed(int index) =>
            DaysLeftListed(index, SimulationClock.Day);

        // ------------------------------------------------------------------- the board

        /// <summary>
        /// The listings on the board on that date, in table order. The board's own order
        /// rather than a sort, so a row does not move under a player's finger on the day a
        /// second listing arrives.
        /// </summary>
        public static int[] AvailableOn(int day)
        {
            var live = new List<int>();
            for (int i = 0; i < board.Length; i++)
                if (IsAvailableOn(i, day)) live.Add(i);
            return live.Count > 0 ? live.ToArray() : NoRows;
        }

        /// <summary>The listings on the board today.</summary>
        public static int[] AvailableToday() => AvailableOn(SimulationClock.Day);

        /// <summary>How many are on the board on that date.</summary>
        public static int AvailableCountOn(int day)
        {
            int count = 0;
            for (int i = 0; i < board.Length; i++)
                if (IsAvailableOn(i, day)) count++;
            return count;
        }

        /// <summary>
        /// How many are on the board today. What the screen's pager counts, so the board pages
        /// against what it draws rather than against the table behind it.
        /// </summary>
        public static int AvailableCount => AvailableCountOn(SimulationClock.Day);

        /// <summary>Whether every business on the board already belongs to this save.</summary>
        public static bool AllOwned
        {
            get
            {
                for (int i = 0; i < board.Length; i++)
                    if (!board[i].Owned) return false;
                return true;
            }
        }

        /// <summary>
        /// The next day something arrives that is not already on the board - the one date a
        /// player who found nothing worth having today actually wants. -1 when there is
        /// nothing left to arrive, which can only mean every business is owned.
        /// </summary>
        public static int NextArrivalDayFrom(int day)
        {
            int soonest = -1;
            for (int i = 0; i < board.Length; i++)
            {
                if (board[i].Owned || IsListedOn(i, day)) continue;
                int next = NextListedDayFrom(i, day);
                if (next < 0) continue;
                if (soonest < 0 || next < soonest) soonest = next;
            }
            return soonest;
        }

        // ------------------------------------------------------------------ the purchase

        /// <summary>
        /// Why this listing cannot be bought right now, in the model's own words, or null when
        /// it can. One place rather than a condition on each screen, so the button a player
        /// sees and the refusal they would get cannot disagree.
        /// </summary>
        public static string WhyUnavailable(int index)
        {
            Listing listing = At(index);
            if (listing == null) return "That is not a listing.";
            if (listing.Owned) return listing.Title + " is already yours.";
            if (!IsListedToday(index))
                return listing.Title + " is not on the board today. Next listed on day " +
                       NextListedDayFrom(index, SimulationClock.Day) + ".";
            if (ClassifiedsMarket.Credits < listing.Price)
                return listing.Title + " is asking " + listing.Price + " CR and the balance " +
                       "will not cover it.";
            return null;
        }

        /// <summary>Whether a press would do something.</summary>
        public static bool CanBuy(int index) => WhyUnavailable(index) == null;

        /// <summary>
        /// Buys a listed business: the one door a player goes through.
        ///
        /// <para>Refuses a listing that is not on the board today and writes nothing, as every
        /// verb in this project's economy does. What it does not do is re-implement the
        /// purchase: the business's own verb spends the credits, writes its own keys and
        /// refuses what it has always refused, so a window added here cannot quietly change
        /// what owning one means.</para>
        ///
        /// <para><b>A lease a player buys out of ends here, and nowhere else.</b> Taking the
        /// deed on a business they were renting is the one way a lease can stop without anyone
        /// pressing a lease control, and a buy-out that left the lease running would charge
        /// rent on a place whose deed is in the buyer's own name - a debit with no landlord
        /// behind it. The call is after the purchase rather than before it, so a refused
        /// purchase leaves the lease exactly where it was.</para>
        /// </summary>
        public static bool TryBuy(int index)
        {
            Listing listing = At(index);
            if (listing == null) return false;
            if (listing.Owned) return false;
            if (!IsListedToday(index)) return false;
            if (!listing.Buy()) return false;

            PropertyLeases.EndOnPurchase(listing.Id);
            return true;
        }

        // ------------------------------------------------------------------- the screens

        /// <summary>What a listing's row says under its title while it is on the board.</summary>
        public static string LineOf(int index)
        {
            Listing listing = At(index);
            return listing == null ? "" : listing.Line;
        }

        /// <summary>What a listing's row is headed.</summary>
        public static string TitleOf(int index)
        {
            Listing listing = At(index);
            return listing == null ? "" : listing.Title;
        }

        /// <summary>What it is asking.</summary>
        public static int PriceOf(int index)
        {
            Listing listing = At(index);
            return listing == null ? 0 : listing.Price;
        }

        /// <summary>
        /// How long a player has, in the fewest words a column that narrow will hold. Named
        /// days rather than a bar, because the hub's clock is the only thing that moves one
        /// and a player counting presses needs a number.
        /// </summary>
        public static string RunLabel(int index)
        {
            int left = DaysLeftListed(index);
            if (left <= 0) return "";
            return left == 1 ? "LAST DAY" : left + " DAYS LEFT";
        }

        /// <summary>
        /// What the right-hand column says on a business's own page when there is no buy
        /// button to put there: that it is yours, or the day it is next on the board. Never a
        /// button, because a control that refuses is the dead end this project has now removed
        /// from six directions.
        /// </summary>
        public static string StatusLabel(int index)
        {
            Listing listing = At(index);
            if (listing == null) return "";
            if (listing.Owned) return "OWNED";
            int next = NextListedDayFrom(index, SimulationClock.Day);
            return next <= SimulationClock.Day ? "LISTED TODAY" : "LISTED DAY " + next;
        }

        /// <summary>
        /// The line a business's own page carries where it used to carry a price: whether it is
        /// on the board, and if not, the day it comes back and what moves a day. The second
        /// half is the part that matters - a player told to wait with no idea what waiting is
        /// made of has been given a dead end in a sentence.
        /// </summary>
        public static string WaitNotice(int index)
        {
            Listing listing = At(index);
            if (listing == null) return "";
            if (listing.Owned) return listing.Title + " is yours.";
            if (IsListedToday(index))
                return "Listed today, " + listing.Price + " CR. " + RunLabel(index) + ".";
            return "Not on the board today. Back on day " +
                   NextListedDayFrom(index, SimulationClock.Day) + ". The hub's clock moves " +
                   "a half-day a press.";
        }

        /// <summary>
        /// What the board says under its rows: what is on it today, and the next date it
        /// changes. The one line on the page that is about the board rather than about a
        /// business.
        /// </summary>
        public static string BoardNotice
        {
            get
            {
                int day = SimulationClock.Day;
                int live = AvailableCountOn(day);
                string head = live == 0
                    ? "Nothing listed today."
                    : live == 1
                        ? "One business listed today."
                        : live + " businesses listed today.";

                if (AllOwned)
                    return head + " Every business on this board is already yours.";

                int next = NextArrivalDayFrom(day);
                if (next < 0) return head + " Listings come and go as the days pass.";
                return head + " Next listing on day " + next + ", and the hub's clock moves a " +
                       "half-day a press.";
            }
        }

        /// <summary>
        /// What a bought listing says back: the business's own sentence, not the board's. See
        /// <see cref="Listing.Bought"/> for why it is per listing.
        /// </summary>
        public static string BoughtNotice(int index)
        {
            Listing listing = At(index);
            return listing == null ? "" : listing.Bought;
        }

        /// <summary>
        /// Every key this class writes: none, and the empty array is the claim rather than a
        /// comment making it. The board is arithmetic over <see cref="SimulationClock.Day"/>
        /// and the ownership it reads belongs to the three businesses, each of which already
        /// has its own <c>Keys()</c>. A suite asserts this is empty before and after a sweep
        /// of two hundred days against a <see cref="MemoryStore"/>, because "it saves nothing"
        /// is exactly the sort of claim that stops being true in the run after the one that
        /// wrote it down.
        /// </summary>
        public static string[] Keys() => new string[0];
    }
}
