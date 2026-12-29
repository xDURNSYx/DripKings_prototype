using System;

namespace DripKings.MVP
{
    /// <summary>
    /// The one-line nudges shown to a player who has nothing obvious to do next.
    ///
    /// The beta one spec asks for nudges rather than a tutorial: on first launch, a line
    /// that points the way without doing the work, and the same pattern wherever a player
    /// can get stranded - a line saying where to look, never which one to pick. So this is
    /// a table of rules rather than a string typed into a screen. Adding a cue for a newly
    /// discovered stall is a row here, and a screen asks what, if anything, it should be
    /// saying; the alternative, a hint written straight into whichever page noticed the
    /// problem, is how the garage ended up telling a stalled player to press a button that
    /// only exists in a development build.
    ///
    /// Every cue is a pure read of the save. Nothing is written, nothing is marked as seen
    /// and no cue is ever spent: a cue is on screen exactly while the state that earns it
    /// holds, and it comes back if the player strands themselves again. A seen-once flag
    /// would turn these into tutorial steps, which is the one thing the spec rules out.
    ///
    /// Reads go through <see cref="ClassifiedsMarket"/> rather than
    /// <see cref="LocalGarage"/>, so the cues follow <see cref="ISimulationStore"/>: the
    /// game reads the player's own save, and a test can ask what a given save would be
    /// told without touching the player's. Outside an isolation both classes read the same
    /// balance key, so the garage screen and the hub cannot disagree about who is broke.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PlayerCues
    {
        /// <summary>
        /// Where a cue can appear. A screen asks for its own rather than being handed one,
        /// so a cue that only makes sense on one page cannot leak onto another.
        /// </summary>
        public enum Place
        {
            /// <summary>The lane-choosing hub, which is where a lost player lands.</summary>
            Hub,

            /// <summary>The garage, whose only purchase is paint.</summary>
            Garage,

            /// <summary>The tablet's app launcher: the paper, and every shop in the game.</summary>
            Tablet
        }

        /// <summary>One nudge: when it applies, what it says, and where it is allowed to say it.</summary>
        public sealed class Cue
        {
            private readonly Func<bool> applies;
            private readonly Place[] places;

            internal Cue(string id, string text, Func<bool> applies, params Place[] places)
            {
                Id = id;
                Text = text;
                this.applies = applies;
                this.places = places;
            }

            /// <summary>Stable name for this cue. Not shown to the player; a test names it.</summary>
            public string Id { get; }

            /// <summary>The line itself. One sentence of where to look, never of what to pick.</summary>
            public string Text { get; }

            /// <summary>Whether the save in force earns this cue right now.</summary>
            public bool Applies => applies != null && applies();

            /// <summary>Whether this cue is allowed on that screen.</summary>
            public bool ShowsOn(Place place)
            {
                if (places == null) return false;
                for (int i = 0; i < places.Length; i++)
                    if (places[i] == place) return true;
                return false;
            }
        }

        /// <summary>
        /// The cues, most blocking first, because <see cref="For"/> shows one line and a
        /// player who cannot afford anything is not helped by being told where fitting is
        /// done. Order is the whole of the priority rule; there is no severity field to keep
        /// in step with it.
        /// </summary>
        private static readonly Cue[] cues =
        {
            // Ahead of "broke" because a player with a car has a way out that a player
            // without one does not, and an escape hatch nobody can find is not an escape
            // hatch. The two rules overlap on purpose: order is the priority rule, so a broke
            // owner is told about the hatch and a broke non-owner about the race.
            // The route named here changed with the third piece of the CLASSIFIEDS item, and
            // the line had to change with it: D-BAY no longer has a launcher tile, so "D-BAY
            // in the TABLET" sent a stalled player to a home screen that does not carry it.
            // That is the DEV REFILL failure exactly - a nudge naming a control that is not
            // there - so these lines name the walk a player can actually take.
            new Cue("sell-a-car",
                "Low on credits. CLASSIFIEDS, FOR SALE, AUTO: D-BAY buys a car back.",
                () => ClassifiedsMarket.Credits < CheapestListing && CarOwnership.OwnsAnyCar,
                Place.Hub, Place.Garage, Place.Tablet),

            // Ahead of "broke" for the same reason the car hatch is: a wrong part is money the
            // player can get back today, and a broke player holding one is better told that
            // than told to go and race. Ahead of "unfitted-part" because a part that cannot be
            // fitted must never be answered with the line that says where fitting is done -
            // that is the dead-end pattern this table was built to stop.
            new Cue("wrong-part",
                "A part will not fit. CLASSIFIEDS, FOR SALE, AUTO PARTS: D-BAY buys it back.",
                () => PartFitting.HasWrongPart,
                Place.Hub, Place.Tablet),

            // Day work is the answer to this one now, and the line names the hours as well as
            // the route. A cue that said only "DK JOBS pays" would be a dead end at night -
            // the board keeps daylight hours - and sending a stalled player to a shut counter
            // is the exact failure this table exists to prevent, met from a new direction.
            new Cue("broke",
                "Short of credits. CLASSIFIEDS, HELP WANTED: DK JOBS pays a day, in daylight.",
                () => ClassifiedsMarket.Credits < CheapestListing,
                Place.Hub, Place.Garage, Place.Tablet),

            new Cue("unfitted-part",
                "A part you own is not fitted. DEP BOYS in the TABLET fits parts.",
                () => HasUnfittedPart,
                Place.Hub, Place.Tablet),

            // Below "broke" on purpose, and that ordering is the rule doing its job rather
            // than a preference: a player who cannot cover the bill is better told where the
            // day's work is than told where the bill is. A banged-up car is not a stall - it
            // still drives, still races and still sells - so this is the quietest cue in the
            // table, and it names the page rather than the price because what it costs
            // depends on the car.
            new Cue("banged-up",
                "Your car is banged up. BODYWORK in DEP BOYS quotes for putting it right.",
                () => CarRepair.DrivenCarLooksRough,
                Place.Hub, Place.Garage, Place.Tablet),

            new Cue("first-steps",
                "New here? The TABLET is the paper: CLASSIFIEDS has cars, parts, shops, work.",
                () => OwnsNothing &&
                      ClassifiedsMarket.Credits <= LocalGarage.StartingAllowance,
                Place.Hub, Place.Tablet)
        };

        /// <summary>How many cues exist. For a test that walks the table.</summary>
        public static int Count => cues.Length;

        /// <summary>The cue at that position, or null when out of range.</summary>
        public static Cue At(int index) =>
            index >= 0 && index < cues.Length ? cues[index] : null;

        /// <summary>
        /// What this screen should be saying, or null when the player has something to get
        /// on with. Null rather than an empty line so a screen draws no rect at all instead
        /// of reserving space for a cue that is not there.
        /// </summary>
        public static Cue For(Place place)
        {
            for (int i = 0; i < cues.Length; i++)
                if (cues[i].ShowsOn(place) && cues[i].Applies) return cues[i];
            return null;
        }

        /// <summary>The line for that screen, or null. Convenience over <see cref="For"/>.</summary>
        public static string TextFor(Place place)
        {
            Cue cue = For(place);
            return cue?.Text;
        }

        /// <summary>
        /// The cheapest thing any shop will sell at the moment: a paint job, or the
        /// cheapest catalogue part at whatever price this player pays for it. Owning the
        /// mechanic shop discounts parts, so this figure moves with the save rather than
        /// being a constant, which is the point of computing it instead of spelling it.
        /// </summary>
        public static int CheapestListing
        {
            get
            {
                int cheapest = ClassifiedsMarket.CustomPaintPrice;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int price = ClassifiedsMarket.PartPrice(i);
                    if (price > 0 && price < cheapest) cheapest = price;
                }
                return cheapest;
            }
        }

        /// <summary>
        /// Whether the player has bought a part that <i>can</i> be fitted and never paid to
        /// have it fitted. A quiet stall: the part is in the save, nothing on the car changed,
        /// and the labour charge is a second step nothing announces.
        ///
        /// <para>A part that will not go on the car being driven is excluded, and that is the
        /// whole of why this read changed when fitment started meaning something. Counting it
        /// would answer a player who bought the wrong thing with the line that says where
        /// fitting is done, sending them to DEP BOYS to be refused — the same dead end the
        /// garage's old hint was, reached from the other side. A wrong part has its own cue,
        /// and that cue points at the counter that buys it back.</para>
        /// </summary>
        public static bool HasUnfittedPart
        {
            get
            {
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                    if (ClassifiedsMarket.OwnsPart(i) && !ClassifiedsMarket.InstalledPart(i) &&
                        PartFitting.FitsDrivenCar(i))
                        return true;
                return false;
            }
        }

        /// <summary>
        /// Whether this save has bought nothing at all. Paired with a balance no higher than
        /// the opening allowance, that is a player who has not worked out where anything is
        /// yet - which is what the first-launch cue is for. Deliberately not a flag written
        /// on first launch: a player who finds the race button has stopped being new whether
        /// or not a key says so, and one who comes back to a save they left alone has not.
        /// </summary>
        public static bool OwnsNothing
        {
            get
            {
                if (ClassifiedsMarket.OwnsShop) return false;
                // A lease counts too, and it is the one entry here that is not a purchase. A
                // player renting a business has bought nothing and is plainly not new, and a
                // player who has let one out owns it anyway; reading only the three deeds
                // would have sent the first-launch line to somebody running a forecourt.
                for (int i = 0; i < PropertyListings.Count; i++)
                    if (PropertyLeases.IsLeased(PropertyListings.IdOf(i))) return false;
                // A bought car counts, or the first-launch line would still be telling a
                // player who has just spent their allowance on a car where to find the shops.
                // The starter car does not count: everybody has that, so counting it would
                // mean nobody was ever new.
                if (CarOwnership.OwnsAnyCar) return false;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                    if (ClassifiedsMarket.OwnsPart(i)) return false;
                return true;
            }
        }
    }
}
