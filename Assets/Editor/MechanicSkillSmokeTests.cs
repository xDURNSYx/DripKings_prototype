#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the skill system: what the player learns to fit, and the miles that teach them.
    ///
    /// <para><b>The item's two sentences are held as two separate properties, because they
    /// fail in different directions.</b> "Simple installs unlock as miles accumulate" is a
    /// threshold, and the way it breaks is by being reached too early or never - so it is
    /// swept at the boundary, one mile short and exactly on it, for every simple listing in
    /// the catalogue. "Heavier jobs stay with the shops until the player owns one" is an
    /// absence, and the way it breaks is quietly: a heavy job that became free at some mile
    /// count would look like a generous unlock rather than like a broken rule. So it is swept
    /// against an odometer run far past anything a save could reach.</para>
    ///
    /// <para><b>The ladder has to exist for the item to mean anything.</b> The dividing line
    /// between a driveway job and a shop job is derived from the catalogue's own labour
    /// figures, which means a book whose labour charges all agreed would make every job
    /// simple and the second sentence a statement about nothing. That is asserted here the
    /// way the fitment suite asserts that the catalogue carries both a universal listing and
    /// a single-body one: a later run re-pricing labour is told what it broke rather than
    /// left with a green gate over a dead rule.</para>
    ///
    /// <para><b>The ladder is reached by driving rather than by arithmetic.</b> The last
    /// section works the board and runs the card day after day, spending the balance down
    /// each night, until every simple job is free, and holds the day count inside a bound. A
    /// threshold compared with a figure would pass on a build where nothing in the game
    /// actually added miles, which - given that nothing in this project counted a mile before
    /// this item - is the failure most worth ruling out.</para>
    ///
    /// Everything runs inside <see cref="SimulationStore.Isolate()"/>, and the player's own
    /// balance and odometer are checked at the end to be exactly where they were.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class MechanicSkillSmokeTests
    {
        /// <summary>
        /// How many days the learning loop is allowed before it is called unreachable. Long
        /// past any patience a player would bring to it, which is the point: the bound rules
        /// out a ladder nothing can climb, not one that is slow.
        /// </summary>
        private const int LearningDayBound = 200;

        /// <summary>
        /// An odometer no save will ever see, for the heavy-job sweep. A heavy job that is
        /// still charged at this figure is charged at every figure.
        /// </summary>
        private const int AbsurdMiles = 5000000;

        [MenuItem("Drip Kings/MVP/Run Mechanic Skill Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);
            bool hadMiles = PlayerPrefs.HasKey(MechanicSkill.MilesKey);
            int savedMiles = PlayerPrefs.GetInt(MechanicSkill.MilesKey, -1);

            int assertions = 0;
            try
            {
                TheLadder(ref assertions);
                TheOdometer(ref assertions);
                SimpleJobsUnlock(ref assertions);
                SimpleJobsAreFittedForNothing(ref assertions);
                HeavyJobsStayWithTheShop(ref assertions);
                HeavyJobsAreFittedByTheShop(ref assertions);
                TheBoardTeaches(ref assertions);
                TheCardTeaches(ref assertions);
                TheLadderIsClimbable(ref assertions);
                TheCeilingMoves(ref assertions);
                Screens(ref assertions);

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits &&
                       PlayerPrefs.HasKey(MechanicSkill.MilesKey) == hadMiles &&
                       PlayerPrefs.GetInt(MechanicSkill.MilesKey, -1) == savedMiles,
                    "the player's own balance and odometer are exactly where they were: every " +
                    "mile in this suite was driven inside an isolated store", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_SKILL_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_SKILL_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        // ------------------------------------------------------------------- the catalogue

        /// <summary>
        /// The two tiers, before any save state is involved. What the line is, that it falls
        /// where the catalogue's own labour figures put it, and that both sides of it are
        /// occupied - which is the assertion the item's second sentence rests on.
        /// </summary>
        private static void TheLadder(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                int lightest = int.MaxValue;
                int heaviest = 0;
                int simple = 0;
                int heavy = 0;

                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    int labour = ClassifiedsMarket.RetailLaborPrice(i);
                    Assert(labour > 0, "listing " + i + " carries a labour charge, or there " +
                        "is no job in it to learn", ref count);
                    Assert(labour == ClassifiedsMarket.GetPart(i).Labor,
                        "listing " + i + " reports one labour charge through both reads",
                        ref count);
                    if (labour < lightest) lightest = labour;
                    if (labour > heaviest) heaviest = labour;

                    Assert(MechanicSkill.IsSimple(i) != MechanicSkill.IsHeavy(i),
                        "listing " + i + " is exactly one of simple and heavy; a job that is " +
                        "both or neither has no answer to who fits it", ref count);
                    if (MechanicSkill.IsSimple(i)) simple++; else heavy++;

                    int needed = MechanicSkill.MilesToUnlock(i);
                    Assert(MechanicSkill.IsSimple(i) ? needed > 0 : needed < 0,
                        "listing " + i + " either states the miles that teach it or says " +
                        "driving never will, and nothing in between", ref count);
                }

                Assert(simple > 0 && heavy > 0,
                    "the catalogue carries both a driveway job and a shop job - " + simple +
                    " simple against " + heavy + " heavy. A book whose labour charges all " +
                    "agree makes every job simple and 'heavier jobs stay with the shops' a " +
                    "rule about nothing", ref count);
                Assert(MechanicSkill.SimpleLabourLimit >= lightest &&
                       MechanicSkill.SimpleLabourLimit <= heaviest,
                    "the line sits inside the catalogue's own range of labour charges: " +
                    MechanicSkill.SimpleLabourLimit + " against " + lightest + " to " +
                    heaviest, ref count);
                Assert(MechanicSkill.IsSimple(CheapestLabourListing()),
                    "the lightest job in the book is a driveway job", ref count);
                Assert(MechanicSkill.IsHeavy(DearestLabourListing()),
                    "and the heaviest is a shop job", ref count);

                Assert(!MechanicSkill.IsSimple(-1) && !MechanicSkill.IsHeavy(-1) &&
                       !MechanicSkill.IsSimple(ClassifiedsMarket.PartCount) &&
                       !MechanicSkill.IsHeavy(ClassifiedsMarket.PartCount),
                    "an index that is not a listing is neither kind of job", ref count);
                Assert(MechanicSkill.MilesToUnlock(-1) < 0 &&
                       MechanicSkill.MilesRemaining(-1) < 0 &&
                       !MechanicSkill.CanSelfInstall(-1) &&
                       !MechanicSkill.NoLabourCharge(-1),
                    "and answers every question about itself with nothing rather than " +
                    "throwing", ref count);
                Assert(ClassifiedsMarket.RetailLaborPrice(-1) == 0 &&
                       !ClassifiedsMarket.IsListing(-1) &&
                       !ClassifiedsMarket.IsListing(ClassifiedsMarket.PartCount),
                    "and the market agrees with it about what is not a listing", ref count);
            }
        }

        // -------------------------------------------------------------------- the odometer

        /// <summary>
        /// The miles themselves: what is written, what is refused, and what a corrupt key
        /// reads as. Mirrors the credit verb it was modelled on, so the refusals are the
        /// same shape.
        /// </summary>
        private static void TheOdometer(ref int count)
        {
            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                Assert(MechanicSkill.Miles == 0, "a fresh save has driven nothing", ref count);

                int keys = store.KeyCount;
                int saves = store.SaveCount;
                Assert(!MechanicSkill.Drive(0) && !MechanicSkill.Drive(-40),
                    "nought miles and a negative are refused outright", ref count);
                Assert(store.KeyCount == keys && store.SaveCount == saves &&
                       MechanicSkill.Miles == 0,
                    "and a refused mile writes nothing at all", ref count);

                Assert(MechanicSkill.Drive(12) && MechanicSkill.Miles == 12,
                    "miles are written down", ref count);
                Assert(MechanicSkill.Drive(30) && MechanicSkill.Miles == 42,
                    "and accumulate rather than replacing", ref count);
                Assert(store.GetInt(MechanicSkill.MilesKey, -1) == 42,
                    "under the one key the skill class spells", ref count);

                store.SetInt(MechanicSkill.MilesKey, int.MaxValue - 1);
                store.Save();
                Assert(!MechanicSkill.Drive(5) &&
                       MechanicSkill.Miles == int.MaxValue - 1,
                    "a mile that would overflow the odometer is refused rather than wrapped, " +
                    "which would put an earned skill back behind its threshold", ref count);
                Assert(MechanicSkill.Drive(1) && MechanicSkill.Miles == int.MaxValue,
                    "and the last mile that does fit still goes on", ref count);

                store.SetInt(MechanicSkill.MilesKey, -900);
                store.Save();
                Assert(MechanicSkill.Miles == 0,
                    "a corrupt or hand-edited odometer reads as nothing driven", ref count);
                Assert(MechanicSkill.Drive(7) && MechanicSkill.Miles == 7,
                    "and driving from there counts from nought rather than from the corruption",
                    ref count);

                Assert(MechanicSkill.Keys().Length == 1 &&
                       MechanicSkill.Keys()[0] == MechanicSkill.MilesKey,
                    "the key list names the odometer, so a suite restoring a real save does " +
                    "not have to spell it", ref count);
                MechanicSkill.ClearRecord();
                Assert(MechanicSkill.Miles == 0 && !store.HasKey(MechanicSkill.MilesKey),
                    "clearing the record forgets the odometer entirely", ref count);
            }
        }

        // ---------------------------------------------------------- the first of the item

        /// <summary>
        /// Simple installs unlock as miles accumulate. Swept at the boundary for every
        /// driveway job in the book, because a threshold is the one thing here that can be
        /// wrong by one and look right.
        /// </summary>
        private static void SimpleJobsUnlock(ref int count)
        {
            for (int part = 0; part < ClassifiedsMarket.PartCount; part++)
            {
                if (!MechanicSkill.IsSimple(part)) continue;
                int needed = MechanicSkill.MilesToUnlock(part);
                string what = "listing " + part;

                using (SimulationStore.Isolate())
                {
                    Assert(!MechanicSkill.CanSelfInstall(part) &&
                           !MechanicSkill.NoLabourCharge(part),
                        what + " cannot be fitted at home on a save that has never driven",
                        ref count);
                    Assert(ClassifiedsMarket.LaborPrice(part) ==
                           ClassifiedsMarket.RetailLaborPrice(part),
                        "and is charged at the counter rate", ref count);
                    Assert(MechanicSkill.MilesRemaining(part) == needed,
                        "with the whole distance still to drive", ref count);

                    Assert(MechanicSkill.Drive(needed - 1),
                        "the save drives to one mile short", ref count);
                    Assert(!MechanicSkill.CanSelfInstall(part) &&
                           ClassifiedsMarket.LaborPrice(part) ==
                               ClassifiedsMarket.RetailLaborPrice(part),
                        what + " is still a paid job one mile short of its threshold - a " +
                        "skill that arrives early is a labour charge nobody ever pays",
                        ref count);
                    Assert(MechanicSkill.MilesRemaining(part) == 1,
                        "and the screen says exactly one mile is left", ref count);

                    Assert(MechanicSkill.Drive(1) && MechanicSkill.Miles == needed,
                        "the last mile goes on", ref count);
                    Assert(MechanicSkill.CanSelfInstall(part) &&
                           MechanicSkill.NoLabourCharge(part) &&
                           ClassifiedsMarket.LaborPrice(part) == 0,
                        what + " is learned exactly on its threshold and costs nothing to fit",
                        ref count);
                    Assert(MechanicSkill.MilesRemaining(part) == 0,
                        "with nothing left to drive", ref count);

                    Assert(MechanicSkill.Drive(AbsurdMiles) &&
                           MechanicSkill.CanSelfInstall(part),
                        "and driving further does not unlearn it", ref count);
                }
            }
        }

        /// <summary>
        /// The learned job run through the real verb rather than through its price: the part
        /// is bought, the car it fits is driven, and fitting it moves no credits at all.
        /// </summary>
        private static void SimpleJobsAreFittedForNothing(ref int count)
        {
            int part = SimplePartFitting(CarOwnership.StarterCarBody);
            if (part < 0) return;

            using (SimulationStore.Isolate())
            {
                Assert(CarOwnership.TryDrive(CarOwnership.StarterCar),
                    "the loaner is the car in front of the counter", ref count);
                ClassifiedsMarket.Receive(ClassifiedsMarket.RetailPartPrice(part));
                Assert(ClassifiedsMarket.BuyPart(part) && ClassifiedsMarket.Credits == 0,
                    "the part is bought and the balance is empty", ref count);
                Assert(!ClassifiedsMarket.PayToInstall(part),
                    "and an unlearned job cannot be fitted on an empty balance", ref count);

                Assert(MechanicSkill.Drive(MechanicSkill.MilesToUnlock(part)),
                    "the miles are driven", ref count);
                Assert(ClassifiedsMarket.PayToInstall(part) &&
                       ClassifiedsMarket.InstalledPart(part) &&
                       ClassifiedsMarket.Credits == 0,
                    "and now it goes on with nothing in the balance at all: a learned job is " +
                    "fitted rather than paid for", ref count);
            }
        }

        // --------------------------------------------------------- the second of the item

        /// <summary>
        /// Heavier jobs stay with the shops until the player owns one. The absence half of
        /// the item, and the one that fails quietly: swept against an odometer no save will
        /// reach, then proved to fall to the shop and to nothing else.
        /// </summary>
        private static void HeavyJobsStayWithTheShop(ref int count)
        {
            for (int part = 0; part < ClassifiedsMarket.PartCount; part++)
            {
                if (!MechanicSkill.IsHeavy(part)) continue;
                string what = "listing " + part;

                using (SimulationStore.Isolate())
                {
                    Assert(MechanicSkill.Drive(AbsurdMiles), "the save drives a lifetime",
                        ref count);
                    Assert(!MechanicSkill.CanSelfInstall(part) &&
                           !MechanicSkill.NoLabourCharge(part),
                        what + " is still a shop job after " + AbsurdMiles + " miles; no " +
                        "amount of driving teaches it", ref count);
                    Assert(ClassifiedsMarket.LaborPrice(part) ==
                           ClassifiedsMarket.RetailLaborPrice(part),
                        "and is still charged in full", ref count);
                    Assert(MechanicSkill.MilesToUnlock(part) < 0 &&
                           MechanicSkill.MilesRemaining(part) < 0,
                        "and the screen is told there is no distance that would do it, " +
                        "rather than a figure to chase", ref count);

                    ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
                    Assert(ClassifiedsMarket.BuyMechanicShop() && ClassifiedsMarket.OwnsShop,
                        "the player buys a shop", ref count);
                    Assert(MechanicSkill.NoLabourCharge(part) &&
                           ClassifiedsMarket.LaborPrice(part) == 0,
                        what + " costs nothing to fit once the shop is owned, which is the " +
                        "only thing that ever frees it", ref count);
                    Assert(!MechanicSkill.CanSelfInstall(part),
                        "and the player still has not learned it: a shop buys the job rather " +
                        "than teaching it, and folding the two together would make the item's " +
                        "second sentence unsayable", ref count);
                }
            }
        }

        /// <summary>
        /// A shop job run through the real verb, on a car that can actually take it. The
        /// charge is paid at the counter and nothing is paid once the shop is owned.
        /// </summary>
        private static void HeavyJobsAreFittedByTheShop(ref int count)
        {
            int part = FirstHeavyListing();
            if (part < 0) return;
            int car = CarTaking(part);
            if (car < 0) return;

            using (SimulationStore.Isolate())
            {
                ClassifiedsMarket.Receive(CarCatalog.AskingPrice(car) +
                    ClassifiedsMarket.RetailPartPrice(part) +
                    ClassifiedsMarket.RetailLaborPrice(part));
                Assert(CarOwnership.TryBuy(car),
                    "a car the heavy part goes on is bought and driven", ref count);
                Assert(ClassifiedsMarket.BuyPart(part) && PartFitting.FitsDrivenCar(part),
                    "and the part with it", ref count);

                Assert(MechanicSkill.Drive(AbsurdMiles), "the save drives a lifetime",
                    ref count);
                int before = ClassifiedsMarket.Credits;
                int charge = ClassifiedsMarket.RetailLaborPrice(part);
                Assert(ClassifiedsMarket.PayToInstall(part) &&
                       ClassifiedsMarket.Credits == before - charge,
                    "the shop fits it and charges the full labour, however far the car has " +
                    "been driven", ref count);
            }
        }

        // ------------------------------------------------------------- where miles come from

        /// <summary>
        /// The board teaches. Every round states a distance, a round worked adds exactly that
        /// distance, and a round refused adds none - which is the half that matters, because
        /// miles granted by a refused round would be a skill earned by pressing a shut button.
        /// </summary>
        private static void TheBoardTeaches(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int expected = 0;

                for (int i = 0; i < DayWork.Count; i++)
                {
                    DayWork.Job job = DayWork.At(i);
                    Assert(job.Miles > 0,
                        job.Id + " is driven somewhere; a round that covers no distance " +
                        "teaches nothing and should not be on a board of errands", ref count);
                    Assert(DayWork.Take(i), "round " + job.Id + " is worked", ref count);
                    expected += job.Miles;
                    Assert(MechanicSkill.Miles == expected,
                        "the odometer rose by exactly the round's distance: " +
                        MechanicSkill.Miles + " against " + expected, ref count);
                }

                Assert(!DayWork.Take(0) && MechanicSkill.Miles == expected,
                    "a round already worked today teaches nothing the second time", ref count);
            }

            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                Assert(SimulationClock.SetPhase(DayPhase.Night), "stand at night", ref count);
                for (int i = 0; i < DayWork.Count; i++)
                    Assert(!DayWork.Take(i), "the board is shut", ref count);
                Assert(MechanicSkill.Miles == 0,
                    "and a shut board teaches nothing at all: the miles are added inside the " +
                    "verb, after its own refusals, rather than by whoever pressed the button",
                    ref count);
            }
        }

        /// <summary>
        /// The card teaches, and only a settled finish does. A practice lap pays nothing and
        /// must teach nothing, or the odometer becomes a record of laps left running.
        /// </summary>
        private static void TheCardTeaches(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int expected = 0;

                for (int i = 0; i < CircuitRacing.Count; i++)
                {
                    CircuitRacing.Event race = CircuitRacing.At(i);
                    Assert(race.Miles > 0,
                        race.Id + " is a course with a length to it", ref count);
                    ClassifiedsMarket.Receive(race.EntryFee);
                    Assert(CircuitRacing.TryEnter(i), "the grid is paid for", ref count);

                    Assert(CircuitRacing.Settle("no-such-course") == 0 &&
                           MechanicSkill.Miles == expected,
                        "finishing a course the entry did not name settles nothing and " +
                        "teaches nothing", ref count);
                    Assert(CircuitRacing.Settle(race.SceneName) == race.Purse,
                        "the right course settles", ref count);
                    expected += race.Miles;
                    Assert(MechanicSkill.Miles == expected,
                        "and the odometer rose by exactly the course's length: " +
                        MechanicSkill.Miles + " against " + expected, ref count);

                    Assert(CircuitRacing.Settle(race.SceneName) == 0 &&
                           MechanicSkill.Miles == expected,
                        "a second finish on a settled entry is a practice lap: no purse and " +
                        "no miles", ref count);
                }
            }
        }

        // --------------------------------------------------------------- climbing it

        /// <summary>
        /// The ladder is reached by driving rather than by arithmetic. The board is worked and
        /// the card is run, day after day, with the balance spent down each night so a rising
        /// balance cannot shut the board, until every driveway job is free.
        ///
        /// <para>Run rather than reasoned about, because the figures agreeing proves only that
        /// two constants were multiplied: this is the check that would fail on a build where
        /// nothing in the game actually put a mile on the odometer. The bound at each end is
        /// the point - more than a day, so the first skill is not handed over on the first
        /// errand, and inside <see cref="LearningDayBound"/>, so the ladder is not a wall.</para>
        /// </summary>
        private static void TheLadderIsClimbable(ref int count)
        {
            using (SimulationStore.Isolate())
            {
                SimulationClock.Reset();
                int days = 0;
                int firstSkillDay = 0;

                while (!EverySimpleJobIsFree() && days < LearningDayBound)
                {
                    for (int i = 0; i < DayWork.Count; i++) DayWork.Take(i);
                    for (int i = 0; i < CircuitRacing.Count; i++)
                        if (CircuitRacing.TryEnter(i))
                            CircuitRacing.Settle(CircuitRacing.At(i).SceneName);

                    // Spent down, so the relief ceiling cannot close the board underneath the
                    // climb. A loop that let the balance rise would stop being a test of the
                    // ladder and start being a test of the ceiling.
                    ClassifiedsMarket.TrySpend(ClassifiedsMarket.Credits);
                    Assert(SimulationClock.AdvanceDay(), "a day passes", ref count);
                    days++;
                    if (firstSkillDay == 0 && AnySimpleJobIsFree()) firstSkillDay = days;
                }

                Assert(days < LearningDayBound,
                    "every driveway job in the book is learned by driving, inside " +
                    LearningDayBound + " days of working the board and running the card. It " +
                    "took " + days + ", and a run that reaches the bound means nothing in the " +
                    "game puts miles on the odometer", ref count);
                Assert(firstSkillDay > 1,
                    "and the first skill is days of driving away rather than one errand: it " +
                    "arrived on day " + firstSkillDay, ref count);
                Assert(MechanicSkill.Miles > 0, "with miles on the clock to show for it",
                    ref count);
                Assert(!EveryJobIsFree(),
                    "and the shop jobs are still shop jobs at the top of the ladder, which is " +
                    "the whole of the item's second sentence", ref count);
            }
        }

        // ------------------------------------------------------------ what it moves elsewhere

        /// <summary>
        /// What skill does to the relief ceiling, which is the one figure elsewhere in the
        /// build that is priced off <see cref="ClassifiedsMarket.LaborPrice"/>.
        ///
        /// <para>The ceiling is "the cheapest car plus the dearest part fitted, at the prices
        /// this player pays", so a player who fits simple parts themselves has a lower one -
        /// the board stops offering work at a lower balance. That is a consequence of this
        /// item rather than a request in it, and it is held rather than left to be noticed:
        /// the ceiling may fall with skill and may not rise, it never drops below the cheapest
        /// car in the paper, and the board still cannot fund a shop in any skill state.</para>
        /// </summary>
        private static void TheCeilingMoves(ref int count)
        {
            int green;
            int skilled;

            using (SimulationStore.Isolate())
            {
                green = DayWork.ReliefCeiling;
                Assert(DayWork.HighestReachableBalance < ClassifiedsMarket.MechanicShopPrice,
                    "a save that has never driven cannot work its way to a shop", ref count);
            }

            using (SimulationStore.Isolate())
            {
                Assert(MechanicSkill.Drive(AbsurdMiles), "the save drives a lifetime",
                    ref count);
                skilled = DayWork.ReliefCeiling;
                Assert(DayWork.HighestReachableBalance < ClassifiedsMarket.MechanicShopPrice,
                    "and neither can one that has driven everything there is to drive: the " +
                    "board cannot fund a shop in any skill state", ref count);
            }

            Assert(skilled <= green,
                "skill lowers the relief ceiling or leaves it alone - " + skilled +
                " against " + green + " - because the ceiling is what this player pays for a " +
                "car and a part, and a learned job costs them less. A ceiling that rose with " +
                "skill would mean the board paid more to the players who need it least",
                ref count);
            Assert(skilled > CarCatalog.CheapestAskingPrice,
                "and it never falls past the cheapest car in the paper, which is the floor " +
                "the whole board stands on", ref count);
        }

        // ----------------------------------------------------------------------- the words

        /// <summary>
        /// What a player is told, in each of the four states. The words live in the model so
        /// the paper and the service page cannot spell them two ways, and a state with no
        /// words is a row with a blank in it.
        /// </summary>
        private static void Screens(ref int count)
        {
            int simple = FirstSimpleListing();
            int heavy = FirstHeavyListing();

            using (SimulationStore.Isolate())
            {
                Assert(MechanicSkill.OdometerLine.Contains("0"),
                    "a save that has never driven says so", ref count);
                Assert(MechanicSkill.FitterLabel(simple) ==
                       MechanicSkill.MilesRemaining(simple) + " MI TO LEARN",
                    "an unlearned driveway job says how far there is to go", ref count);
                Assert(MechanicSkill.FitterLabel(heavy) == "SHOP JOB",
                    "and a shop job says what it is rather than a distance nobody can drive",
                    ref count);

                Assert(MechanicSkill.Drive(MechanicSkill.MilesToUnlock(simple)),
                    "the miles are driven", ref count);
                Assert(MechanicSkill.FitterLabel(simple) == "YOU CAN FIT THIS",
                    "a learned job says whose hands it is in", ref count);
                Assert(MechanicSkill.FitterLabel(heavy) == "SHOP JOB",
                    "and the shop job is unmoved by it", ref count);
                Assert(MechanicSkill.OdometerLine.Contains(MechanicSkill.Miles.ToString()),
                    "and the odometer line reads the odometer", ref count);

                ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice);
                Assert(ClassifiedsMarket.BuyMechanicShop(), "a shop is bought", ref count);
                Assert(MechanicSkill.FitterLabel(heavy) == "YOUR SHOP FITS THIS",
                    "and now the shop job names the shop", ref count);
                Assert(MechanicSkill.FitterLabel(simple) == "YOU CAN FIT THIS",
                    "while a job already learned stays the player's own", ref count);

                Assert(MechanicSkill.FitterLabel(-1) == string.Empty,
                    "an index that is not a listing reads as nothing", ref count);
            }
        }

        // ------------------------------------------------------------------------- helpers

        private static bool AnySimpleJobIsFree()
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (MechanicSkill.IsSimple(i) && MechanicSkill.CanSelfInstall(i)) return true;
            return false;
        }

        private static bool EverySimpleJobIsFree()
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (MechanicSkill.IsSimple(i) && !MechanicSkill.CanSelfInstall(i)) return false;
            return true;
        }

        private static bool EveryJobIsFree()
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (!MechanicSkill.NoLabourCharge(i)) return false;
            return true;
        }

        private static int FirstSimpleListing()
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (MechanicSkill.IsSimple(i)) return i;
            return -1;
        }

        private static int FirstHeavyListing()
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (MechanicSkill.IsHeavy(i)) return i;
            return -1;
        }

        /// <summary>A driveway job that will go on that body, or -1.</summary>
        private static int SimplePartFitting(CarCatalog.BodyClass body)
        {
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (MechanicSkill.IsSimple(i) &&
                    PartFitting.Fits(ClassifiedsMarket.FitmentOf(i), body)) return i;
            return -1;
        }

        /// <summary>A car in the paper that this listing will go on, or -1.</summary>
        private static int CarTaking(int partIndex)
        {
            for (int i = 0; i < CarCatalog.Count; i++)
                if (PartFitting.Fits(ClassifiedsMarket.FitmentOf(partIndex),
                        CarCatalog.Get(i).Body)) return i;
            return -1;
        }

        private static int CheapestLabourListing()
        {
            int best = -1;
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (best < 0 || ClassifiedsMarket.RetailLaborPrice(i) <
                        ClassifiedsMarket.RetailLaborPrice(best)) best = i;
            return best;
        }

        private static int DearestLabourListing()
        {
            int best = -1;
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                if (best < 0 || ClassifiedsMarket.RetailLaborPrice(i) >
                        ClassifiedsMarket.RetailLaborPrice(best)) best = i;
            return best;
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
