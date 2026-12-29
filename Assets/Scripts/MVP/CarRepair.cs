using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// What a knock does to a car, and what a shop charges to put it right.
    ///
    /// <para>The scope doc splits this in two and asks for them kept apart: a repair cost,
    /// which is "a bill paid at a shop, with labour, so damage feeds the garage economy
    /// instead of being a flat penalty", and a value loss that outlasts the repair. Both
    /// halves are now here. A repair puts the panels back to mint and puts a rebuild on the
    /// car's record, and the record is the half that never comes off: the count lives in
    /// <see cref="CarOwnership.RepairsOf"/>, what it costs the car is
    /// <see cref="CarValuation.HistoryPermille"/>, and where it stops falling is
    /// <see cref="CarValuation.HistoryFloor"/> - with the floor in the valuation, beside the
    /// condition floor, for the reason that one gives.</para>
    ///
    /// <para><b>The two halves have to be priced together or the first one starts lying.</b>
    /// A repair raises what a car is worth and lowers it in the same movement, so the bill is
    /// quoted against what is actually left over - see
    /// <see cref="HistoryAfterRepair"/> - and the job is refused outright where the rebuild
    /// would cost more than the work puts back, which is <see cref="WorthMending"/> and is
    /// the one new refusal this item needed.</para>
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

            // The vehicle in front of the player, which may be a hire they will hand back bent.
            // A knock while on foot marks nothing, and is refused here rather than landing on
            // the starter car, which is what reading ActiveCarId would have done.
            string id = CarOwnership.DrivenVehicleId;
            if (!IsRepairable(id)) return 0;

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
        /// Whether this is a vehicle a shop will look at: the starter car, one the player owns,
        /// or the one they have on hire. A vehicle that is none of the three prices to nothing,
        /// so asking first is what separates "no damage" from "not your car" in
        /// <see cref="WhyNoRepair"/>.
        ///
        /// <para>A hire is mended here like anything else, and that is the point rather than a
        /// convenience: <see cref="CarOwnership.NoVehicle"/> is not repairable, so a player on
        /// foot gets "not your car" rather than a quote for the coupe they are not in. What a
        /// bent hire costs to hand back is the rental item's question; what it costs to put
        /// right is this one's, and it is the same bill it has always been.</para>
        /// </summary>
        public static bool IsRepairable(string id) => CarOwnership.Knows(id);

        /// <summary>Whether there is anything to put right.</summary>
        public static bool NeedsRepair(string id) =>
            IsRepairable(id) && ConditionOf(id) < CarValuation.MintCondition;

        /// <summary>
        /// Whether a shop will take the job on: a car that is damaged, and damaged enough that
        /// straightening it leaves it worth more than it is now.
        ///
        /// <para><b>The second half is the trap this item would otherwise have set.</b> A
        /// rebuild costs standing value whatever it mends, so mending a scratch would take
        /// <see cref="CarValuation.RepairLossPermille"/> off the car to put a credit or two
        /// back - a button on a page that destroys value and charges the player a credit for
        /// the privilege. Nothing in the game would have said so, because the bill is floored
        /// at a credit precisely so that no repair is ever free. So the shop refuses the job
        /// instead, and the band where it refuses is not a figure written here: it is exactly
        /// the band above <see cref="CarCatalog.ShowroomCondition"/>, which falls out of the
        /// loss rate. A panel beater turning away a car that still looks showroom-fresh is
        /// also the answer a player would expect from one.</para>
        ///
        /// <para>Once the history is at its floor the refusal lifts on its own, because a
        /// repair then costs no standing value, so a car that has bottomed out can be
        /// straightened however light the damage. Nothing had to be written for that either.</para>
        /// </summary>
        public static bool WorthMending(string id) =>
            NeedsRepair(id) && ValueRestoredBy(id) > 0;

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
                car.FittedPartsValue, HistoryAfterRepair(id));
            int gain = CarValuation.Value(mended) - CarValuation.Value(car);
            return gain > 0 ? gain : 0;
        }

        /// <summary>
        /// What this car's history will leave of its body value once this repair is behind it:
        /// one more rebuild than it carries now, through
        /// <see cref="CarValuation.HistoryPermille"/>.
        ///
        /// <para><b>This is what makes the bill honest, and it is the whole of the value-loss
        /// item as far as money is concerned.</b> A repair raises what a car is worth and
        /// lowers it in the same movement, and <see cref="ValueRestoredBy"/> has to price the
        /// difference that is actually left - the car as it will stand afterwards against the
        /// car as it stands now. Price the gain against a history the car will not have and the
        /// bill is quoted for value the player never receives, which is the no-profit proof the
        /// repair item built, read backwards into a charge for nothing.</para>
        ///
        /// <para>At the floor this answers the same figure the car already books at, so the
        /// gain goes back to being the whole of the damage and repairs stop costing standing
        /// value. That is what bottoming out means, stated as arithmetic rather than as a
        /// special case.</para>
        /// </summary>
        public static int HistoryAfterRepair(string id)
        {
            int repairs = CarOwnership.RepairsOf(id);
            // Saturating rather than wrapping. A count only a hand-edited save could hold would
            // otherwise come back round as a negative, which reads as a car nobody has mended -
            // so the one car in the game with the longest record would be quoted as an
            // original, and the bill would charge for value it cannot put back.
            return CarValuation.HistoryPermille(repairs < int.MaxValue ? repairs + 1 : repairs);
        }

        /// <summary>
        /// What this repair will take off the car's standing value, for good: what the mended
        /// car would have been worth without the rebuild on its record against what it will be
        /// worth with it. Nought once the history is at its floor.
        ///
        /// <para>Here so the page can say it before the player pays rather than after. A
        /// permanent cost a player only discovers by watching a sale price is the kind of
        /// hidden charge this project has been removing from its own screens all queue.</para>
        /// </summary>
        public static int ValueLostToHistoryBy(string id)
        {
            if (!IsRepairable(id)) return 0;

            CarValuation.Car car = CarOwnership.Describe(id);
            var kept = new CarValuation.Car(car.BodyValue, CarValuation.MintCondition,
                car.FittedPartsValue, car.History);
            var rebuilt = new CarValuation.Car(car.BodyValue, CarValuation.MintCondition,
                car.FittedPartsValue, HistoryAfterRepair(id));
            int lost = CarValuation.Value(kept) - CarValuation.Value(rebuilt);
            return lost > 0 ? lost : 0;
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
        ///
        /// <para>Asks who <i>runs</i> the shop rather than who owns it, since leasing: the
        /// labour is free because the job is done on the player's own lift, and a lift belongs
        /// to whoever holds the keys this month.</para>
        /// </summary>
        public static int LabourBill(string id)
        {
            if (ClassifiedsMarket.RunsShop) return 0;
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
        /// How a car's record reads: how many times it has been put right and what that leaves
        /// of its book value, or that it is original. Said in whole percent, which is what the
        /// condition line next to it already speaks in.
        ///
        /// <para>The floor is named when it is reached, because that is the moment the rule
        /// changes for the player: from there on a repair costs nothing in standing value, and
        /// a page that went on charging the same warning would be lying by omission.</para>
        /// </summary>
        public static string HistoryLine(string id)
        {
            if (!IsRepairable(id)) return string.Empty;

            int repairs = CarOwnership.RepairsOf(id);
            if (repairs <= 0) return "ORIGINAL, NEVER REBUILT";

            int history = CarOwnership.HistoryOf(id);
            string line = "REBUILT " + repairs + (repairs == 1 ? " TIME" : " TIMES") +
                          "  ·  BOOKS AT " + history * 100 / CarValuation.Permille +
                          "% OF LIST";
            return history <= CarValuation.HistoryFloor
                ? line + "  ·  AS LOW AS IT GOES"
                : line;
        }

        /// <summary>
        /// Why the shop will not be mending this car, or an empty string when it will. A
        /// screen draws the reason instead of a button it would have to refuse - the dead
        /// control this project has now removed seven times.
        /// </summary>
        public static string WhyNoRepair(string id)
        {
            if (!IsRepairable(id)) return "That is not your car.";
            if (!NeedsRepair(id)) return "Nothing to put right. This car is straight.";
            // Before the balance, because this refusal holds whatever the player can pay and
            // the reason is the car rather than the money.
            if (!WorthMending(id))
                return "Only a scratch. Rebuilding it would cost the car more in value " +
                       "than the work would put back.";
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
            if (!WorthMending(id)) return false;

            int bill = TotalBill(id);
            if (!ClassifiedsMarket.TrySpend(bill)) return false;

            if (!CarOwnership.SetConditionOf(id, CarValuation.MintCondition))
            {
                ClassifiedsMarket.Receive(bill);
                return false;
            }

            // Last, and only once the car is actually straight: a history is what a repair
            // leaves behind, so nothing that did not mend a car may add to it. The order is
            // also the safe one if the impossible happens - this refuses only a car the player
            // does not own, which NeedsRepair ruled out two lines up, and a mend recorded
            // without its rebuild leaves the car worth more than it should be rather than
            // charging for a loss that was never applied. A bug in the player's favour cannot
            // become a way to print money, because the money moved before either write.
            CarOwnership.RecordRepairOf(id);
            return true;
        }

        /// <summary>Mends the vehicle the player is in, their own or a hire.</summary>
        public static bool TryRepairDrivenCar() => TryRepair(CarOwnership.DrivenVehicleId);

        /// <summary>
        /// Whether the car being driven is damaged enough to be worth telling the player
        /// about. The threshold is the paper's own "Clean" grade, so the cue appears exactly
        /// when a player looking at their car would call it banged up rather than scratched.
        ///
        /// <para>A scratch earns no cue on purpose. Every cue is a pure read with no
        /// seen-once flag, so a cue that fired on a single per mille of wear would be
        /// permanent furniture on three screens and would stop being read - which is how a
        /// nudge turns back into the decoration the spec rules out.</para>
        ///
        /// <para>Guarded on there being a vehicle at all, and that guard is not decoration.
        /// <see cref="CarOwnership.ConditionOf"/> answers nought for a vehicle this record
        /// knows nothing about, and nought is below every threshold — so a player on foot would
        /// have been told their car looks rough, on three screens, with no car to look at.
        /// A pure read with no seen-once flag turns a wrong answer into permanent
        /// furniture.</para>
        /// </summary>
        public static bool DrivenCarLooksRough =>
            CarOwnership.HasVehicle &&
            ConditionOf(CarOwnership.DrivenVehicleId) < CarCatalog.CleanCondition;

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
