using UnityEngine;

namespace DripKings.MVP
{
    /// <summary>Offline-only cosmetics and credits. No purchases, networking or real-world value.</summary>
    public sealed class LocalGarage : MonoBehaviour
    {
        // One spelling of the balance key, owned by the market. The garage deliberately still
        // reads and writes it through PlayerPrefs rather than through the simulation's store
        // seam: this is the player's own save, and nothing a tuning run does should reach it.
        private const string CreditsKey = ClassifiedsMarket.CreditsKey;
        private const string ColorKey = "DripKings.MVP.Color";
        private const string StarterGrantKey = "DripKings.MVP.1000CreditTestGrantV1";
        public const int StarterTestCredits = 1000;

        // One-time offline testing balance. Existing paint, installed parts and shops are untouched.
        // This must be removed/replaced by a server-authoritative onboarding grant in multiplayer.
        public static bool EnsureStarterTestCredits()
        {
            if (PlayerPrefs.GetInt(StarterGrantKey, 0) == 1) return false;
            int existing = Mathf.Max(0, PlayerPrefs.GetInt(CreditsKey, 0));
            PlayerPrefs.SetInt(CreditsKey, Mathf.Max(existing, StarterTestCredits));
            PlayerPrefs.SetInt(StarterGrantKey, 1);
            PlayerPrefs.Save();
            return true;
        }
        private static readonly Color[] Palette = { Color.red, Color.blue, Color.green, Color.yellow, Color.white };

        // Shared saved values let the title-menu garage work before the racing scene is loaded.
        public const int PaintCost = 25;
        public static int PaintStyleCount => Palette.Length;
        private static readonly string[] PaintNames = { "Street Red", "Electric Blue", "Track Green", "Sunburst Yellow", "Pearl White" };
        public static string PaintName(int index) => IsValidPaint(index) ? PaintNames[index] : "Unknown";
        public static Color PaintColor(int index) => IsValidPaint(index) ? Palette[index] : Color.gray;
        public static bool IsValidPaint(int index) => index >= 0 && index < Palette.Length;

        // Development builds ONLY. One click grants test money so the mechanic shop can be tested
        // without deleting purchases. This does NOT exist in a production player.
        public static bool AddDeveloperTestCredits(int amount = 1000)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (amount <= 0 || amount > 1000) return false;
            int before = SavedCredits;
            if (before > int.MaxValue - amount) return false;
            PlayerPrefs.SetInt(CreditsKey, before + amount);
            PlayerPrefs.Save();
            return true;
#else
            return false;
#endif
        }
        public static int SavedCredits => Mathf.Max(0, PlayerPrefs.GetInt(CreditsKey, StarterTestCredits));
        public static int SavedPaintIndex => Mathf.Clamp(PlayerPrefs.GetInt(ColorKey, 0), 0, Palette.Length - 1);
        public static Color SavedPaintColor => Palette[SavedPaintIndex];

        public static bool BuySavedPaint()
            => BuySavedPaint((SavedPaintIndex + 1) % Palette.Length);

        // Purchase a SPECIFIC visible color. Existing owners get their own color for free.
        public static bool BuySavedPaint(int colorIndex)
        {
            if (!IsValidPaint(colorIndex) || colorIndex == SavedPaintIndex) return false;
            int credits = SavedCredits;
            if (credits < PaintCost) return false;
            PlayerPrefs.SetInt(CreditsKey, credits - PaintCost);
            PlayerPrefs.SetInt(ColorKey, colorIndex);
            PlayerPrefs.Save();
            return true;
        }
        [SerializeField] private Renderer carRenderer;
        [SerializeField] private int startingCredits = StarterTestCredits;
        [SerializeField] private int paintCost = 25;
        private int credits;
        private int colorIndex;
        private Material runtimeMaterial;

        private void Awake()
        {
            credits = Mathf.Max(0, PlayerPrefs.GetInt(CreditsKey, Mathf.Max(startingCredits, StarterTestCredits)));
            colorIndex = Mathf.Clamp(PlayerPrefs.GetInt(ColorKey, 0), 0, Palette.Length - 1);
            if (carRenderer != null)
            {
                runtimeMaterial = carRenderer.material;
                ApplyPaint();
            }
        }

        // Paint is now purchased from a visible swatch in Garage or DEP BOYS.
        // No blind keyboard purchase while racing.

        public void RefreshFromSave()
        {
            credits = SavedCredits;
            colorIndex = SavedPaintIndex;
            ApplyPaint();
        }

        public bool BuyNextPaint()
        {
            // Menu purchases may have changed PlayerPrefs since this scene loaded.
            // Refresh before spending so stale scene state cannot overwrite saved credits.
            credits = SavedCredits;
            colorIndex = SavedPaintIndex;
            // Serialized costs must never be negative or allow free purchases.
            int safePaintCost = Mathf.Max(1, paintCost);
            if (credits < safePaintCost) return false;
            credits -= safePaintCost;
            colorIndex = (colorIndex + 1) % Palette.Length;
            ApplyPaint();
            Save();
            return true;
        }

        public void AwardCredits(int amount)
        {
            if (amount <= 0) return;
            credits = SavedCredits;
            colorIndex = SavedPaintIndex;
            credits = (int)System.Math.Min((long)int.MaxValue, (long)credits + amount);
            ApplyPaint();
            Save();
        }

        private void ApplyPaint()
        {
            if (runtimeMaterial == null) return;
            if (runtimeMaterial.HasProperty("_BaseColor")) runtimeMaterial.SetColor("_BaseColor", Palette[colorIndex]);
            else if (runtimeMaterial.HasProperty("_Color")) runtimeMaterial.color = Palette[colorIndex];
        }

        private void Save()
        {
            PlayerPrefs.SetInt(CreditsKey, credits);
            PlayerPrefs.SetInt(ColorKey, colorIndex);
            PlayerPrefs.Save();
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
        }

        private void OnGUI()
        {
            if (!DripKingsMenuController.IsGameplayActive) return;
            // Read the shared save so menu purchases never leave stale HUD values.
            GUI.Label(new Rect(16, 70, 500, 25), $"Garage: {SavedCredits} credits | Paint: {PaintName(SavedPaintIndex)} | Change it in Garage / DEP BOYS");
        }
    }
}
