#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DripKings.MVP;
using UnityEditor;
using UnityEngine;

namespace DripKings.EditorTools
{
    /// <summary>
    /// Exercises NPC arrivals and customer identity, restoring every simulation key it touches
    /// so a repeat run stays hermetic and the player's own save survives.
    /// </summary>
    public static class CustomerFlowSmokeTests
    {
        private const string Prefix = "DripKings.Simulation.";
        private const string TrafficKey = Prefix + "TrafficPerDay";
        private const string ReturnChanceKey = Prefix + "ReturnChancePercent";

        private static readonly string[] ScalarKeys =
        {
            Prefix + "CustomerCounter",
            Prefix + "CustomerLastDay",
            Prefix + "RosterCount",
            Prefix + "RosterNext",
            Prefix + "Day",
            TrafficKey,
            ReturnChanceKey
        };

        [MenuItem("Drip Kings/MVP/Run Customer Flow Tests")]
        public static void Run()
        {
            var saved = new Dictionary<string, int>();
            var absent = new List<string>();
            Snapshot(saved, absent);

            int assertions = 0;
            try
            {
                CustomerFlow.Reset();
                PlayerPrefs.DeleteKey(TrafficKey);
                PlayerPrefs.DeleteKey(ReturnChanceKey);
                PlayerPrefs.Save();

                // A clean save knows nobody and has generated no day.
                Assert(CustomerFlow.KnownCustomerCount == 0,
                    "a reset roster knows nobody", ref assertions);
                Assert(CustomerFlow.CustomersEverSeen == 0,
                    "a reset save has minted no customers", ref assertions);
                Assert(CustomerFlow.LastGeneratedDay < SimulationClock.FirstDay,
                    "no day has been generated on a fresh save", ref assertions);
                Assert(CustomerFlow.VisitsFor(1) == 0 && CustomerFlow.FirstSeenDayFor(1) == 0,
                    "an unknown customer has no visits and no first day", ref assertions);
                Assert(CustomerFlow.VisitsFor(0) == 0 && CustomerFlow.VisitsFor(-5) == 0,
                    "an id below the first customer id reads as nobody", ref assertions);

                // The site's traffic figure and return share.
                Assert(CustomerFlow.TrafficPerDay == CustomerFlow.DefaultTrafficPerDay,
                    "an untuned site uses the default traffic figure", ref assertions);
                Assert(CustomerFlow.ReturnChancePercent == CustomerFlow.DefaultReturnChancePercent,
                    "an untuned site uses the default return share", ref assertions);
                Assert(CustomerFlow.SetTrafficPerDay(5) && CustomerFlow.TrafficPerDay == 5,
                    "the traffic figure can be set per site", ref assertions);
                Assert(!CustomerFlow.SetTrafficPerDay(-1) &&
                       !CustomerFlow.SetTrafficPerDay(CustomerFlow.MaxTrafficPerDay + 1) &&
                       CustomerFlow.TrafficPerDay == 5,
                    "a traffic figure out of range is refused and changes nothing", ref assertions);
                Assert(!CustomerFlow.SetReturnChancePercent(-1) &&
                       !CustomerFlow.SetReturnChancePercent(101) &&
                       CustomerFlow.ReturnChancePercent == CustomerFlow.DefaultReturnChancePercent,
                    "a return share out of range is refused and changes nothing", ref assertions);

                // A site nobody visits is a legal setting, not a refusal.
                CustomerFlow.Customer[] arrivals;
                Assert(CustomerFlow.SetTrafficPerDay(0),
                    "zero traffic is a legal figure for a dead site", ref assertions);
                Assert(CustomerFlow.TryGenerateArrivals(1, out arrivals) && arrivals.Length == 0,
                    "a site with no traffic generates a day with nobody in it", ref assertions);
                Assert(CustomerFlow.LastGeneratedDay == 1 && CustomerFlow.CustomersEverSeen == 0,
                    "an empty day still counts as generated and mints nobody", ref assertions);

                // Arrivals carry a need from the catalog and an identity of their own.
                CustomerFlow.SetTrafficPerDay(5);
                CustomerFlow.SetReturnChancePercent(0);
                Assert(CustomerFlow.TryGenerateArrivals(2, out arrivals) && arrivals.Length == 5,
                    "the traffic figure sets how many customers arrive", ref assertions);

                bool allNew = true, needsInRange = true, firstSeenIsToday = true, idsValid = true;
                var distinct = new HashSet<int>();
                foreach (CustomerFlow.Customer customer in arrivals)
                {
                    if (customer.VisitCount != 1 || customer.IsReturning) allNew = false;
                    if (customer.NeedIndex < 0 || customer.NeedIndex >= ClassifiedsMarket.PartCount)
                        needsInRange = false;
                    if (customer.FirstSeenDay != 2) firstSeenIsToday = false;
                    if (!customer.IsValid) idsValid = false;
                    distinct.Add(customer.Id);
                }
                Assert(allNew, "with no return share every arrival is a first visit", ref assertions);
                Assert(needsInRange, "every need is drawn from the parts catalog", ref assertions);
                Assert(firstSeenIsToday,
                    "a new customer's first day is the day it arrived", ref assertions);
                Assert(idsValid && distinct.Count == 5,
                    "every arrival carries its own persistent id", ref assertions);
                Assert(CustomerFlow.CustomersEverSeen == 5 && CustomerFlow.KnownCustomerCount == 5,
                    "five new customers are minted and remembered", ref assertions);
                Assert(CustomerFlow.VisitsFor(arrivals[0].Id) == 1,
                    "the visit is recorded against the customer, not a counter", ref assertions);
                Assert(arrivals[0].Label.StartsWith("c_") && arrivals[0].Label.Length >= 6,
                    "an id reads the way the CSV writes it", ref assertions);

                int mintedSoFar = CustomerFlow.CustomersEverSeen;

                // A day's arrivals are generated once, so a metric cannot be doubled by a re-step.
                CustomerFlow.Customer[] refused;
                Assert(!CustomerFlow.TryGenerateArrivals(2, out refused) && refused.Length == 0,
                    "the same day cannot be generated twice", ref assertions);
                Assert(!CustomerFlow.TryGenerateArrivals(1, out refused),
                    "a day already behind the marker cannot be generated again", ref assertions);
                Assert(!CustomerFlow.TryGenerateArrivals(0, out refused) &&
                       !CustomerFlow.TryGenerateArrivals(-4, out refused),
                    "a day before the first day is refused", ref assertions);
                Assert(CustomerFlow.LastGeneratedDay == 2 &&
                       CustomerFlow.CustomersEverSeen == mintedSoFar,
                    "a refused day mints nobody and moves nothing", ref assertions);

                // A repeat visit is distinguishable from a new one, which is the point of the item.
                CustomerFlow.SetReturnChancePercent(100);
                Assert(CustomerFlow.TryGenerateArrivals(3, out arrivals) && arrivals.Length == 5,
                    "a later day generates its own arrivals", ref assertions);

                bool allReturning = true, keptFirstDay = true;
                foreach (CustomerFlow.Customer customer in arrivals)
                {
                    if (!customer.IsReturning || customer.VisitCount < 2) allReturning = false;
                    if (customer.FirstSeenDay != 2) keptFirstDay = false;
                }
                Assert(allReturning,
                    "a full return share brings back customers already known", ref assertions);
                Assert(keptFirstDay,
                    "a returning customer keeps the day it was first seen", ref assertions);
                Assert(CustomerFlow.CustomersEverSeen == mintedSoFar,
                    "a returning customer mints no new id", ref assertions);
                // The recorded total can exceed this visit's count: a small roster can hand the
                // same customer two slots in one day, which is a second visit, not a new one.
                Assert(CustomerFlow.VisitsFor(arrivals[0].Id) >= arrivals[0].VisitCount &&
                       arrivals[0].VisitCount >= 2,
                    "repeat visits accumulate against one id", ref assertions);

                // With nobody to come back, a full return share still has to mint customers.
                CustomerFlow.Reset();
                CustomerFlow.SetReturnChancePercent(100);
                CustomerFlow.SetTrafficPerDay(3);
                Assert(CustomerFlow.TryGenerateArrivals(1, out arrivals) && arrivals.Length == 3,
                    "an empty roster still generates a day", ref assertions);
                bool mintedAnyway = true;
                foreach (CustomerFlow.Customer customer in arrivals)
                    if (!customer.IsValid || customer.VisitCount != 1) mintedAnyway = false;
                Assert(mintedAnyway,
                    "with nobody to return, every arrival is a new customer", ref assertions);

                // The same day replays identically, so a tuning run is reproducible.
                CustomerFlow.Reset();
                CustomerFlow.SetTrafficPerDay(12);
                CustomerFlow.SetReturnChancePercent(0);
                CustomerFlow.Customer[] firstPass;
                Assert(CustomerFlow.TryGenerateArrivals(7, out firstPass) && firstPass.Length == 12,
                    "a day of arrivals is generated for the replay check", ref assertions);

                CustomerFlow.Reset();
                CustomerFlow.Customer[] replay;
                Assert(CustomerFlow.TryGenerateArrivals(7, out replay) && replay.Length == 12,
                    "the same day generates again after a reset", ref assertions);

                bool identical = firstPass.Length == replay.Length;
                for (int i = 0; identical && i < firstPass.Length; i++)
                    if (firstPass[i].Id != replay[i].Id ||
                        firstPass[i].NeedIndex != replay[i].NeedIndex) identical = false;
                Assert(identical,
                    "the same day and the same state replay identically", ref assertions);

                bool needsVary = false;
                for (int i = 1; i < firstPass.Length; i++)
                    if (firstPass[i].NeedIndex != firstPass[0].NeedIndex) needsVary = true;
                Assert(needsVary, "needs vary across a day's arrivals", ref assertions);

                // Arrivals are per day, so the clock is what opens the next set.
                CustomerFlow.Reset();
                SimulationClock.Reset();
                CustomerFlow.SetTrafficPerDay(2);
                Assert(CustomerFlow.TryGenerateArrivalsForToday(out arrivals) && arrivals.Length == 2,
                    "today's arrivals come from the clock", ref assertions);
                Assert(CustomerFlow.LastGeneratedDay == SimulationClock.Day,
                    "the generated marker follows the clock", ref assertions);
                Assert(!CustomerFlow.TryGenerateArrivalsForToday(out refused),
                    "today cannot be generated twice without advancing the clock", ref assertions);
                Assert(SimulationClock.AdvanceDay() &&
                       CustomerFlow.TryGenerateArrivalsForToday(out arrivals) && arrivals.Length == 2,
                    "advancing the day opens the next set of arrivals", ref assertions);

                // Identity only. Selling to these customers is a later item.
                int credits = ClassifiedsMarket.Credits;
                int stock = ClassifiedsMarket.ShopStock(0);
                Assert(SimulationClock.AdvanceDay() &&
                       CustomerFlow.TryGenerateArrivalsForToday(out arrivals) &&
                       ClassifiedsMarket.Credits == credits &&
                       ClassifiedsMarket.ShopStock(0) == stock,
                    "a customer arriving moves no credits and takes no stock", ref assertions);

                int knownId = arrivals.Length > 0 ? arrivals[0].Id : CustomerFlow.FirstCustomerId;
                CustomerFlow.Reset();
                Assert(CustomerFlow.KnownCustomerCount == 0 && CustomerFlow.CustomersEverSeen == 0,
                    "a reset forgets every customer", ref assertions);
                Assert(CustomerFlow.VisitsFor(knownId) == 0,
                    "a reset clears the recorded visits with them", ref assertions);
                Assert(CustomerFlow.LastGeneratedDay < SimulationClock.FirstDay,
                    "a reset reopens day one for generation", ref assertions);

                Debug.Log("DRIP_KINGS_CUSTOMERS_PASS: " + assertions + " assertions passed");
            }
            catch (Exception exception)
            {
                Debug.LogError("DRIP_KINGS_CUSTOMERS_FAIL: " + exception);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                throw;
            }
            finally
            {
                CustomerFlow.Reset();
                Restore(saved, absent);
            }
        }

        private static void Snapshot(Dictionary<string, int> saved, List<string> absent)
        {
            foreach (string key in ScalarKeys) Capture(key, saved, absent);
            for (int slot = 0; slot < CustomerFlow.MaxRosterSize; slot++)
            {
                string slotKey = Prefix + "Roster." + slot;
                Capture(slotKey, saved, absent);
                int id = PlayerPrefs.GetInt(slotKey, 0);
                if (id < CustomerFlow.FirstCustomerId) continue;
                Capture(Prefix + "Customer." + id + ".Visits", saved, absent);
                Capture(Prefix + "Customer." + id + ".FirstSeen", saved, absent);
                // Reset forgets a customer's reputation along with its visits, so that key has
                // to be snapshotted here too or a test pass would take it off the real save.
                Capture(Prefix + "Customer." + id + ".Reputation", saved, absent);
            }
        }

        private static void Capture(string key, Dictionary<string, int> saved, List<string> absent)
        {
            if (PlayerPrefs.HasKey(key)) saved[key] = PlayerPrefs.GetInt(key, 0);
            else absent.Add(key);
        }

        private static void Restore(Dictionary<string, int> saved, List<string> absent)
        {
            foreach (KeyValuePair<string, int> pair in saved)
                PlayerPrefs.SetInt(pair.Key, pair.Value);
            foreach (string key in absent)
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        private static void Assert(bool condition, string message, ref int total)
        {
            if (!condition) throw new InvalidOperationException(message);
            total++;
        }
    }
}
#endif
