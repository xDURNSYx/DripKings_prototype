using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The pre-built cars offered for sale in the paper: what is listed, what each one is,
    /// and what the seller is asking for it.
    ///
    /// Listings only. Nothing here buys a car, owns a car or writes a single key — buying is
    /// the next item on the queue and ownership is the concept it introduces. This class is
    /// pure data plus arithmetic over <see cref="CarValuation"/>, which is what lets the gate
    /// check the prices before any of them can be paid.
    ///
    /// <para><b>Two things decide the shape of this class, and both are about the items after
    /// it.</b></para>
    ///
    /// <para><b>A listing has a stable id and the index is not it.</b> Part ownership in
    /// <see cref="ClassifiedsMarket"/> is saved under the catalogue index, so inserting or
    /// reordering a part silently rewrites what every existing player owns; three runs have
    /// now flagged that, and the car items are exactly the ones that grow catalogues. A car
    /// is about to become property, which is the same exposure with a purchase price attached,
    /// so <see cref="Listing.Id"/> exists from birth. Whatever records an owned car must key
    /// off the id. <see cref="IndexOf"/> is the one bridge from an id back to a position, and
    /// a position is a thing to draw a row at, never a thing to write down.</para>
    ///
    /// <para><b>An asking price is derived from the valuation, not typed in beside it.</b> A
    /// listed price and a valuation are two numbers for one car, and if the listed one can
    /// fall below what a dealer pays the paper becomes a money printer: buy at the asking
    /// price, sell at <see cref="CarValuation.SellBackPrice(int)"/>, repeat. Deriving the
    /// asking price from the value means no listing can be written that way, rather than
    /// meaning the suite has to notice that one was. What a seller declares is the markup
    /// over the car's worth, and the markup cannot be negative.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class CarCatalog
    {
        /// <summary>
        /// The least a seller can ask: exactly what the car is worth. A markup below this
        /// would price a car under the dealer's own offer, which is the loop this item has
        /// to not open. Stated as the whole of the scale rather than as 1000 so it moves
        /// with <see cref="CarValuation.Permille"/> if that ever does.
        /// </summary>
        public const int MinAskingPermille = CarValuation.Permille;

        /// <summary>Condition at or above which a car reads as showroom-fresh.</summary>
        public const int ShowroomCondition = 950;

        /// <summary>Condition at or above which a car reads as clean.</summary>
        public const int CleanCondition = 800;

        /// <summary>Condition at or above which a car reads as used rather than rough.</summary>
        public const int UsedCondition = 600;

        /// <summary>Condition at or above which a car reads as rough rather than a project.</summary>
        public const int RoughCondition = 400;

        /// <summary>
        /// What shape of car this is, which is the only thing about a car that decides whether
        /// a part goes on it.
        ///
        /// <para>The wrong-part item is the one that gets to invent this. The cars item left it
        /// out on purpose — "inventing car attributes before the wrong-part item needs them is
        /// a guess that later code would have to honour" — so this is that attribute, and it is
        /// deliberately the smallest one that makes a misfit possible. One axis, two bodies. A
        /// car is not an engine size, a drivetrain or a year, because nothing yet would read
        /// any of those and a field nothing reads is a field that drifts.</para>
        ///
        /// <para><b>There is no <c>Anything</c> here, and that absence is the design.</b> A car
        /// that declared itself universal would make every part in the game fit it, silently,
        /// and from the wrong side of the comparison. <see cref="ClassifiedsMarket.PartFitment"/>
        /// is where universality can be said; keeping the two types apart means a car cannot
        /// say it. <see cref="Unknown"/> is nought for the same reason the part side's is: a
        /// defaulted car takes nothing but a universal part.</para>
        /// </summary>
        public enum BodyClass
        {
            Unknown = 0,
            Coupe = 1,
            Sedan = 2
        }

        /// <summary>
        /// One car offered for sale. Everything a row in the paper draws and everything the
        /// price is worked out from, and nothing else: no stock count, because a pre-built
        /// car is one car rather than a shelf of them, and now a <see cref="BodyClass"/>,
        /// because the wrong-part item is the one that needed a car to have an attribute at
        /// all and so is the one allowed to add it.
        /// </summary>
        public struct Listing
        {
            /// <summary>
            /// What this car is called in a save, forever. Never the index. Lower case with
            /// dashes, so an id is obviously not a number and cannot be mistaken for one.
            /// </summary>
            public readonly string Id;

            /// <summary>What the paper calls it.</summary>
            public readonly string Name;

            /// <summary>The seller's line about it.</summary>
            public readonly string Description;

            /// <summary>The body in mint condition, before wear. See <see cref="CarValuation.Car"/>.</summary>
            public readonly int BodyValue;

            /// <summary>What state it is in, per mille.</summary>
            public readonly int Condition;

            /// <summary>
            /// What the seller wants over the car's worth, per mille, where
            /// <see cref="MinAskingPermille"/> is asking exactly what it is worth.
            /// </summary>
            public readonly int AskingPermille;

            /// <summary>
            /// What shape of car it is, which is what decides whether a part goes on it.
            /// Stated rather than defaulted, so a listing cannot say nothing and be read as
            /// taking nothing but universal parts.
            /// </summary>
            public readonly BodyClass Body;

            public Listing(string id, string name, string description, int bodyValue,
                int condition, int askingPermille, BodyClass body)
            {
                Id = id;
                Name = name;
                Description = description;
                BodyValue = bodyValue;
                Condition = condition;
                AskingPermille = askingPermille;
                Body = body;
            }
        }

        // Every field is stated by every entry. Same reasoning as the part catalogue's
        // fitment: a constructor default is how a later listing says nothing about its price
        // and is read as asking the one figure nobody checked.
        //
        // The first entry is the cheap car the opening allowance was defined to buy, and its
        // body value is CarValuation.PrototypeCarValue by reference rather than 150 typed
        // again. That constant is already the starting allowance by reference, so one turn of
        // LocalGarage.StartingAllowance moves the allowance, the prototype car's worth and
        // this asking price together. It asks no markup, which is what makes it affordable
        // on exactly the opening balance and not a credit more - "enough to get into a cheap
        // car and no further" is a sentence about this row.
        //
        // The other two straddle the mechanic shop's 500 on purpose: one a player can reach
        // before the shop and one they cannot, so the ladder poses a choice between a better
        // car and the business rather than putting both on the same rung. The three asking
        // prices as these numbers stand are 150, 378 and 983.
        private static readonly Listing[] Listings =
        {
            // Cheap because the body is worth little, not because it is worn: it is listed
            // at mint condition, so ConditionLabel reads "Showroom" and the seller's line
            // has to agree with that rather than describe a wreck. The condition is mint
            // because the price is PrototypeCarValue with no markup, which is what makes it
            // cost exactly the opening allowance by reference instead of by coincidence.
            new Listing("beater-coupe", "'88 Street Coupe",
                "Nothing fancy, nothing wrong with it. Clean title, keys in hand.",
                CarValuation.PrototypeCarValue, CarValuation.MintCondition, MinAskingPermille,
                BodyClass.Coupe),
            new Listing("hauler-sedan", "'96 Four-Door Hauler",
                "Daily driver with honest miles. Needs tyres before winter.",
                420, 820, 1100, BodyClass.Sedan),
            new Listing("weekend-coupe", "'02 Weekend Coupe",
                "Garage kept, second owner. Serious buyers only.",
                900, 950, 1150, BodyClass.Coupe)
        };

        /// <summary>How many cars the paper is carrying.</summary>
        public static int Count => Listings.Length;

        /// <summary>Whether a position names a listing.</summary>
        public static bool IsValid(int index) => index >= 0 && index < Listings.Length;

        /// <summary>
        /// The listing at a position. <c>default</c> for a position that is not one, which
        /// carries a null <see cref="Listing.Id"/> — following the market's habit of
        /// answering a bad index with nothing rather than throwing.
        /// </summary>
        public static Listing Get(int index) => IsValid(index) ? Listings[index] : default;

        /// <summary>
        /// Where a listing with this id currently sits, or -1. The only bridge from an id to
        /// a position: a caller that holds an id is holding the durable thing and is asking
        /// where to draw it today, which is the only question a position answers.
        /// </summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < Listings.Length; i++)
                if (Listings[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// A listing described for pricing. A listed car carries no fitted parts: parts are
        /// bought from the parts catalogue and fitted afterwards, so a car on the forecourt
        /// is a body and its condition. <see cref="CarValuation.Car"/> clamps the condition,
        /// so the valuation's floor applies to a listing exactly as it applies to the
        /// player's own car.
        /// </summary>
        public static CarValuation.Car CarFor(int index)
        {
            if (!IsValid(index)) return new CarValuation.Car(0, CarValuation.MintCondition, 0);
            Listing listing = Listings[index];
            return new CarValuation.Car(listing.BodyValue, listing.Condition, 0);
        }

        /// <summary>What a listed car is worth, by the one valuation every system shares.</summary>
        public static int Value(int index) => CarValuation.Value(CarFor(index));

        /// <summary>
        /// What the seller is asking. Derived, never declared: the car's worth with the
        /// seller's markup on top, rounded down, and never below the worth itself. A
        /// listing priced under the dealer's offer would let a player buy here and sell
        /// there at a profit, in a loop, which is why this is arithmetic rather than a
        /// column somebody could fill in wrongly.
        /// </summary>
        public static int AskingPrice(int index)
        {
            if (!IsValid(index)) return 0;
            int value = Value(index);
            if (value <= 0) return 0;
            int permille = Mathf.Max(MinAskingPermille, Listings[index].AskingPermille);
            long asking = (long)value * permille / CarValuation.Permille;
            if (asking < value) asking = value;
            return asking > int.MaxValue ? int.MaxValue : (int)asking;
        }

        /// <summary>
        /// What a dealer would pay for a listed car. Here so the gate can hold the no-profit
        /// property against the asking price in one place, and so the selling-back item
        /// finds the comparison already made.
        /// </summary>
        public static int SellBackPrice(int index) => CarValuation.SellBackPrice(Value(index));

        /// <summary>The cheapest car in the paper, or -1 when the paper is carrying none.</summary>
        public static int CheapestIndex
        {
            get
            {
                int best = -1;
                int bestPrice = int.MaxValue;
                for (int i = 0; i < Listings.Length; i++)
                {
                    int price = AskingPrice(i);
                    if (price >= bestPrice) continue;
                    best = i;
                    bestPrice = price;
                }
                return best;
            }
        }

        /// <summary>
        /// What getting into a car costs at all. The number that decides whether a new player
        /// is in the game or stuck looking at it, which is why the suite pins it to the
        /// opening allowance rather than letting the two drift.
        /// </summary>
        public static int CheapestAskingPrice
        {
            get
            {
                int index = CheapestIndex;
                return index < 0 ? 0 : AskingPrice(index);
            }
        }

        /// <summary>
        /// How many of these a balance could cover. Nothing calls it yet; the buying item
        /// and the cue that points a carless player at the paper both need exactly this
        /// question answered, and answering it here keeps the comparison out of a screen.
        /// </summary>
        public static int AffordableCount(int credits)
        {
            if (credits <= 0) return 0;
            int count = 0;
            for (int i = 0; i < Listings.Length; i++)
                if (AskingPrice(i) <= credits) count++;
            return count;
        }

        /// <summary>
        /// What shape of car a listing is. <see cref="BodyClass.Unknown"/> for a position
        /// that is not one, following the market's habit of answering a bad index with
        /// nothing rather than throwing — and Unknown takes nothing but a universal part, so
        /// a non-listing cannot claim to accept a specific one.
        /// </summary>
        public static BodyClass BodyClassOf(int index) =>
            IsValid(index) ? Listings[index].Body : BodyClass.Unknown;

        /// <summary>
        /// How a body reads to a player. Here rather than in a screen for the same reason
        /// <see cref="ConditionLabel"/> is: two screens now draw a car, and a car described
        /// two ways is a car a player cannot match to a part.
        /// </summary>
        public static string BodyLabel(BodyClass body)
        {
            switch (body)
            {
                case BodyClass.Coupe: return "Coupe";
                case BodyClass.Sedan: return "Sedan";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// How a car's condition reads to a player. The wording lives here, once, so the
        /// paper and whatever screen shows an owned car later cannot describe the same car
        /// two different ways. Empty for a position that is not a listing.
        /// </summary>
        public static string ConditionLabel(int index) =>
            IsValid(index) ? ConditionLabelFor(CarFor(index).Condition) : string.Empty;

        /// <summary>
        /// The same wording for a condition that belongs to no listing: a car the player owns,
        /// or the loaner, as the save holds it.
        ///
        /// <para>Split out rather than spelled a second time, which is exactly what the note
        /// above asks for - the paper and the shop counter describing one car two ways is a
        /// car a player cannot match to either. It takes a raw per mille, so a car damaged
        /// below <see cref="CarValuation.ConditionFloor"/> reads as the wreck it is even
        /// though the valuation has stopped pricing it any lower.</para>
        /// </summary>
        public static string ConditionLabelFor(int permille)
        {
            if (permille >= ShowroomCondition) return "Showroom";
            if (permille >= CleanCondition) return "Clean";
            if (permille >= UsedCondition) return "Used";
            if (permille >= RoughCondition) return "Rough";
            return "Project";
        }
    }
}
