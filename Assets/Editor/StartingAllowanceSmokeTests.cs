#if UNITY_EDITOR
using System;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Covers the opening balance a fresh save starts with: the figure itself, who gets it,
    /// who does not, and the thing this item was really about - that a save with no balance
    /// in it now reads as nought rather than reporting credits nobody granted.
    ///
    /// Before this suite the opening balance was a default value in three separate reads
    /// (<see cref="LocalGarage.SavedCredits"/>, the garage's Awake and
    /// <see cref="ClassifiedsMarket.Credits"/>), all of them 1000. A default is not a grant:
    /// the balance was not in the save, it came back whenever the key was cleared, and every
    /// isolated simulation run opened the shop with 1000 credits that no verb had paid in.
    ///
    /// Restores the player's own balance and both grant keys, so running the gate neither
    /// hands the owner's save an allowance nor takes one away.
    ///
    /// In-game credits only. No token, no convertibility, no real-world value.
    /// </summary>
    public static class StartingAllowanceSmokeTests
    {
        private const string CreditsKey = ClassifiedsMarket.CreditsKey;
        private const string AllowanceKey = LocalGarage.StartingAllowanceGrantKey;

        /// <summary>The old testing grant's key, spelled here because it is private to the garage.</summary>
        private const string TestGrantKey = "DripKings.MVP.1000CreditTestGrantV1";

        [MenuItem("Drip Kings/MVP/Run Starting Allowance Tests")]
        public static void Run()
        {
            bool hadCredits = PlayerPrefs.HasKey(CreditsKey);
            bool hadAllowance = PlayerPrefs.HasKey(AllowanceKey);
            bool hadTestGrant = PlayerPrefs.HasKey(TestGrantKey);
            int savedCredits = PlayerPrefs.GetInt(CreditsKey, 0);
            int savedAllowance = PlayerPrefs.GetInt(AllowanceKey, 0);
            int savedTestGrant = PlayerPrefs.GetInt(TestGrantKey, 0);

            int assertions = 0;
            try
            {
                // ------------------------------------------------------------- the figure
                Assert(LocalGarage.StartingAllowance > 0,
                    "a fresh save opens with something rather than nothing", ref assertions);
                Assert(LocalGarage.StartingAllowance < ClassifiedsMarket.MechanicShopPrice,
                    "the opening balance cannot buy the mechanic shop on launch: thin is the " +
                    "point of it, and a player who can buy a business before driving has " +
                    "skipped the game", ref assertions);
                Assert(LocalGarage.StartingAllowance < LocalGarage.StarterTestCredits,
                    "the opening balance is an allowance, not the old testing grant",
                    ref assertions);
                Assert(LocalGarage.StartingAllowance >= LocalGarage.PaintCost,
                    "the opening balance buys at least the cheapest thing in the game, or it " +
                    "is thin to the point of being a joke", ref assertions);
                Assert(AllowanceKey != TestGrantKey,
                    "the allowance is recorded under its own key, so an old save that took " +
                    "the testing grant is not mistaken for one that took an allowance",
                    ref assertions);

                // -------------------------------------------------------- on a fresh save
                FreshSave();
                Assert(LocalGarage.SavedCredits == 0 && ClassifiedsMarket.Credits == 0,
                    "a save with no balance key reads as nought, not as an opening balance: " +
                    "a default is not a grant", ref assertions);
                Assert(!LocalGarage.StartingAllowanceSettled,
                    "a fresh save has not been through the opening-balance decision",
                    ref assertions);

                int dayBefore = SimulationClock.Day;
                int stockBefore = ClassifiedsMarket.ShopStock(0);
                Assert(LocalGarage.EnsureStartingAllowance(),
                    "a fresh save is granted the allowance", ref assertions);
                Assert(LocalGarage.SavedCredits == LocalGarage.StartingAllowance,
                    "the granted balance is the allowance", ref assertions);
                Assert(PlayerPrefs.HasKey(CreditsKey) &&
                       PlayerPrefs.GetInt(CreditsKey, -1) == LocalGarage.StartingAllowance,
                    "the allowance is written into the save rather than defaulted on read",
                    ref assertions);
                Assert(LocalGarage.StartingAllowanceSettled,
                    "the grant is recorded so it is never asked again", ref assertions);
                Assert(ClassifiedsMarket.Credits == LocalGarage.SavedCredits,
                    "the market and the garage read one balance, not two", ref assertions);
                Assert(SimulationClock.Day == dayBefore &&
                       ClassifiedsMarket.ShopStock(0) == stockBefore,
                    "granting the allowance moves no stock and no days", ref assertions);

                // ------------------------------------------------------------ once only
                Assert(!LocalGarage.EnsureStartingAllowance() &&
                       LocalGarage.SavedCredits == LocalGarage.StartingAllowance,
                    "the allowance cannot be taken twice", ref assertions);

                PlayerPrefs.SetInt(CreditsKey, 0);
                PlayerPrefs.Save();
                Assert(!LocalGarage.EnsureStartingAllowance() && LocalGarage.SavedCredits == 0,
                    "a player who spends the allowance is not handed another: it is an " +
                    "opening balance, not an income", ref assertions);

                // -------------------------------------------------------- an older save
                FreshSave();
                PlayerPrefs.SetInt(CreditsKey, 7);
                PlayerPrefs.Save();
                Assert(!LocalGarage.EnsureStartingAllowance() && LocalGarage.SavedCredits == 7,
                    "a save that already holds a balance is left exactly as it is",
                    ref assertions);
                Assert(LocalGarage.StartingAllowanceSettled,
                    "declining is recorded too, so the question is asked once per save",
                    ref assertions);

                FreshSave();
                PlayerPrefs.SetInt(CreditsKey, 0);
                PlayerPrefs.Save();
                Assert(!LocalGarage.EnsureStartingAllowance() && LocalGarage.SavedCredits == 0,
                    "a save sitting at nought is a player who spent their money, not a new " +
                    "player, and gets no allowance", ref assertions);

                FreshSave();
                PlayerPrefs.SetInt(TestGrantKey, 1);
                PlayerPrefs.Save();
                Assert(!LocalGarage.EnsureStartingAllowance() &&
                       !PlayerPrefs.HasKey(CreditsKey),
                    "a save carrying the old testing grant is not a fresh save and is not " +
                    "topped up", ref assertions);

                // ------------------------------------------- what a run sees, and does not
                FreshSave();
                LocalGarage.EnsureStartingAllowance();
                using (SimulationStore.Isolate())
                {
                    Assert(ClassifiedsMarket.Credits == 0,
                        "an isolated run opens on nought: the player's allowance is in the " +
                        "player's save and a simulation is not handed it", ref assertions);

                    // Thinness stated as behaviour rather than arithmetic, and inside an
                    // isolation so the player's own shop ownership cannot decide the answer.
                    ClassifiedsMarket.Receive(LocalGarage.StartingAllowance);
                    Assert(ClassifiedsMarket.Credits == LocalGarage.StartingAllowance,
                        "the run's own balance is the allowance for this check", ref assertions);
                    Assert(!ClassifiedsMarket.BuyMechanicShop() &&
                           !ClassifiedsMarket.OwnsShop &&
                           ClassifiedsMarket.Credits == LocalGarage.StartingAllowance,
                        "the opening balance is refused at the mechanic shop and charged " +
                        "nothing for the refusal", ref assertions);
                    Assert(ClassifiedsMarket.PartPrice(0) + ClassifiedsMarket.LaborPrice(0) <=
                           LocalGarage.StartingAllowance,
                        "the opening balance covers the cheapest part fitted, or a new player " +
                        "can do nothing at all with it", ref assertions);
                }

                Assert(LocalGarage.SavedCredits == LocalGarage.StartingAllowance &&
                       ClassifiedsMarket.Credits == LocalGarage.StartingAllowance,
                    "the player's allowance is untouched by what the run did", ref assertions);

                Debug.Log("DRIP_KINGS_ALLOWANCE_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_ALLOWANCE_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                Restore(CreditsKey, hadCredits, savedCredits);
                Restore(AllowanceKey, hadAllowance, savedAllowance);
                Restore(TestGrantKey, hadTestGrant, savedTestGrant);
                PlayerPrefs.Save();
            }
        }

        /// <summary>A save that has never held a credit: no balance, neither grant recorded.</summary>
        private static void FreshSave()
        {
            PlayerPrefs.DeleteKey(CreditsKey);
            PlayerPrefs.DeleteKey(AllowanceKey);
            PlayerPrefs.DeleteKey(TestGrantKey);
            PlayerPrefs.Save();
        }

        private static void Restore(string key, bool existed, int value)
        {
            if (existed) PlayerPrefs.SetInt(key, value);
            else PlayerPrefs.DeleteKey(key);
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
