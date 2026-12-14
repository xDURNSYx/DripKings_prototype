#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the beta tester top-up: the two notices the queue item requires on screen,
    /// the policy that decides whether a press does anything, and the grant itself.
    ///
    /// The thing worth saying about this suite is that it can test a build it is not
    /// running in. <see cref="TesterCredits.BetaChannel"/> is true in the Editor, so the
    /// real grant path is reachable from inside the gate; the channel being <i>closed</i>,
    /// which is every player a launch would ship, is unreachable here and is checked
    /// through <see cref="TesterCredits.Allows"/>, which takes the channel as an argument
    /// rather than reading it. Without that split, the one state that matters most - the
    /// button doing nothing once the define goes - would be the one state nothing covered.
    ///
    /// Which build carries the define is <see cref="BuildFlavourSmokeTests"/>'s half.
    ///
    /// Runs inside <see cref="SimulationStore.Isolate()"/>, like the cue suite: the grant
    /// writes through the store on purpose, so this asks what a press would do to a save
    /// without the owner's save being in the blast radius at all.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value - which is
    /// the sentence an assertion below insists is on the screen.
    /// </summary>
    public static class TesterCreditsSmokeTests
    {
        /// <summary>
        /// The longest either notice line may be. Both land in a 290-pixel rect at 11
        /// point with wrapping off, so a longer line is clipped mid-sentence - and a
        /// scope statement that reads "Credits have no real-wo" is worse than none.
        /// Measured here rather than eyeballed, because nobody opens the tablet at
        /// 1280 wide before committing.
        /// </summary>
        private const int NoticeWidth = 46;

        [MenuItem("Drip Kings/MVP/Run Tester Credit Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey);
            int savedCredits = PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1);
            bool hadGranted = PlayerPrefs.HasKey(TesterCredits.GrantedKey);

            int assertions = 0;
            try
            {
                CheckTheWording(ref assertions);
                CheckThePolicy(ref assertions);
                CheckTheGrant(ref assertions);

                Assert(PlayerPrefs.HasKey(ClassifiedsMarket.CreditsKey) == hadCredits &&
                       PlayerPrefs.GetInt(ClassifiedsMarket.CreditsKey, -1) == savedCredits,
                    "the player's own balance is exactly where it was: the grant writes " +
                    "through the store, so this suite never had the save in its blast radius",
                    ref assertions);
                Assert(PlayerPrefs.HasKey(TesterCredits.GrantedKey) == hadGranted,
                    "no tester-grant key was written to the player's own save", ref assertions);
                Assert(!SimulationStore.IsIsolated,
                    "every isolation this suite opened has been handed back", ref assertions);

                Debug.Log("DRIP_KINGS_TESTER_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_TESTER_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
        }

        /// <summary>
        /// What the panel says. The queue item asks for on-screen text saying credits have
        /// no real-world value and for the button to be understood as temporary, so both
        /// lines are pinned here rather than left to whoever next edits the tablet.
        /// </summary>
        private static void CheckTheWording(ref int assertions)
        {
            string value = TesterCredits.ValueNotice;
            string beta = TesterCredits.BetaNotice;

            Assert(!string.IsNullOrEmpty(value) && !string.IsNullOrEmpty(beta),
                "both notices are written", ref assertions);
            Assert(value.IndexOf("no real-world value", StringComparison.OrdinalIgnoreCase) >= 0,
                "the value notice says credits have no real-world value, in those words: '" +
                value + "'", ref assertions);
            Assert(beta.IndexOf("launch", StringComparison.OrdinalIgnoreCase) >= 0,
                "the beta notice says the button goes at launch: '" + beta + "'", ref assertions);
            Assert(beta.IndexOf("beta", StringComparison.OrdinalIgnoreCase) >= 0,
                "the beta notice says this is beta only: '" + beta + "'", ref assertions);
            Assert(value.Length <= NoticeWidth,
                "the value notice fits its rect without clipping: " + value.Length +
                " of " + NoticeWidth, ref assertions);
            Assert(beta.Length <= NoticeWidth,
                "the beta notice fits its rect without clipping: " + beta.Length +
                " of " + NoticeWidth, ref assertions);
            Assert(value.Trim() == value && beta.Trim() == beta,
                "neither notice carries stray whitespace into a left-aligned rect",
                ref assertions);

            // The same guard the cue suite carries, for the same reason: this panel exists
            // because the one credit tap in the game was a development-only button, and a
            // notice that sent a tester back to it would reintroduce the dead end.
            string[] lines = { value, beta, TesterCredits.PanelTitle,
                               TesterCredits.ButtonLabel, TesterCredits.RefusedNotice,
                               TesterCredits.GrantedNotice };
            foreach (string line in lines)
                Assert(line.IndexOf("DEV REFILL", StringComparison.OrdinalIgnoreCase) < 0 &&
                       line.IndexOf("DEV +", StringComparison.OrdinalIgnoreCase) < 0,
                    "no line on this panel points a tester at a development-only button: '" +
                    line + "'", ref assertions);

            Assert(TesterCredits.ButtonLabel.IndexOf(
                       TesterCredits.GrantAmount.ToString(), StringComparison.Ordinal) >= 0,
                "the button says how much it hands over: '" + TesterCredits.ButtonLabel + "'",
                ref assertions);
            Assert(TesterCredits.ButtonLabel.Length <= 24,
                "the button caption fits its 290-pixel rect at 13 point", ref assertions);
            Assert(TesterCredits.PanelTitle.Length <= 24,
                "the panel heading fits its rect at 15 point bold", ref assertions);
            Assert(TesterCredits.RefusedNotice.IndexOf(
                       "No credits were changed", StringComparison.OrdinalIgnoreCase) >= 0,
                "a refused press says plainly that nothing moved", ref assertions);
        }

        /// <summary>
        /// The policy, asked about channels and balances the Editor cannot be in. This is
        /// the half that covers the launch player.
        /// </summary>
        private static void CheckThePolicy(ref int assertions)
        {
            Assert(TesterCredits.GrantAmount > 0,
                "a press hands over something", ref assertions);
            Assert(TesterCredits.GrantAmount < ClassifiedsMarket.MechanicShopPrice,
                "one press does not buy the shop outright, so a tester's topping up is " +
                "visible in the count rather than invisible in one press", ref assertions);

            Assert(!TesterCredits.Allows(false, 0, 0),
                "with the define gone the button does nothing: this is what 'goes at " +
                "launch' means once the panel is no longer drawn", ref assertions);
            Assert(!TesterCredits.Allows(false, 500, 1000),
                "a closed channel refuses whatever the save looks like", ref assertions);
            Assert(TesterCredits.Allows(true, 0, 0),
                "a beta player with a fresh save may be topped up", ref assertions);
            Assert(TesterCredits.Allows(true, 500, 2500),
                "a beta player that has been topped up before may be again: the count is a " +
                "record, not a ration", ref assertions);

            // Refusals follow Receive: an overflow is refused outright, never clamped.
            Assert(!TesterCredits.Allows(true, int.MaxValue, 0),
                "a balance that cannot take the grant refuses it", ref assertions);
            Assert(!TesterCredits.Allows(true, int.MaxValue - TesterCredits.GrantAmount + 1, 0),
                "a balance one short of taking the grant refuses it", ref assertions);
            Assert(TesterCredits.Allows(true, int.MaxValue - TesterCredits.GrantAmount, 0),
                "a balance that can take the grant exactly is allowed it", ref assertions);
            Assert(!TesterCredits.Allows(true, 0, int.MaxValue),
                "a counter that cannot take the grant refuses it, rather than letting the " +
                "record wrap while the credits land", ref assertions);
            Assert(!TesterCredits.Allows(true, -1, 0) && !TesterCredits.Allows(true, 0, -1),
                "a negative balance or count is refused rather than treated as room",
                ref assertions);
        }

        /// <summary>
        /// A real press, against a save of this suite's own making. The channel is open in
        /// the Editor, so this is the grant the beta player will perform, not a stand-in.
        /// </summary>
        private static void CheckTheGrant(ref int assertions)
        {
            using (SimulationStore.Isolate())
            {
                Assert(ClassifiedsMarket.Credits == 0 && TesterCredits.GrantedTotal == 0,
                    "an isolated run starts from a save with no balance and nothing granted",
                    ref assertions);
                Assert(TesterCredits.Available,
                    "the button is on screen and live in a beta player with a fresh save",
                    ref assertions);

                Assert(TesterCredits.Grant(), "a press hands credits over", ref assertions);
                Assert(ClassifiedsMarket.Credits == TesterCredits.GrantAmount,
                    "the balance moved by exactly the grant: " + ClassifiedsMarket.Credits,
                    ref assertions);
                Assert(TesterCredits.GrantedTotal == TesterCredits.GrantAmount,
                    "the save wrote down what it was given, which is what makes a tester's " +
                    "economy feedback readable afterwards", ref assertions);

                Assert(TesterCredits.Grant() && TesterCredits.Grant(),
                    "the button can be pressed again: this is a top-up, not a one-off grant",
                    ref assertions);
                Assert(ClassifiedsMarket.Credits == TesterCredits.GrantAmount * 3,
                    "three presses are three grants, not one", ref assertions);
                Assert(TesterCredits.GrantedTotal == TesterCredits.GrantAmount * 3,
                    "the count follows every press", ref assertions);
                Assert(TesterCredits.GrantedNotice.IndexOf(
                           TesterCredits.GrantedTotal.ToString(), StringComparison.Ordinal) >= 0,
                    "what the tablet says after a press carries the running total: '" +
                    TesterCredits.GrantedNotice + "'", ref assertions);
                Assert(TesterCredits.GrantedNotice.IndexOf(
                           TesterCredits.ValueNotice, StringComparison.Ordinal) >= 0,
                    "and repeats that the credits have no real-world value", ref assertions);

                // Spending is untouched by any of this: the grant goes in through Receive,
                // the one credit verb, rather than at the key behind the market's back.
                Assert(ClassifiedsMarket.BuyPart(0),
                    "granted credits spend like any others", ref assertions);
                Assert(TesterCredits.GrantedTotal == TesterCredits.GrantAmount * 3,
                    "spending does not change what was granted", ref assertions);

                TesterCredits.ClearGrantedTotal();
                Assert(TesterCredits.GrantedTotal == 0,
                    "the count can be cleared without touching the balance", ref assertions);
                Assert(ClassifiedsMarket.Credits > 0,
                    "and clearing it left the credits where they were", ref assertions);
            }

            // A balance that cannot take another grant: the button is drawn but refuses,
            // and a refusal writes nothing at all.
            using (SimulationStore.Isolate())
            {
                SimulationStore.Current.SetInt(ClassifiedsMarket.CreditsKey, int.MaxValue);
                Assert(!TesterCredits.Available,
                    "a balance that cannot take the grant is not offered it", ref assertions);
                Assert(!TesterCredits.Grant(),
                    "and a press on it is refused", ref assertions);
                Assert(ClassifiedsMarket.Credits == int.MaxValue &&
                       TesterCredits.GrantedTotal == 0,
                    "a refused press moved no credits and wrote no count", ref assertions);
            }

            // A corrupt or hand-edited count reads as none rather than as a negative that
            // would let the next grant under-report itself.
            using (SimulationStore.Isolate())
            {
                SimulationStore.Current.SetInt(TesterCredits.GrantedKey, -4000);
                Assert(TesterCredits.GrantedTotal == 0,
                    "a negative count reads as nothing granted", ref assertions);
                Assert(TesterCredits.Grant() &&
                       TesterCredits.GrantedTotal == TesterCredits.GrantAmount,
                    "and the next grant counts from there rather than from the bad value",
                    ref assertions);
            }

            Assert(!SimulationStore.IsIsolated,
                "the grant checks handed the player's save back", ref assertions);
        }

        private static void Assert(bool condition, string message, ref int count)
        {
            if (!condition) throw new InvalidOperationException(message);
            count++;
        }
    }
}
#endif
