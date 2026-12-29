using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// Single-player prototype ledger for classified purchases, installations, and job applications.
    ///
    /// Writes go through <see cref="SimulationStore"/>, which is the player's PlayerPrefs save
    /// in the game and a run's own in-memory store inside a tuning run, so a simulated sale
    /// cannot reach a real balance. PlayerPrefs is NOT suitable for a real multiplayer or
    /// token-based economy.
    /// </summary>
    public static class ClassifiedsMarket
    {
        private const string Prefix = "DripKings.Classifieds.";

        /// <summary>
        /// Where the credit balance is written down. Public because it was spelled by hand in
        /// four places — here, <see cref="LocalGarage"/>, the tuning harness and the editor
        /// suites — and four spellings of one key is three chances to typo the save.
        /// </summary>
        public const string CreditsKey = "DripKings.MVP.Credits";
        private const string ShopKey = Prefix + "MechanicShop";
        private const string AppliedKey = Prefix + "MechanicApplication";
        private const string StockPrefix = Prefix + "ShopStock.";

        public const int MechanicShopPrice = 500;
        public const int CustomPaintPrice = 25;

        /// <summary>Upper bound on shelf stock for one listing; keeps the running total in range.</summary>
        public const int MaxShopStockPerListing = 999;

        /// <summary>
        /// What a listing will go on: every car, or only cars of one body.
        ///
        /// Typed rather than a sentence, which is what the fitment item bought a run ago: a
        /// second kind of fitment is a member here rather than a new spelling of a string in
        /// however many entries the catalogue holds. The player-facing wording lives in
        /// <see cref="FitmentLabel"/>, once.
        ///
        /// <para>A car's own body is <see cref="CarCatalog.BodyClass"/> and deliberately not
        /// this type. A car must not be able to declare itself <see cref="Anything"/>, which
        /// would quietly make every part in the game fit it; two types make that unsayable
        /// rather than something a suite has to catch. The one mapping between them lives in
        /// <see cref="PartFitting.Fits"/>.</para>
        ///
        /// <see cref="Unknown"/> is nought deliberately. <see cref="GetPart"/> hands back
        /// <c>default(Part)</c> for an index that is not a listing, and a zero value of
        /// <see cref="Anything"/> would have that non-listing claim it fits every car. No
        /// catalogue entry may carry Unknown; the classifieds suite fails if one does.
        /// </summary>
        public enum PartFitment
        {
            Unknown = 0,
            Anything = 1,
            Coupe = 2,
            Sedan = 3
        }

        public struct Part
        {
            public readonly string Name;
            public readonly string Description;
            public readonly int Price;
            public readonly int Labor;
            public readonly PartFitment Fitment;

            public Part(string name, string description, int price, int labor, PartFitment fitment)
            {
                Name = name;
                Description = description;
                Price = price;
                Labor = labor;
                Fitment = fitment;
            }
        }

        // Fitment is stated by every entry rather than defaulted by the constructor. A default
        // would let a later entry say nothing and be read as fitting everything, which is the
        // one wrong answer: a part that fits nothing is a visible bug, a part that silently
        // fits everything is a wrong purchase nobody can see coming.
        //
        // THE CATALOGUE IS DELIBERATELY NOT GROWN HERE, and the wrong-part item is the one that
        // would have grown it. Three reasons, in order of consequence. CustomerFlow.NeedFor is
        // a modulus over PartCount, so a fourth listing changes what every simulated customer
        // arrives wanting, and the 180-day sweep table two runs built the demand finding on
        // would quietly become a different table. THE SCREEN IS NO LONGER ONE OF THE REASONS:
        // the three parts screens drew a fixed three rows and a fourth would have run through
        // the footer rule, which the gate held with a tripwire against this catalogue's own
        // length; they now draw a page at a time with a pager, so a fourth listing lands on a
        // second page and the gate checks that paging reaches it instead. The two reasons
        // either side of this one still stand, and they are the ones that matter: a fourth
        // listing still moves the demand table and still rewrites ownership.
        // Part ownership is still keyed off the index below, which five runs
        // have flagged: inserting or reordering an entry rewrites what every existing save
        // owns, and a resale price now makes that cost money. Fitment mattering needs two
        // fitments among the listings that exist, not more listings; content is cheap to add
        // once parts carry a stable id, and dear to add before.
        private static readonly Part[] Catalog =
        {
            new Part("Street Intake", "Entry-level engine airflow upgrade", 60, 20, PartFitment.Anything),
            new Part("Sport Brake Kit", "Big-rotor stopping hardware, two-door spindles", 85, 30, PartFitment.Coupe),
            new Part("Performance Tires", "Street-grip wheel package, four-door bolt pattern", 110, 25, PartFitment.Sedan)
        };

        /// <summary>
        /// The store in force. Read through a property rather than held in a field, so a run
        /// that isolates the simulation takes effect on the next call instead of on the next
        /// domain reload.
        /// </summary>
        private static ISimulationStore Store => SimulationStore.Current;

        public static int PartCount => Catalog.Length;
        public static Part GetPart(int index) => IsValid(index) ? Catalog[index] : default;

        /// <summary>
        /// Whether this index names a listing at all. Public because
        /// <see cref="MechanicSkill"/> has to answer questions about a listing without being
        /// able to tell a missing one from a free one: a skill class that read a defaulted
        /// part would have said a non-listing was a simple job with nought labour on it.
        /// </summary>
        public static bool IsListing(int index) => IsValid(index);

        /// <summary>
        /// What a listing fits. <see cref="PartFitment.Unknown"/> when the index is not a listing,
        /// following the market's habit of answering an invalid index with nothing rather than
        /// throwing.
        /// </summary>
        public static PartFitment FitmentOf(int index) =>
            IsValid(index) ? Catalog[index].Fitment : PartFitment.Unknown;

        /// <summary>
        /// How a listing's fitment reads to a player, in its own right. The words live here
        /// rather than in a screen, so the paper and the service page cannot spell them two
        /// ways. What a row says about this part against <i>this player's</i> car is
        /// <see cref="PartFitting.LabelFor"/>, which falls back to this when it fits.
        /// </summary>
        public static string FitmentLabel(int index)
        {
            switch (FitmentOf(index))
            {
                case PartFitment.Anything: return "Fits anything";
                case PartFitment.Coupe: return "Coupes only";
                case PartFitment.Sedan: return "Sedans only";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// The balance the market spends and receives against.
        ///
        /// Read from the store rather than delegated to <see cref="LocalGarage.SavedCredits"/>,
        /// which reads PlayerPrefs directly, because the market now writes through the store:
        /// a balance written to a run's store and read back from the player's save would mean
        /// a simulated sale earning nothing the simulation could see, and a run reading the
        /// player's real balance. Same key and same fallback as the garage's read, so the game
        /// is unchanged. While a run is isolated the two deliberately disagree — the market
        /// reports the run's balance and the garage the player's, which is what isolation is.
        ///
        /// A store with no balance in it reads as nought. This defaulted to
        /// <see cref="LocalGarage.StarterTestCredits"/> until the starting allowance landed,
        /// which had two consequences worth naming: a player's save reported 1000 credits that
        /// were not in it until something happened to write the key, and every isolated
        /// simulation run — which starts on an empty store by definition — opened the shop
        /// with 1000 credits nobody granted. A default is not a grant; the opening balance is
        /// granted once, explicitly, by <see cref="LocalGarage.EnsureStartingAllowance"/>.
        /// </summary>
        public static int Credits => Mathf.Max(0, Store.GetInt(CreditsKey, 0));
        public static bool OwnsShop => Store.GetInt(ShopKey, 0) == 1;

        /// <summary>
        /// The id the property board and the lease table know the garage by. Spelled once,
        /// here, and read by both of them rather than typed into either.
        /// </summary>
        public const string ShopListingId = "mechanic-shop";

        /// <summary>
        /// Whether the player <i>runs</i> the garage, as against whose name is on the deed.
        /// Every operational read - the wholesale counter, the free labour, the skill ladder's
        /// shortcut and the cue that sends a player here - goes through this; the deed above
        /// stays what decides whether the garage is on the for-sale board and whether it can be
        /// let out.
        ///
        /// <para>The two were one question until leasing, and collapsing them again would break
        /// in both directions at once: a player renting the garage would pay retail for parts
        /// in a shop they are paying rent on, and a player letting theirs out would keep the
        /// wholesale counter while collecting rent for it - which is running the place twice
        /// and is the dominant strategy the queue's balance warning is about.</para>
        /// </summary>
        public static bool RunsShop => PropertyLeases.Runs(ShopListingId, OwnsShop);

        public static bool MechanicApplicationSent => Store.GetInt(AppliedKey, 0) == 1;
        public static bool OwnsPart(int index) =>
            IsValid(index) && Store.GetInt(PartKey(index), 0) == 1;
        public static bool InstalledPart(int index) =>
            IsValid(index) && Store.GetInt(InstalledKey(index), 0) == 1;

        // Owning a mechanic shop unlocks wholesale discounts, and fits anything for nothing
        // because the job is done on the owner's own lift. What a player without a shop can
        // fit themselves is miles driven, and only for the simple half of the catalogue:
        // see MechanicSkill.

        /// <summary>What a listing costs over the counter, before any discount.</summary>
        public static int RetailPartPrice(int index) => IsValid(index) ? Catalog[index].Price : 0;

        /// <summary>
        /// What a listing costs a shop owner: the 25% wholesale discount, rounded up.
        ///
        /// Worked out without asking whether the player owns a shop, because this is the
        /// lowest price the game will ever sell the part for and <see cref="CarValuation"/>
        /// needs that figure rather than the price in front of this particular player. A
        /// resale priced off retail would pay a shop owner more than they paid, which is a
        /// money printer rather than a second-hand market. Split out of
        /// <see cref="PartPrice"/> rather than spelled twice: two spellings of one discount
        /// is one chance for the resale floor to drift above a purchase price.
        /// </summary>
        public static int WholesalePartPrice(int index) =>
            IsValid(index) ? (Catalog[index].Price * 3 + 3) / 4 : 0;

        /// <summary>
        /// What this player pays: wholesale while they run the shop, retail otherwise. Runs
        /// rather than owns since leasing - a tenant buys at the counter they are paying rent
        /// on, and a landlord who has let theirs out buys at the one they let.
        /// </summary>
        public static int PartPrice(int index) =>
            RunsShop ? WholesalePartPrice(index) : RetailPartPrice(index);

        /// <summary>
        /// What a shop charges to fit this listing, before anyone's hands or lift come into
        /// it. The labour twin of <see cref="RetailPartPrice"/>, and split out for the same
        /// kind of reason: <see cref="MechanicSkill"/> grades a job by how much labour it
        /// carries, and grading it by <see cref="LaborPrice"/> - which asks the skill class
        /// whether the job is free - would be an unbounded recursion rather than a wrong
        /// figure.
        /// </summary>
        public static int RetailLaborPrice(int index) => IsValid(index) ? Catalog[index].Labor : 0;

        /// <summary>
        /// What fitting this listing costs <i>this</i> player: nothing when they can do it
        /// themselves or own the shop it would be done in, the counter charge otherwise.
        ///
        /// The two ways of paying nothing are one question here and two in
        /// <see cref="MechanicSkill.NoLabourCharge"/>, which is where they belong: this verb
        /// only ever wanted a price.
        /// </summary>
        public static int LaborPrice(int index)
        {
            if (!IsValid(index)) return 0;
            return MechanicSkill.NoLabourCharge(index) ? 0 : Catalog[index].Labor;
        }

        public static bool BuyPart(int index)
        {
            if (!IsValid(index) || OwnsPart(index)) return false;
            int price = PartPrice(index);
            if (!TrySpend(price)) return false;
            Store.SetInt(PartKey(index), 1);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Pays a mechanic to bolt an owned part to the car being driven.
        ///
        /// <para><b>A part that does not fit is refused here, and nowhere else.</b> That is the
        /// line the wrong-part item draws: the <i>listing</i> is never filtered and the
        /// purchase is never refused, because the mistake is meant to stay possible — but a
        /// brake kit for a two-door does not go on a four-door, and pretending otherwise would
        /// make fitment a label rather than a fact. So the money can be wasted and the part
        /// cannot be fitted, which is exactly what makes <see cref="SellPart"/> the way out.</para>
        ///
        /// <para>The guard is in the model rather than in the screen that draws the button, so
        /// a second caller cannot bypass it — the newspaper view, which no scene reaches,
        /// installs parts too and would have been that caller. Screens still ask
        /// <see cref="PartFitting.FitsDrivenCar"/> first, so a button that cannot work is not
        /// drawn; a refusal here is the backstop, not the message.</para>
        /// </summary>
        public static bool PayToInstall(int index)
        {
            if (!IsValid(index) || !OwnsPart(index) || InstalledPart(index)) return false;
            if (!PartFitting.FitsDrivenCar(index)) return false;
            if (!TrySpend(LaborPrice(index))) return false;
            Store.SetInt(InstalledKey(index), 1);
            Store.Save();
            return true;
        }

        /// <summary>
        /// How the garage is listed while nobody owns it. Here rather than typed on a screen
        /// because two screens now draw it - DK JOBS / CAREERS and the property board - and
        /// the forecourt and the booth each already state their own line on their own class
        /// (<see cref="GasStation.ForSaleNotice"/>, <see cref="PaintShop.ForSaleNotice"/>).
        /// The garage was the one of the three whose line lived on the page that drew it,
        /// which is one screen away from two screens asking different prices for it.
        /// </summary>
        public static string ShopForSaleNotice =>
            "Wholesale parts and self-install privileges. " + MechanicShopPrice + " CR.";

        public static bool BuyMechanicShop()
        {
            if (OwnsShop || !TrySpend(MechanicShopPrice)) return false;
            Store.SetInt(ShopKey, 1);
            Store.Save();
            return true;
        }

        public static bool ApplyForMechanicJob()
        {
            if (MechanicApplicationSent) return false;
            Store.SetInt(AppliedKey, 1);
            Store.Save();
            return true;
        }

        // Shop shelf stock and player part ownership are different concepts and are stored
        // separately. The player either has a listing fitted or bought (a boolean flag), while
        // the shop holds a count of a listing it can hand over, which rises and falls. Nothing
        // charges or earns credits here yet; a sale is wired up once money can flow in.

        /// <summary>How many units of a listing the shop currently holds.</summary>
        public static int ShopStock(int index) =>
            IsValid(index) ? Mathf.Max(0, Store.GetInt(StockKey(index), 0)) : 0;

        /// <summary>Adds units to the shelf. Rejects a non-positive quantity or one that would pass the cap.</summary>
        public static bool Restock(int index, int quantity)
        {
            if (!IsValid(index) || quantity <= 0) return false;
            int held = ShopStock(index);
            if (quantity > MaxShopStockPerListing - held) return false;
            Store.SetInt(StockKey(index), held + quantity);
            Store.Save();
            return true;
        }

        /// <summary>Removes units from the shelf, all or nothing. Leaves player ownership untouched.</summary>
        public static bool TryTakeFromStock(int index, int quantity = 1)
        {
            if (!IsValid(index) || quantity <= 0) return false;
            int held = ShopStock(index);
            if (held < quantity) return false;
            Store.SetInt(StockKey(index), held - quantity);
            Store.Save();
            return true;
        }

        /// <summary>Empties every shelf. For a fresh simulation run or a test.</summary>
        public static void ClearShopStock()
        {
            for (int i = 0; i < Catalog.Length; i++)
                Store.DeleteKey(StockKey(i));
            Store.Save();
        }

        /// <summary>
        /// How many catalogue parts are fitted right now. The figure a screen needs to tell a
        /// player what is about to leave with a car, and the one the selling suite holds the
        /// release against.
        /// </summary>
        public static int FittedPartCount
        {
            get
            {
                int fitted = 0;
                for (int i = 0; i < Catalog.Length; i++)
                    if (Store.GetInt(InstalledKey(i), 0) == 1) fitted++;
                return fitted;
            }
        }

        /// <summary>
        /// Hands over every fitted part, because the car they are bolted to has changed hands.
        /// Returns how many were released.
        ///
        /// <para><b>Ownership goes, not just the fitting.</b> Clearing the installed flag
        /// alone would leave the player still owning a part they have just been paid for, free
        /// to bolt it to the next car for the labour charge and be paid for it again, which is
        /// a money printer with an extra click in it. A part sold with a car is gone.</para>
        ///
        /// <para>Here rather than in <see cref="CarOwnership"/> because the part keys are this
        /// class's to spell. The car record calls it; it does not reach into these keys, the
        /// same way nothing outside this class touches the balance except through
        /// <see cref="Receive"/> and <see cref="TrySpend"/>.</para>
        ///
        /// <para>Deliberately all-or-nothing rather than per-part: a car changing hands takes
        /// everything bolted to it. Selling one part on its own is <see cref="SellPart"/>,
        /// which the wrong-part item added, and the two are kept apart because they answer
        /// different questions — this one is paid for by the car's price and pays nothing of
        /// its own.</para>
        /// </summary>
        public static int ReleaseFittedParts()
        {
            int released = 0;
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (Store.GetInt(InstalledKey(i), 0) != 1) continue;
                Store.DeleteKey(InstalledKey(i));
                Store.DeleteKey(PartKey(i));
                released++;
            }
            if (released > 0) Store.Save();
            return released;
        }

        /// <summary>
        /// What a dealer would pay the player for a part they own, fitted or not. Nought for a
        /// part they do not own, so a screen can ask without first asking whether there is
        /// anything to ask about.
        ///
        /// The one place that decides whether this part counts as fitted. A screen working
        /// that out for itself would be a second answer to the question that sets the price.
        /// </summary>
        public static int PartSellBackPrice(int index) =>
            OwnsPart(index) ? CarValuation.PartResalePrice(index, InstalledPart(index)) : 0;

        /// <summary>
        /// Sells one part back. The recoverable half of the wrong-part item: a part bought for
        /// a car it does not fit can be turned back into credits, at a loss.
        ///
        /// <para><b>The loss is the point and it is not a punishment.</b> A part resells at
        /// half of the lowest price the game will ever sell it for — see
        /// <see cref="CarValuation.PartResalePrice"/> — so buying and selling the same part in
        /// a loop costs money every time round. One number used for both directions would be a
        /// money printer with no car required, which is the thing this verb could most easily
        /// have been. The fitment suite sweeps every listing against both discount states to
        /// hold it.</para>
        ///
        /// <para><b>A fitted part can be sold, and takes the worse price.</b> Pulling a part
        /// off a car does not make it new, so the fitted rate applies, and the car's value
        /// falls by what left it — <see cref="CarValuation.FittedPartsValue"/> reads the same
        /// flags this clears, so nothing has to be told. Refusing to sell a fitted part would
        /// have meant inventing an unfit verb nobody asked for.</para>
        ///
        /// <para><b>Ownership goes, exactly as it does in
        /// <see cref="ReleaseFittedParts"/>.</b> A part that has been paid for is gone: leaving
        /// the owned flag behind would let a player sell the same part again, or refit it for
        /// the labour charge having already been paid for it.</para>
        ///
        /// <para>Order mirrors <see cref="CarOwnership.TrySell"/>, and for the same reason. The
        /// price is read before anything is cleared, since clearing changes it, and the money
        /// arrives before the record is torn up: a <see cref="Receive"/> refused on overflow
        /// leaves the player still owning their part rather than having given it away.</para>
        /// </summary>
        public static bool SellPart(int index)
        {
            if (!IsValid(index) || !OwnsPart(index)) return false;

            int offer = PartSellBackPrice(index);
            if (!Receive(offer)) return false;

            Store.DeleteKey(InstalledKey(index));
            Store.DeleteKey(PartKey(index));
            Store.Save();
            return true;
        }

        // Credits can now flow in as well as out, which is what makes anything downstream
        // measurable. Mirrors TrySpend: a bad amount is refused outright rather than clamped,
        // and nothing is written when it is refused. Public where TrySpend is private because
        // the demand simulation and its tests pay the shop from outside this class, while
        // spending stays behind the market's own verbs.
        //
        // In-game credits only. This balance has no exchange, no convertibility and no
        // real-world value, and nothing here creates one. PlayerPrefs is a prototype store;
        // a real economy needs a server-authoritative ledger.
        public static bool Receive(int amount)
        {
            if (amount < 0) return false;
            int balance = Credits;
            if (amount > int.MaxValue - balance) return false; // Refuse rather than wrap or saturate.
            Store.SetInt(CreditsKey, balance + amount);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Takes credits out of the balance, all or nothing. The one debit verb, mirroring
        /// <see cref="Receive"/>: a negative cost or a balance that will not cover it is
        /// refused outright and nothing is written.
        ///
        /// Public since cars became property. <see cref="CarOwnership.TryBuy"/> pays for a
        /// car from outside this class, the same way the demand simulation pays the shop from
        /// outside it, and the alternative was a <c>BuyCar</c> verb here — which would have
        /// made the parts market the owner of the car record, a worse place for it than a
        /// class of its own. Every credit in the game still moves through this pair of verbs,
        /// which is the property worth keeping; what is behind them is the catalogue's own
        /// purchases, not spending in general.
        /// </summary>
        public static bool TrySpend(int cost)
        {
            if (cost < 0 || Credits < cost) return false;
            int remaining = Credits - cost;
            Store.SetInt(CreditsKey, remaining);
            Store.Save();
            return true;
        }

        private static bool IsValid(int index) => index >= 0 && index < Catalog.Length;
        private static string PartKey(int index) => Prefix + "PartOwned." + index;
        private static string InstalledKey(int index) => Prefix + "PartInstalled." + index;
        private static string StockKey(int index) => StockPrefix + index;
    }
}
