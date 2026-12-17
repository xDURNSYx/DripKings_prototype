using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// Which cars the player owns, which one they are driving, and what each of them is
    /// worth. <see cref="CarCatalog"/> is the shop window; this is the record of property.
    ///
    /// <para><b>A bought car is written down, not looked up.</b> An owned car keeps its own
    /// body value and condition in the save, copied from the listing at the moment it is
    /// paid for. The catalogue is then only an advertisement: a listing edited, reordered or
    /// withdrawn cannot change what a player already owns or what it is worth. This is the
    /// same exposure three runs have flagged on parts — part ownership is keyed off the
    /// catalogue index, so inserting an entry rewrites what every save owns — met head-on
    /// rather than inherited, because this is the item where the catalogue starts costing
    /// money. Ids are the only names used, positions are never written down, and the roster
    /// is a list of ids so a car survives its listing disappearing entirely.</para>
    ///
    /// <para><b>The starter car is not property.</b> The car the player has always driven
    /// stays what it was: a car they can race without owning one, worth
    /// <see cref="CarValuation.PrototypeCarValue"/>, outside this record, not sellable and
    /// not in <see cref="Count"/>. Making it the player's first asset would hand a fresh save
    /// the opening allowance <i>and</i> a car the dealer pays for, which breaks "enough to get
    /// into a cheap car and no further" now that <see cref="TrySell"/> exists. Owning no
    /// car still means having something to drive, so neither item strands anybody: the starter
    /// car is what a player lands in when they sell the last thing they own.</para>
    ///
    /// <para><b>Fitted parts belong to the car being driven, and to one car only.</b> Part
    /// fitting in <see cref="ClassifiedsMarket"/> is a flag on the save rather than on a car,
    /// which was harmless while there was one car and is a money printer the moment there are
    /// two: <see cref="CarValuation.FittedPartsValue"/> added to every car would value one
    /// brake kit once per car owned, and selling one car would be paid for parts still bolted
    /// to another. Until parts are keyed per car — a bigger item, and one that needs the
    /// stable part id this project still lacks — the only assignment that invents no data is
    /// that the parts are on the car the player is in.</para>
    ///
    /// <para><b>Which car that is now decides what can be fitted at all.</b> A car has a
    /// <see cref="CarCatalog.BodyClass"/> from the wrong-part item, written down at purchase
    /// like its body value, and <see cref="PartFitting"/> compares it against what a part
    /// declares. One consequence falls straight out of parts being flags on the save rather
    /// than on a car: changing cars can strand a fitted part on a body it does not suit. It
    /// stays fitted and stays counted, because nothing is written when the player swaps and
    /// taking a part off a car the player is no longer in would be a silent charge; what
    /// changes is that the part reads as wrong until they swap back or sell it.</para>
    ///
    /// <para><b>A car also carries what has been done to it.</b> Condition is what is wrong
    /// with a car today and a repair puts it back to mint; the count of repairs is what no
    /// repair can undo, and <see cref="HistoryOf"/> turns it into the share of its body value
    /// the car still books at. Both are per car and keyed by id, which is also why both are
    /// torn up when a car is sold and cleared again when one is bought: an id names a car, not
    /// a car for all time, so the same id can arrive twice.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarOwnership
    {
        private const string Prefix = "DripKings.Cars.";

        /// <summary>Flag per owned car, suffixed with the car's id. Public so a test can restore a save.</summary>
        public const string OwnedKeyPrefix = Prefix + "OwnedV1.";

        /// <summary>What the car's body was worth when it was bought, suffixed with the id.</summary>
        public const string BodyKeyPrefix = Prefix + "BodyV1.";

        /// <summary>What state an owned car is in, suffixed with the id.</summary>
        public const string ConditionKeyPrefix = Prefix + "ConditionV1.";

        /// <summary>
        /// What shape of car an owned one is, suffixed with the id. Written down at purchase
        /// for the same reason the body value is: a listing re-classed in the paper must not
        /// be able to make a part somebody already bought fit, or stop fitting, a car they
        /// already own.
        /// </summary>
        public const string BodyClassKeyPrefix = Prefix + "BodyClassV1.";

        /// <summary>
        /// How many times an owned car has been put right, suffixed with the id. The one thing
        /// about a car that a repair cannot undo, which is why it is written down rather than
        /// worked out: condition goes back to mint and this does not.
        /// </summary>
        public const string RepairsKeyPrefix = Prefix + "RepairsV1.";

        /// <summary>The ids of every car owned, in the order they were bought.</summary>
        public const string RosterKey = Prefix + "RosterV1";

        /// <summary>Which car is being driven. Empty, or absent, means the starter car.</summary>
        public const string ActiveKey = Prefix + "ActiveV1";

        /// <summary>
        /// What separates ids in the roster. An id carrying one would split one car into two
        /// on the way back out, which is why the ownership suite refuses any id that does.
        /// </summary>
        public const char RosterSeparator = ',';

        /// <summary>
        /// The id of no owned car: what <see cref="ActiveCarId"/> reads while the player is in
        /// the starter car. Empty rather than a name, so a save that has never bought a car
        /// and a save hand-edited to nothing read the same way.
        /// </summary>
        public const string StarterCar = "";

        /// <summary>
        /// What shape the starter car is. A coupe, which is a judgement call with a
        /// consequence worth naming: a brand-new player driving it can fit the universal part
        /// and the coupe part, so their very first purchase cannot be a mistake they have to
        /// sell their way out of on a 150-credit balance. The wrong part becomes reachable the
        /// day they own a second kind of car, which is the day they can afford to get it
        /// wrong. Making the loaner a sedan would put the trap in the first ten minutes.
        ///
        /// <para>It is a constant rather than a saved key because the starter car is not
        /// property: there is nothing to write it against, and a loaner nobody bought cannot
        /// have been re-classed under them.</para>
        /// </summary>
        public const CarCatalog.BodyClass StarterCarBody = CarCatalog.BodyClass.Coupe;

        /// <summary>
        /// The store in force, read through a property for the same reason the market reads
        /// it that way: an isolated run takes effect on the next call rather than on the next
        /// domain reload.
        /// </summary>
        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>How many cars the player owns. The starter car is not one of them.</summary>
        public static int Count => Roster().Length;

        /// <summary>Whether the player has bought a car at all.</summary>
        public static bool OwnsAnyCar => Count > 0;

        /// <summary>
        /// The id of the car at that place in the roster, oldest purchase first, or
        /// <see cref="StarterCar"/> for a place that is not one. A position in this list is a
        /// thing to draw a row at and never a thing to write down.
        /// </summary>
        public static string IdAt(int index)
        {
            string[] ids = Roster();
            return index >= 0 && index < ids.Length ? ids[index] : StarterCar;
        }

        /// <summary>Whether this car is the player's.</summary>
        public static bool Owns(string id) =>
            !string.IsNullOrEmpty(id) && Store.GetInt(OwnedKeyPrefix + id, 0) == 1;

        /// <summary>
        /// The car being driven: an owned car's id, or <see cref="StarterCar"/>.
        ///
        /// An id that names no owned car reads as the starter car rather than throwing or
        /// pricing a car that is not there, which is how a corrupt save, or one written by a
        /// build whose catalogue has since changed, recovers forward. Same habit as
        /// <see cref="TrackCatalog"/> reading an unknown track as the default.
        /// </summary>
        public static string ActiveCarId
        {
            get
            {
                string id = Store.GetString(ActiveKey, StarterCar);
                return Owns(id) ? id : StarterCar;
            }
        }

        /// <summary>Whether the player is in the car they started with rather than one they bought.</summary>
        public static bool DrivingStarterCar => string.IsNullOrEmpty(ActiveCarId);

        /// <summary>
        /// What an owned car's body was worth when it was bought, before condition and before
        /// parts. Nought for a car the player does not own.
        ///
        /// Read from the save rather than from the listing on purpose: this is the number the
        /// catalogue must not be able to move. A listing re-priced, re-ordered or taken out of
        /// the paper leaves an owned car worth exactly what it was worth yesterday.
        /// </summary>
        public static int BodyValueOf(string id) =>
            Owns(id) ? Mathf.Max(0, Store.GetInt(BodyKeyPrefix + id, 0)) : 0;

        /// <summary>
        /// What shape a car is, which is the only thing that decides whether a part goes on
        /// it. <see cref="StarterCarBody"/> for the starter car and
        /// <see cref="CarCatalog.BodyClass.Unknown"/> for a car the player does not own, which
        /// takes nothing but a universal part.
        ///
        /// <para><b>Read from the save, with the catalogue as a fallback for one case only.</b>
        /// A car bought by a build older than the body class has no key — it was paid for
        /// before cars had a shape — so its listing is asked instead, which is the one reading
        /// that cannot be wrong for it: nothing had re-classed anything, because nothing had
        /// classed anything. From the first purchase after this, the save answers, and the
        /// paper cannot reach back into a car somebody owns. A car whose listing has also gone
        /// reads as Unknown rather than guessing, and the only cost of that is a universal
        /// part being the only thing it takes.</para>
        /// </summary>
        public static CarCatalog.BodyClass BodyClassOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return StarterCarBody;
            if (!Owns(id)) return CarCatalog.BodyClass.Unknown;

            string key = BodyClassKeyPrefix + id;
            if (Store.HasKey(key))
            {
                int stored = Store.GetInt(key, 0);
                if (System.Enum.IsDefined(typeof(CarCatalog.BodyClass), stored))
                    return (CarCatalog.BodyClass)stored;
                return CarCatalog.BodyClass.Unknown;
            }

            return CarCatalog.BodyClassOf(CarCatalog.IndexOf(id));
        }

        /// <summary>What shape the car being driven is.</summary>
        public static CarCatalog.BodyClass DrivenCarBodyClass => BodyClassOf(ActiveCarId);

        /// <summary>
        /// What state a car is in, nought to mint, exactly as the save holds it. Accepts
        /// <see cref="StarterCar"/>, whose condition is still kept under
        /// <see cref="CarValuation.ConditionKey"/> — byte for byte the key it has always used,
        /// so an existing save reads unchanged.
        /// </summary>
        public static int ConditionOf(string id)
        {
            if (!string.IsNullOrEmpty(id) && !Owns(id)) return 0;
            return Mathf.Clamp(
                Store.GetInt(ConditionKey(id), CarValuation.MintCondition),
                0, CarValuation.Permille);
        }

        /// <summary>
        /// Records what state a car is in. Refuses a condition outside nought to mint, and a
        /// car the player does not own, and writes nothing when it refuses — the market's
        /// habit, because a caller recording a condition that cannot exist has a bug and
        /// silently storing a different one would hide it. The valuation's floor is applied
        /// when the car is priced, not when the damage is written down.
        /// </summary>
        public static bool SetConditionOf(string id, int permille)
        {
            if (permille < 0 || permille > CarValuation.Permille) return false;
            if (!string.IsNullOrEmpty(id) && !Owns(id)) return false;
            Store.SetInt(ConditionKey(id), permille);
            Store.Save();
            return true;
        }

        /// <summary>Forgets a car's condition, so it reads as mint again.</summary>
        public static void ResetConditionOf(string id)
        {
            if (!string.IsNullOrEmpty(id) && !Owns(id)) return;
            Store.DeleteKey(ConditionKey(id));
            Store.Save();
        }

        /// <summary>
        /// How many times this car has been put right. Nought for a car the player does not
        /// own, and for the starter car until somebody mends it - which they can, because the
        /// loaner takes damage like anything else.
        /// </summary>
        public static int RepairsOf(string id)
        {
            if (!string.IsNullOrEmpty(id) && !Owns(id)) return 0;
            return Mathf.Max(0, Store.GetInt(RepairsKey(id), 0));
        }

        /// <summary>
        /// What that history leaves of the car's body value, per mille. The bridge between a
        /// count in the save and the one valuation: the arithmetic is
        /// <see cref="CarValuation.HistoryPermille"/>'s, which is pure, and the count is this
        /// record's, which is not.
        /// </summary>
        public static int HistoryOf(string id) =>
            CarValuation.HistoryPermille(RepairsOf(id));

        /// <summary>
        /// Writes down that this car has been put right once more. Refuses a car the player
        /// does not own and writes nothing, the record's habit throughout.
        ///
        /// <para>Only <see cref="CarRepair.TryRepair"/> calls it, and only once the bill has
        /// been paid: a history is what a repair leaves behind, so nothing that did not mend a
        /// car may add to it. The count saturates rather than overflowing, which costs nothing
        /// - the history has been at its floor for billions of repairs by then.</para>
        /// </summary>
        public static bool RecordRepairOf(string id)
        {
            if (!string.IsNullOrEmpty(id) && !Owns(id)) return false;

            int repairs = RepairsOf(id);
            if (repairs < int.MaxValue) Store.SetInt(RepairsKey(id), repairs + 1);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Forgets a car's repair history. Nothing in the game calls it, for the reason
        /// <see cref="CarValuation.ResetRepairHistory"/> gives: a history a player could clear
        /// would not be one. It is for a fresh run and for a test putting a save back.
        /// </summary>
        public static void ResetRepairsOf(string id)
        {
            if (!string.IsNullOrEmpty(id) && !Owns(id)) return;
            Store.DeleteKey(RepairsKey(id));
            Store.Save();
        }

        /// <summary>
        /// What the paper calls a car, or the id itself when the listing it was bought from
        /// is no longer in the paper. A name is flavour, so it is read from the catalogue
        /// rather than copied into the save; the id is the fallback precisely because a car
        /// whose advertisement is gone is still the player's car.
        /// </summary>
        public static string NameOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return StarterCarName;
            int index = CarCatalog.IndexOf(id);
            return index < 0 ? id : CarCatalog.Get(index).Name;
        }

        /// <summary>What a screen calls the car nobody bought.</summary>
        public const string StarterCarName = "Starter Car";

        /// <summary>
        /// A car described for pricing: its own body value, its own condition, and the fitted
        /// parts only when it is the car being driven. A car the player does not own prices
        /// to nothing, rather than to whatever a listing of the same name happens to say.
        ///
        /// See the class note on why the parts go on one car: they are a flag on the save and
        /// not on a car, so counting them against every car owned would value one brake kit
        /// once per car and pay for it again on every sale.
        /// </summary>
        public static CarValuation.Car Describe(string id)
        {
            if (string.IsNullOrEmpty(id))
                return new CarValuation.Car(CarValuation.PrototypeCarValue,
                    ConditionOf(StarterCar), CarValuation.FittedPartsValue(),
                    HistoryOf(StarterCar));

            if (!Owns(id)) return new CarValuation.Car(0, CarValuation.MintCondition, 0);

            int fitted = id == ActiveCarId ? CarValuation.FittedPartsValue() : 0;
            return new CarValuation.Car(BodyValueOf(id), ConditionOf(id), fitted,
                HistoryOf(id));
        }

        /// <summary>The car the player is driving, described for pricing.</summary>
        public static CarValuation.Car DrivenCar() => Describe(ActiveCarId);

        /// <summary>What a car is worth, by the one valuation every system shares.</summary>
        public static int ValueOf(string id) => CarValuation.Value(Describe(id));

        /// <summary>What a dealer would pay for it. The selling-back item's whole question.</summary>
        public static int SellBackPriceOf(string id) => CarValuation.SellBackPrice(ValueOf(id));

        /// <summary>
        /// What everything the player owns is worth together. Here because it is the figure
        /// that catches the parts being counted twice: a fleet worth more than the sum of its
        /// bodies plus one set of parts has valued something that does not exist.
        /// </summary>
        public static int FleetValue
        {
            get
            {
                string[] ids = Roster();
                long total = 0;
                for (int i = 0; i < ids.Length; i++) total += ValueOf(ids[i]);
                return total > int.MaxValue ? int.MaxValue : (int)total;
            }
        }

        /// <summary>
        /// Buys the car at that place in the paper, at the price the paper is asking.
        ///
        /// Refuses, and writes nothing, when the position is not a listing, when the listing
        /// carries no id, when the player already owns that car — a pre-built car is one car,
        /// not a shelf of them, so a listing sells once — or when the balance will not cover
        /// the asking price. Credits leave through <see cref="ClassifiedsMarket.TrySpend"/>,
        /// the one debit verb, so a car cannot be paid for by a route the rest of the economy
        /// does not see.
        ///
        /// The order matters: the money moves first, and the record is written only once it
        /// has. The reverse would hand out a car and then discover the balance was short.
        ///
        /// A first purchase is also the car the player then drives. Buying something and
        /// having nothing happen is the dead control two earlier runs went and removed from
        /// this project; a later purchase joins the fleet without taking the wheel, because
        /// quietly moving a player into a cheaper car they just bought as a second one is a
        /// decision no verb should make for them. <see cref="TryDrive"/> is how they choose.
        /// </summary>
        public static bool TryBuy(int listingIndex)
        {
            if (!CarCatalog.IsValid(listingIndex)) return false;

            CarCatalog.Listing listing = CarCatalog.Get(listingIndex);
            if (string.IsNullOrEmpty(listing.Id)) return false;
            if (listing.Id.IndexOf(RosterSeparator) >= 0) return false;
            if (Owns(listing.Id)) return false;

            int price = CarCatalog.AskingPrice(listingIndex);
            if (price <= 0) return false;
            if (!ClassifiedsMarket.TrySpend(price)) return false;

            // What was bought, written down: the catalogue is an advertisement from here on.
            Store.SetInt(OwnedKeyPrefix + listing.Id, 1);
            Store.SetInt(BodyKeyPrefix + listing.Id, Mathf.Max(0, listing.BodyValue));
            Store.SetInt(ConditionKeyPrefix + listing.Id,
                Mathf.Clamp(listing.Condition, 0, CarValuation.Permille));
            Store.SetInt(BodyClassKeyPrefix + listing.Id, (int)listing.Body);

            // And what was not bought: a repair history belonging to some earlier car of the
            // same name. <b>A car id is not unique over time</b> - the pink slip item found
            // that from the other end - because a listing sells once while it is owned, so
            // selling a car puts it back in the paper and buying it again mints a second car
            // wearing the first one's id. <see cref="TrySell"/> clears this on the way out and
            // this clears it on the way in, which is not belt and braces: a save interrupted
            // between the two, or hand-edited, would otherwise hand a brand-new car somebody
            // else's rebuilds and quietly charge the asking price for a car worth less than
            // the paper says.
            Store.DeleteKey(RepairsKeyPrefix + listing.Id);
            AddToRoster(listing.Id);

            if (DrivingStarterCar) Store.SetString(ActiveKey, listing.Id);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Whether a dealer will take this car: a car the player owns, and never the starter
        /// car. A screen asks this rather than working it out from a price, because
        /// <see cref="SellBackPriceOf"/> answers what the starter car is worth — a pink slip
        /// needs that number — and a price alone would have drawn a SELL button over the one
        /// car in the game that cannot be sold.
        /// </summary>
        public static bool CanSell(string id) => !string.IsNullOrEmpty(id) && Owns(id);

        /// <summary>
        /// Sells a car back to a dealer at <see cref="SellBackPriceOf"/>: the escape hatch for
        /// a player who is broke and stuck.
        ///
        /// <para><b>Nobody is stranded by using it.</b> Selling the last car is allowed, and is
        /// the case the item exists for. The starter car catches the player — it is outside
        /// this record, cannot be sold and is always there — so the hatch can be used down to
        /// an empty fleet without producing a player who owns nothing and can drive nothing.
        /// That is what the buying item's decision to leave the starter car out bought.</para>
        ///
        /// <para><b>The parts go with the car, and this is the whole hazard of the item.</b>
        /// Part fitting is a flag on the save rather than on a car, so
        /// <see cref="Describe"/> counts fitted parts against whichever car is being driven.
        /// Selling that car therefore pays for them. Leaving the flags alone would pay for the
        /// same brake kit on the next car and the car after that — buy a cheap car, fit a part,
        /// sell the car, repeat — so a sale that was paid for fitted parts releases them
        /// through <see cref="ClassifiedsMarket.ReleaseFittedParts"/>. Selling a car the player
        /// is <i>not</i> in is priced without parts and takes none, so a player who wants to
        /// keep a part can take the wheel of something else first and be paid less for the car.
        /// Strictly less money, which is why that is a choice rather than a loophole.</para>
        ///
        /// <para><b>Order matters, as it does in <see cref="TryBuy"/>, and in the same
        /// direction.</b> The price is worked out before anything is released, since releasing
        /// the parts would change it. The money arrives before any record is torn up: a
        /// <see cref="ClassifiedsMarket.Receive"/> refused on overflow leaves the player still
        /// owning their car rather than having given it away for nothing.</para>
        ///
        /// <para>A player selling the car they are in lands in their newest remaining car, or
        /// the starter car when the fleet is empty. Unlike a purchase — which deliberately does
        /// not move a player who already has a car they chose — a sale leaves them nowhere to
        /// stay, and putting an owner with a fleet into the loaner would be a worse guess than
        /// putting them in the car they bought most recently.</para>
        /// </summary>
        public static bool TrySell(string id)
        {
            if (!CanSell(id)) return false;

            // Before the release: the parts are part of what is being paid for.
            int offer = SellBackPriceOf(id);
            bool drivingIt = id == ActiveCarId;

            // And before the record goes: whether this car was on the line tonight. Asked here
            // rather than after, because a stake naming a car the player no longer owns already
            // reads as void and so would answer no.
            bool stakedTonight = PinkSlip.StakedCarId == id;

            if (!ClassifiedsMarket.Receive(offer)) return false;
            if (drivingIt) ClassifiedsMarket.ReleaseFittedParts();

            Store.DeleteKey(OwnedKeyPrefix + id);
            Store.DeleteKey(BodyKeyPrefix + id);
            Store.DeleteKey(ConditionKeyPrefix + id);
            Store.DeleteKey(BodyClassKeyPrefix + id);
            Store.DeleteKey(RepairsKeyPrefix + id);
            RemoveFromRoster(id);

            // Written rather than left to ActiveCarId's read-time fallback: the save should
            // say which car the player is in, not merely fail to name one that is gone.
            if (drivingIt) Store.SetString(ActiveKey, NewestOwnedCar());

            // A pink slip on this car goes with it, and is cleared rather than left to read as
            // void. <b>A car id is not unique over time</b>: a listing sells once while it is
            // owned, so selling a car puts it back in the paper, and buying it again the same
            // night produces a second car wearing the first one's name. A stake that was merely
            // unreadable would come back to life against a car the man never looked at. Same
            // call the fitted parts make one line up: a sale tidies up after itself rather than
            // leaving the next reader to work out what is still true.
            if (stakedTonight) PinkSlip.WalkAway();
            Store.Save();
            return true;
        }

        /// <summary>
        /// Takes the wheel of a car the player owns, or hands the starter car back. Refuses a
        /// car they do not own and writes nothing, so a save cannot be pointed at a car that
        /// is not there.
        /// </summary>
        public static bool TryDrive(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                Store.SetString(ActiveKey, StarterCar);
                Store.Save();
                return true;
            }

            if (!Owns(id)) return false;
            Store.SetString(ActiveKey, id);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Forgets every car the player owns and puts them back in the starter car. For a
        /// fresh run or a test putting a save back; nothing in the game calls it.
        /// </summary>
        public static void Forget()
        {
            string[] ids = Roster();
            for (int i = 0; i < ids.Length; i++)
            {
                Store.DeleteKey(OwnedKeyPrefix + ids[i]);
                Store.DeleteKey(BodyKeyPrefix + ids[i]);
                Store.DeleteKey(ConditionKeyPrefix + ids[i]);
                Store.DeleteKey(BodyClassKeyPrefix + ids[i]);
                Store.DeleteKey(RepairsKeyPrefix + ids[i]);
            }
            Store.DeleteKey(RosterKey);
            Store.DeleteKey(ActiveKey);
            Store.Save();
        }

        /// <summary>
        /// The ids on the roster. Empty rather than null, and empty entries are dropped, so a
        /// roster hand-edited to a stray separator reads as the cars either side of it rather
        /// than as a car with no name.
        /// </summary>
        private static string[] Roster()
        {
            string raw = Store.GetString(RosterKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return EmptyRoster;
            return raw.Split(new[] { RosterSeparator },
                System.StringSplitOptions.RemoveEmptyEntries);
        }

        private static readonly string[] EmptyRoster = new string[0];

        private static void AddToRoster(string id)
        {
            string raw = Store.GetString(RosterKey, string.Empty);
            Store.SetString(RosterKey,
                string.IsNullOrEmpty(raw) ? id : raw + RosterSeparator + id);
        }

        /// <summary>
        /// Takes one car off the roster and leaves the rest in the order they were bought.
        /// The key is deleted rather than set to an empty string when the last car goes, so a
        /// fleet sold down to nothing leaves a save indistinguishable from one that never
        /// bought a car.
        /// </summary>
        private static void RemoveFromRoster(string id)
        {
            string[] ids = Roster();
            var kept = new System.Text.StringBuilder();
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == id) continue;
                if (kept.Length > 0) kept.Append(RosterSeparator);
                kept.Append(ids[i]);
            }

            if (kept.Length == 0) Store.DeleteKey(RosterKey);
            else Store.SetString(RosterKey, kept.ToString());
        }

        /// <summary>
        /// The most recently bought car still owned, or <see cref="StarterCar"/> when none is.
        /// Read after the roster has been updated, which is why it is the last thing
        /// <see cref="TrySell"/> does.
        /// </summary>
        private static string NewestOwnedCar()
        {
            string[] ids = Roster();
            return ids.Length == 0 ? StarterCar : ids[ids.Length - 1];
        }

        /// <summary>
        /// Where a car's condition is written. The starter car keeps the key it has always
        /// had, so no existing save has to be migrated and
        /// <see cref="CarValuation.RecordedCondition"/> reads exactly what it read before any
        /// car could be bought.
        /// </summary>
        private static string ConditionKey(string id) =>
            string.IsNullOrEmpty(id) ? CarValuation.ConditionKey : ConditionKeyPrefix + id;

        /// <summary>
        /// Where a car's repair count is written. The starter car takes
        /// <see cref="CarValuation.RepairsKey"/>, under the singular <c>DripKings.Car.</c>
        /// prefix, which is the same split the condition key makes and for a stronger reason
        /// here: there is no legacy key to preserve, but an owned car called <c>Loaner</c>
        /// would collide with any name invented for the loaner inside this record's own
        /// prefix. Two prefixes cannot collide; one prefix and a reserved word can.
        /// </summary>
        private static string RepairsKey(string id) =>
            string.IsNullOrEmpty(id) ? CarValuation.RepairsKey : RepairsKeyPrefix + id;
    }
}
