#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>Exercises the local classified ledger while restoring every existing player save key.</summary>
    public static class ClassifiedsSmokeTests
    {
        private struct SavedValue
        {
            public bool Existed;
            public int Value;
        }

        [MenuItem("Drip Kings/MVP/Run Newspaper Commerce Tests")]
        public static void Run()
        {
            var keys = new List<string>
            {
                "DripKings.MVP.Credits",
                "DripKings.MVP.Color",
                "DripKings.Classifieds.MechanicShop",
                "DripKings.Classifieds.MechanicApplication"
            };
            // The odometer, because labour is now priced off it. This suite is the last one
            // that still works against the player's own PlayerPrefs rather than an isolated
            // store, and the skill item is what turned that from a style difference into a
            // hazard: an owner's real save carrying a few hundred miles would make every
            // labour charge below read as nought and fail this suite on their machine and
            // nowhere else. Named through MechanicSkill.Keys() rather than spelled, so the
            // next key the odometer gains is restored without this list being edited again.
            keys.AddRange(MechanicSkill.Keys());
            for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
            {
                keys.Add("DripKings.Classifieds.PartOwned." + i);
                keys.Add("DripKings.Classifieds.PartInstalled." + i);
                keys.Add("DripKings.Classifieds.ShopStock." + i);
            }

            var snapshot = new Dictionary<string, SavedValue>();
            foreach (string key in keys)
                snapshot[key] = new SavedValue
                {
                    Existed = PlayerPrefs.HasKey(key),
                    Value = PlayerPrefs.GetInt(key, 0)
                };

            int assertions = 0;
            try
            {
                foreach (string key in keys) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.SetInt("DripKings.MVP.Credits", 200);
                PlayerPrefs.Save();

                Assert(ClassifiedsMarket.PartCount == 3, "catalog has three real listings", ref assertions);
                Assert(!ClassifiedsMarket.BuyPart(-1) && !ClassifiedsMarket.PayToInstall(99),
                    "invalid listing rejected", ref assertions);
                Assert(ClassifiedsMarket.BuyPart(0), "buy intake", ref assertions);
                Assert(ClassifiedsMarket.Credits == 140 && ClassifiedsMarket.OwnsPart(0),
                    "purchase debits balance and persists ownership", ref assertions);
                Assert(!ClassifiedsMarket.BuyPart(0) && ClassifiedsMarket.Credits == 140,
                    "duplicate purchase cannot charge again", ref assertions);
                Assert(!ClassifiedsMarket.PayToInstall(1), "cannot install an unowned part", ref assertions);
                Assert(ClassifiedsMarket.PayToInstall(0), "hire mechanic to install intake", ref assertions);
                Assert(ClassifiedsMarket.Credits == 120 && ClassifiedsMarket.InstalledPart(0),
                    "labor paid and installation persists", ref assertions);
                Assert(!ClassifiedsMarket.PayToInstall(0) && ClassifiedsMarket.Credits == 120,
                    "duplicate labor payment rejected", ref assertions);
                Assert(ClassifiedsMarket.BuyPart(1) && ClassifiedsMarket.Credits == 35,
                    "second item purchased", ref assertions);
                Assert(!ClassifiedsMarket.BuyPart(2) && ClassifiedsMarket.Credits == 35,
                    "unaffordable part does not charge", ref assertions);
                Assert(!ClassifiedsMarket.BuyMechanicShop(),
                    "unaffordable shop cannot be owned", ref assertions);
                Assert(ClassifiedsMarket.ApplyForMechanicJob() &&
                       ClassifiedsMarket.MechanicApplicationSent, "job application saved", ref assertions);
                Assert(!ClassifiedsMarket.ApplyForMechanicJob(),
                    "duplicate application rejected", ref assertions);

                PlayerPrefs.SetInt("DripKings.MVP.Credits", 600);
                PlayerPrefs.Save();
                Assert(ClassifiedsMarket.BuyMechanicShop() &&
                       ClassifiedsMarket.Credits == 100 && ClassifiedsMarket.OwnsShop,
                    "shop purchase costs 500 and saves ownership", ref assertions);
                Assert(!ClassifiedsMarket.BuyMechanicShop(),
                    "cannot purchase shop twice", ref assertions);
                Assert(ClassifiedsMarket.PartPrice(2) == 83 &&
                       ClassifiedsMarket.LaborPrice(2) == 0,
                    "shop unlocks wholesale prices and installation skill", ref assertions);
                Assert(ClassifiedsMarket.BuyPart(2) && ClassifiedsMarket.Credits == 17,
                    "wholesale price applied", ref assertions);
                // Was "owned shop installs for zero labor charge" against this listing, which
                // it can no longer be: listing 2 is for another body, and the wrong-part item
                // made that a refusal rather than a label. The zero-labour property is still
                // covered below, on the listing this car can actually take. What is asserted
                // here instead is the half of the item that costs money: the purchase went
                // through at the wholesale price and the fitting will not.
                Assert(!ClassifiedsMarket.PayToInstall(2) &&
                       ClassifiedsMarket.Credits == 17 && !ClassifiedsMarket.InstalledPart(2),
                    "a part bought for another body cannot be fitted, and the refusal charges " +
                    "nothing", ref assertions);
                Assert(!ClassifiedsMarket.BuyPart(2) && ClassifiedsMarket.Credits == 17,
                    "discounted duplicate purchase rejected", ref assertions);

                // Shop shelf stock is a count and is held apart from the player's own parts.
                Assert(ClassifiedsMarket.ShopStock(0) == 0 && ClassifiedsMarket.ShopStock(-1) == 0,
                    "shelf starts empty and an invalid listing holds nothing", ref assertions);
                Assert(ClassifiedsMarket.Restock(0, 4) && ClassifiedsMarket.ShopStock(0) == 4,
                    "restocking adds a quantity", ref assertions);
                Assert(!ClassifiedsMarket.Restock(0, 0) && !ClassifiedsMarket.Restock(0, -3) &&
                       ClassifiedsMarket.ShopStock(0) == 4,
                    "restock rejects a non-positive quantity", ref assertions);
                Assert(!ClassifiedsMarket.Restock(0, ClassifiedsMarket.MaxShopStockPerListing) &&
                       ClassifiedsMarket.ShopStock(0) == 4,
                    "restock refuses to pass the per-listing cap", ref assertions);
                Assert(ClassifiedsMarket.Restock(0, 2) && ClassifiedsMarket.ShopStock(0) == 6,
                    "stock accumulates rather than toggling", ref assertions);
                Assert(ClassifiedsMarket.TryTakeFromStock(0, 2) && ClassifiedsMarket.ShopStock(0) == 4,
                    "taking stock decrements the shelf", ref assertions);
                Assert(ClassifiedsMarket.TryTakeFromStock(0) && ClassifiedsMarket.ShopStock(0) == 3,
                    "taking stock removes one unit by default", ref assertions);
                Assert(!ClassifiedsMarket.TryTakeFromStock(0, 99) && ClassifiedsMarket.ShopStock(0) == 3,
                    "cannot take more stock than the shelf holds", ref assertions);
                Assert(ClassifiedsMarket.OwnsPart(0) && ClassifiedsMarket.InstalledPart(0) &&
                       ClassifiedsMarket.Credits == 17,
                    "shelf movements leave ownership, installation and credits alone", ref assertions);
                Assert(ClassifiedsMarket.OwnsPart(1) && ClassifiedsMarket.ShopStock(1) == 0,
                    "owning a part does not stock the shelf", ref assertions);
                Assert(ClassifiedsMarket.Restock(2, 1) && !ClassifiedsMarket.BuyPart(2) &&
                       ClassifiedsMarket.ShopStock(2) == 1,
                    "shelf stock does not re-grant an already owned part", ref assertions);
                ClassifiedsMarket.ClearShopStock();
                Assert(ClassifiedsMarket.ShopStock(0) == 0 && ClassifiedsMarket.ShopStock(2) == 0 &&
                       ClassifiedsMarket.OwnsPart(0) && ClassifiedsMarket.OwnsPart(2),
                    "clearing the shelf empties every listing and keeps player parts", ref assertions);

                // Credits can flow in as well as out.
                Assert(ClassifiedsMarket.Receive(0) && ClassifiedsMarket.Credits == 17,
                    "receiving nothing is allowed and moves no credits", ref assertions);
                Assert(!ClassifiedsMarket.Receive(-5) && ClassifiedsMarket.Credits == 17,
                    "a negative receipt is refused", ref assertions);
                Assert(ClassifiedsMarket.Receive(33) && ClassifiedsMarket.Credits == 50,
                    "a receipt credits the balance", ref assertions);
                Assert(ClassifiedsMarket.Receive(10) && ClassifiedsMarket.Receive(5) &&
                       ClassifiedsMarket.Credits == 65,
                    "receipts accumulate", ref assertions);
                Assert(PlayerPrefs.GetInt("DripKings.MVP.Credits", 0) == 65,
                    "a receipt persists to the same credits key that spending uses", ref assertions);
                Assert(!ClassifiedsMarket.Receive(int.MaxValue) && ClassifiedsMarket.Credits == 65,
                    "a receipt that would overflow the balance is refused outright", ref assertions);
                Assert(ClassifiedsMarket.PayToInstall(1) && ClassifiedsMarket.Credits == 65,
                    "the spend path still clears after a receipt", ref assertions);

                // Fitment on the catalogue: that every entry states one, that the two reads
                // agree, and that every stated value has words for a player. What a fitment
                // means against a particular car - and the purchase, refusal and resale that
                // follow from it - is the FITMENT suite's, not this one's.
                //
                // The two assertions that have always mattered are still the ones that are not
                // about any particular value: that no entry may be Unknown, and that an index
                // which is not a listing lands on Unknown instead of silently reporting that it
                // fits every car.
                int creditsBeforeFitment = ClassifiedsMarket.Credits;
                bool anyUniversal = false;
                bool anySpecific = false;
                for (int i = 0; i < ClassifiedsMarket.PartCount; i++)
                {
                    ClassifiedsMarket.PartFitment fitment = ClassifiedsMarket.GetPart(i).Fitment;
                    Assert(fitment != ClassifiedsMarket.PartFitment.Unknown,
                        "listing " + i + " states a fitment", ref assertions);
                    Assert(ClassifiedsMarket.FitmentOf(i) == fitment,
                        "listing " + i + " reports one fitment through both reads", ref assertions);
                    Assert(!string.IsNullOrEmpty(ClassifiedsMarket.FitmentLabel(i)),
                        "listing " + i + " has words for what it fits", ref assertions);
                    if (fitment == ClassifiedsMarket.PartFitment.Anything) anyUniversal = true;
                    else anySpecific = true;
                }
                // The catalogue is not grown by the wrong-part item, so the only thing making
                // a wrong purchase reachable at all is that these three listings do not all
                // say the same thing. A catalogue that drifted back to all-universal would
                // leave every assertion in the FITMENT suite passing against a game in which
                // the mistake could not be made.
                Assert(anyUniversal && anySpecific,
                    "the catalogue carries both a universal listing and one for a single body, " +
                    "or no wrong part can be bought in the game at all", ref assertions);
                Assert(ClassifiedsMarket.FitmentOf(-1) == ClassifiedsMarket.PartFitment.Unknown &&
                       ClassifiedsMarket.FitmentOf(ClassifiedsMarket.PartCount) ==
                           ClassifiedsMarket.PartFitment.Unknown,
                    "an index that is not a listing has unknown fitment", ref assertions);
                Assert(ClassifiedsMarket.GetPart(-1).Fitment == ClassifiedsMarket.PartFitment.Unknown,
                    "a defaulted part does not claim to fit every car", ref assertions);
                Assert((int)ClassifiedsMarket.PartFitment.Unknown == 0,
                    "unknown is the zero value, which is where a defaulted part lands", ref assertions);
                Assert(ClassifiedsMarket.FitmentLabel(-1) == string.Empty,
                    "an index that is not a listing reads as nothing", ref assertions);
                Assert(ClassifiedsMarket.Credits == creditsBeforeFitment &&
                       ClassifiedsMarket.OwnsPart(0) && ClassifiedsMarket.PartCount == 3,
                    "reading fitment moves no credits and changes no listing", ref assertions);

                Debug.Log("DRIP_KINGS_CLASSIFIEDS_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_CLASSIFIEDS_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                foreach (var item in snapshot)
                {
                    if (item.Value.Existed) PlayerPrefs.SetInt(item.Key, item.Value.Value);
                    else PlayerPrefs.DeleteKey(item.Key);
                }
                PlayerPrefs.Save();
            }
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
