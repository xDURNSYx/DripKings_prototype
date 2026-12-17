using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// What a knock does to a car, and what a shop charges to put it right.
    ///
    /// <para>The scope doc splits this in two and asks for them kept apart: a repair cost,
    /// which is "a bill paid at a shop, with labour, so damage feeds the garage economy
    /// instead of being a flat penalty", and a value loss that outlasts the repair. This is
    /// the first half. A repair here puts a car back to mint and leaves no history, because
    /// the history is the next queue item and inventing it now would be an attribute later
    /// code has to honour - the precedent the cars item set.</para>
    ///
    /// <para><b>The bill is priced against what it puts back, and that is the one thing in
    /// here that is not a judgement call.</b> A repair raises what a car is worth, so a bill
    /// cheaper than the value it restores makes a damaged car a thing to buy, mend and sell.
    /// Work it through with the dealer's spread: a flipper pays at least the car's damaged
    /// worth, since <see cref="CarCatalog.AskingPrice"/> can never go below it, and is paid
    /// <see cref="CarValuation.SellBackPermille"/> of its mended worth. With
    /// <see cref="PartsPermille"/> at a thousand - the materials costing exactly what they
    /// put back - the two cancel and every flip in the game loses the dealer's 30% whatever
    /// the car, the markup or the damage. Price the materials below what they restore and
    /// that proof fails the day somebody lists a wreck. So the figure is derived from the
    /// property rather than chosen, the way
    /// <see cref="ClassifiedsMarket.WholesalePartPrice"/> was.</para>
    ///
    /// <para><b>Which leaves repair a cost of racing rather than an investment, and that is
    /// the honest answer rather than a gap.</b> Nothing in this build makes a damaged car
    /// drive differently, so until it does, mending one buys a number on a screen and the
    /// value it restores can never exceed the bill. What makes it a decision is when a player
    /// pays it and whether they own the shop: labour is the half ownership removes, exactly
    /// as it does for fitting a part, which is the garage economy the item names.</para>
    ///
    /// <para><b>Nothing here can strand anybody.</b> A damaged car still drives, still races,
    /// still stakes and still sells: a wreck never ends a car, so a player who cannot afford
    /// the bill carries on in a worse car rather than losing it. The gate holds that, and
    /// holds the kinder property underneath it - the worst bill the loaner can ever present
    /// is payable on the opening allowance, which is what keeps a beginner's first crash from
    /// being the end of their first hour.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarRepair
    {
        /// <summary>
        /// What the materials cost, against the value they put back on the car. A thousand
        /// per mille: exactly what they restore.
        ///
        /// Derived rather than chosen - see the class note. Any figure below this makes
        /// buying a wreck, mending it and selling it pay as soon as the paper carries a
        /// wreck, and the paper is a catalogue somebody edits. At a thousand, no buyer in
        /// the game can profit by mending a car, whoever they are and whatever discounts
        /// they hold, which is the same shape of guard the part resale floor is.
        /// </summary>
        public const int PartsPermille = CarValuation.Permille;

        /// <summary>
        /// What the shop charges in labour, against the materials. Nought for an owner, who
        /// does the work themselves - the ownership payoff the code already applies to
        /// fitting a part in <see cref="ClassifiedsMarket.LaborPrice"/>.
        ///
        /// <para>A judgement call with a ceiling over it. Neither doc names a figure, so the
        /// shape comes from the parts catalogue, whose own labour runs between 227 and 353
        /// per mille of a part's price. The ceiling is the kindness rule: a loaner wrecked
        /// to the valuation floor must still be mendable on the opening allowance, and
        /// because the loaner's body value <i>is</i> that allowance, the whole bill works out
        /// at a fixed share of it - 975 per mille as these numbers stand. Much past 330 and a
        /// beginner's first bad crash costs more than a beginner has. The gate pins the
        /// property rather than the number, so turning this is safe until it is not.</para>
        /// </summary>
        public const int LabourPermille = 300;

        /// <summary>
        /// A knock at or below this, in metres per second, marks nothing. Kerbs, scrapes and
        /// landing on the wheels are driving, not damage.
        /// </summary>
        public const float HarmlessImpactSpeed = 6f;

        /// <summary>
        /// At or above this, one hit does the worst a single hit can do. Everything between
        /// the two is read off the straight line between them.
        /// </summary>
        public const float WreckingImpactSpeed = 28f;

        /// <summary>
        /// The most condition one impact can take, in per mille.
        ///
        /// A judgement call, and the kindness rule is what sizes it: at this figure it takes
        /// five flat-out hits to drag a car from mint to the valuation floor, so one bad
        /// corner costs a beginner a bill rather than their car. One hit that wrecked a car
        /// outright is the opening the scope doc says not to build.
        /// </summary>
        public const int WorstImpactDamage = 180;

        /// <summary>
        /// How square a surface has to be to count as bodywork. A contact normal is compared
        /// against straight up: a wall's points sideways and reads near nought, the ground's
        /// points up and reads one.
        ///
        /// <para>This is not tidiness. The car rests on the ground and re-contacts it over
        /// every bump and landing, so a rule that read speed alone would bill a player for
        /// driving. Asking which way the surface faces is the difference between hitting
        /// something and being held up by something.</para>
        /// </summary>
        public const float MaxBodyworkNormal = 0.5f;

        /// <summary>
        /// Whether a contact is bodywork rather than road: hard enough to mark, and against
        /// a surface that faces sideways rather than up.
        ///
        /// Pure, and public, for the same reason <see cref="RaceHandlingFeedback.IsSlide"/>
        /// is: nothing in a batch run can drive a car into a wall, so the rule is a function
        /// the gate can call and <see cref="RaceCollisionDamage"/> is three lines that read a
        /// collision and call it.
        /// </summary>
        public static bool IsBodyworkImpact(float relativeSpeed, float normalUpDot) =>
            relativeSpeed > HarmlessImpactSpeed &&
            Mathf.Abs(normalUpDot) <= MaxBodyworkNormal;

        /// <summary>
        /// What one impact takes off a car's condition, in per mille. Nought for anything
        /// that is not bodywork, and never more than <see cref="WorstImpactDamage"/>.
        /// </summary>
        public static int DamageFromImpact(float relativeSpeed, float normalUpDot)
        {
            if (!IsBodyworkImpact(relativeSpeed, normalUpDot)) return 0;
            if (relativeSpeed >= WreckingImpactSpeed) return WorstImpactDamage;

            float across = WreckingImpactSpeed - HarmlessImpactSpeed;
            float share = (relativeSpeed - HarmlessImpactSpeed) / across;
            int damage = Mathf.RoundToInt(share * WorstImpactDamage);
            return Mathf.Clamp(damage, 0, WorstImpactDamage);
        }

        /// <summary>
        /// Writes an impact onto the car being driven and answers how much condition it took.
        /// Nought when the knock marks nothing, or when the car is already as bad as the save
        /// can record it.
        ///
        /// <para>Damage accumulates and the save records it honestly, down to nought, which is
        /// the division of labour <see cref="CarValuation.ConditionFloor"/> was built around:
        /// the save holds what happened and the valuation refuses to price a body below a
        /// quarter. So a car can be in a worse state than it can be worth.</para>
        ///
        /// <para>The starter car takes damage like any other, which is deliberate - a loaner
        /// that shrugged off every wall would make the first hour the one place in the game
        /// where crashing is free. It cannot be lost, only banged up, and the bill for putting
        /// it right fits inside the opening allowance.</para>
        /// </summary>
        public static int RecordImpact(float relativeSpeed, float normalUpDot)
        {
            int damage = DamageFromImpact(relativeSpeed, normalUpDot);
            if (damage <= 0) return 0;

            string id = CarOwnership.ActiveCarId;
            int current = CarOwnership.ConditionOf(id);
            int next = Mathf.Max(0, current - damage);
            if (next == current) return 0;

            return CarOwnership.SetConditionOf(id, next) ? current - next : 0;
        }

        /// <summary>
        /// What a car's condition is, as the save holds it. The starter car answers here as
        /// well, since it is a car a player drives and crashes even though they do not own it.
        /// </summary>
        public static int ConditionOf(string id) => CarOwnership.ConditionOf(id);

        /// <summary>
        /// Whether this is a car a shop will look at: the starter car, or one the player owns.
        /// A car they do not own prices to nothing, so asking first is what separates "no
        /// damage" from "not your car" in <see cref="WhyNoRepair"/>.
        /// </summary>
        public static bool IsRepairable(string id) =>
            string.IsNullOrEmpty(id) || CarOwnership.Owns(id);

        /// <summary>Whether there is anything to put right.</summary>
        public static bool NeedsRepair(string id) =>
            IsRepairable(id) && ConditionOf(id) < CarValuation.MintCondition;

        /// <summary>
        /// What mending this car would add to what it is worth: its worth at mint against its
        /// worth as it stands.
        ///
        /// <para>Pure arithmetic over the one valuation, and the fitted parts cancel out of
        /// both sides - which is right, because a brake kit is not what a panel beater
        /// replaces. What is left is the body and its condition, so the figure is the damage
        /// expressed in credits.</para>
        ///
        /// <para>Nought once a car is at the valuation's floor <i>and</i> below it in the
        /// save: past the floor the price has stopped falling, so there is no value left to
        /// put back even though the car is still getting worse. A bill is still charged,
        /// because the panels are still bent; see <see cref="TotalBill"/>.</para>
        /// </summary>
        public static int ValueRestoredBy(string id)
        {
            if (!IsRepairable(id)) return 0;

            CarValuation.Car car = CarOwnership.Describe(id);
            var mended = new CarValuation.Car(car.BodyValue, CarValuation.MintCondition,
                car.FittedPartsValue);
            int gain = CarValuation.Value(mended) - CarValuation.Value(car);
            return gain > 0 ? gain : 0;
        }

        /// <summary>What the materials come to. See <see cref="PartsPermille"/>.</summary>
        public static int PartsBill(string id)
        {
            if (!NeedsRepair(id)) return 0;
            long parts = (long)ValueRestoredBy(id) * PartsPermille / CarValuation.Permille;
            return parts > int.MaxValue ? int.MaxValue : (int)parts;
        }

        /// <summary>
        /// What the shop charges to fit them, and nought for an owner who does it themselves.
        /// Worked out from the materials rather than from the car, so one turn of
        /// <see cref="LabourPermille"/> moves every bill in the game.
        /// </summary>
        public static int LabourBill(string id)
        {
            if (ClassifiedsMarket.OwnsShop) return 0;
            long labour = (long)PartsBill(id) * LabourPermille / CarValuation.Permille;
            return labour > int.MaxValue ? int.MaxValue : (int)labour;
        }

        /// <summary>
        /// The bill. Materials plus labour, and at least one credit for a car with anything
        /// wrong with it.
        ///
        /// <para>The floor matters in two places that look like edge cases and are not. A car
        /// barely off mint restores less than a credit, and a car past the valuation floor
        /// restores nothing at all; both would otherwise be mended for free, which would make
        /// a REPAIR button that charges nothing and - at the floor - a way to walk a car's
        /// condition back up without paying. Rounding only ever works downward here, so the
        /// floor is the one place the bill is allowed to round the player's way and does
        /// not.</para>
        /// </summary>
        public static int TotalBill(string id)
        {
            if (!NeedsRepair(id)) return 0;
            long bill = (long)PartsBill(id) + LabourBill(id);
            if (bill < 1) bill = 1;
            return bill > int.MaxValue ? int.MaxValue : (int)bill;
        }

        /// <summary>Whether the player could pay for this repair right now.</summary>
        public static bool CanAfford(string id) =>
            NeedsRepair(id) && ClassifiedsMarket.Credits >= TotalBill(id);

        /// <summary>
        /// Why the shop will not be mending this car, or an empty string when it will. A
        /// screen draws the reason instead of a button it would have to refuse - the dead
        /// control this project has now removed seven times.
        /// </summary>
        public static string WhyNoRepair(string id)
        {
            if (!IsRepairable(id)) return "That is not your car.";
            if (!NeedsRepair(id)) return "Nothing to put right. This car is straight.";
            if (!CanAfford(id))
                return "The bill is " + TotalBill(id) + " CR and you have " +
                       ClassifiedsMarket.Credits + " CR. It will keep.";
            return string.Empty;
        }

        /// <summary>
        /// Pays the bill and puts the car back to mint.
        ///
        /// <para>Credits leave through <see cref="ClassifiedsMarket.TrySpend"/>, the one debit
        /// verb, so a repair cannot be paid for by a route the rest of the economy does not
        /// see. The order follows <see cref="CarOwnership.TryBuy"/> rather than a sale's: this
        /// is a purchase, so the money moves first and the car is mended only once it has. A
        /// mend that somehow failed hands the money straight back, because a charge that
        /// mended nothing is the worst outcome this verb has available to it.</para>
        /// </summary>
        public static bool TryRepair(string id)
        {
            if (!NeedsRepair(id)) return false;

            int bill = TotalBill(id);
            if (!ClassifiedsMarket.TrySpend(bill)) return false;

            if (!CarOwnership.SetConditionOf(id, CarValuation.MintCondition))
            {
                ClassifiedsMarket.Receive(bill);
                return false;
            }

            return true;
        }

        /// <summary>Mends the car the player is in.</summary>
        public static bool TryRepairDrivenCar() => TryRepair(CarOwnership.ActiveCarId);

        /// <summary>
        /// Whether the car being driven is damaged enough to be worth telling the player
        /// about. The threshold is the paper's own "Clean" grade, so the cue appears exactly
        /// when a player looking at their car would call it banged up rather than scratched.
        ///
        /// <para>A scratch earns no cue on purpose. Every cue is a pure read with no
        /// seen-once flag, so a cue that fired on a single per mille of wear would be
        /// permanent furniture on three screens and would stop being read - which is how a
        /// nudge turns back into the decoration the spec rules out.</para>
        /// </summary>
        public static bool DrivenCarLooksRough =>
            ConditionOf(CarOwnership.ActiveCarId) < CarCatalog.CleanCondition;

        /// <summary>
        /// How a car's state reads on the bodywork page: the percentage and the same grade the
        /// paper gives a listing.
        ///
        /// The grade comes from <see cref="CarCatalog.ConditionLabelFor"/> rather than from a
        /// second scale written here, which is what that method's own note asks for: a car
        /// described one way in the paper and another on the shop counter is a car the player
        /// cannot match to either.
        /// </summary>
        public static string ConditionLine(string id)
        {
            if (!IsRepairable(id)) return string.Empty;
            int condition = ConditionOf(id);
            return condition * 100 / CarValuation.Permille + "%  ·  " +
                   CarCatalog.ConditionLabelFor(condition).ToUpperInvariant();
        }

        /// <summary>
        /// The bill, itemised, exactly as a shop would read it out. Empty for a car with
        /// nothing wrong with it, so a screen draws no line rather than a line of noughts.
        /// </summary>
        public static string BillLine(string id)
        {
            if (!NeedsRepair(id)) return string.Empty;
            int labour = LabourBill(id);
            return "PARTS " + PartsBill(id) + " CR  ·  LABOUR " +
                   (labour > 0 ? labour + " CR" : "NONE, YOUR SHOP") +
                   "  ·  TOTAL " + TotalBill(id) + " CR";
        }
    }
}
