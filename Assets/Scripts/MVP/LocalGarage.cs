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

        /// <summary>
        /// Records that the opening-balance question has been settled for this save, one way
        /// or the other: granted on a fresh save, declined on a save that already had a
        /// balance of its own. Versioned, so changing the figure below never re-grants to a
        /// save that has already been through it.
        /// </summary>
        public const string StartingAllowanceGrantKey = "DripKings.MVP.StartingAllowanceV1";

        /// <summary>
        /// What a brand-new save opens with. Deliberately thin — enough to get into a cheap
        /// car and no further, which is the opening this beta is built around: broke, carless,
        /// and having to go looking. For scale: the cheapest circuit entry costs
        /// <see cref="CircuitRacing.CheapestEntryFee"/> and pays a stated purse, a day's work
        /// off the paper pays <see cref="DayWork.FullBoardPay"/>, a paint job costs 25,
        /// the cheapest catalogue part costs 60 plus 20 labour, and the mechanic shop costs
        /// <see cref="ClassifiedsMarket.MechanicShopPrice"/>. This number is also what "cheap
        /// car" will have to mean once cars go on sale, so it lives in one place for the owner
        /// to turn rather than being spelled into a scene or a default.
        ///
        /// In-game credits only. No token, no convertibility, no real-world value.
        /// </summary>
        public const int StartingAllowance = 150;

        /// <summary>Whether this save has already been through the opening-balance decision.</summary>
        public static bool StartingAllowanceSettled =>
            PlayerPrefs.GetInt(StartingAllowanceGrantKey, 0) == 1;

        /// <summary>
        /// Grants the opening balance, once, to a save that has never held credits. Returns
        /// true only when credits were actually granted.
        ///
        /// A fresh save is one with no balance key and no trace of the old testing grant. A
        /// save holding zero credits is a player who spent them, not a new player: handing
        /// that player an allowance would make it an income rather than an opening balance,
        /// and being broke is a state this design wants to be real. Either way the decision is
        /// written down, so it is asked once per save and never again.
        ///
        /// This replaces the automatic 1000-credit testing grant that used to fire from the
        /// menu's Awake, whose own comment said it had to become a real onboarding grant. The
        /// testing money has not gone: <see cref="AddDeveloperTestCredits"/> still hands it
        /// over in the Editor and development builds, on a deliberate click rather than at
        /// every launch, and the beta's own tester top-up is a queue item of its own.
        /// </summary>
        public static bool EnsureStartingAllowance()
        {
            if (StartingAllowanceSettled) return false;

            bool freshSave = !PlayerPrefs.HasKey(CreditsKey) &&
                             PlayerPrefs.GetInt(StarterGrantKey, 0) != 1;
            if (freshSave) PlayerPrefs.SetInt(CreditsKey, StartingAllowance);
            PlayerPrefs.SetInt(StartingAllowanceGrantKey, 1);
            PlayerPrefs.Save();
            return freshSave;
        }

        // One-time offline testing balance, no longer called at launch: a fresh save now takes
        // the thin starting allowance above instead. Kept as an explicit Editor-side top-up for
        // the operator playtest suite, which is the only caller left.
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
        /// <summary>
        /// The saved balance. A save with no balance in it reads as nought, not as an opening
        /// balance: a default is not a grant. It used to default to
        /// <see cref="StarterTestCredits"/>, which meant the game showed 1000 credits that
        /// were nowhere in the save, and a balance that sprang back to 1000 any time the key
        /// was cleared. The opening balance now arrives once, written down, from
        /// <see cref="EnsureStartingAllowance"/>.
        /// </summary>
        public static int SavedCredits => Mathf.Max(0, PlayerPrefs.GetInt(CreditsKey, 0));
        public static int SavedPaintIndex => Mathf.Clamp(PlayerPrefs.GetInt(ColorKey, 0), 0, Palette.Length - 1);
        public static Color SavedPaintColor => Palette[SavedPaintIndex];

        public static bool BuySavedPaint()
            => BuySavedPaint((SavedPaintIndex + 1) % Palette.Length);

        // Purchase a SPECIFIC visible color. Existing owners get their own color for free.
        //
        // What it costs is PaintShop.ResprayPrice rather than PaintCost, and the difference is
        // the whole of what owning the booth does: a player who owns it pays for the paint and
        // not for the job. PaintCost stays what DEP BOYS charge everybody else - a suite holds
        // it equal to ClassifiedsMarket.CustomPaintPrice - so a save that owns no booth is
        // charged exactly what it was charged before.
        public static bool BuySavedPaint(int colorIndex)
        {
            if (!IsValidPaint(colorIndex) || colorIndex == SavedPaintIndex) return false;
            int price = Mathf.Max(0, PaintShop.ResprayPrice);
            int credits = SavedCredits;
            if (credits < price) return false;
            PlayerPrefs.SetInt(CreditsKey, credits - price);
            PlayerPrefs.SetInt(ColorKey, colorIndex);
            PlayerPrefs.Save();
            return true;
        }
        [SerializeField] private Renderer carRenderer;
        [SerializeField] private int paintCost = 25;
        private int credits;
        private int colorIndex;
        private Material runtimeMaterial;

        private void Awake()
        {
            // Reads the save and nothing else. The serialized startingCredits field that used
            // to sit here could only ever raise this to 1000 and never wrote a credit to the
            // save, so it read as a starting balance while granting nothing; the opening
            // balance is EnsureStartingAllowance's job.
            credits = SavedCredits;
            colorIndex = SavedPaintIndex;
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
