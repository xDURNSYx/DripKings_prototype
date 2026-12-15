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

            public Car(int bodyValue, int condition, int fittedPartsValue)
            {
                BodyValue = Mathf.Max(0, bodyValue);
                Condition = ClampCondition(condition);
                FittedPartsValue = Mathf.Max(0, fittedPartsValue);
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
        /// The one number. Body value scaled by condition, plus what the fitted parts are
        /// worth second-hand.
        ///
        /// Parts are added at their resale value and are deliberately not scaled by the car's
        /// condition. A wrecked car's new brake kit is still a brake kit, and valuing it at
        /// resale is what closes the loop between this and part resale: pulling a part off and
        /// selling it returns the same as leaving it on and selling the car, so there is no
        /// side of that choice that pays better and no reason to grind either one.
        ///
        /// A car with anything to it at all is worth at least one credit. A value of nought
        /// would take the escape hatch away at exactly the moment a player needs it, which is
        /// the same dead end the condition floor is there to prevent, reached by arithmetic
        /// instead of by damage.
        /// </summary>
        public static int Value(Car car)
        {
            long body = (long)car.BodyValue * car.Condition / Permille;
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
        /// </summary>
        public static int RecordedCondition => CarOwnership.ConditionOf(CarOwnership.ActiveCarId);

        /// <summary>
        /// Records the car's condition. Refuses anything outside nought to mint and writes
        /// nothing, following the market's refusal style rather than clamping: a caller
        /// handing over a condition that cannot exist has a bug, and silently recording a
        /// different one would hide it. The valuation's own floor is applied when the car is
        /// priced, not when the damage is written down.
        /// </summary>
        public static bool SetCondition(int permille) =>
            CarOwnership.SetConditionOf(CarOwnership.ActiveCarId, permille);

        /// <summary>Forgets the condition, so the car reads as mint again.</summary>
        public static void ResetCondition() =>
            CarOwnership.ResetConditionOf(CarOwnership.ActiveCarId);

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
