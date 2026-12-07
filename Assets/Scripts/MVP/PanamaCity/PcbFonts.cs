using System;
using UnityEngine;

namespace DripKings.MVP.PanamaCity
{
    /// <summary>Shared access to Unity's built-in text font for procedural signage.</summary>
    public static class PcbFonts
    {
        private static Font cached;

        /// <summary>
        /// TextMesh glyph width is roughly 4.6 world metres per character per unit of
        /// characterSize, so signage has to be sized to the board it sits on or it
        /// overflows across the road.
        /// </summary>
        public static float FitCharacterSize(string text, float boardWidthMetres)
            => Mathf.Clamp(boardWidthMetres / Mathf.Max(1, text.Length) / 4.6f, 0.08f, 0.9f);

        public static Font Builtin()
        {
            if (cached != null) return cached;
            try
            {
                cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch (Exception)
            {
                // Unity 2021 and older only ship Arial.ttf.
            }
            if (cached != null) return cached;
            try
            {
                cached = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            catch (Exception)
            {
                // Signage is decorative: the city still builds without a font.
            }
            return cached;
        }
    }
}
