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

        public App CurrentApp { get; private set; } = App.Home;
        public bool AtHome => CurrentApp == App.Home;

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

        private void SetNotice(string message)
        {
            notice = message;
            Changed?.Invoke();
        }
    }
}
