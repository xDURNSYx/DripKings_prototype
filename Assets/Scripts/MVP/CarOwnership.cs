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
        /// On what terms the player holds the vehicle they are in: one they own (the starter
        /// car counts, because it is always theirs to drive), one they are hiring, or nothing
        /// at all.
        ///
        /// <para><b><see cref="Owned"/> is nought deliberately.</b> An integer key absent from
        /// a save reads as nought, so every save written before this existed — and every save
        /// that never hires anything — reads as <see cref="Owned"/> and answers exactly what it
        /// answered before. Nothing had to be migrated.</para>
        ///
        /// <para><see cref="None"/> is not the same as being in the starter car. The starter
        /// car is a vehicle: it has a body, it takes parts, it can be bent and it can be put
        /// right. <see cref="None"/> is a player on foot, which is what a fare rather than a
        /// car means, and every read about the driven vehicle has to answer about nothing
        /// rather than fall back to the coupe.</para>
        /// </summary>
        public enum Tenure
        {
            Owned = 0,
            Hired = 1,
            None = 2
        }

        /// <summary>Which of the three <see cref="Tenure"/> terms is in force.</summary>
        public const string TenureKey = Prefix + "TenureV1";

        /// <summary>The id of the vehicle on hire, or absent when none is.</summary>
        public const string HiredIdKey = Prefix + "HiredIdV1";

        /// <summary>What the hired vehicle's body is worth, for the bill if it comes back bent.</summary>
        public const string HiredBodyKey = Prefix + "HiredBodyV1";

        /// <summary>What shape the hired vehicle is, which is what decides what fits it.</summary>
        public const string HiredBodyClassKey = Prefix + "HiredBodyClassV1";

        /// <summary>
        /// What state the hired vehicle is in. A key of its own rather than
        /// <see cref="ConditionKeyPrefix"/> plus the id: a hire is not property, and a per-car
        /// key under the ownership prefix for something nobody owns is a key nothing cleans up.
        /// </summary>
        public const string HiredConditionKey = Prefix + "HiredConditionV1";

        /// <summary>How many times the hired vehicle has been put right, for the same reason.</summary>
        public const string HiredRepairsKey = Prefix + "HiredRepairsV1";

        /// <summary>
        /// What the hired vehicle is called. A key of its own, and the fourth fact a hire
        /// states about itself rather than having looked up.
        ///
        /// <para><b>It exists because without it every screen that names the vehicle under the
        /// player printed a raw id at them.</b> <see cref="NameOf"/> reads
        /// <see cref="CarCatalog"/>, which is the cars for sale - so a hire fell through to the
        /// id fallback and MY CARS read "Driving rental-sport", as did the bodywork counter and
        /// the valuation line. The fallback itself is right for what it was written for, a car
        /// whose advertisement has been withdrawn; it was never right for a vehicle that is in
        /// a catalogue, just not that one. Keeping the name on the hire rather than teaching
        /// <see cref="NameOf"/> about the rental counter is the same decision the body value,
        /// the shape and the condition already took, and it means a hire from any other source
        /// gets a name the same way.</para>
        /// </summary>
        public const string HiredNameKey = Prefix + "HiredNameV1";

        /// <summary>
        /// What <see cref="DrivenVehicleId"/> reads while the player is in nothing at all.
        ///
        /// <para><b>It carries <see cref="RosterSeparator"/>, and that is the point.</b>
        /// <see cref="TryBuy"/> and <see cref="TryHire"/> both refuse an id holding the
        /// separator, so no car in any save can ever wear this name: a reader asking this
        /// record about it gets "not a vehicle of yours" from <see cref="Owns"/> and
        /// <see cref="IsHired"/> without a single call site having to be taught a fourth
        /// answer. Empty would not do — empty already means the starter car.</para>
        /// </summary>
        public const string NoVehicle = ",no-vehicle,";

        /// <summary>What a screen calls being on foot.</summary>
        public const string NoVehicleName = "No Vehicle";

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

        /// <summary>
        /// Whether the player is in the car they started with rather than one they bought.
        ///
        /// Reads the tenure as well as the id, because an empty <see cref="ActiveCarId"/> no
        /// longer settles it on its own: a player hiring something, or walking, owns no car
        /// and is still not in the loaner.
        /// </summary>
        public static bool DrivingStarterCar =>
            DrivenTenure == Tenure.Owned && string.IsNullOrEmpty(ActiveCarId);

        /// <summary>
        /// On what terms the player holds whatever they are in.
        ///
        /// <para>Two readings are recovered forward rather than trusted, the habit
        /// <see cref="ActiveCarId"/> set: a tenure outside the three reads as
        /// <see cref="Tenure.Owned"/>, and so does <see cref="Tenure.Hired"/> with no hire on
        /// the save, because a save claiming to be in a hired vehicle that is not named is a
        /// save with nothing to price.</para>
        /// </summary>
        public static Tenure DrivenTenure
        {
            get
            {
                int stored = Store.GetInt(TenureKey, (int)Tenure.Owned);
                if (stored == (int)Tenure.None) return Tenure.None;
                if (stored == (int)Tenure.Hired && !string.IsNullOrEmpty(HiredVehicleId))
                    return Tenure.Hired;
                return Tenure.Owned;
            }
        }

        /// <summary>
        /// The id of the vehicle on hire, or <see cref="StarterCar"/> when none is. Independent
        /// of what is being driven: a hire the player has parked to take their own car out is
        /// still on hire, still theirs to bring back, and still has to answer about its own
        /// condition when it does.
        ///
        /// <para>Three readings are refused the same way <see cref="ActiveCarId"/> refuses a
        /// car it does not own: an id carrying <see cref="RosterSeparator"/>, and an id the
        /// player owns. Neither can be written by <see cref="TryHire"/>; both can arrive in a
        /// hand-edited save, and a hire that is also a car on the roster would be counted once
        /// as property and once as a liability.</para>
        /// </summary>
        public static string HiredVehicleId
        {
            get
            {
                string id = Store.GetString(HiredIdKey, StarterCar);
                if (string.IsNullOrEmpty(id)) return StarterCar;
                if (id.IndexOf(RosterSeparator) >= 0) return StarterCar;
                return Owns(id) ? StarterCar : id;
            }
        }

        /// <summary>Whether that id names the vehicle currently on hire.</summary>
        public static bool IsHired(string id) =>
            !string.IsNullOrEmpty(id) && id == HiredVehicleId;

        /// <summary>Whether there is a vehicle out on hire at all.</summary>
        public static bool HasHire => !string.IsNullOrEmpty(HiredVehicleId);

        /// <summary>
        /// <b>The read every system that asks "what am I driving" goes through.</b> An owned
        /// car's id, <see cref="StarterCar"/> for the loaner, the hire's id while one is being
        /// driven, or <see cref="NoVehicle"/> for a player on foot.
        ///
        /// <para><see cref="ActiveCarId"/> is deliberately left as what it was — which car the
        /// player owns and has taken out — so the car pages, the roster and everything about
        /// property keep reading it unchanged. Fitment, the repair bill, the valuation, the
        /// police and the bodywork counter read this instead, because those are questions about
        /// the vehicle in front of the player and not about the one in their name.</para>
        /// </summary>
        public static string DrivenVehicleId
        {
            get
            {
                switch (DrivenTenure)
                {
                    case Tenure.Hired: return HiredVehicleId;
                    case Tenure.None: return NoVehicle;
                    default: return ActiveCarId;
                }
            }
        }

        /// <summary>Whether the player is in anything at all.</summary>
        public static bool HasVehicle => DrivenTenure != Tenure.None;

        /// <summary>Whether what they are in is hired rather than theirs.</summary>
        public static bool DrivingHiredVehicle => DrivenTenure == Tenure.Hired;

        /// <summary>
        /// Whether this record can answer about that vehicle at all: the starter car, a car the
        /// player owns, or the vehicle on hire.
        ///
        /// <para>The one predicate the per-vehicle reads below are gated on, where they used to
        /// be gated on <see cref="Owns"/>. The difference is the whole of this item: a hire has
        /// a condition, a shape and a repair history, and none of them is property. Everything
        /// that is about <i>property</i> — <see cref="Count"/>, <see cref="FleetValue"/>,
        /// <see cref="CanSell"/>, the roster and a pink slip — stays on <see cref="Owns"/>, so a
        /// hire can never be sold, staked or counted as an asset.</para>
        /// </summary>
        public static bool Knows(string id) =>
            string.IsNullOrEmpty(id) || Owns(id) || IsHired(id);

        /// <summary>
        /// What an owned car's body was worth when it was bought, before condition and before
        /// parts. Nought for a car the player does not own.
        ///
        /// Read from the save rather than from the listing on purpose: this is the number the
        /// catalogue must not be able to move. A listing re-priced, re-ordered or taken out of
        /// the paper leaves an owned car worth exactly what it was worth yesterday.
        /// </summary>
        public static int BodyValueOf(string id)
        {
            if (IsHired(id)) return Mathf.Max(0, Store.GetInt(HiredBodyKey, 0));
            return Owns(id) ? Mathf.Max(0, Store.GetInt(BodyKeyPrefix + id, 0)) : 0;
        }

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

            // A hire states its own shape when it is taken out, so there is no catalogue to
            // fall back to and nothing older to migrate. Out of range reads as Unknown, which
            // takes a universal part and nothing else.
            if (IsHired(id))
            {
                int hired = Store.GetInt(HiredBodyClassKey, (int)CarCatalog.BodyClass.Unknown);
                return System.Enum.IsDefined(typeof(CarCatalog.BodyClass), hired)
                    ? (CarCatalog.BodyClass)hired
                    : CarCatalog.BodyClass.Unknown;
            }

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

        /// <summary>
        /// What shape the vehicle being driven is: the hire's while one is out, and
        /// <see cref="CarCatalog.BodyClass.Unknown"/> for a player on foot, who has nothing for
        /// a part to go on.
        /// </summary>
        public static CarCatalog.BodyClass DrivenCarBodyClass => BodyClassOf(DrivenVehicleId);

        /// <summary>
        /// What state a car is in, nought to mint, exactly as the save holds it. Accepts
        /// <see cref="StarterCar"/>, whose condition is still kept under
        /// <see cref="CarValuation.ConditionKey"/> — byte for byte the key it has always used,
        /// so an existing save reads unchanged.
        /// </summary>
        public static int ConditionOf(string id)
        {
            if (!Knows(id)) return 0;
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
            if (!Knows(id)) return false;
            Store.SetInt(ConditionKey(id), permille);
            Store.Save();
            return true;
        }

        /// <summary>Forgets a car's condition, so it reads as mint again.</summary>
        public static void ResetConditionOf(string id)
        {
            if (!Knows(id)) return;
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
            if (!Knows(id)) return 0;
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
            if (!Knows(id)) return false;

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
            if (!Knows(id)) return;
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
            // Named before the empty check, because the sentinel is a real string and a screen
            // printing ",no-vehicle," at a player would be this item leaking into the page.
            if (id == NoVehicle) return NoVehicleName;
            if (string.IsNullOrEmpty(id)) return StarterCarName;
            // A hire states its own name, for the reason HiredNameKey gives: the catalogue
            // below is the cars for sale, so a hire fell through to the id and screens read
            // "Driving rental-sport" at the player. Asked before the catalogue rather than
            // after it, because a hire is the more specific answer.
            if (IsHired(id))
            {
                string hired = Store.GetString(HiredNameKey, string.Empty);
                return string.IsNullOrEmpty(hired) ? id : hired;
            }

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
            // Nothing is worth nothing. A player on foot has no body, no condition worth
            // reading and no parts counted anywhere, which is what stops a fare being priced
            // as if the starter coupe were still underneath them.
            if (id == NoVehicle) return new CarValuation.Car(0, CarValuation.MintCondition, 0);

            if (string.IsNullOrEmpty(id))
                return new CarValuation.Car(CarValuation.PrototypeCarValue,
                    ConditionOf(StarterCar), FittedPartsOn(StarterCar),
                    HistoryOf(StarterCar));

            if (IsHired(id))
                return new CarValuation.Car(BodyValueOf(id), ConditionOf(id),
                    FittedPartsOn(id), HistoryOf(id));

            if (!Owns(id)) return new CarValuation.Car(0, CarValuation.MintCondition, 0);

            return new CarValuation.Car(BodyValueOf(id), ConditionOf(id), FittedPartsOn(id),
                HistoryOf(id));
        }

        /// <summary>
        /// What the parts bolted on are worth, for this vehicle and no other.
        ///
        /// <para><b>Keyed off <see cref="DrivenVehicleId"/>, not <see cref="ActiveCarId"/>, and
        /// that is a correction this item had to make rather than a convenience.</b> Parts are
        /// a flag on the save and go on the vehicle the player is in; with a hire in the
        /// picture the vehicle they are in is no longer necessarily the car in their name. Left
        /// on <see cref="ActiveCarId"/> the parts would have been priced into a car parked in
        /// the garage while they were bolted to a hire — paid for on a sale that handed over
        /// neither the parts nor the vehicle carrying them.</para>
        ///
        /// <para>The starter car goes through the same read for the same reason, which also
        /// closes a count it has always had: its branch in <see cref="Describe"/> used to add
        /// the fitted parts whatever the player was driving, so the loaner and an owned car
        /// both priced the same brake kit. Nothing summed the two, so nothing was wrong on any
        /// screen; it was one caller away from being.</para>
        /// </summary>
        private static int FittedPartsOn(string id) =>
            id == DrivenVehicleId ? CarValuation.FittedPartsValue() : 0;

        /// <summary>
        /// The vehicle the player is driving, described for pricing: their own car, the
        /// starter car, the hire, or nothing.
        /// </summary>
        public static CarValuation.Car DrivenCar() => Describe(DrivenVehicleId);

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

            // And never a car that is out on hire under the same id. HiredVehicleId refuses an
            // id the player owns, so buying one would have made the hire read as no hire at
            // all: a vehicle still in somebody's possession, quietly gone from the save, with
            // its condition and its repair count orphaned under keys nothing would clean up.
            // Refused here rather than reconciled, because a hire that becomes property is
            // a buy-out, which is its own verb and not a side effect of the paper.
            if (IsHired(listing.Id)) return false;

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

            // The owned slot, not the tenure: a player who has never bought a car takes the
            // wheel of their first one, and a player who buys their first car while out in a
            // hire gets the car in their name without being yanked out of the hire mid-journey.
            // Reading DrivingStarterCar here would have left the owned slot empty for them, so
            // the car they had just paid for would not have been the one ActiveCarId named.
            if (string.IsNullOrEmpty(ActiveCarId)) Store.SetString(ActiveKey, listing.Id);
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

            // Two questions this item had to prise apart, because they used to be one line and
            // are now two different facts. Is this the vehicle the player is actually in — so
            // the parts are on it, so the price includes them and the sale releases them? And
            // is it the car the owned slot names — so the slot has to be repointed when it
            // goes? With a hire in the picture a player can be in one and own the other, and
            // asking only the second would have paid for a brake kit bolted to a hired car.
            bool drivingIt = id == DrivenVehicleId;
            bool wasActiveCar = id == ActiveCarId;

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
            if (wasActiveCar) Store.SetString(ActiveKey, NewestOwnedCar());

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
                Store.SetInt(TenureKey, (int)Tenure.Owned);
                Store.Save();
                return true;
            }

            if (!Owns(id)) return false;
            Store.SetString(ActiveKey, id);
            Store.SetInt(TenureKey, (int)Tenure.Owned);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Takes out a vehicle on hire and takes the wheel of it: a driven vehicle that is not
        /// the player's, which is the whole of this item.
        ///
        /// <para><b>The hire's facts are handed in rather than looked up, deliberately.</b>
        /// There is no rental catalogue and no daily fee in this piece — both are their own
        /// item — so the body value, the shape and the state come from the caller and are
        /// written down, the same way <see cref="TryBuy"/> writes down what it bought. When the
        /// catalogue arrives it fills these arguments and nothing here changes.</para>
        ///
        /// <para>Refuses, and writes nothing: no id, an id carrying
        /// <see cref="RosterSeparator"/> (which is also what keeps <see cref="NoVehicle"/>
        /// out), a car the player owns, a body value below nought, a condition outside nought
        /// to mint, a shape that is not one, and <b>a second hire while one is already out</b>.
        /// The last matters most: silently replacing a hire would lose a vehicle somebody still
        /// has to bring back, along with whatever damage it has taken. One hire at a time until
        /// an item says otherwise.</para>
        /// </summary>
        public static bool TryHire(string id, int bodyValue, CarCatalog.BodyClass body,
            int condition, string name = null)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.IndexOf(RosterSeparator) >= 0) return false;
            if (Owns(id)) return false;
            if (HasHire) return false;
            if (bodyValue < 0) return false;
            if (condition < 0 || condition > CarValuation.Permille) return false;
            if (!System.Enum.IsDefined(typeof(CarCatalog.BodyClass), body)) return false;

            Store.SetString(HiredIdKey, id);
            Store.SetInt(HiredBodyKey, bodyValue);
            Store.SetInt(HiredBodyClassKey, (int)body);
            Store.SetInt(HiredConditionKey, condition);
            // Written whichever way round, so the key is never left behind by one hire for the
            // next to read. The id is the fallback and not a placeholder: it is already what
            // NameOf gives a car whose advertisement has gone, so a caller with no name to
            // offer gets today's behaviour rather than a blank where a name should be.
            Store.SetString(HiredNameKey, string.IsNullOrEmpty(name) ? id : name);

            // A hire arrives with no rebuilds against it, whatever the last hire left behind.
            // Same reasoning as TryBuy clearing the repair key on the way in: an id names a
            // vehicle, not a vehicle for all time.
            Store.DeleteKey(HiredRepairsKey);
            Store.SetInt(TenureKey, (int)Tenure.Hired);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Hands the hire back. Refuses when there is none, and writes nothing.
        ///
        /// <para><b>Fitted parts are not released, and that is the opposite of what
        /// <see cref="TrySell"/> does for a reason.</b> A sale is paid for the parts, so leaving
        /// the flags up would sell the same brake kit twice; handing a hire back pays for
        /// nothing, so releasing them would quietly destroy parts the player bought. Nothing is
        /// written either way, which is the same thing that happens when a player simply swaps
        /// cars — a part can end up on a body it does not suit, and reads as wrong until they
        /// change back.</para>
        ///
        /// <para>A player who was out in it lands back in whatever the owned slot names, which
        /// is their newest car or the starter car. Nobody is ever left with nothing to drive by
        /// bringing a hire back.</para>
        /// </summary>
        public static bool EndHire()
        {
            if (!HasHire) return false;

            bool wasDrivingIt = DrivenTenure == Tenure.Hired;

            Store.DeleteKey(HiredIdKey);
            Store.DeleteKey(HiredBodyKey);
            Store.DeleteKey(HiredBodyClassKey);
            Store.DeleteKey(HiredConditionKey);
            Store.DeleteKey(HiredRepairsKey);
            Store.DeleteKey(HiredNameKey);
            if (wasDrivingIt) Store.SetInt(TenureKey, (int)Tenure.Owned);
            Store.Save();
            return true;
        }

        /// <summary>
        /// Puts the player on foot: no vehicle at all, which is what a fare rather than a car
        /// means. The hire, if there is one, stays out — walking is not handing it back.
        ///
        /// <para>Nothing in the game calls this yet; the taxi is its own item. It is here
        /// because the third tenure is what makes the other two readable: without it, "no
        /// vehicle" and "the starter car" would have been the same state and every read would
        /// have answered about the coupe.</para>
        /// </summary>
        public static void DriveNothing()
        {
            Store.SetInt(TenureKey, (int)Tenure.None);
            Store.Save();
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

            // The hire and the tenure go with the fleet, or a fresh run would start in a
            // vehicle the run before it took out. Tenure is deleted rather than set to Owned:
            // absent reads as Owned, and a key written where none was before would show up in
            // every key-count assertion this project measures a save with.
            Store.DeleteKey(HiredIdKey);
            Store.DeleteKey(HiredBodyKey);
            Store.DeleteKey(HiredBodyClassKey);
            Store.DeleteKey(HiredConditionKey);
            Store.DeleteKey(HiredRepairsKey);
            Store.DeleteKey(HiredNameKey);
            Store.DeleteKey(TenureKey);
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
            string.IsNullOrEmpty(id) ? CarValuation.ConditionKey
            : IsHired(id) ? HiredConditionKey
            : ConditionKeyPrefix + id;

        /// <summary>
        /// Where a car's repair count is written. The starter car takes
        /// <see cref="CarValuation.RepairsKey"/>, under the singular <c>DripKings.Car.</c>
        /// prefix, which is the same split the condition key makes and for a stronger reason
        /// here: there is no legacy key to preserve, but an owned car called <c>Loaner</c>
        /// would collide with any name invented for the loaner inside this record's own
        /// prefix. Two prefixes cannot collide; one prefix and a reserved word can.
        /// </summary>
        private static string RepairsKey(string id) =>
            string.IsNullOrEmpty(id) ? CarValuation.RepairsKey
            : IsHired(id) ? HiredRepairsKey
            : RepairsKeyPrefix + id;
    }
}
