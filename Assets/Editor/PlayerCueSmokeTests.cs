#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the first-launch and get-unstuck nudges: the shape of every line, which
    /// screen each one is allowed on, which one wins when several apply, and the thing
    /// that made this item worth doing - that a cue names somewhere the player can
    /// actually go.
    ///
    /// Before this suite the garage told a player with too few credits to "Use DEV REFILL
    /// in Tablet". That button is compiled out unless UNITY_EDITOR or DEVELOPMENT_BUILD, so
    /// in the release player the beta ships it pointed a stalled player at nothing at all.
    /// One assertion here fails on any cue that mentions a development-only route again.
    ///
    /// Runs entirely inside <see cref="SimulationStore.Isolate()"/>, so unlike the suites
    /// that snapshot and restore the player's keys, this one cannot touch the player's save
    /// even if it throws halfway: <see cref="PlayerCues"/> reads through the store on
    /// purpose, and a test drives a save of its own rather than the owner's. Two assertions
    /// at the end check that the owner's balance is exactly where it was.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class PlayerCueSmokeTests
    {
        /// <summary>
        /// The longest a cue may be. The rects these land in are a single line 24 to 36
        /// pixels tall at 14 to 19 point, and a cue that wraps or clips is a cue that fails
        /// at the one job it has. Measured rather than eyeballed because nobody looks at the
        /// garage at 1280 wide before committing.
        /// </summary>
        private const int LineLimit = 100;

        [MenuItem("Drip Kings/MVP/Run Player Cue Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);

            int assertions = 0;
            try
            {
                CheckTheLines(ref assertions);
                CheckTheRules(ref assertions);

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance is exactly where it was: the cues read through " +
                    "the store, so this suite never had the save in its blast radius",
                    ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_CUES_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_CUES_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>Every cue's text and registration, before any save state is involved.</summary>
        private static void CheckTheLines(ref int assertions)
        {
            Assert(PlayerCues.Count > 0,
                "there is at least one cue, or the screens are asking an empty table",
                ref assertions);

            for (int i = 0; i < PlayerCues.Count; i++)
            {
                PlayerCues.Cue cue = PlayerCues.At(i);
                Assert(cue != null, "cue " + i + " is there", ref assertions);
                Assert(!string.IsNullOrEmpty(cue.Id), "cue " + i + " has an id", ref assertions);
                Assert(!string.IsNullOrWhiteSpace(cue.Text),
                    cue.Id + " says something", ref assertions);
                Assert(cue.Text.Trim() == cue.Text && !cue.Text.Contains("  "),
                    cue.Id + " is tidy: no stray or doubled spacing in a line drawn into a " +
                    "fixed rect", ref assertions);
                Assert(cue.Text.IndexOf('\n') < 0 && cue.Text.IndexOf('\r') < 0,
                    cue.Id + " is one line, because the rect it lands in is one line",
                    ref assertions);
                Assert(cue.Text.Length <= LineLimit,
                    cue.Id + " fits the rect: " + cue.Text.Length + " characters against a " +
                    LineLimit + " limit", ref assertions);
                Assert(cue.Text.EndsWith("."),
                    cue.Id + " is a finished sentence", ref assertions);

                // The regression this item exists to fix. A nudge that names a route the
                // player cannot take is worse than no nudge: it sends them looking for a
                // button that a release build does not contain.
                Assert(cue.Text.IndexOf("DEV", StringComparison.OrdinalIgnoreCase) < 0,
                    cue.Id + " names no development-only route; the garage's old hint sent a " +
                    "stalled player to DEV REFILL, which is compiled out of a release player",
                    ref assertions);

                // The same regression from the other direction, and the third piece of the
                // CLASSIFIEDS item is what opened it. A cue may name an app that has a tile on
                // the launcher, or an app reached through CLASSIFIEDS while also naming
                // CLASSIFIEDS - but naming a tile-less app on its own sends a player to a home
                // screen that does not carry it. Three cues said "D-BAY in the TABLET" and
                // "DK JOBS in the TABLET" the moment those tiles went, which is DEV REFILL
                // again in different words.
                foreach (DripKingsTabletView.App app in
                         Enum.GetValues(typeof(DripKingsTabletView.App)))
                {
                    if (app == DripKingsTabletView.App.Home) continue;
                    string title = DripKingsTabletView.AppTitle(app);
                    if (cue.Text.IndexOf(title, StringComparison.Ordinal) < 0) continue;

                    bool hasTile = Array.IndexOf(
                        DripKingsTabletView.LauncherApps(), app) >= 0;
                    bool namesTheTree = cue.Text.IndexOf(
                        DripKingsTabletView.AppTitle(DripKingsTabletView.App.Classifieds),
                        StringComparison.Ordinal) >= 0;
                    Assert(hasTile || namesTheTree,
                        cue.Id + " names " + title + ", which has no launcher tile, without " +
                        "naming the CLASSIFIEDS tree that reaches it", ref assertions);
                }

                bool anywhere = false;
                foreach (PlayerCues.Place place in Enum.GetValues(typeof(PlayerCues.Place)))
                    if (cue.ShowsOn(place)) anywhere = true;
                Assert(anywhere, cue.Id + " is shown somewhere", ref assertions);

                for (int j = i + 1; j < PlayerCues.Count; j++)
                    Assert(PlayerCues.At(j).Id != cue.Id,
                        "cue ids are unique; " + cue.Id + " appears twice", ref assertions);
            }

            // A screen wired to the cue layer with no rule that can ever reach it would draw
            // nothing for ever and look like a working nudge.
            foreach (PlayerCues.Place place in Enum.GetValues(typeof(PlayerCues.Place)))
            {
                bool served = false;
                for (int i = 0; i < PlayerCues.Count; i++)
                    if (PlayerCues.At(i).ShowsOn(place)) served = true;
                Assert(served, place + " has at least one cue that can appear on it",
                    ref assertions);
            }
        }

        /// <summary>Which cue a given save earns, and which screen is allowed to say it.</summary>
        private static void CheckTheRules(ref int assertions)
        {
            // ------------------------------------------------- the figures the cues lean on
            Assert(PlayerCues.CheapestListing > 0,
                "something in the game has a price, or 'nothing is within reach' is " +
                "unfalsifiable", ref assertions);
            Assert(PlayerCues.CheapestListing <= ClassifiedsMarket.CustomPaintPrice,
                "the cheapest listing is never dearer than a paint job, which every screen " +
                "can sell", ref assertions);
            Assert(LocalGarage.PaintCost == ClassifiedsMarket.CustomPaintPrice,
                "the garage charges what the market quotes; if these drift, the garage can " +
                "offer a BUY PAINT button while the cue beneath it says nothing is in reach",
                ref assertions);
            Assert(PlayerCues.CheapestListing <= LocalGarage.StartingAllowance,
                "a fresh save can afford at least one thing, or the first-launch cue points " +
                "a player at shops they cannot use", ref assertions);

            var store = new MemoryStore();
            using (SimulationStore.Isolate(store))
            {
                // --------------------------------------------- a save with nothing in it
                Assert(ClassifiedsMarket.Credits == 0 && PlayerCues.OwnsNothing &&
                       !PlayerCues.HasUnfittedPart,
                    "an isolated run opens on a save that owns nothing and holds nothing",
                    ref assertions);
                AssertCue("broke", PlayerCues.Place.Hub, ref assertions);
                AssertCue("broke", PlayerCues.Place.Garage, ref assertions);
                AssertCue("broke", PlayerCues.Place.Tablet, ref assertions);

                // A read is a read. Nothing about being told where to look may change the
                // save, and the in-memory store counts keys and flushes, so this is checked
                // rather than asserted in a comment.
                int keys = store.KeyCount;
                int saves = store.SaveCount;
                for (int i = 0; i < 3; i++)
                {
                    PlayerCues.For(PlayerCues.Place.Hub);
                    PlayerCues.For(PlayerCues.Place.Garage);
                    PlayerCues.For(PlayerCues.Place.Tablet);
                }
                Assert(store.KeyCount == keys && store.SaveCount == saves,
                    "asking for a cue writes nothing and flushes nothing", ref assertions);

                // ------------------------------------------------------ a brand-new save
                ClassifiedsMarket.Receive(LocalGarage.StartingAllowance);
                Assert(ClassifiedsMarket.Credits == LocalGarage.StartingAllowance,
                    "the save now holds exactly the opening allowance", ref assertions);
                AssertCue("first-steps", PlayerCues.Place.Hub, ref assertions);
                AssertCue("first-steps", PlayerCues.Place.Tablet, ref assertions);
                Assert(PlayerCues.For(PlayerCues.Place.Garage) == null,
                    "the garage keeps quiet for a new player who can afford paint: a cue " +
                    "cannot appear on a screen it is not registered for", ref assertions);

                // ------------------------------------- a player who has been earning
                ClassifiedsMarket.Receive(50);
                Assert(PlayerCues.For(PlayerCues.Place.Hub) == null &&
                       PlayerCues.For(PlayerCues.Place.Tablet) == null &&
                       PlayerCues.For(PlayerCues.Place.Garage) == null,
                    "a player with money and nothing half-finished is left alone; nudges are " +
                    "for a stall, not a running commentary", ref assertions);
            }

            // ------------------------------------------------- a part bought and not fitted
            using (SimulationStore.Isolate())
            {
                ClassifiedsMarket.Receive(400);
                Assert(ClassifiedsMarket.BuyPart(0) && !ClassifiedsMarket.InstalledPart(0),
                    "buying a part does not fit it; the labour is a second charge",
                    ref assertions);
                Assert(PlayerCues.HasUnfittedPart && !PlayerCues.OwnsNothing,
                    "the save now owns something, unfitted", ref assertions);
                AssertCue("unfitted-part", PlayerCues.Place.Hub, ref assertions);
                AssertCue("unfitted-part", PlayerCues.Place.Tablet, ref assertions);
                Assert(PlayerCues.For(PlayerCues.Place.Garage) == null,
                    "the garage does not talk about parts; it sells paint", ref assertions);

                Assert(ClassifiedsMarket.PayToInstall(0) && ClassifiedsMarket.InstalledPart(0),
                    "paying the labour fits the part", ref assertions);
                Assert(!PlayerCues.HasUnfittedPart &&
                       PlayerCues.For(PlayerCues.Place.Hub) == null,
                    "the cue goes when the thing it was about is done, without anything " +
                    "being marked as seen", ref assertions);
            }

            // ------------------------------------------------------------------ priority
            using (SimulationStore.Isolate())
            {
                ClassifiedsMarket.Receive(ClassifiedsMarket.PartPrice(0));
                Assert(ClassifiedsMarket.BuyPart(0) && ClassifiedsMarket.Credits == 0,
                    "the save has spent everything it had on one unfitted part",
                    ref assertions);
                Assert(PlayerCues.HasUnfittedPart, "which is still unfitted", ref assertions);
                AssertCue("broke", PlayerCues.Place.Hub, ref assertions);
                AssertCue("broke", PlayerCues.Place.Tablet, ref assertions);
                Assert(PlayerCues.For(PlayerCues.Place.Hub) ==
                       PlayerCues.For(PlayerCues.Place.Tablet),
                    "two screens stalled on the same thing say the same thing", ref assertions);
            }

            // -------------------------------------------- owning a business is not being new
            using (SimulationStore.Isolate())
            {
                int cheapestBefore = PlayerCues.CheapestListing;
                ClassifiedsMarket.Receive(ClassifiedsMarket.MechanicShopPrice +
                                          LocalGarage.StartingAllowance);
                Assert(ClassifiedsMarket.BuyMechanicShop() && ClassifiedsMarket.OwnsShop,
                    "the save owns the mechanic shop", ref assertions);
                Assert(ClassifiedsMarket.Credits == LocalGarage.StartingAllowance &&
                       !PlayerCues.OwnsNothing,
                    "and is sitting on exactly the opening allowance while owning something",
                    ref assertions);
                Assert(PlayerCues.For(PlayerCues.Place.Hub) == null,
                    "a proprietor is not told where to start, however thin the balance: the " +
                    "first-launch cue reads the save, not a launch counter", ref assertions);
                Assert(PlayerCues.CheapestListing <= cheapestBefore,
                    "the wholesale discount cannot raise the cheapest listing, so a cue " +
                    "cannot start lying when the player buys the shop", ref assertions);
            }
        }

        /// <summary>Asserts that this screen is showing that cue, and names what it got instead.</summary>
        private static void AssertCue(string expected, PlayerCues.Place place, ref int total)
        {
            PlayerCues.Cue cue = PlayerCues.For(place);
            Assert(cue != null && cue.Id == expected,
                place + " shows '" + expected + "', not '" + (cue == null ? "nothing" : cue.Id) +
                "'", ref total);
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
