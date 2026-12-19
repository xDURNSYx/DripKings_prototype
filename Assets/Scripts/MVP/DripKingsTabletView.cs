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

        /// <summary>
        /// What DK JOBS is showing. The app now carries two unrelated things — the day-work
        /// board, which pays today, and the standing positions, which are an application and
        /// a shop for sale — and the page has room for three rows, not five. Two pages rather
        /// than a longer one, exactly as D-BAY split when the paper took on cars.
        ///
        /// Not saved, for the same reason a D-BAY section is not: it is where a player is
        /// standing this minute, not a decision about their game.
        ///
        /// <para>A third page now, for the forecourt's pumps. The careers page sells the
        /// station on a row that is already two rows in one, and the page runs out at the
        /// footer rule with no fourth row to have - so the one control the business has could
        /// not go there without pushing something off the bottom of the slate. The same
        /// measurement that split D-BAY, DK JOBS and DEP BOYS before it.</para>
        /// </summary>
        public enum JobsSection { DayWork, Careers, Pumps }

        /// <summary>
        /// What DEP BOYS is showing: the fitting counter it has always been, or the bodywork
        /// counter the damage item added.
        ///
        /// Two pages rather than one longer one, for the reason the other two split and this
        /// time measured rather than guessed: the paint row sits at 337 and three part rows
        /// run to 561, while the footer rule is at 572. There was no fourth row to have, so a
        /// repair bill squeezed onto this page would have had to push the paint row or the
        /// parts off the bottom of the slate.
        ///
        /// Not saved, like the other two: it is where a player is standing this minute.
        /// </summary>
        public enum ServiceSection { Fitting, Bodywork }

        public App CurrentApp { get; private set; } = App.Home;
        public bool AtHome => CurrentApp == App.Home;

        /// <summary>
        /// Which D-BAY page is in view. Parts by default, which is the page this app has
        /// always opened on. The reason has changed: cars can now be bought and sold, so
        /// opening here is no longer about hiding a page nobody can act on. It stays because
        /// parts are what a player with no money can still afford to look at.
        /// </summary>
        public DBaySection CurrentSection { get; private set; } = DBaySection.Parts;

        /// <summary>
        /// Which DK JOBS page is in view. The day-work board, because it is the page that
        /// pays today: a broke player sent here by a cue is looking for a round, not for a
        /// shop they cannot afford.
        /// </summary>
        public JobsSection CurrentJobsSection { get; private set; } = JobsSection.DayWork;

        /// <summary>
        /// Which DEP BOYS page is in view. The fitting counter, because that is the page this
        /// app has always opened on and the one a player arrives at holding a part. A car
        /// with nothing wrong with it is the usual case, so opening on a bill of nought would
        /// be opening on an empty page.
        /// </summary>
        public ServiceSection CurrentServiceSection { get; private set; } = ServiceSection.Fitting;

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

        /// <summary>
        /// Turns DK JOBS to one of its pages. Refuses a section that is not one and changes
        /// nothing, exactly as <see cref="OpenDBaySection"/> does: a caller handing over a
        /// value outside the enum has a bug, and quietly showing some other page would hide
        /// it. The notice says what the page is for, which is the only place the app can say
        /// it without writing it into a row that will outlive the fact.
        /// </summary>
        public void OpenJobsSection(JobsSection section)
        {
            if (!Enum.IsDefined(typeof(JobsSection), section)) return;
            CurrentJobsSection = section;
            notice = NoticeFor(section);
            Changed?.Invoke();
        }

        /// <summary>
        /// Turns DEP BOYS to one of its pages. Refuses a section that is not one and changes
        /// nothing, exactly as the other two do.
        ///
        /// The bodywork notice is read off <see cref="CarRepair"/> rather than written here,
        /// so what the counter says about this car - a quote, or that there is nothing to put
        /// right - cannot disagree with what the page below it draws.
        /// </summary>
        public void OpenServiceSection(ServiceSection section)
        {
            if (!Enum.IsDefined(typeof(ServiceSection), section)) return;
            CurrentServiceSection = section;
            notice = section == ServiceSection.Bodywork
                ? BodyworkNotice
                : "Paint and part fitting. Labour is free once you own the shop.";
            Changed?.Invoke();
        }

        /// <summary>
        /// What each DK JOBS page says it is for, in one line.
        ///
        /// <para>A switch rather than a conditional pair, now that there are three pages: the
        /// pumps line is read off <see cref="GasStation"/> rather than written here, so the
        /// notice and the page below it cannot disagree about what the forecourt is asking -
        /// the habit <see cref="BodyworkNotice"/> set.</para>
        /// </summary>
        public static string NoticeFor(JobsSection section)
        {
            switch (section)
            {
                case JobsSection.Careers:
                    return "Standing positions and businesses for sale. These do not pay today.";
                case JobsSection.Pumps:
                    return GasStation.OwnsStation
                        ? GasStation.PumpPriceNotice
                        : "The forecourt's own page. The station is listed for sale on CAREERS.";
                default:
                    return DayWork.BoardNotice;
            }
        }

        /// <summary>
        /// What the bodywork counter says about the car the player is in: the quote, or the
        /// reason there is no quote to give. One sentence, built from the repair model so the
        /// notice and the page agree.
        /// </summary>
        public static string BodyworkNotice
        {
            get
            {
                string id = CarOwnership.ActiveCarId;
                if (!CarRepair.NeedsRepair(id))
                    return "Bodywork and panel work. Nothing to put right on this car.";
                if (!CarRepair.WorthMending(id))
                    return "Bodywork on " + CarOwnership.NameOf(id) + ": " +
                           CarRepair.WhyNoRepair(id);
                return "Bodywork on " + CarOwnership.NameOf(id) + ": " +
                       CarRepair.BillLine(id) + ".";
            }
        }

        /// <summary>
        /// How an app is named on its tile and in its own header.
        ///
        /// <para>Exists so the batch gate can hold <see cref="DayNightCycle"/> and this
        /// launcher to each other, the same way <c>DripKingsMenuController.HubLaneNames</c>
        /// does for the hub: a lane this build can reach has a route a player can press, and
        /// a lane that is only on the queue has none. Day work is read off the paper rather
        /// than driven to, so its route is a tile here, and the gate can now see that — a
        /// screen cannot be walked in batch mode, but the names it draws from can.</para>
        ///
        /// <para>Spelled once. These were four literals inside the launcher and would have
        /// been compared against a copy of themselves, with the gate passing while the screen
        /// said something else — the drift the hub's own name list was written to stop.</para>
        /// </summary>
        public static string AppTitle(App app)
        {
            switch (app)
            {
                case App.DBay: return "D-BAY";
                case App.DepBoys: return "DEP BOYS";
                case App.DAutoZone: return "DAUTO ZONE";
                case App.Jobs: return "DK JOBS";
                case App.Gazette: return "DK GAZETTE";
                default: return "HOME";
            }
        }

        /// <summary>The line under an app's name on its tile.</summary>
        public static string AppSubtitle(App app)
        {
            switch (app)
            {
                case App.DBay: return "Classifieds & marketplace";
                case App.DepBoys: return "Mechanic service & paint";
                case App.DAutoZone: return "Auto parts & upgrades";
                case App.Jobs: return "Day work, jobs & shops for sale";
                case App.Gazette: return "Community news & events";
                default: return "Your apps";
            }
        }

        private void SetNotice(string message)
        {
            notice = message;
            Changed?.Invoke();
        }
    }
}
