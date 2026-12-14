namespace DripKings.MVP
{
    /// <summary>
    /// The beta tester top-up: a button that hands a tester credits so they can reach the
    /// parts of the game that cost money without grinding for them first.
    ///
    /// Three things the queue item asks for, and one it does not.
    ///
    /// <para><b>Beta only.</b> The existing development refill
    /// (<see cref="LocalGarage.AddDeveloperTestCredits"/>) is compiled out unless
    /// <c>UNITY_EDITOR</c> or <c>DEVELOPMENT_BUILD</c>, which is exactly the dead end the
    /// cue run found: the beta is handed a <i>release</i> player, so the one credit tap in
    /// the game is not in the build the testers get. This one keys off its own channel,
    /// <see cref="BetaDefine"/>, declared per build plan rather than inherited from the
    /// debug flags, so a release beta player carries it and a release launch player does
    /// not.</para>
    ///
    /// <para><b>It goes at launch.</b> Not by anyone remembering to hide it: with the
    /// define absent, <see cref="BetaChannel"/> is false, <see cref="Available"/> is false
    /// and the tablet draws the panel it drew before. One build plan carries the define and
    /// a gate assertion fails if a second one ever does.</para>
    ///
    /// <para><b>It says so on screen.</b> <see cref="ValueNotice"/> and
    /// <see cref="BetaNotice"/> sit beside the button, not in a readme, and the suite pins
    /// both their wording and their width.</para>
    ///
    /// <para><b>What the item does not ask for, and is here anyway:</b> the save counts
    /// what it has been given. Free credits are indistinguishable from earned ones once
    /// they are in the balance, so without a counter every piece of economy feedback a beta
    /// tester sends back is unreadable — a tester who tops up twenty times and reports that
    /// the shop pays for itself has reported nothing. <see cref="GrantedTotal"/> is one key
    /// and makes that legible. It is a counter rather than a ceiling on purpose: a ceiling
    /// protects nothing real and would block a tester mid-test, which is a bug report about
    /// the wrong thing.</para>
    ///
    /// The policy is split from the grant for the same reason the build prune is split from
    /// the disk walk: <see cref="Allows"/> is pure and can be asked about a channel that is
    /// off, which is the one state a gate running inside the Editor could never otherwise
    /// reach. A feature compiled out of the test environment is a feature nothing covers.
    ///
    /// Writes go through <see cref="ISimulationStore"/> and the balance moves through
    /// <see cref="ClassifiedsMarket.Receive"/>, the one credit verb, rather than straight at
    /// the key: an isolated run can then ask what this would do to a save without the
    /// owner's save being in the blast radius.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value. Nothing here
    /// creates one, which is the whole of what the on-screen notice says out loud.
    /// </summary>
    public static class TesterCredits
    {
        /// <summary>
        /// The scripting define that turns this on in a player. Stated here, next to the
        /// <c>#if</c> that reads it, and used by the build plans rather than spelled a
        /// second time there, so the button and the build cannot disagree about its name.
        /// The one thing no test can read is the spelling inside the <c>#if</c> itself:
        /// C# offers no way to ask which defines a conditional block was compiled under.
        /// </summary>
        public const string BetaDefine = "DRIPKINGS_BETA";

        /// <summary>Where the running total of granted credits is written down.</summary>
        public const string GrantedKey = "DripKings.MVP.TesterCreditsGrantedV1";

        /// <summary>
        /// What one press hands over. Deliberately a few presses away from anything
        /// expensive rather than one: a tester pressing it four times to afford the
        /// mechanic shop has told us what the shop costs them, where a single press that
        /// buys everything tells us nothing. For scale, the opening allowance is
        /// <see cref="LocalGarage.StartingAllowance"/> and the cheapest catalogue part is
        /// 60 plus 20 labour.
        /// </summary>
        public const int GrantAmount = 250;

        /// <summary>
        /// Whether this build is a beta player. True in the Editor as well, so the owner
        /// can see the panel in play mode and so the gate exercises the real grant rather
        /// than only the policy. <c>UNITY_EDITOR</c> is never defined in a player, so it
        /// cannot leak the button into a launch build.
        /// </summary>
        public static bool BetaChannel =>
#if DRIPKINGS_BETA || UNITY_EDITOR
            true;
#else
            false;
#endif

        /// <summary>The line that has to be on screen: the one the queue item names.</summary>
        public const string ValueNotice = "Credits have no real-world value.";

        /// <summary>The line that says this is temporary, so no tester plans around it.</summary>
        public const string BetaNotice = "Beta only. This button goes at launch.";

        /// <summary>The panel's heading, so the tablet does not spell it itself.</summary>
        public const string PanelTitle = "BETA TESTER CREDITS";

        /// <summary>The button's caption, naming the amount rather than restating it.</summary>
        public static string ButtonLabel => "+" + GrantAmount + " TEST CREDITS";

        /// <summary>
        /// What was said after a press, for the tablet's notice line. Read after the grant,
        /// so the running total it carries is the one including that press. The total is
        /// here rather than on the panel because the panel has no room for a fourth line,
        /// and a tester who has topped up is the one person who should see the figure.
        /// </summary>
        public static string GrantedNotice =>
            "+" + GrantAmount + " TEST CREDITS ADDED (" + GrantedTotal +
            " granted to this save). " + ValueNotice;

        /// <summary>What was said after a press that was refused.</summary>
        public const string RefusedNotice =
            "Test credits unavailable. No credits were changed.";

        private static ISimulationStore Store => SimulationStore.Current;

        /// <summary>
        /// How many credits this save has been handed by the button, ever. Floors at nought,
        /// so a corrupt or hand-edited key reads as "none that we know of" rather than as a
        /// negative that would let the next grant under-report.
        /// </summary>
        public static int GrantedTotal => System.Math.Max(0, Store.GetInt(GrantedKey, 0));

        /// <summary>Whether the button should be on screen and would do something if pressed.</summary>
        public static bool Available => Allows(BetaChannel, ClassifiedsMarket.Credits, GrantedTotal);

        /// <summary>
        /// The policy, with nothing read from a save or a define: whether a grant of
        /// <see cref="GrantAmount"/> is allowed given the channel, the balance and what has
        /// been granted already. Pure so the gate can ask about a channel that is off, which
        /// in the Editor is otherwise unreachable.
        ///
        /// Refusals follow <see cref="ClassifiedsMarket.Receive"/>: an amount that would
        /// overflow is refused outright rather than clamped or saturated, and a refused
        /// grant writes nothing at all.
        /// </summary>
        public static bool Allows(bool betaChannel, int balance, int grantedSoFar)
        {
            if (!betaChannel) return false;
            if (GrantAmount <= 0) return false;
            if (balance < 0 || grantedSoFar < 0) return false;
            if (balance > int.MaxValue - GrantAmount) return false;
            if (grantedSoFar > int.MaxValue - GrantAmount) return false;
            return true;
        }

        /// <summary>
        /// Hands over one grant and writes down that it did. Returns true only when credits
        /// actually moved.
        ///
        /// The counter is written after the balance rather than before it, so it can only
        /// ever under-report a grant that half happened, never claim one that did not: the
        /// only way <see cref="ClassifiedsMarket.Receive"/> refuses is an overflow, which
        /// <see cref="Allows"/> has already ruled out above it.
        /// </summary>
        public static bool Grant()
        {
            if (!Available) return false;
            if (!ClassifiedsMarket.Receive(GrantAmount)) return false;
            Store.SetInt(GrantedKey, GrantedTotal + GrantAmount);
            Store.Save();
            return true;
        }

        /// <summary>Forgets what this save was granted. For a test that wants a clean slate.</summary>
        public static void ClearGrantedTotal()
        {
            Store.DeleteKey(GrantedKey);
            Store.Save();
        }
    }
}
