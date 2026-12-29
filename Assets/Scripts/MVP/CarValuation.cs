using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// What a car is worth, as one number, and the two prices derived from it.
    ///
    /// Three systems further down the queue need a car priced and none of them can price it
    /// themselves: pink slips need both cars valued or the stake means nothing, selling a car
    /// back is the escape hatch out of being broke and carless, and part resale runs on the
    /// same machinery because a part fitted to a car is part of what the car is worth. Built
    /// once here rather than three times badly, which is what the scope doc asks for.
    ///
    /// The arithmetic is pure: <see cref="Value(Car)"/> takes a whole car description and
    /// reads nothing. That is what makes a pink slip possible — a car cannot be worth one
    /// number in the owner's hands and another in the challenger's, and a valuation that
    /// read the save could not help being exactly that.
    ///
    /// Money is whole credits throughout, held in <c>long</c> while being worked out and
    /// rounded down on the way back, so a price can never round up into money the game did
    /// not mean to pay. Fractions are per mille (<see cref="Permille"/>) rather than floats:
    /// a float price is a price that disagrees with itself across two machines, and a pink
    /// slip is a comparison of two prices.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarValuation
    {
        private const string Prefix = "DripKings.Car.";

        /// <summary>
        /// Where the car's condition is written down. Versioned, so a later change to what
        /// condition means cannot be read out of a save that meant the old thing. Public so
        /// a test can put the player's own save back.
        /// </summary>
        public const string ConditionKey = Prefix + "ConditionV1";

        /// <summary>
        /// Where the starter car's repair count is written down. Under this class's own
        /// singular prefix rather than <see cref="CarOwnership"/>'s plural one, exactly as
        /// <see cref="ConditionKey"/> is, so no owned car's id can ever produce the same key:
        /// <c>DripKings.Car.RepairsV1</c> and <c>DripKings.Cars.RepairsV1.&lt;id&gt;</c> cannot
        /// collide whatever a listing calls itself. Public so a test can put a save back.
        /// </summary>
        public const string RepairsKey = Prefix + "RepairsV1";

        /// <summary>The denominator for every fraction here. Whole credits in, whole credits out.</summary>
        public const int Permille = 1000;

        /// <summary>A car with nothing wrong with it.</summary>
        public const int MintCondition = Permille;

        /// <summary>
        /// How far condition can drag a car's body value down, and no further: a car in the
        /// worst state the game can put it in is still worth a quarter of its body value.
        ///
        /// The floor lives here rather than in the damage system that will produce the
        /// damage, which is the whole point of building valuation first. The scope doc's
        /// guard is that value loss has to bottom out, because a car that depreciates to
        /// nothing while still being somebody's only car is the dead end this design is
        /// trying to avoid, reached slowly instead of suddenly. A floor applied by whatever
        /// writes the damage is a floor the next writer forgets; a floor applied by the one
        /// number nobody can price a car without is a floor nobody can get around.
        ///
        /// Note the division of labour with <see cref="RecordedCondition"/>: the save holds
        /// what actually happened to the car, down to nought, and the valuation refuses to
        /// price it below this. Damage stays honest; the price stops falling.
        /// </summary>
        public const int ConditionFloor = 250;

        /// <summary>
        /// What a car's repair history leaves of its body value when it has never been put
        /// right. The whole of it: a car nobody has rebuilt books at what it is.
        /// </summary>
        public const int UntouchedHistory = Permille;

        /// <summary>
        /// What one repair takes off a car's standing value, for good, against whatever its
        /// history had left. A rebuilt car is a rebuilt car however straight the panels are,
        /// which is what this queue item asks for and what condition alone cannot say: mending
        /// restores condition completely, so without a history a car could be wrecked and
        /// straightened without limit and still book as new.
        ///
        /// <para><b>The figure is chosen so the break-even lands on a grade the paper already
        /// has.</b> Mending pays for itself in value exactly while condition sits below
        /// <c>Permille - RepairLossPermille</c>, and at this figure that is
        /// <see cref="CarCatalog.ShowroomCondition"/> to the credit — so a shop will not touch
        /// a car the paper still calls showroom-fresh, and will touch anything below it. That
        /// band is not a second rule written next to this one; it falls out of this number,
        /// and the gate pins the identity rather than the 50, so turning one turns both. The
        /// ratio is the same at every repair, because each one takes its share of what is left,
        /// so the band does not drift as a car's history grows.</para>
        /// </summary>
        public const int RepairLossPermille = Permille - CarCatalog.ShowroomCondition;

        /// <summary>
        /// How far a repair history can take a car's body value down, and no further.
        ///
        /// <para><b>This is the floor the queue item names, and it is the half of the item
        /// that is not arithmetic.</b> Value loss on repair compounds, so without a floor a
        /// well-driven car - the one that has been raced, bent and mended most, which is to
        /// say the one a player has used the game with - becomes worth nothing at all, and a
        /// car worth nothing is the dead end this whole design keeps refusing to build,
        /// reached slowly instead of suddenly. The floor is where depreciation bottoms out.</para>
        ///
        /// <para>It is set at the share the paper calls <see cref="CarCatalog.UsedCondition"/>,
        /// and the argument is that a rebuilt car should never book below a car that is merely
        /// well-used: a player who pays to put their car right must not end up behind one who
        /// never bothered. Precisely: history alone takes a car to this share of its body value
        /// and stops. Condition still scales what is left, and keeps its own floor in
        /// <see cref="ConditionFloor"/>, so the two floors multiply rather than replacing each
        /// other - which is deliberate, because they answer different questions. The lowest a
        /// body can ever book is the two together, and <see cref="Value(Car)"/> keeps even that
        /// above nought.</para>
        ///
        /// <para>Reaching it takes <see cref="RepairsToFloor"/> repairs, which is a number
        /// rather than a limit: past it, repairs stop costing standing value altogether, and a
        /// car that has bottomed out can be straightened as often as the player likes.</para>
        /// </summary>
        public const int HistoryFloor = CarCatalog.UsedCondition;

        /// <summary>
        /// What a dealer pays for a car, against what the car is worth. The spread is the
        /// reason selling a car back is an escape hatch rather than an income: a player who
        /// buys a car and sells it straight back is out 30% of it, so the hatch costs
        /// something to use and cannot be used in a loop.
        ///
        /// This is the number that makes the whole item dangerous to get wrong. One number
        /// used for both buying and selling is a money printer; the spread is the only thing
        /// standing between the escape hatch and an infinite balance, and the suite asserts
        /// it across the range rather than at one example.
        /// </summary>
        public const int SellBackPermille = 700;

        /// <summary>
        /// What a part fetches second-hand, against the lowest price the game will ever sell
        /// that part for. See <see cref="PartResalePrice"/> for why the basis is the lowest
        /// price rather than the price the player happened to pay.
        /// </summary>
        public const int PartResalePermille = 500;

        /// <summary>
        /// What a part that has been fitted fetches, against an unfitted one. A fitted part
        /// has been driven on; pulling it off a car does not make it new again.
        /// </summary>
        public const int FittedPartPermille = 600;

        /// <summary>
        /// The body value of the one car this build has, before parts and before condition.
        ///
        /// Deliberately the same figure as the starting allowance. That allowance is defined
        /// as enough to get into a cheap car and no further, and this is the cheap car: a new
        /// player can buy it and have nothing left, which is the opening the beta is built
        /// around. Written as a reference rather than as a repeated 150 so the two cannot
        /// drift into disagreeing about what a cheap car costs.
        ///
        /// It is now the body value of the starter car specifically. Cars became property in
        /// the buying item, and a bought car carries its own body value in the save, written
        /// down at the moment it was paid for; this is what the car a player has without
        /// buying one is worth. That is deliberately not an asset — it is outside
        /// <see cref="CarOwnership"/>, cannot be sold, and exists so that owning no car still
        /// means having something to drive. Granting it as the player's first property would
        /// open a fresh save with the allowance and a car a dealer would pay for, which is
        /// more than "enough to get into a cheap car and no further".
        /// </summary>
        public const int PrototypeCarValue = LocalGarage.StartingAllowance;

        /// <summary>
        /// Everything that decides what a car is worth, in one value, so the arithmetic can
        /// be pure. A pink slip prices two of these and nothing else about either car.
        ///
        /// This one clamps where the rest of the codebase refuses. A condition is a
        /// measurement rather than a request: a caller handing over 1200 per mille has a bug,
        /// but refusing to build the description would leave a pink slip with one car priced
        /// and the other not, which is worse than pricing a slightly wrong car. The clamp is
        /// also where <see cref="ConditionFloor"/> is applied, which is the guard this item
        /// exists to put somewhere permanent.
        /// </summary>
        public struct Car
        {
            /// <summary>The body in mint condition, before parts and before wear.</summary>
            public readonly int BodyValue;

            /// <summary>Condition as valued: per mille, never below <see cref="ConditionFloor"/>.</summary>
            public readonly int Condition;

            /// <summary>What the parts fitted to it are worth second-hand.</summary>
            public readonly int FittedPartsValue;

            /// <summary>
            /// What its repair history has left of the body value: per mille, never below
            /// <see cref="HistoryFloor"/> and never above <see cref="UntouchedHistory"/>.
            ///
            /// <para>In the description rather than read from the save inside
            /// <see cref="Value(Car)"/>, for exactly the reason condition is: a pink slip
            /// prices two cars and a rebuilt one has to be worth the same to both sides of
            /// the handshake. A history the valuation looked up would be the player's
            /// history, whichever car it was pricing.</para>
            /// </summary>
            public readonly int History;

            /// <summary>A car nobody has had to put right.</summary>
            public Car(int bodyValue, int condition, int fittedPartsValue)
                : this(bodyValue, condition, fittedPartsValue, UntouchedHistory)
            {
            }

            public Car(int bodyValue, int condition, int fittedPartsValue, int history)
            {
                BodyValue = Mathf.Max(0, bodyValue);
                Condition = ClampCondition(condition);
                FittedPartsValue = Mathf.Max(0, fittedPartsValue);
                History = ClampHistory(history);
            }
        }

        /// <summary>
        /// A condition as the valuation will use it: inside the legal range and never below
        /// the floor. Public because the damage item will want to know what a condition it is
        /// about to record will actually be priced at.
        /// </summary>
        public static int ClampCondition(int permille) =>
            Mathf.Clamp(permille, ConditionFloor, MintCondition);

        /// <summary>
        /// A repair history as the valuation will use it: inside the legal range and never
        /// below <see cref="HistoryFloor"/>. The counterpart of
        /// <see cref="ClampCondition"/>, and the place the floor is actually enforced, so a
        /// caller cannot price a car past it however the figure was arrived at.
        /// </summary>
        public static int ClampHistory(int permille) =>
            Mathf.Clamp(permille, HistoryFloor, UntouchedHistory);

        /// <summary>
        /// What a car with this many repairs behind it books at, per mille of its body value.
        /// Pure, so a screen can show what the next repair will cost before it is paid for.
        ///
        /// <para>Each repair takes <see cref="RepairLossPermille"/> of what is left rather than
        /// of the original, which is what makes the loss heaviest on a car's first rebuild and
        /// lighter on its tenth - the shape a history actually has - and what keeps the
        /// break-even band from drifting as the history grows. It also means the fall never
        /// quite reaches nought on its own, which is a reason to state the floor rather than a
        /// substitute for one: integer arithmetic would get there eventually, and "eventually"
        /// is not a guarantee to hand a player who has raced the same car all month.</para>
        ///
        /// <para>A count from a corrupt save cannot spin this: the loop returns the moment the
        /// floor is met, which it is inside <see cref="RepairsToFloor"/> steps whatever the
        /// count says.</para>
        /// </summary>
        public static int HistoryPermille(int repairs)
        {
            if (repairs <= 0) return UntouchedHistory;

            int history = UntouchedHistory;
            for (int i = 0; i < repairs; i++)
            {
                if (history <= HistoryFloor) return HistoryFloor;
                history = (int)((long)history * (Permille - RepairLossPermille) / Permille);
            }

            return history < HistoryFloor ? HistoryFloor : history;
        }

        /// <summary>
        /// How many repairs it takes to bottom a car's history out. Worked out from the two
        /// constants rather than written down beside them, so it cannot disagree with them.
        /// </summary>
        public static int RepairsToFloor
        {
            get
            {
                int repairs = 0;
                int history = UntouchedHistory;
                while (history > HistoryFloor)
                {
                    history = (int)((long)history * (Permille - RepairLossPermille) / Permille);
                    repairs++;
                }
                return repairs;
            }
        }

        /// <summary>
        /// The one number. Body value scaled by condition, plus what the fitted parts are
        /// worth second-hand.
        ///
        /// Parts are added at their resale value and are deliberately not scaled by the car's
        /// condition. A wrecked car's new brake kit is still a brake kit, and valuing it at
        /// resale is what closes the loop between this and part resale: pulling a part off and
        /// selling it returns the same as leaving it on and selling the car, so there is no
        /// side of that choice that pays better and no reason to grind either one.
        ///
        /// The body is scaled twice and the parts not at all: by how the car stands today, and
        /// then by what its repair history has left of it. Two scalings rather than one because
        /// they are undone differently - a repair puts condition back to mint and the history
        /// never comes back - and they are applied to the body alone because a panel beater
        /// does not touch a brake kit.
        ///
        /// A car with anything to it at all is worth at least one credit. A value of nought
        /// would take the escape hatch away at exactly the moment a player needs it, which is
        /// the same dead end the condition floor is there to prevent, reached by arithmetic
        /// instead of by damage. That guarantee is the reason both floors can multiply safely:
        /// at the very worst a body books at a quarter of three-fifths of itself, and still
        /// never at nothing.
        /// </summary>
        public static int Value(Car car)
        {
            long body = (long)car.BodyValue * car.Condition / Permille;
            body = body * car.History / Permille;
            long total = body + car.FittedPartsValue;
            if (total <= 0)
                return car.BodyValue > 0 || car.FittedPartsValue > 0 ? 1 : 0;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        /// <summary>
        /// What a dealer pays for a car worth <paramref name="value"/>. Rounded down, and at
        /// least one credit for a car worth anything, so the hatch always opens.
        ///
        /// Never above the value, which is the invariant the whole escape hatch rests on. The
        /// two meet only at a value of one credit, where no listing can exist to be bought in
        /// the first place.
        /// </summary>
        public static int SellBackPrice(int value)
        {
            if (value <= 0) return 0;
            long offer = (long)value * SellBackPermille / Permille;
            return (int)(offer < 1 ? 1 : offer);
        }

        /// <summary>What a dealer pays for this car.</summary>
        public static int SellBackPrice(Car car) => SellBackPrice(Value(car));

        /// <summary>
        /// What a listing fetches second-hand, fitted or not.
        ///
        /// The basis is <see cref="ClassifiedsMarket.WholesalePartPrice"/> — the lowest price
        /// the game will ever sell that part for — and not
        /// <see cref="ClassifiedsMarket.PartPrice"/>, which is what the player in front of us
        /// pays. That is the difference between a resale price and a money printer. A shop
        /// owner buys at the 25% wholesale discount, so a resale worked out from retail would
        /// have let them buy at 45 and sell at 50 and do it until the counter overflowed.
        /// Pricing every resale off the cheapest the part can be bought for means no buyer in
        /// the game, present or future, can sell one back for more than they paid, whatever
        /// discounts they hold.
        ///
        /// It also makes the answer independent of the save, which is what a pink slip needs:
        /// the parts on a challenger's car cannot be worth more because the player happens to
        /// own a mechanic shop.
        /// </summary>
        public static int PartResalePrice(int index, bool fitted)
        {
            int basis = ClassifiedsMarket.WholesalePartPrice(index);
            if (basis <= 0) return 0;
            long offer = (long)basis * PartResalePermille / Permille;
            if (fitted) offer = offer * FittedPartPermille / Permille;
            return (int)(offer < 1 ? 1 : offer);
        }

        /// <summary>
        /// What the parts fitted to the player's car are worth second-hand. Reads the save
        /// through <see cref="ISimulationStore"/>, like every other verb that reads part
        /// ownership, so an isolated run sees its own fitted parts and not the player's.
        /// </summary>
        public static int FittedPartsValue()
        {
            long total = 0;
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (ClassifiedsMarket.InstalledPart(i))
                    total += PartResalePrice(i, true);
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }

        /// <summary>
        /// The car's condition exactly as the save holds it, nought to mint. Nothing writes
        /// it yet — damage and repair are their own queue item — so a save that has never
        /// been damaged reads as mint and nothing about today's prices changes.
        ///
        /// Kept apart from what the valuation prices: this is the damage, and
        /// <see cref="ClampCondition"/> is the floor under the price. A save hand-edited out
        /// of range reads as the nearest legal condition rather than throwing on the way into
        /// a wager.
        ///
        /// <para>Since cars became property this is the condition of the car being driven,
        /// which <see cref="CarOwnership"/> keeps per car. For a save that has bought no car
        /// that is the starter car, under this same key and with this same default, so an
        /// existing save reads exactly what it read before.</para>
        ///
        /// <para>Reads <see cref="CarOwnership.DrivenVehicleId"/> since vehicles can be hired:
        /// the condition that matters is the one of the thing the player is in, which is not
        /// always the car in their name. A player on foot reads nought, because there is
        /// nothing to be in any condition.</para>
        /// </summary>
        public static int RecordedCondition =>
            CarOwnership.ConditionOf(CarOwnership.DrivenVehicleId);

        /// <summary>
        /// Records the car's condition. Refuses anything outside nought to mint and writes
        /// nothing, following the market's refusal style rather than clamping: a caller
        /// handing over a condition that cannot exist has a bug, and silently recording a
        /// different one would hide it. The valuation's own floor is applied when the car is
        /// priced, not when the damage is written down.
        /// </summary>
        public static bool SetCondition(int permille) =>
            CarOwnership.SetConditionOf(CarOwnership.DrivenVehicleId, permille);

        /// <summary>Forgets the condition, so the vehicle reads as mint again.</summary>
        public static void ResetCondition() =>
            CarOwnership.ResetConditionOf(CarOwnership.DrivenVehicleId);

        /// <summary>
        /// How many times the car being driven has been put right. The save's own count, which
        /// only <see cref="CarRepair.TryRepair"/> adds to.
        /// </summary>
        public static int RecordedRepairs =>
            CarOwnership.RepairsOf(CarOwnership.DrivenVehicleId);

        /// <summary>What that history leaves of its body value, per mille.</summary>
        public static int RecordedHistory =>
            CarOwnership.HistoryOf(CarOwnership.DrivenVehicleId);

        /// <summary>
        /// Forgets the repair history, so the car books as one nobody has had to put right.
        /// Nothing in the game calls it: a history that a player could clear is not a history.
        /// It is here for a fresh run and for a test putting a save back, which is exactly what
        /// <see cref="ResetCondition"/> is for.
        /// </summary>
        public static void ResetRepairHistory() =>
            CarOwnership.ResetRepairsOf(CarOwnership.DrivenVehicleId);

        /// <summary>
        /// The car the player is driving, described for pricing. The one place in this class
        /// that reads which car that is, and the place the car items changed: it used to be
        /// this build's one fixed car, and is now whichever car <see cref="CarOwnership"/>
        /// says the player is in. Everything above it is untouched, which is what taking the
        /// whole description as an argument was for.
        ///
        /// A save that has bought no car still has a car to drive — the starter car, worth
        /// <see cref="PrototypeCarValue"/> — so this answers the same number it always did
        /// until a player buys something.
        /// </summary>
        public static Car CurrentCar() => CarOwnership.DrivenCar();

        /// <summary>What the player's car is worth.</summary>
        public static int CurrentCarValue => Value(CurrentCar());

        /// <summary>What a dealer would pay the player for it.</summary>
        public static int CurrentCarSellBackPrice => SellBackPrice(CurrentCarValue);
    }
}
