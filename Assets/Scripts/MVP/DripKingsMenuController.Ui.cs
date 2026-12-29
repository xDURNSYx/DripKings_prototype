using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DripKings.MVP
{
    /// <summary>
    /// The UGUI half of the menu: chrome and one screen per <see cref="Page"/>, rebuilt on
    /// demand. Logic (timescale, scene loading, save purchases) stays in
    /// DripKingsMenuController; this file only draws it and routes clicks back.
    ///
    /// Screens are rebuilt rather than bound field-by-field because every screen is small
    /// and fully described by save data, so a rebuild cannot go stale.
    /// </summary>
    public sealed partial class DripKingsMenuController
    {
        private const float DesignWidth = 1280f;
        private const float DesignHeight = 720f;

        private Canvas menuCanvas;
        private RectTransform menuFrame;
        private RectTransform pageRoot;
        private GameObject backdropRoot;
        private GameObject brandRoot;
        private RectTransform overlayRoot;
        private int renderedPage = int.MinValue;
        private bool uiDirty = true;

        private void BuildMenuUi()
        {
            menuCanvas = DripKingsUi.CreateCanvas(transform, "Drip Kings UI", 100);
            DripKingsUi.EnsureEventSystem(menuCanvas.transform);

            backdropRoot = BuildBackdrop(menuCanvas.transform).gameObject;

            menuFrame = DripKingsUi.Anchor(menuCanvas.transform, "Frame",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(DesignWidth, DesignHeight));

            brandRoot = BuildBrand(menuFrame).gameObject;

            pageRoot = DripKingsUi.Fill(menuFrame, "Page");
            overlayRoot = DripKingsUi.Fill(menuCanvas.transform, "Overlay");
            overlayRoot.GetComponent<RectTransform>().SetAsLastSibling();

            uiDirty = true;
            renderedPage = int.MinValue;
        }

        /// <summary>
        /// Every destination the hub draws a button for, by the name printed on it: one per
        /// track, then the circuit card, the yard, the garage and the tablet.
        ///
        /// <para>Exists so the batch gate can hold <see cref="DayNightCycle"/> and this screen
        /// to each other - every open lane has a button here, and no planned lane does. A
        /// screen cannot be walked in batch mode, but the list it builds its buttons from can,
        /// so this is the same trick the track suite uses to prove the hub never offers a
        /// course missing from the build. Derived from the same sources the row itself is
        /// built from, not typed out a second time.</para>
        /// </summary>
        public static string[] HubLaneNames()
        {
            var names = new string[TrackCatalog.Count + 4];
            for (int i = 0; i < TrackCatalog.Count; i++)
                names[i] = TrackCatalog.TrackAt(i).DisplayName;
            names[TrackCatalog.Count] = CircuitLaneName;
            names[TrackCatalog.Count + 1] = HangoutLaneName;
            names[TrackCatalog.Count + 2] = GarageLaneName;
            names[TrackCatalog.Count + 3] = TabletLaneName;
            return names;
        }

        // The four non-track buttons, named once. Spelling them here and again in the row the
        // hub draws would be exactly the drift this list exists to catch, with the gate
        // comparing one copy against the other and passing while the screen said something
        // else. The track names already come from the catalogue for the same reason.
        //
        // CIRCUIT and THE HANGOUT must read exactly as their lanes in DayNightCycle name
        // themselves: that is the string the gate matches a lane against, and a lane with no
        // matching route is either a feature with no door or a door onto nothing.
        private const string CircuitLaneName = "CIRCUIT";
        private const string HangoutLaneName = "THE HANGOUT";
        private const string GarageLaneName = "GARAGE";
        private const string TabletLaneName = "TABLET";

        /// <summary>
        /// A lane button's font size, shrunk to whatever the caption needs to fit in the width
        /// the row has left.
        ///
        /// <para>The row learned to shrink its button widths last run, when five fixed 250-wide
        /// buttons came to 1354 against a 1280 frame. A sixth makes each one 167 wide, and the
        /// caption is the same bug one level down: THE HANGOUT at 27 point overruns 167 and the
        /// label does not wrap, so it would be clipped on both ends. Derived per caption rather
        /// than lowered for everyone, so short names keep the size they have always had and the
        /// next lane added costs no layout edit either.</para>
        /// </summary>
        private static int LaneFontSize(string caption, float width)
        {
            const int preferred = 27;
            const int smallest = 14;
            if (string.IsNullOrEmpty(caption)) return preferred;
            // 20 is Decorate's horizontal padding; 0.58 is the bold face's average advance as a
            // fraction of its point size, which is close enough for a cap-height caption.
            int fits = Mathf.FloorToInt((width - 20f) / (caption.Length * 0.58f));
            return Mathf.Clamp(fits, smallest, preferred);
        }

        /// <summary>Ask for a rebuild at end of frame; safe to call from a button handler.</summary>
        private void MarkUiDirty()
        {
            uiDirty = true;
        }

        private void UpdateUi()
        {
            if (menuCanvas == null) return;
            if (!uiDirty && renderedPage == (int)page) return;

            uiDirty = false;
            renderedPage = (int)page;
            Rebuild();
        }

        private void Rebuild()
        {
            bool chrome = page != Page.Race;
            if (backdropRoot != null) backdropRoot.SetActive(chrome);
            if (brandRoot != null) brandRoot.SetActive(chrome);

            ClearChildren(pageRoot);
            ClearChildren(overlayRoot);

            switch (page)
            {
                case Page.Title: BuildTitlePage(); break;
                case Page.Hub: BuildHubPage(); break;
                case Page.Garage: BuildGaragePage(); break;
                case Page.Circuit: BuildCircuitPage(); break;
                case Page.Hangout: BuildHangoutPage(); break;
                case Page.Wager: BuildWagerPage(); break;
                case Page.PinkSlip: BuildPinkSlipPage(); break;
                case Page.Newspaper: BuildTabletPage(); break;
                case Page.Race: BuildRaceOverlay(); break;
            }
        }

        private static void ClearChildren(RectTransform root)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject;
                // Deactivate before Destroy: Destroy is deferred to end of frame, and a live
                // child would still draw and swallow clicks until then.
                child.SetActive(false);
                Destroy(child);
            }
        }

        // ----------------------------------------------------------------------- chrome

        private RectTransform BuildBackdrop(Transform parent)
        {
            RectTransform root = DripKingsUi.Fill(parent, "Backdrop");
            StretchImage(root, "Night", DripKingsUi.Night);

            // Evenly spread across whatever the canvas width turns out to be, so the texture
            // reaches both edges instead of stopping at the 1280-wide reference box.
            const int stripes = 24;
            for (int i = 0; i < stripes; i++)
            {
                float t = i / (stripes - 1f);
                RectTransform stripe = DripKingsUi.Anchor(root, "Stripe", new Vector2(t, 0f),
                    new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 0f));
                stripe.anchorMax = new Vector2(t, 1f);
                stripe.sizeDelta = new Vector2(2f, 0f);
                AddImage(stripe, DripKingsUi.Stripe);
            }

            RectTransform topRule = DripKingsUi.Anchor(root, "Top Rule", new Vector2(0f, 1f),
                new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 7f));
            topRule.anchorMax = new Vector2(1f, 1f);
            AddImage(topRule, DripKingsUi.Gold);

            RectTransform footer = DripKingsUi.Anchor(root, "Footer", new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 118f));
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            AddImage(footer, DripKingsUi.Bar);

            RectTransform footerRule = DripKingsUi.Anchor(footer, "Footer Rule",
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f));
            footerRule.anchorMax = new Vector2(1f, 1f);
            AddImage(footerRule, new Color(0.96f, 0.62f, 0.15f, 0.55f));

            // Bottom-anchored inside the bar, as the previous layout had them. Centring them in
            // the bar instead puts them under the tablet's CLOSE button, which also lives here.
            RectTransform production = DripKingsUi.Anchor(footer, "Production",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(60f, 32f),
                new Vector2(740f, 28f));
            DripKingsUi.Label(production,
                "A DURNS PRODUCTION   /   DEVELOP. UNITE. REINVENT. NAVIGATE. SUCCEED.",
                15, DripKingsUi.Muted, TextAlignmentOptions.MidlineLeft, FontStyles.Normal, false);
            RectTransform build = DripKingsUi.Anchor(footer, "Build", new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-60f, 32f), new Vector2(270f, 28f));
            DripKingsUi.Label(build, "LOCAL DEVELOPMENT BUILD", 14, DripKingsUi.Muted,
                TextAlignmentOptions.MidlineRight, FontStyles.Normal, false);

            return root;
        }

        private RectTransform BuildBrand(Transform parent)
        {
            // An empty stretch rect, so children use the same top-left design coordinates as
            // the rest of the screens.
            RectTransform root = DripKingsUi.Fill(parent, "Brand");

            DripKingsUi.Panel(root, "Mark", 58f, 44f, 9f, 95f, DripKingsUi.Gold);

            TextMeshProUGUI drip = DripKingsUi.Label(root, "Drip", 90f, 36f, 400f, 77f, "DRIP",
                72, DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);
            // Measure instead of guessing where DRIP ends, so KINGS always butts up to it.
            // Do not resize the label to its text: it is a stretched child, and sizeDelta on
            // a stretched rect grows it past the parent on both sides and shifts the text.
            drip.ForceMeshUpdate();
            float dripWidth = drip.preferredWidth;

            DripKingsUi.Label(root, "Kings", 90f + dripWidth, 36f, 400f, 77f, "KINGS", 72,
                DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, false);

            DripKingsUi.Label(root, "Tagline", 92f, 111f, 650f, 32f,
                "OWN THE ROAD. BUILD YOUR LEGACY.", 20, DripKingsUi.Muted);
            DripKingsUi.Panel(root, "Brand Rule", 90f, 154f, 1100f, 1f, DripKingsUi.Hairline);

            return root;
        }

        // ----------------------------------------------------------------------- screens

        private void BuildTitlePage()
        {
            DripKingsUi.Label(pageRoot, "Heading", 100f, 205f, 1080f, 62f,
                "WELCOME TO THE STREETS", 40, DripKingsUi.Cream, TextAlignmentOptions.Center,
                FontStyles.Bold);
            DripKingsUi.Label(pageRoot, "Subheading", 130f, 270f, 1020f, 48f,
                "Your race. Your ride. Your story.", 23, DripKingsUi.Muted,
                TextAlignmentOptions.Center);
            DripKingsUi.TextButton(pageRoot, "Start", 450f, 358f, 380f, 86f, "START", true, 30,
                OpenHub);
            DripKingsUi.Label(pageRoot, "Hint", 355f, 464f, 570f, 36f,
                "PRESS ENTER OR SELECT START", 17, DripKingsUi.Muted, TextAlignmentOptions.Center);
        }

        private void BuildHubPage()
        {
            DripKingsUi.Label(pageRoot, "Heading", 74f, 173f, 1130f, 48f, "CHOOSE YOUR LANE",
                36, DripKingsUi.Cream, TextAlignmentOptions.Center, FontStyles.Bold);
            // The nudge takes the subheading's place rather than a rect of its own. The
            // subheading is decoration and the cue is information, so a stalled player gets
            // the useful line in the spot their eye is already on, and a screen that has a
            // cue cannot collide with one that does not. See PlayerCues.
            PlayerCues.Cue cue = PlayerCues.For(PlayerCues.Place.Hub);
            DripKingsUi.Label(pageRoot, "Subheading", 90f, 221f, 1100f, 32f,
                cue != null ? cue.Text : "Where do you want to go?", 19,
                cue != null ? DripKingsUi.Gold : DripKingsUi.Muted, TextAlignmentOptions.Center);

            const float gap = 26f;
            const float top = 278f;
            const float margin = 74f;
            // One button per track, then the circuit card, the yard, the garage and the tablet.
            // The row is measured from the catalogue rather than from a hardcoded four, so
            // adding a track moves the row back into the centre instead of pushing it off the
            // right edge - and the width shrinks to fit as well, because five buttons at the
            // old fixed 250 came to 1354 against a 1280-wide frame and hung off both ends. At
            // six the width is 167, which is where LaneFontSize comes in: the caption has to
            // shrink with the button or THE HANGOUT is clipped at both ends.
            int tracks = TrackCatalog.Count;
            int buttons = tracks + 4;
            float width = Mathf.Min(250f,
                (DesignWidth - margin * 2f - gap * (buttons - 1)) / buttons);
            float left = (DesignWidth - (width * buttons + gap * (buttons - 1))) * 0.5f;
            float step = width + gap;
            int chosen = TrackCatalog.SelectedIndex;

            for (int i = 0; i < tracks; i++)
            {
                TrackCatalog.Track track = TrackCatalog.TrackAt(i);
                int index = i;
                // The chosen track is the primary button, so the hub shows what RESUME and
                // RESTART will load instead of leaving the choice invisible until a race
                // starts.
                DripKingsUi.TextButton(pageRoot, track.DisplayName, left + step * i, top, width,
                    104f, track.DisplayName, i == chosen,
                    LaneFontSize(track.DisplayName, width), () => StartTrack(index));
                // The caption says what a track button is for now that finishing one pays
                // nothing unless an entry is open: a player who presses it and crosses the
                // line used to be handed 50 credits, and saying nothing here would leave the
                // difference between this button and CIRCUIT to be discovered at a finish
                // line. Composed at the hub rather than written into the catalogue, which
                // describes courses and knows nothing about purses.
                string caption = TrackCatalog.IsAvailable(i)
                    ? track.Caption + "  ·  PRACTICE"
                    : "NOT IN THIS BUILD";
                DripKingsUi.Label(pageRoot, "Caption " + i, left + step * i, top + 114f, width,
                    40f, caption, 14, DripKingsUi.Muted, TextAlignmentOptions.Center);
            }

            DripKingsUi.TextButton(pageRoot, "Circuit", left + step * tracks, top, width, 104f,
                CircuitLaneName, false, LaneFontSize(CircuitLaneName, width), OpenCircuit);
            DripKingsUi.TextButton(pageRoot, "Hangout", left + step * (tracks + 1f), top, width,
                104f, HangoutLaneName, false, LaneFontSize(HangoutLaneName, width), OpenHangout);
            DripKingsUi.TextButton(pageRoot, "Garage", left + step * (tracks + 2f), top, width,
                104f, GarageLaneName, false, LaneFontSize(GarageLaneName, width), OpenGarage);
            DripKingsUi.TextButton(pageRoot, "Tablet", left + step * (tracks + 3f), top, width,
                104f, TabletLaneName, false, LaneFontSize(TabletLaneName, width), OpenNewspaper);
            // The circuit caption carries the hours as well as the purse. A player who reads
            // "RACE FOR A PURSE" at three in the morning and presses it finds a shut card,
            // which is the dead end this project has met from five directions; the line is
            // true at both hours instead, and the hours come from the cycle table.
            DripKingsUi.Label(pageRoot, "Caption Circuit", left + step * tracks, top + 114f,
                width, 40f, "SANCTIONED RACES, BY DAY", 14,
                CircuitRacing.OpenNow ? DripKingsUi.Gold : DripKingsUi.Muted,
                TextAlignmentOptions.Center);
            // The hangout caption carries its hours the same way, and for the same reason from
            // the other side: this is the first lane that is open at night and shut by day, so
            // a player reading it at noon needs to be told it is an after-dark place rather
            // than left to press it and be refused.
            DripKingsUi.Label(pageRoot, "Caption Hangout", left + step * (tracks + 1f),
                top + 114f, width, 40f, "STREET MEET, AFTER DARK", 14,
                StreetHangout.OpenNow ? DripKingsUi.Gold : DripKingsUi.Muted,
                TextAlignmentOptions.Center);
            DripKingsUi.Label(pageRoot, "Caption Garage", left + step * (tracks + 2f),
                top + 114f, width, 40f, "CUSTOMIZE YOUR RIDE", 14, DripKingsUi.Muted,
                TextAlignmentOptions.Center);
            DripKingsUi.Label(pageRoot, "Caption Tablet", left + step * (tracks + 3f),
                top + 114f, width, 40f, "APPS / SHOPS / CLASSIFIEDS", 14, DripKingsUi.Muted,
                TextAlignmentOptions.Center);

            DripKingsUi.Label(pageRoot, "Route", 74f, top + 158f, 1132f, 30f,
                "PANAMA CITY BEACH COAST RUN  ·  FRONT BEACH ROAD FROM THE WEST END TO THE HATHAWAY BRIDGE",
                15, DripKingsUi.Gold, TextAlignmentOptions.Center);

            // What the clock will open later, named where a player can read it and nowhere
            // they can press it. See DayNightCycle: a planned lane drawn as a button is the
            // bug this project has met four times, so the gate holds these two apart.
            string planned = DayNightCycle.PlannedLine();
            if (planned.Length > 0)
                DripKingsUi.Label(pageRoot, "Planned", 74f, top + 190f, 1132f, 22f, planned, 13,
                    DripKingsUi.Muted, TextAlignmentOptions.Center);

            // The clock row. Nothing else in the game moves the day on, so without this the
            // phase would be a number a player could read and never change - a cycle that
            // does not cycle, which is the failure the queue item names from the other side.
            DripKingsUi.Label(pageRoot, "Clock", left, 554f, 300f, 36f, DayNightCycle.ClockLine(),
                19, DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            DripKingsUi.TextButton(pageRoot, "Advance Clock", left + 320f, 552f, 300f, 42f,
                DayNightCycle.NextPhaseLabel(), false, 17, AdvanceClock);
            DripKingsUi.Label(pageRoot, "Clock Caption", left + 640f, 554f, 440f, 36f,
                DayNightCycle.NextPhaseCaption(), 13, DripKingsUi.Muted);

            if (!raceLoaded) return;

            DripKingsUi.TextButton(pageRoot, "Restart Race", left, 486f, 250f, 58f,
                "RESTART RACE", false, 18, StartNewRace);
            // Named from the catalogue rather than a two-way test on the scene, so a third
            // track reads correctly here instead of being reported as the street track.
            DripKingsUi.Label(pageRoot, "Status", left + step, 492f, 640f, 46f,
                TrackCatalog.Selected.DisplayName
                + " IS LIVE.  RESUME keeps your position. RESTART returns you to the start.",
                16, DripKingsUi.Gold);
        }

        private void BuildGaragePage()
        {
            DripKingsUi.Panel(pageRoot, "Panel", 160f, 185f, 960f, 382f, DripKingsUi.PanelBack);
            DripKingsUi.Panel(pageRoot, "Panel Rule", 160f, 185f, 960f, 4f, DripKingsUi.Gold);
            DripKingsUi.Label(pageRoot, "Heading", 198f, 203f, 880f, 72f, "THE GARAGE", 40,
                DripKingsUi.Cream, TextAlignmentOptions.Center, FontStyles.Bold);
            DripKingsUi.Label(pageRoot, "Subheading", 198f, 269f, 880f, 32f, "MAKE IT YOURS",
                18, DripKingsUi.Muted, TextAlignmentOptions.Center);
            DripKingsUi.Panel(pageRoot, "Panel Hairline", 196f, 298f, 885f, 1f,
                DripKingsUi.Hairline);

            if (garagePreview != null && garagePreview.Texture != null)
            {
                // 640x336 target, centred in the 520-wide showroom slot.
                const float height = 208f;
                float width = height * garagePreview.Texture.width / garagePreview.Texture.height;
                float x = 190f + (520f - width) * 0.5f;
                RectTransform showroom = DripKingsUi.Node(pageRoot, "Showroom", x, 311f, width,
                    height);
                var raw = showroom.gameObject.AddComponent<RawImage>();
                raw.texture = garagePreview.Texture;
                raw.raycastTarget = false;
                DripKingsUi.Label(pageRoot, "Showroom Caption", x, 518f, width, 25f,
                    "ROTATING SHOWROOM CAR", 13, DripKingsUi.Muted, TextAlignmentOptions.Center);
            }

            int credits = LocalGarage.SavedCredits;
            int paint = LocalGarage.SavedPaintIndex;
            if (!LocalGarage.IsValidPaint(selectedPaint)) selectedPaint = paint;
            if (garagePreview != null) garagePreview.PreviewPaint(selectedPaint);

            DripKingsUi.Label(pageRoot, "Credits Label", 744f, 309f, 330f, 32f, "LOCAL CREDITS",
                17, DripKingsUi.Muted);
            DripKingsUi.Label(pageRoot, "Credits", 744f, 341f, 330f, 70f, credits.ToString(), 47,
                DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            DripKingsUi.Label(pageRoot, "Preview", 744f, 402f, 360f, 34f,
                "PREVIEW: " + LocalGarage.PaintName(selectedPaint), 20, DripKingsUi.Cream);

            for (int i = 0; i < LocalGarage.PaintStyleCount; i++)
            {
                int index = i;
                DripKingsUi.Swatch(pageRoot, "Paint " + i, 744f + i * 67f, 441f, 57f, 39f,
                    LocalGarage.PaintColor(i), i == selectedPaint,
                    () => SelectPaint(index));
            }

            if (selectedPaint == paint)
                DripKingsUi.Label(pageRoot, "Applied", 744f, 489f, 333f, 45f,
                    "THIS PAINT IS ALREADY APPLIED", 16, DripKingsUi.Gold);
            else
                // The asking price rather than the catalogue price, for the reason the tablet's
                // own paint button reads it: a save that owns the spray booth is charged for
                // the paint and not for the job, and the hub sells paint too.
                DripKingsUi.TextButton(pageRoot, "Buy Paint", 744f, 489f, 327f, 48f,
                    "BUY PAINT  - " + PaintShop.ResprayPrice + " CR", true, 20,
                    BuyPaintClicked);

            // This line used to read "Need credits? Use DEV REFILL in Tablet." - a dead end
            // in the release player the beta ships, because that button is compiled out
            // unless UNITY_EDITOR or DEVELOPMENT_BUILD. The cue comes from PlayerCues now,
            // which is the point of having the rules in one place: the line a stalled player
            // reads here is the same one the hub gives them, and it names something that is
            // actually in the build.
            PlayerCues.Cue cue = PlayerCues.For(PlayerCues.Place.Garage);
            if (cue != null)
                DripKingsUi.Label(pageRoot, "Hint", 744f, 545f, 340f, 36f, cue.Text, 14,
                    DripKingsUi.Gold);

            DripKingsUi.TextButton(pageRoot, "Back", 60f, 525f, 285f, 57f, "‹  BACK TO MENU",
                false, 20, OpenHub);
        }

        /// <summary>
        /// The circuit sign-up card: every sanctioned event, what it costs, what it pays, and
        /// whether it can be entered right now.
        ///
        /// <para>The purse is printed beside the entry fee before a credit moves, which is
        /// the "known payout" half of the queue item drawn rather than merely stored. A row
        /// that cannot be entered gets a badge and the reason instead of a button, never a
        /// button that refuses - the dead-control rule this project has now applied six
        /// times - and a row the player has already paid into offers the way back to the grid
        /// rather than a second charge.</para>
        /// </summary>
        private void BuildCircuitPage()
        {
            DripKingsUi.Panel(pageRoot, "Panel", 160f, 185f, 960f, 382f, DripKingsUi.PanelBack);
            DripKingsUi.Panel(pageRoot, "Panel Rule", 160f, 185f, 960f, 4f, DripKingsUi.Gold);
            DripKingsUi.Label(pageRoot, "Heading", 198f, 203f, 880f, 72f, "LEGAL CIRCUIT", 40,
                DripKingsUi.Cream, TextAlignmentOptions.Center, FontStyles.Bold);

            // The clock, and the reason the card is shut when it is. Both from the cycle
            // table, so the hours are worded in one place.
            string shut = DayNightCycle.WhyShut(CircuitRacing.Lane);
            DripKingsUi.Label(pageRoot, "Subheading", 198f, 269f, 880f, 32f,
                DayNightCycle.ClockLine() + (shut == null ? "  ·  THE CARD IS OPEN" : "  ·  " + shut),
                18, shut == null ? DripKingsUi.Gold : DripKingsUi.Muted,
                TextAlignmentOptions.Center);
            DripKingsUi.Panel(pageRoot, "Panel Hairline", 196f, 298f, 885f, 1f,
                DripKingsUi.Hairline);

            const float rowTop = 311f;
            const float rowStep = 92f;
            for (int i = 0; i < CircuitRacing.Count; i++)
            {
                CircuitRacing.Event race = CircuitRacing.At(i);
                int index = i;
                float y = rowTop + rowStep * i;

                DripKingsUi.Label(pageRoot, "Event " + i, 190f, y, 420f, 30f, race.Name, 22,
                    DripKingsUi.Cream, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                DripKingsUi.Label(pageRoot, "Event Line " + i, 190f, y + 30f, 430f, 44f,
                    race.Description, 14, DripKingsUi.Muted);
                DripKingsUi.Label(pageRoot, "Terms " + i, 628f, y, 250f, 30f,
                    "ENTRY " + race.EntryFee + " CR  ·  PURSE " + race.Purse + " CR", 16,
                    DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft);
                DripKingsUi.Label(pageRoot, "Badge " + i, 628f, y + 30f, 250f, 26f,
                    CircuitRacing.StatusLabel(i), 13, DripKingsUi.Muted);

                bool onThisGrid = CircuitRacing.OpenEntryIndex == i;
                bool enterable = CircuitRacing.CanEnter(i) && CircuitRacing.TrackLoadable(i);
                if (onThisGrid)
                    DripKingsUi.TextButton(pageRoot, "Grid " + i, 886f, y + 2f, 196f, 52f,
                        "RETURN TO GRID", true, 17, () => EnterCircuitEvent(index));
                else if (enterable)
                    DripKingsUi.TextButton(pageRoot, "Enter " + i, 886f, y + 2f, 196f, 52f,
                        "ENTER  - " + race.EntryFee + " CR", true, 17,
                        () => EnterCircuitEvent(index));
                else
                    DripKingsUi.Label(pageRoot, "Closed " + i, 886f, y, 200f, 72f,
                        CircuitRacing.TrackLoadable(i)
                            ? CircuitRacing.WhyUnavailable(i)
                            : "That course is not in this build.",
                        12, DripKingsUi.Muted);
            }

            // What the card last said back, or what the card is for. The same slot either
            // way, so a refusal cannot land somewhere a player is not already looking. The
            // licence line takes the slot while a ban is running, because this card is the
            // only place in the build a suspension is felt and so the only place a player
            // will come looking for the reason.
            bool owing = PolicePenalty.InDebt && ClassifiedsMarket.Credits > 0;
            DripKingsUi.Label(pageRoot, "Notice", 190f, 500f, owing ? 680f : 890f, 56f,
                circuitNotice.Length > 0 ? circuitNotice
                    : PolicePenalty.Suspended ? PolicePenalty.LicenceLine()
                    : CircuitRacing.CardNotice, 14,
                circuitNotice.Length > 0 || PolicePenalty.Suspended
                    ? DripKingsUi.Gold
                    : DripKingsUi.Muted);

            // The way out of a ban, on the card the ban is read from. A debt with no button
            // anywhere is a permanent suspension wearing a timer, which is the softlock this
            // item was not allowed to build; the button is drawn only while something is
            // owed, so it is never a control that refuses.
            if (owing)
                DripKingsUi.TextButton(pageRoot, "Pay Fines", 886f, 497f, 196f, 52f,
                    PolicePenalty.CanClearDebt
                        ? "PAY FINES  - " + PolicePenalty.Owed + " CR"
                        : "PAY WHAT YOU CAN", PolicePenalty.CanClearDebt, 15, PayFines);

            DripKingsUi.TextButton(pageRoot, "Back", 60f, 525f, 285f, 57f, "‹  BACK TO MENU",
                false, 20, OpenHub);
        }

        /// <summary>
        /// The yard's page: where it is, who is parked up tonight, who the player has met, and
        /// the way out to it.
        ///
        /// <para>Every racer the yard knows is listed, not only tonight's crowd, because the
        /// content of a hangout before wagers exist is learning who the regulars are: a page
        /// that showed only who was present would make BIG MIKE and ORTIZ look like the same
        /// kind of face. A row the player has never seen says so rather than naming them, so
        /// the list is a thing that fills in.</para>
        ///
        /// <para>A row carries a TALK button only for somebody out there tonight whom the
        /// player has met, which is exactly who will discuss a number; everybody else gets the
        /// badge saying which of those two is missing instead of a control that refuses. There
        /// is still no RACE button, and the notice says why rather than leaving the absence to
        /// be discovered: a handshake needs a race to settle it and no course in this build
        /// carries an opponent who can beat you.</para>
        /// </summary>
        private void BuildHangoutPage()
        {
            DripKingsUi.Panel(pageRoot, "Panel", 160f, 185f, 960f, 382f, DripKingsUi.PanelBack);
            DripKingsUi.Panel(pageRoot, "Panel Rule", 160f, 185f, 960f, 4f, DripKingsUi.Gold);
            DripKingsUi.Label(pageRoot, "Heading", 198f, 203f, 880f, 72f, StreetHangout.VenueName,
                40, DripKingsUi.Cream, TextAlignmentOptions.Center, FontStyles.Bold);

            // The clock, and either the reason the yard is shut or how many cars are in it.
            // Both from one place, so the hours are worded once.
            string shut = StreetHangout.WhyShut();
            DripKingsUi.Label(pageRoot, "Subheading", 198f, 269f, 880f, 32f,
                DayNightCycle.ClockLine() + "  ·  " +
                (shut == null ? StreetHangout.CrowdLine() : shut.ToUpperInvariant()), 18,
                shut == null ? DripKingsUi.Gold : DripKingsUi.Muted,
                TextAlignmentOptions.Center);
            DripKingsUi.Panel(pageRoot, "Panel Hairline", 196f, 298f, 885f, 1f,
                DripKingsUi.Hairline);

            const float rowTop = 309f;
            const float rowStep = 38f;
            for (int i = 0; i < StreetHangout.Count; i++)
            {
                StreetHangout.Racer racer = StreetHangout.At(i);
                float y = rowTop + rowStep * i;
                bool here = StreetHangout.OpenNow && StreetHangout.IsHereTonight(i);
                bool known = StreetHangout.HasMet(i);

                DripKingsUi.Label(pageRoot, "Racer " + i, 190f, y, 150f, 28f,
                    known ? racer.Name : "- - -", 19,
                    here ? DripKingsUi.Cream : DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
                DripKingsUi.Label(pageRoot, "Racer Line " + i, 344f, y, 530f, 28f,
                    known ? racer.Line : "Nobody you have met yet.", 14, DripKingsUi.Muted);
                DripKingsUi.Label(pageRoot, "Racer Ride " + i, 344f, y + 16f, 530f, 24f,
                    known ? racer.Ride : "", 12, DripKingsUi.Muted);
                DripKingsUi.Label(pageRoot, "Racer Badge " + i, 880f, y, 124f, 28f,
                    StreetHangout.StatusLabel(i), 13,
                    here ? DripKingsUi.Gold : DripKingsUi.Muted,
                    TextAlignmentOptions.MidlineRight);

                // The way into a haggle, and only for somebody who is standing there tonight
                // and known to the player. A row that offered the button to everybody and
                // then refused is the dead control this project has met seven times; the
                // badge beside it already says which of those two is missing.
                if (StreetWager.CanHaggle(i) || StreetWager.AgreedRacerIndex == i)
                {
                    int racerIndex = i;
                    DripKingsUi.SmallButton(pageRoot, "Racer Talk " + i, 1010f, y + 1f, 72f, 26f,
                        StreetWager.AgreedRacerIndex == i ? "DEAL" : "TALK",
                        () => OpenWager(racerIndex));
                }
            }

            // The lights, when they come, drawn in place of the way out rather than beside it.
            // A player being stopped is not also driving off somewhere, and the choice has to
            // sit where the night is happening: both staking cards are one level below this
            // page, so a stop announced down there with its buttons up here would be the dead
            // control this project has now met from eight directions.
            bool lights = StreetPolice.ShowsUpTonight;
            if (lights)
            {
                DripKingsUi.Label(pageRoot, "Police Badge", 886f, 470f, 196f, 24f,
                    StreetPolice.StatusLabel(), 13, DripKingsUi.Gold,
                    TextAlignmentOptions.MidlineRight);
                DripKingsUi.TextButton(pageRoot, "Pull Over", 886f, 494f, 196f, 32f,
                    "PULL OVER", false, 15, PullOverForPolice);
                DripKingsUi.TextButton(pageRoot, "Run", 886f, 528f, 196f, 32f,
                    "RUN", true, 15, RunFromPolice);
            }
            else if (shut == null && StreetHangout.TrackLoadable)
            {
                // One control, and only while there is somewhere to go. A shut yard gets the
                // reason in the notice line instead of a button that refuses.
                DripKingsUi.TextButton(pageRoot, "Drive Out", 886f, 497f, 196f, 52f,
                    StreetHangout.VisitedTonight ? "BACK OUT THERE" : "DRIVE OUT", true, 17,
                    DriveOutToHangout);
            }

            DripKingsUi.Label(pageRoot, "Notice", 190f, 500f, 680f, 60f,
                hangoutNotice.Length > 0 ? hangoutNotice
                    : lights ? StreetPolice.Notice() : StreetHangout.VenueNotice, 14,
                hangoutNotice.Length > 0 || lights ? DripKingsUi.Gold : DripKingsUi.Muted);

            DripKingsUi.TextButton(pageRoot, "Back", 60f, 525f, 285f, 57f, "‹  BACK TO MENU",
                false, 20, OpenHub);
        }

        /// <summary>
        /// Standing in front of one racer with a number in your hand.
        ///
        /// <para>The page shows what can be read and never what is true. The tell - the car he
        /// turned up in and how he carries himself - is coarse on purpose, and the sharp half is
        /// what the player has already had refused, which is printed back at them because a
        /// refusal they cannot remember is a refusal they have to buy twice. His band is nowhere
        /// on this page; the whole item is that it has to be read.</para>
        ///
        /// <para>The number is stepped rather than typed, because the UI has no text field and
        /// because nobody haggles in single credits in a dark lot. The step is coarse enough
        /// that the night's three offers cannot walk the edge of a band.</para>
        /// </summary>
        private void BuildWagerPage()
        {
            StreetHangout.Racer racer = StreetHangout.At(wagerRacer);
            if (racer == null)
            {
                OpenHangout();
                return;
            }

            bool shook = StreetWager.AgreedRacerIndex == wagerRacer;

            DripKingsUi.Panel(pageRoot, "Panel", 160f, 185f, 960f, 382f, DripKingsUi.PanelBack);
            DripKingsUi.Panel(pageRoot, "Panel Rule", 160f, 185f, 960f, 4f, DripKingsUi.Gold);
            DripKingsUi.Label(pageRoot, "Heading", 198f, 203f, 880f, 60f, racer.Name, 40,
                DripKingsUi.Cream, TextAlignmentOptions.Center, FontStyles.Bold);
            DripKingsUi.Label(pageRoot, "Subheading", 198f, 258f, 880f, 30f,
                racer.Ride.ToUpperInvariant(), 16, DripKingsUi.Gold,
                TextAlignmentOptions.Center);
            DripKingsUi.Panel(pageRoot, "Panel Hairline", 196f, 290f, 885f, 1f,
                DripKingsUi.Hairline);

            // The two halves of the tell, and then what the player has earned by being refused.
            DripKingsUi.Label(pageRoot, "Ride Tell", 190f, 300f, 890f, 26f,
                StreetWager.RideTell(wagerRacer), 15, DripKingsUi.Muted);
            DripKingsUi.Label(pageRoot, "Nerve Tell", 190f, 324f, 890f, 26f,
                StreetWager.NerveTell(wagerRacer), 15, DripKingsUi.Muted);
            DripKingsUi.Label(pageRoot, "Known", 190f, 352f, 890f, 26f,
                StreetWager.KnownLine(wagerRacer), 15, DripKingsUi.Cream);

            // The number, and the two presses that move it.
            DripKingsUi.Label(pageRoot, "Stake Caption", 190f, 392f, 240f, 26f,
                shook ? "SHOOK ON" : "YOUR NUMBER", 14, DripKingsUi.Muted);
            DripKingsUi.Label(pageRoot, "Stake", 190f, 414f, 240f, 44f,
                (shook ? StreetWager.AgreedStake : wagerOffer) + " CR", 32, DripKingsUi.Gold,
                TextAlignmentOptions.MidlineLeft, FontStyles.Bold);

            if (!shook)
            {
                DripKingsUi.TextButton(pageRoot, "Stake Down", 440f, 414f, 62f, 44f, "-",
                    false, 24, () => StepOffer(-1));
                DripKingsUi.TextButton(pageRoot, "Stake Up", 508f, 414f, 62f, 44f, "+",
                    false, 24, () => StepOffer(1));
                DripKingsUi.TextButton(pageRoot, "Offer", 886f, 414f, 196f, 44f, "NAME IT",
                    true, 17, MakeOffer);
            }
            else
            {
                DripKingsUi.TextButton(pageRoot, "Walk Away", 886f, 414f, 196f, 44f,
                    "WALK AWAY", false, 17, WalkAwayFromWager);
            }

            // The other thing that can be on the line with the same man. Drawn only when he
            // will talk slips or already has one of the player's cars up, so the eighth dead
            // control in this project's history was not built here either: a player who owns
            // no car, or who has already shaken on money tonight, gets no button and reads the
            // reason in the notice slot instead.
            bool slipOpen = PinkSlip.CanOffer(wagerRacer) ||
                            PinkSlip.StakedRacerIndex == wagerRacer;
            if (slipOpen)
            {
                DripKingsUi.Label(pageRoot, "Slip Badge", 660f, 392f, 196f, 24f,
                    PinkSlip.StatusLabel(wagerRacer), 13, DripKingsUi.Muted);
                DripKingsUi.TextButton(pageRoot, "Pink Slip", 660f, 414f, 196f, 44f,
                    "PINK SLIPS", false, 15, () => OpenPinkSlip(wagerRacer));
            }

            // What he last said back, or what the haggle is and what the night's budget is.
            // One slot either way, so an answer cannot land somewhere the player is not looking.
            DripKingsUi.Label(pageRoot, "Notice", 190f, 470f, 890f, 76f,
                wagerNotice.Length > 0 ? wagerNotice : StreetWager.Notice(wagerRacer), 14,
                wagerNotice.Length > 0 ? DripKingsUi.Gold : DripKingsUi.Muted);

            DripKingsUi.TextButton(pageRoot, "Back", 60f, 525f, 285f, 57f, "‹  BACK TO THE LOT",
                false, 20, OpenHangout);
        }

        /// <summary>
        /// Car against car, with both cars priced on the page.
        ///
        /// <para><b>This page shows its numbers where the haggle hides its own, and that is the
        /// point rather than an inconsistency.</b> A cash band has to be read, so a figure on
        /// that screen would be the answer to the whole item; a slip is a trade, and a trade
        /// whose two sides are not priced is a coin flip played with the player's property. So
        /// his car's worth, what he demands against it and what each of the player's own cars is
        /// worth are all printed to the credit.</para>
        ///
        /// <para><b>The last-car rule is stated here, before the stake.</b> A player is allowed
        /// to put up the only car they own - the starter car catches them and the day-work board
        /// still pays - and is told exactly that, in the slot above the control rather than in a
        /// notice they would read afterwards.</para>
        /// </summary>
        private void BuildPinkSlipPage()
        {
            StreetHangout.Racer racer = StreetHangout.At(wagerRacer);
            if (racer == null)
            {
                OpenHangout();
                return;
            }

            bool staked = PinkSlip.StakedRacerIndex == wagerRacer;
            string carId = CarOwnership.IdAt(slipCarIndex);
            bool haveCar = PinkSlip.CanStakeCar(carId);

            DripKingsUi.Panel(pageRoot, "Panel", 160f, 185f, 960f, 382f, DripKingsUi.PanelBack);
            DripKingsUi.Panel(pageRoot, "Panel Rule", 160f, 185f, 960f, 4f, DripKingsUi.Gold);
            DripKingsUi.Label(pageRoot, "Heading", 198f, 203f, 880f, 60f,
                racer.Name + " - PINK SLIPS", 36, DripKingsUi.Cream,
                TextAlignmentOptions.Center, FontStyles.Bold);
            DripKingsUi.Label(pageRoot, "Subheading", 198f, 258f, 880f, 30f,
                PinkSlip.StatusLabel(wagerRacer), 16, DripKingsUi.Gold,
                TextAlignmentOptions.Center);
            DripKingsUi.Panel(pageRoot, "Panel Hairline", 196f, 290f, 885f, 1f,
                DripKingsUi.Hairline);

            // His side of it, and his bar. Both to the credit: see the page note.
            DripKingsUi.Label(pageRoot, "His Car", 190f, 300f, 890f, 26f,
                PinkSlip.HisSideLine(wagerRacer), 15, DripKingsUi.Muted);
            DripKingsUi.Label(pageRoot, "His Ask", 190f, 324f, 890f, 26f,
                PinkSlip.AskLine(wagerRacer), 15, DripKingsUi.Cream);
            DripKingsUi.Label(pageRoot, "Warning", 190f, 352f, 890f, 26f,
                PinkSlip.WarningLine(carId), 14, DripKingsUi.Muted);

            // The player's side: one car out of the fleet, with what it is worth on the line.
            DripKingsUi.Label(pageRoot, "Stake Caption", 190f, 392f, 440f, 26f,
                staked ? "ON THE LINE" : "YOUR SIDE  (" + (slipCarIndex + 1) + " of " +
                CarOwnership.Count + ")", 14, DripKingsUi.Muted);
            DripKingsUi.Label(pageRoot, "Stake", 190f, 414f, 440f, 44f,
                haveCar
                    ? CarOwnership.NameOf(carId) + "  ·  " + PinkSlip.StakeValueOf(carId) + " CR"
                    : "NOTHING OF YOUR OWN",
                26, DripKingsUi.Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);

            if (!staked)
            {
                // Only when there is a choice to make. One car is not a list to walk.
                if (CarOwnership.Count > 1)
                {
                    DripKingsUi.TextButton(pageRoot, "Car Back", 640f, 414f, 62f, 44f, "‹",
                        false, 24, () => StepSlipCar(-1));
                    DripKingsUi.TextButton(pageRoot, "Car Next", 708f, 414f, 62f, 44f, "›",
                        false, 24, () => StepSlipCar(1));
                }

                if (haveCar)
                    DripKingsUi.TextButton(pageRoot, "Put It Up", 886f, 414f, 196f, 44f,
                        "PUT IT UP", true, 17, OfferPinkSlip);
            }
            else
            {
                DripKingsUi.TextButton(pageRoot, "Take It Back", 886f, 414f, 196f, 44f,
                    "TAKE IT BACK", false, 17, WalkAwayFromPinkSlip);
            }

            // The trade in one line, then what he last said or what the card is.
            DripKingsUi.Label(pageRoot, "Trade", 190f, 462f, 890f, 26f,
                PinkSlip.TradeLine(wagerRacer, carId), 15,
                PinkSlip.ClearsBar(wagerRacer, carId) ? DripKingsUi.Gold : DripKingsUi.Muted);
            DripKingsUi.Label(pageRoot, "Notice", 190f, 488f, 890f, 60f,
                slipNotice.Length > 0 ? slipNotice : PinkSlip.Notice(wagerRacer), 14,
                slipNotice.Length > 0 ? DripKingsUi.Gold : DripKingsUi.Muted);

            DripKingsUi.TextButton(pageRoot, "Back", 60f, 525f, 285f, 57f, "‹  BACK TO HIM",
                false, 20, () => OpenWager(wagerRacer));
        }

        private void BuildTabletPage()
        {
            if (tabletView != null)
                tabletView.Render(pageRoot, BuySelectedPaint, DriveOutFromTablet);

            // Screen-anchored, because the footer bar is anchored to the screen rather than
            // the 720-tall design box and the two must stay together on tall displays.
            RectTransform close = DripKingsUi.Anchor(overlayRoot, "Close Tablet",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(85f, 61f),
                new Vector2(267f, 37f));
            DripKingsUi.Decorate(close, "‹  CLOSE TABLET", 15, false, OpenHub);
        }

        private void BuildRaceOverlay()
        {
            RectTransform rect = DripKingsUi.Anchor(overlayRoot, "Menu Plate",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -26f),
                new Vector2(196f, 43f));
            DripKingsUi.Decorate(rect, "MENU  [ESC]", 18, false, OpenHub);
        }

        // ----------------------------------------------------------------------- actions

        private void SelectPaint(int index)
        {
            selectedPaint = index;
            if (garagePreview != null) garagePreview.PreviewPaint(index);
            MarkUiDirty();
        }

        private void BuyPaintClicked()
        {
            BuySelectedPaint(selectedPaint);
            MarkUiDirty();
        }

        // ------------------------------------------------------------------ small helpers

        private static Image StretchImage(RectTransform parent, string name, Color color)
        {
            RectTransform rect = DripKingsUi.Fill(parent, name);
            return AddImage(rect, color);
        }

        private static Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.sprite = DripKingsUi.Solid;
            image.raycastTarget = false;
            return image;
        }
    }
}
