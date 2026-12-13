using UnityEngine;

namespace DripKings.Vehicles.Paint
{
    /// <summary>
    /// One purchasable paint job, as data.
    ///
    /// This is the whole point of the chameleon shader: a paint is a handful of
    /// numbers, not a 260 MB model. The shop lists these, the save file stores a
    /// reference to one, and the customer-car spawner picks one at random.
    /// Adding a new paint costs nothing at runtime.
    /// </summary>
    [CreateAssetMenu(menuName = "DripKings/Paint Job", fileName = "PaintJob_New")]
    public sealed class PaintJob : ScriptableObject
    {
        [Header("Shop")]
        public string displayName = "Untitled Paint";
        [Min(0)] public int price = 500;
        [TextArea(2, 4)] public string description;

        [Header("Flip-Flop Colours")]
        [Tooltip("Seen looking straight at a panel.")]
        public Color faceColor = new Color(0.90f, 0.16f, 0.03f, 1f);
        [Tooltip("Seen through the middle of the shift.")]
        public Color midColor = new Color(0.48f, 0.04f, 0.09f, 1f);
        [Tooltip("Seen at glancing angles - panel edges, wheel arches, the roof from low down.")]
        public Color flopColor = new Color(0.015f, 0.015f, 0.02f, 1f);

        [Header("Shift")]
        [Tooltip("Higher = the flop colour stays pinned to the extreme edges.")]
        [Range(0.25f, 8f)] public float shiftFalloff = 2.2f;
        [Range(0.05f, 0.95f)] public float midPoint = 0.45f;
        [Tooltip("0 = soft wash between colours, 1 = hard banded flip.")]
        [Range(0f, 1f)] public float shiftSharpness = 0.35f;

        [Header("Surface")]
        [Range(0f, 1f)] public float metallic = 0.85f;
        [Range(0f, 1f)] public float smoothness = 0.78f;

        [Header("Clear Coat")]
        public bool clearCoat = true;
        [Range(0f, 1f)] public float clearCoatStrength = 1f;
        [Range(0f, 1f)] public float clearCoatSmoothness = 0.95f;

        [Header("Metallic Flake")]
        public bool flake = true;
        public Color flakeColor = Color.white;
        [Tooltip("Flakes are anchored in object space, so they stay stuck to the car as it drives.")]
        [Range(20f, 600f)] public float flakeDensity = 180f;
        [Range(0f, 1f)] public float flakeCoverage = 0.12f;
        [Range(0f, 1f)] public float flakeStrength = 0.5f;
    }
}
