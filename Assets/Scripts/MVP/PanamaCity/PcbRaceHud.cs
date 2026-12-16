using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>
    /// Coast-run HUD: which landmark is next, how far, elapsed time, and a route rail
    /// with a tick per gate so the driver can judge progress down the beach.
    /// The stock checkpoint HUD is switched off while this one is active.
    /// </summary>
    public sealed class PcbRaceHud : MonoBehaviour
    {
        private static readonly Color Gold = new Color32(244, 171, 58, 255);
        private static readonly Color Cream = new Color32(244, 237, 220, 255);
        private static readonly Color Teal = new Color32(74, 214, 198, 255);
        private static readonly Color Dim = new Color32(162, 170, 187, 255);

        private CheckpointRace race;
        private PcbRoute route;
        private PcbRaceCourse.Gate[] gates;
        private Transform car;

        private GUIStyle timeStyle;
        private GUIStyle headingStyle;
        private GUIStyle subStyle;
        private GUIStyle finishStyle;
        private GUIStyle detailStyle;

        private float progress;
        private float toNextGate;
        private string nextName = string.Empty;
        private int nextGate;
        private int totalGates;

        public void Configure(CheckpointRace checkpointRace, PcbRoute coastRoute, PcbRaceCourse.Gate[] courseGates,
            Transform carTransform)
        {
            race = checkpointRace;
            route = coastRoute;
            gates = courseGates;
            car = carTransform;
            totalGates = gates != null ? gates.Length : 0;
        }

        private void Update()
        {
            if (race == null || route == null || gates == null || gates.Length == 0 || car == null) return;

            float station = route.ClosestStation(car.position);
            progress = Mathf.Clamp01(station / Mathf.Max(1f, PcbRoute.FinishStation));

            int index = Mathf.Clamp(race.NextCheckpoint, 0, gates.Length - 1);
            nextGate = index;
            nextName = gates[index].Name;
            toNextGate = Mathf.Max(0f, gates[index].Station - station);
        }

        private void OnGUI()
        {
            if (!DripKingsMenuController.IsGameplayActive) return;
            if (race == null || gates == null || gates.Length == 0) return;

            EnsureStyles();

            // Keep the rail clear of the MENU button in the top right corner.
            float width = Mathf.Max(360f, Screen.width - 96f - 290f);
            var rail = new Rect(48f, 26f, width, 10f);
            Fill(rail, new Color(0f, 0f, 0f, 0.45f));
            Fill(new Rect(rail.x, rail.y, rail.width * progress, rail.height), Teal);

            for (int i = 0; i < gates.Length; i++)
            {
                float t = Mathf.Clamp01(gates[i].Station / Mathf.Max(1f, PcbRoute.FinishStation));
                Fill(new Rect(rail.x + rail.width * t - 1f, rail.y - 4f, 2f, 18f),
                    gates[i].IsFinish ? Gold : new Color(1f, 1f, 1f, 0.35f));
            }
            Fill(new Rect(rail.x + rail.width * progress - 3f, rail.y - 6f, 6f, 22f), Cream);

            if (race.Finished)
            {
                Draw(new Rect(0f, 62f, Screen.width, 46f), "FINISH · EAST END BRIDGE", finishStyle, Gold);
                // The purse comes from the circuit's own wording rather than being spelled as
                // "+N CREDITS" here: a practice lap pays nothing, and a finish line reading
                // "+0 CREDITS" tells a player their winnings went missing rather than telling
                // them they never entered. See CircuitRacing.FinishNotice.
                Draw(new Rect(0f, 108f, Screen.width, 34f),
                    "TIME " + Format(race.ElapsedSeconds) + "   ·   "
                    + CircuitRacing.FinishNotice(race.AwardedCredits),
                    detailStyle, Cream);
                return;
            }

            Draw(new Rect(0f, 62f, Screen.width, 46f), nextName, headingStyle, Cream);
            Draw(new Rect(0f, 104f, Screen.width, 28f),
                "GATE " + (nextGate + 1) + " / " + gates.Length + "   ·   "
                + Mathf.RoundToInt(toNextGate) + " M AHEAD",
                subStyle, Teal);

            // Time panel sits clear of the menu button in the top right.
            GUI.Label(new Rect(48f, 52f, 320f, 30f), "TIME " + Format(race.ElapsedSeconds), timeStyle);
        }

        private static string Format(float seconds)
        {
            int minutes = Mathf.FloorToInt(seconds / 60f);
            float rest = seconds - minutes * 60f;
            return minutes.ToString("00") + ":" + rest.ToString("00.0");
        }

        private void EnsureStyles()
        {
            if (timeStyle != null) return;
            // Built once: OnGUI runs several times per frame and per-call styles would
            // allocate garbage every pass.
            timeStyle = NewStyle(20, FontStyle.Bold, TextAnchor.MiddleLeft);
            timeStyle.normal.textColor = Dim;
            headingStyle = NewStyle(32, FontStyle.Bold, TextAnchor.MiddleCenter);
            subStyle = NewStyle(18, FontStyle.Normal, TextAnchor.MiddleCenter);
            finishStyle = NewStyle(34, FontStyle.Bold, TextAnchor.MiddleCenter);
            detailStyle = NewStyle(20, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        private static GUIStyle NewStyle(int size, FontStyle weight, TextAnchor anchor)
            => new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                fontStyle = weight,
                alignment = anchor
            };

        private static void Fill(Rect bounds, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void Draw(Rect bounds, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(bounds, text, style);
        }
    }
}
