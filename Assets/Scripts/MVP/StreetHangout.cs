using System;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// The after-dark meet: a yard a player drives out to, and the racers who park up in it.
    ///
    /// <para><b>What the queue item asks for, split in two.</b> "A place to drive to at night
    /// where NPC racers turn up" is a <i>place</i> and an <i>attendance</i>, and they are
    /// different kinds of thing. The place is a fixed spot on a course that already exists -
    /// the yard between the south connector and the warehouse in the test district - so
    /// driving out there is loading that course and arriving somewhere, not opening a screen
    /// that calls itself a location. The attendance is who is in the yard on a given night,
    /// which is the half the next two queue items hang off.</para>
    ///
    /// <para><b>Numbers are haggled over out here, and nothing is staked.</b> The wager item
    /// landed on top of this one, so a racer who is out tonight and known to the player will
    /// talk money: see <see cref="StreetWager"/> for the band, the tell and the two ways of
    /// naming the wrong number. What a handshake does not do is move credits, because settling
    /// a wager means racing and nobody on any course in this build can beat you. The yard says
    /// that where a player reads it rather than leaving it to be discovered, and both suites
    /// assert that a night out here moves nothing in either direction.</para>
    ///
    /// <para><b>Who turns up is a cadence, not a lottery.</b> Each racer comes out every N
    /// nights from a first night of their own, so a given date always draws the same crowd and
    /// different dates draw different ones. That is the shape the demand model was rebuilt
    /// into two weeks ago for exactly this reason: drawing a returning face uniformly from a
    /// growing roster meant nobody was ever seen twice, and the fix was to give each one its
    /// own return interval. A hangout whose crowd is a dice roll has the same defect - a
    /// player cannot learn that ORTIZ is a Friday regular if ORTIZ is a coin flip - and
    /// learning the regulars is the whole content of a hangout before wagers exist.</para>
    ///
    /// <para><b>One of them is always there.</b> The host keeps a cadence of one night, so the
    /// yard is never empty after dark. A hangout that is empty on nights a player cannot
    /// predict is a drive out to nothing, and the gate holds the floor at one car rather than
    /// leaving it to the arithmetic of five cadences.</para>
    ///
    /// <para><b>Racers carry stable ids and a met-record from birth.</b> Part ownership is
    /// keyed off the catalogue index, which seven runs have now flagged. A cast is content and
    /// content gets reordered, so what a save records is <c>Met.&lt;id&gt;</c>. That record is
    /// the identity the wager item needs: a private accept band belongs to somebody the player
    /// has met, and a tell is only readable to somebody who has seen them before.</para>
    ///
    /// <para><b>What is still not here.</b> No pink slip and no race. A racer's car now carries
    /// a worth, because the wager item is the item that reads it and the accept band is derived
    /// from it, which is the precedent the cars item set: an attribute arrives with the item
    /// that reads it rather than ahead of it. What nobody has yet is an opponent who drives, so
    /// nothing settles.</para>
    ///
    /// Writes go through <see cref="ISimulationStore"/>, so a suite can walk a year of nights
    /// without the player's save being in the blast radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class StreetHangout
    {
        /// <summary>Key prefix. Public so a test can put the player's save back.</summary>
        public const string Prefix = "DripKings.Hangout.";

        /// <summary>How many nights the player has been out to the yard.</summary>
        public const string NightsAttendedKey = Prefix + "NightsV1";

        /// <summary>The date of the last night they went. Stops one night counting twice.</summary>
        public const string LastVisitKey = Prefix + "LastVisitDay";

        /// <summary>
        /// Which lane of the day/night table this yard is. Named here rather than looked up by
        /// the screens, so the hours, the reason a shut yard gives and the button a player
        /// presses are all one row.
        /// </summary>
        public const DayNightCycle.Activity Lane = DayNightCycle.Activity.StreetHangout;

        /// <summary>What the yard is called on screen.</summary>
        public const string VenueName = "THE WAREHOUSE LOT";

        /// <summary>Where it is, in words, for a player who has not been.</summary>
        public const string VenueDirections =
            "The yard off the south connector, behind the warehouse. Lights off, engines on.";

        /// <summary>
        /// The course the yard sits on, as <see cref="TrackCatalog"/> spells it. The test
        /// district rather than the coast run, because the district is the scene that already
        /// builds a warehouse to park behind and the yard is placed against its south face.
        /// </summary>
        public const string SceneName = TrackCatalog.StreetTrackScene;

        /// <summary>
        /// The middle of the yard, in that scene's own coordinates. It fills the gap between
        /// the south connector road, whose asphalt ends at z = -35, and the warehouse, whose
        /// north face stands at z = -42.5, so the yard is off the four-gate course rather than
        /// on it: a player driving the circuit never crosses it by accident, and a player who
        /// drives south off the course arrives in it. Those two numbers come from
        /// <see cref="RaceDistrictStreets"/>, which builds both, and the gate holds the yard
        /// inside them rather than trusting this comment.
        /// </summary>
        public static readonly Vector3 LotCenter = new Vector3(12.5f, 0f, -38.5f);

        /// <summary>
        /// The yard's footprint, across and deep. As wide as the district between its two main
        /// roads, and exactly as deep as the gap it fills.
        /// </summary>
        public static readonly Vector2 LotSize = new Vector2(24f, 7f);

        /// <summary>Where the south connector's asphalt stops. The yard's open side.</summary>
        public const float RoadEdgeZ = -35f;

        /// <summary>Where the warehouse's north face stands. The yard's back wall.</summary>
        public const float WarehouseFaceZ = -42.5f;

        /// <summary>
        /// Parking spaces along the yard's warehouse side. One more than the cast, so a racer
        /// added to the table below does not have to find a space before it can turn up; the
        /// gate holds the count above <see cref="Count"/> rather than equal to it.
        /// </summary>
        public const int SlotCount = 6;

        /// <summary>One racer who parks up out here.</summary>
        public sealed class Racer
        {
            internal Racer(string id, string name, string ride, string line, int showsEveryNights,
                int firstNight, int rideSharePerMille, int nerve)
            {
                Id = id;
                Name = name;
                Ride = ride;
                Line = line;
                ShowsEveryNights = showsEveryNights;
                FirstNight = firstNight;
                RideSharePerMille = rideSharePerMille;
                Nerve = nerve;
            }

            /// <summary>
            /// What this racer is called in a save, forever. Never the index: the cast is
            /// content, content gets reordered, and a met-record keyed off a position would
            /// hand a player a stranger they had supposedly already met.
            /// </summary>
            public string Id { get; }

            /// <summary>The handle they go by.</summary>
            public string Name { get; }

            /// <summary>What they drive, in words. Nothing a valuation can price - see the class note.</summary>
            public string Ride { get; }

            /// <summary>How they carry themselves. A seed for the wager item's tell, not the tell.</summary>
            public string Line { get; }

            /// <summary>
            /// How often they come out, in nights. One means every night. Never nought: a
            /// cadence of nought is a racer who exists and never arrives, which the gate
            /// refuses rather than dividing by.
            /// </summary>
            public int ShowsEveryNights { get; }

            /// <summary>The first night they are out, so two cadences do not sit on top of each other.</summary>
            public int FirstNight { get; }

            /// <summary>
            /// What the car they turned up in is worth, as a share of the dearest car in the
            /// paper, per mille. A share rather than a figure so the yard is priced against the
            /// economy a player is actually in: re-price the paper and the cars out here move
            /// with it. <see cref="StreetWager.RideValue"/> turns it into credits.
            ///
            /// <para>Stated by every row rather than defaulted by the constructor, for the
            /// reason the parts catalogue states its fitment: a racer added later cannot say
            /// nothing about his car and be read as driving whatever the zero value happens to
            /// mean. It is also the number the pink-slip item needs, since car against car is
            /// meaningless until both cars are priced.</para>
            /// </summary>
            public int RideSharePerMille { get; }

            /// <summary>
            /// How much he rates himself, per mille: nought is a man who will take less than
            /// his car deserves and a thousand is one who reckons he cannot be beaten. The half
            /// of the wager tell the car cannot give - a cheap car under a brash man asks more
            /// than it is worth - which is what makes reading the yard a read rather than a
            /// lookup. <see cref="StreetWager.AskPerMilleOf"/> turns it into an asking share.
            /// </summary>
            public int Nerve { get; }
        }

        // The cast. The host first, on a cadence of one, because the floor the gate holds -
        // the yard is never empty after dark - is this row and not an accident of the four
        // under it. The other cadences are co-prime enough to give thin nights and busy ones
        // without a pattern a player reads off in a week. Ids are spelled once, here, and
        // never derived from the name.
        //
        // The lines said who was worth watching, who talks and who is new, and the wager item
        // turned them into the two numbers beside them: the share of the paper's dearest car
        // the man turned up in, and how much he rates himself. The pair is the accept band, and
        // the pair is also the tell, which is the point - the ride says what the car is worth
        // and the nerve says what he thinks it is worth, and the two disagree on purpose for
        // COLTON and ORTIZ. A cheap lifted four-door under a man who will not stop talking
        // about a bridge run asks more than the car deserves; a sedan that looks stock to the
        // eye is worth the top of the paper and its owner knows it. Reading the car alone gets
        // a player refused by both of them.
        private static readonly Racer[] cast =
        {
            new Racer("lot-host", "BIG MIKE", "Primered box Chevy on steel wheels",
                "Runs the yard. Has watched this town have every bad idea twice.", 1, 1,
                400, 350),
            new Racer("night-regular", "DEE", "Black coupe, tinted, nothing badged",
                "Out most nights. Watches the first run and takes the second.", 2, 1,
                600, 600),
            new Racer("bridge-runner", "COLTON", "Lifted four-door on the wrong tyres",
                "Still talking about the bridge run he won. Nobody saw it.", 3, 2,
                300, 1000),
            new Racer("west-end-kid", "RAE", "Borrowed hatch, mother's plates",
                "New out here. Asks what everything costs, and listens to the answer.", 4, 3,
                200, 250),
            new Racer("quiet-one", "ORTIZ", "Clean sedan, stock to the eye",
                "Says nothing, leaves early, and nobody here has beaten him.", 5, 5,
                950, 800)
        };

        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>How many racers the yard knows at all.</summary>
        public static int Count => cast.Length;

        /// <summary>The racer at that position, or null when out of range.</summary>
        public static Racer At(int index) => IsValid(index) ? cast[index] : null;

        /// <summary>Position of the racer with that id, or -1. The only bridge back to an index.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < cast.Length; i++)
                if (cast[i].Id == id) return i;
            return -1;
        }

        /// <summary>Whether the yard is reachable at all right now: the build and the clock.</summary>
        public static bool OpenNow => DayNightCycle.OpenNow(Lane);

        /// <summary>
        /// Why the yard is shut, or null when it is open. Worded by
        /// <see cref="DayNightCycle.WhyShut"/> rather than again here, so the clock is
        /// explained in one place.
        /// </summary>
        public static string WhyShut() => DayNightCycle.WhyShut(Lane);

        /// <summary>
        /// Whether this build can load the yard's course. Kept apart from the rules above so
        /// the rules can be tested without a build's scene list, exactly as
        /// <see cref="TrackCatalog.IsAvailable"/> is kept apart from the selection it guards.
        /// </summary>
        public static bool TrackLoadable => TrackIndex >= 0 && TrackCatalog.IsAvailable(TrackIndex);

        /// <summary>Which track in <see cref="TrackCatalog"/> the yard sits on, or -1.</summary>
        public static int TrackIndex => TrackCatalog.IndexOfScene(SceneName);

        // ------------------------------------------------------------------- who is out there

        /// <summary>
        /// Whether this racer is in the yard on that date. A pure read of the cadence, so the
        /// same night always draws the same crowd and a suite can walk a year of them without
        /// a save.
        ///
        /// <para>A date before their first night is a no rather than a modulus that happens to
        /// land, which is what keeps RAE out of the yard on the first two nights of a new save
        /// instead of having her turn up before she exists.</para>
        /// </summary>
        public static bool IsPresentOn(int index, int day)
        {
            Racer racer = At(index);
            if (racer == null || racer.ShowsEveryNights < 1) return false;
            if (day < racer.FirstNight) return false;
            return (day - racer.FirstNight) % racer.ShowsEveryNights == 0;
        }

        /// <summary>Whether this racer is out there tonight.</summary>
        public static bool IsHereTonight(int index) => IsPresentOn(index, SimulationClock.Day);

        /// <summary>How many cars are in the yard on that date.</summary>
        public static int PresentCountOn(int day)
        {
            int here = 0;
            for (int i = 0; i < cast.Length; i++)
                if (IsPresentOn(i, day)) here++;
            return here;
        }

        /// <summary>How many cars are in the yard tonight.</summary>
        public static int PresentCount => PresentCountOn(SimulationClock.Day);

        /// <summary>
        /// Tonight's crowd, in cast order, for a screen or a scene that has to place them. A
        /// fresh array each call rather than a shared one, because the scene side parks cars
        /// off it and a shared buffer handed to two callers is a bug waiting for a second
        /// caller.
        /// </summary>
        public static int[] PresentOn(int day)
        {
            var here = new int[PresentCountOn(day)];
            int next = 0;
            for (int i = 0; i < cast.Length && next < here.Length; i++)
                if (IsPresentOn(i, day)) here[next++] = i;
            return here;
        }

        // ------------------------------------------------------------------- what the save holds

        /// <summary>
        /// How many nights the player has been out to the yard. Floors at nought, so a corrupt
        /// or hand-edited key reads as "none that we know of" rather than as a negative - the
        /// same call the day-work and circuit counters both make.
        /// </summary>
        public static int NightsAttended => Math.Max(0, Store.GetInt(NightsAttendedKey, 0));

        /// <summary>The date of the last night out there, or nought for never.</summary>
        public static int LastVisitDay => Math.Max(0, Store.GetInt(LastVisitKey, 0));

        /// <summary>Whether the player has already been out tonight.</summary>
        public static bool VisitedTonight => LastVisitDay == SimulationClock.Day;

        /// <summary>
        /// The night this racer was first met, or nought for never. This is the record the
        /// wager item needs: an accept band belongs to somebody a player has stood in a yard
        /// with, and a tell is only readable to somebody who has seen them before.
        /// </summary>
        public static int MetOnNight(int index) =>
            IsValid(index) ? Math.Max(0, Store.GetInt(MetKey(cast[index].Id), 0)) : 0;

        /// <summary>Whether the player has met this racer.</summary>
        public static bool HasMet(int index) => MetOnNight(index) > 0;

        /// <summary>How many of the cast the player has met.</summary>
        public static int MetCount
        {
            get
            {
                int met = 0;
                for (int i = 0; i < cast.Length; i++)
                    if (HasMet(i)) met++;
                return met;
            }
        }

        /// <summary>
        /// Records a night out in the yard: the night itself, and a first meeting with
        /// everybody parked up in it. Returns true only when a night was newly recorded.
        ///
        /// <para>Refused outright when the yard is shut, so a player cannot be recorded as
        /// having met a crowd that is not there. A second drive out on the same night meets
        /// nobody new, because attendance is fixed per date, and counts no second night - the
        /// date is the token, exactly as it is for a day-work round and a circuit entry.</para>
        /// </summary>
        public static bool Visit()
        {
            if (!OpenNow) return false;

            int day = SimulationClock.Day;
            bool firstTonight = LastVisitDay != day;
            if (firstTonight && NightsAttended < int.MaxValue)
                Store.SetInt(NightsAttendedKey, NightsAttended + 1);
            if (firstTonight)
                Store.SetInt(LastVisitKey, day);

            for (int i = 0; i < cast.Length; i++)
                if (IsPresentOn(i, day) && !HasMet(i))
                    Store.SetInt(MetKey(cast[i].Id), day);

            Store.Save();
            return firstTonight;
        }

        // ------------------------------------------------------------------- what the screens say

        /// <summary>
        /// The badge on a row, in two or three words. Beside the rules rather than in the
        /// screen, because a screen writing its own badge would be a second opinion about who
        /// is in the yard.
        /// </summary>
        public static string StatusLabel(int index)
        {
            if (!IsValid(index)) return "";
            if (!OpenNow)
                return DayNightCycle.KeepsHours(Lane, DayPhase.Night) &&
                       SimulationClock.Phase == DayPhase.Daytime
                    ? "AFTER DARK"
                    : "NOT OUT";
            if (!IsHereTonight(index)) return HasMet(index) ? "NOT TONIGHT" : "NOT SEEN YET";
            return HasMet(index) ? "HERE TONIGHT" : "NEW FACE";
        }

        /// <summary>
        /// What the yard says about itself: where it is, what it is for, and - the half that
        /// matters - that nothing is run for money out here yet. A place with nothing to press
        /// and no reason given is the dead control this project has met six times.
        /// </summary>
        public static string VenueNotice =>
            VenueDirections + " Numbers get talked about and no money moves yet: a handshake " +
            "needs a race to settle it, and nobody on these courses can beat you. Nights out " +
            "there: " + NightsAttended + ", faces known: " + MetCount + " of " + Count + ".";

        /// <summary>
        /// The one line about tonight. Honest in daylight rather than silent: an empty yard at
        /// two in the afternoon is the yard working, not the yard broken.
        /// </summary>
        public static string CrowdLine()
        {
            if (!OpenNow)
            {
                string shut = WhyShut();
                return "THE YARD IS EMPTY" + (shut == null ? "" : "  ·  " + shut.ToUpperInvariant());
            }

            int here = PresentCount;
            return here == 1
                ? "ONE CAR IN THE YARD TONIGHT"
                : here + " CARS IN THE YARD TONIGHT";
        }

        /// <summary>What the page says back once a player has driven out.</summary>
        public static string ArrivedNotice()
        {
            int here = PresentCount;
            return "Out at " + VenueName + " on night " + SimulationClock.Day + ". " +
                   (here == 1 ? "One car" : here + " cars") + " parked up, " + MetCount +
                   " of " + Count + " faces known. Talk numbers with whoever is out.";
        }

        // ------------------------------------------------------------------- where the cars sit

        /// <summary>
        /// Where the car in that space stands, in the course's own coordinates. Pure
        /// arithmetic, kept here rather than in the scene component, so the gate can check the
        /// spaces are distinct, roomy and inside the yard without a scene being loaded - the
        /// same split the build prune made between choosing folders and deleting them.
        /// </summary>
        public static Vector3 SlotPosition(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return Vector3.zero;
            float span = SlotSpacing * (SlotCount - 1);
            float x = LotCenter.x - span * 0.5f + SlotSpacing * slot;
            return new Vector3(x, 0f, LotCenter.z - LotSize.y * 0.5f + 2f);
        }

        /// <summary>
        /// Which way a parked car points: noses out at the road, the way a car is backed into
        /// a space by somebody who may want to leave in a hurry.
        /// </summary>
        public const float SlotFacingDegrees = 0f;

        /// <summary>Gap between spaces, across. Wider than a car, so nothing overlaps.</summary>
        public const float SlotSpacing = 3.8f;

        /// <summary>Whether a point is inside the yard's footprint.</summary>
        public static bool InsideLot(Vector3 point) =>
            Mathf.Abs(point.x - LotCenter.x) <= LotSize.x * 0.5f &&
            Mathf.Abs(point.z - LotCenter.z) <= LotSize.y * 0.5f;

        // ------------------------------------------------------------------- housekeeping

        /// <summary>Forgets what this save has seen out here. For a test wanting a clean yard.</summary>
        public static void ClearRecord()
        {
            for (int i = 0; i < cast.Length; i++)
                Store.DeleteKey(MetKey(cast[i].Id));
            Store.DeleteKey(NightsAttendedKey);
            Store.DeleteKey(LastVisitKey);
            Store.Save();
        }

        /// <summary>
        /// Every key the yard writes, for a suite that has to put a real save back. The clock
        /// learned this lesson three runs ago: four suites named its one key as a literal and
        /// would each have left the second one behind when it gained a phase.
        /// </summary>
        public static string[] Keys()
        {
            var keys = new string[cast.Length + 2];
            for (int i = 0; i < cast.Length; i++) keys[i] = MetKey(cast[i].Id);
            keys[cast.Length] = NightsAttendedKey;
            keys[cast.Length + 1] = LastVisitKey;
            return keys;
        }

        private static bool IsValid(int index) => index >= 0 && index < cast.Length;

        private static string MetKey(string id) => Prefix + "Met." + id;
    }
}
