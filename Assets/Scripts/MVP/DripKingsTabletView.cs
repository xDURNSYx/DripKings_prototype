using System;
using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>
    /// A single offline tablet launcher for the existing simulated marketplace.
    /// Apps share the same local inventory/credit balance; none contacts a real store.
    ///
    /// This half owns the state and is headless on purpose: the smoke tests drive it on a
    /// bare GameObject, and the screens in DripKingsTabletView.Ui.cs only read it.
    /// </summary>
    public sealed partial class DripKingsTabletView : MonoBehaviour
    {
        public enum App { Home, DBay, DepBoys, DAutoZone, Jobs, Gazette }

        /// <summary>
        /// What D-BAY is showing. The paper now carries cars as well as parts and the screen
        /// has room for one list at a time, so the app has two pages rather than a longer
        /// one: the part rows run from 340 to 533 and the footer note sits at 543, which
        /// leaves no vertical space for a second list underneath.
        ///
        /// A property rather than a private field, deliberately. Every run on this queue that
        /// went looking for a player's choice found it in a private field on a
        /// <see cref="MonoBehaviour"/> — unreachable by the batch gate, so nothing had ever
        /// covered it. This one is readable, and <see cref="OpenDBaySection"/> is the only way
        /// to set it, which is what lets the suite drive it headless.
        ///
        /// Not saved. A section is where a player is standing this minute, not a decision
        /// about their game, and <see cref="TrackCatalog"/> exists for the kind that is.
        /// </summary>
        public enum DBaySection { Parts, Cars }

        public App CurrentApp { get; private set; } = App.Home;
        public bool AtHome => CurrentApp == App.Home;

        /// <summary>
        /// Which D-BAY page is in view. Parts by default, which is the page this app has
        /// always opened on. The reason has changed: cars can now be bought and sold, so
        /// opening here is no longer about hiding a page nobody can act on. It stays because
        /// parts are what a player with no money can still afford to look at.
        /// </summary>
        public DBaySection CurrentSection { get; private set; } = DBaySection.Parts;

        /// <summary>Raised whenever the visible app changes, so the view can rebuild.</summary>
        public event Action Changed;

        private string notice = "All shops are fictional. Purchases use local game credits only.";
        private int selectedPaint = -1;

        public void OpenApp(App app)
        {
            if (!Enum.IsDefined(typeof(App), app)) return;
            CurrentApp = app;
            notice = app == App.Home
                ? "Select an app. Your credits and owned parts work across every shop."
                : "Offline simulator — no real payments, player listings or outside stores.";
            Changed?.Invoke();
        }

        public void GoHome() => OpenApp(App.Home);

        /// <summary>
        /// Turns D-BAY to one of its pages. Refuses a section that is not one and changes
        /// nothing, the same way <see cref="OpenApp"/> refuses an app that is not one: a
        /// caller handing over a value outside the enum has a bug, and quietly showing it
        /// some other page would hide it.
        ///
        /// The notice says what the page is for, because the notice line is the only place
        /// the paper can say what the page can do without writing it into a row that will
        /// outlive the fact. It said cars could not be bought until they could, and said
        /// nobody would take an offer until the selling item made one.
        /// </summary>
        public void OpenDBaySection(DBaySection section)
        {
            if (!Enum.IsDefined(typeof(DBaySection), section)) return;
            CurrentSection = section;
            notice = section == DBaySection.Cars
                ? "Pre-built cars from local sellers. A dealer buys yours back below asking."
                : "Buy local classified parts; seller postings are coming later.";
            Changed?.Invoke();
        }

        private void SetNotice(string message)
        {
            notice = message;
            Changed?.Invoke();
        }
    }
}
