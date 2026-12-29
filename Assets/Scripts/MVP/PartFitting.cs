namespace DripKings.MVP
{
    /// <summary>
    /// Whether a part goes on a car, and what order the paper lists parts in for the car the
    /// player is actually driving.
    ///
    /// <para><b>Weighted, never filtered.</b> The queue item is explicit: listings lean toward
    /// what fits rather than being cut down to it, so the mistake stays possible and stays
    /// recoverable. A filtered list cannot be got wrong, which also means it cannot be learned
    /// from and cannot be the thing a resale market exists for.
    /// <see cref="OrderFor"/> therefore returns every listing, in a different order; nothing
    /// here hides a row and nothing here refuses a purchase.</para>
    ///
    /// <para><b>The join lives above both catalogues.</b> Parts are
    /// <see cref="ClassifiedsMarket"/>'s and cars are <see cref="CarCatalog"/>'s and
    /// <see cref="CarOwnership"/>'s; the question "does this part fit that car" belongs to
    /// neither, so it is here, where both can be read without either having to know about the
    /// other's catalogue.</para>
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PartFitting
    {
        /// <summary>
        /// What a row says about a part that will not go on the car the player is in. Short
        /// because it shares a 160-pixel slot with the fitment label it replaces, and blunt
        /// because the point of showing a misfit at all is that the player sees it before
        /// paying rather than after.
        /// </summary>
        public const string MisfitLabel = "Not for yours";

        /// <summary>
        /// The one mapping between what a part declares and what a car is.
        ///
        /// <para>Two things are refused rather than waved through, and both are the same
        /// mistake in different directions. <see cref="ClassifiedsMarket.PartFitment.Unknown"/>
        /// fits nothing: that is the value a part lands on when an index is not a listing, and
        /// a non-listing that fitted every car would be the exact bug the fitment item put
        /// Unknown at nought to prevent. <see cref="CarCatalog.BodyClass.Unknown"/> takes
        /// nothing but a universal part: a car whose body nobody has stated is a car nothing
        /// specific is known to fit, and guessing in its favour would let a wrong part look
        /// right.</para>
        ///
        /// <para>An unmapped fitment fits nothing, which is the safe direction for a member
        /// added later and forgotten here — a part that cannot be fitted is a visible bug,
        /// where a part that silently fits everything is a hidden one. The fitment suite
        /// fails if any member above Unknown fits no body at all, so forgetting is loud.</para>
        /// </summary>
        public static bool Fits(ClassifiedsMarket.PartFitment fitment, CarCatalog.BodyClass body)
        {
            if (fitment == ClassifiedsMarket.PartFitment.Anything) return true;
            if (fitment == ClassifiedsMarket.PartFitment.Unknown) return false;
            if (body == CarCatalog.BodyClass.Unknown) return false;

            switch (fitment)
            {
                case ClassifiedsMarket.PartFitment.Coupe:
                    return body == CarCatalog.BodyClass.Coupe;
                case ClassifiedsMarket.PartFitment.Sedan:
                    return body == CarCatalog.BodyClass.Sedan;
                default:
                    return false;
            }
        }

        /// <summary>Whether that listing goes on that car. An index which is not a listing fits nothing.</summary>
        public static bool FitsCar(int partIndex, string carId) =>
            Fits(ClassifiedsMarket.FitmentOf(partIndex), CarOwnership.BodyClassOf(carId));

        /// <summary>
        /// Whether that listing goes on the vehicle the player is in. The question every screen
        /// and <see cref="ClassifiedsMarket.PayToInstall"/> actually asks, since a part is
        /// bolted to the vehicle being driven and to no other.
        ///
        /// <para>Reads <see cref="CarOwnership.DrivenVehicleId"/> rather than
        /// <see cref="CarOwnership.ActiveCarId"/>: a part has to fit the car in front of the
        /// player, which may be a hire, and nothing fits a player on foot — whose
        /// <see cref="CarCatalog.BodyClass"/> is Unknown, so <see cref="Fits"/> refuses
        /// everything but a universal part without a line being written for that case.</para>
        /// </summary>
        public static bool FitsDrivenCar(int partIndex) =>
            FitsCar(partIndex, CarOwnership.DrivenVehicleId);

        /// <summary>
        /// Every listing, in the order the paper should draw them for that car: the ones that
        /// fit first, each group in catalogue order.
        ///
        /// <para>A permutation of every index and never a subset — that is the whole of
        /// "weighted toward what fits, not filtered to it", and the fitment suite holds it as
        /// a property rather than checking one example. Catalogue order inside each group
        /// keeps the list stable: two players driving the same body see the same paper, and a
        /// player who swaps cars sees rows move rather than appear and vanish.</para>
        ///
        /// <para>This is a drawing order and nothing else. The positions it returns are
        /// positions to draw a row at; the catalogue array itself is never reordered, because
        /// part ownership is still keyed off the catalogue index and reordering that array
        /// would rewrite what every existing save owns.</para>
        /// </summary>
        public static int[] OrderFor(string carId)
        {
            int count = ClassifiedsMarket.PartCount;
            var order = new int[count];
            int next = 0;
            for (int i = 0; i < count; i++)
                if (FitsCar(i, carId)) order[next++] = i;
            for (int i = 0; i < count; i++)
                if (!FitsCar(i, carId)) order[next++] = i;
            return order;
        }

        /// <summary>The listing order for the vehicle the player is in, hire or own car alike.</summary>
        public static int[] OrderForDrivenCar() => OrderFor(CarOwnership.DrivenVehicleId);

        /// <summary>
        /// What a listing's row should say about fitment: the misfit warning when it will not
        /// go on this car, and the catalogue's own wording when it will. The relative half of
        /// the wording is here and the absolute half stays in
        /// <see cref="ClassifiedsMarket.FitmentLabel"/>, so neither is spelled twice.
        /// </summary>
        public static string LabelFor(int partIndex, string carId) =>
            FitsCar(partIndex, carId)
                ? ClassifiedsMarket.FitmentLabel(partIndex)
                : MisfitLabel;

        /// <summary>The row wording for the vehicle the player is in.</summary>
        public static string LabelForDrivenCar(int partIndex) =>
            LabelFor(partIndex, CarOwnership.DrivenVehicleId);

        /// <summary>
        /// How many parts the player owns that will not go on the car they are driving. The
        /// count a cue leans on, and the figure that says whether the mistake this item exists
        /// to allow has actually been made.
        /// </summary>
        public static int WrongPartCount
        {
            get
            {
                int wrong = 0;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                    if (ClassifiedsMarket.OwnsPart(i) && !FitsDrivenCar(i)) wrong++;
                return wrong;
            }
        }

        /// <summary>
        /// The first owned part that will not go on the car being driven, or -1. A screen
        /// naming one part rather than a count needs exactly this, and a cue needs to know
        /// whether there is one at all.
        /// </summary>
        public static int FirstWrongPart
        {
            get
            {
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                    if (ClassifiedsMarket.OwnsPart(i) && !FitsDrivenCar(i)) return i;
                return -1;
            }
        }

        /// <summary>
        /// Whether a part the player owns is stranded on the wrong car. Note what this does
        /// <i>not</i> mean: a part can stop fitting because the player changed cars rather
        /// than because they bought the wrong thing, and it starts fitting again if they
        /// change back. Nothing is written down either way, which is why a wrong part is a
        /// recoverable mistake rather than a recorded one.
        /// </summary>
        public static bool HasWrongPart => FirstWrongPart >= 0;
    }
}
