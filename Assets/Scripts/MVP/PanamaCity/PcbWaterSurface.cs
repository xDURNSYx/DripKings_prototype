using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>Scrolls the sea texture so the Gulf and bay read as moving water.</summary>
    public sealed class PcbWaterSurface : MonoBehaviour
    {
        [SerializeField] private Vector2 driftMetresPerSecond = new Vector2(0.35f, 0.12f);

        private Material waterMaterial;
        private Vector2 baseScale = Vector2.one;
        private Vector2 offset;

        public void Configure(Material material)
        {
            waterMaterial = material;
            // Keep whatever tiling the palette chose instead of overwriting it every frame.
            if (waterMaterial != null && waterMaterial.HasProperty("_BaseMap"))
                baseScale = waterMaterial.GetTextureScale("_BaseMap");
        }

        private void Update()
        {
            if (waterMaterial == null) return;
            offset += driftMetresPerSecond * Time.deltaTime;
            if (baseScale.sqrMagnitude < 1e-6f) baseScale = Vector2.one;
            // Texture space runs one repeat per (1/scale) metres of authored UV.
            var textureOffset = new Vector2(offset.x * baseScale.x, offset.y * baseScale.y);
            if (waterMaterial.HasProperty("_BaseMap"))
                waterMaterial.SetTextureOffset("_BaseMap", textureOffset);
            if (waterMaterial.HasProperty("_MainTex"))
                waterMaterial.SetTextureOffset("_MainTex", textureOffset);
        }
    }
}
