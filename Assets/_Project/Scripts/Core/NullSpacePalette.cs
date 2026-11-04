using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>Colour baseline from GDD 5.2. Use these instead of ad-hoc colour literals.</summary>
    public static class NullSpacePalette
    {
        public static readonly Color Navy = FromHex(0x20243A);
        public static readonly Color Peach = FromHex(0xE9A08E);
        public static readonly Color Salmon = FromHex(0xF0B5A4);
        public static readonly Color Ivory = FromHex(0xF5F0E7);
        public static readonly Color SignalRed = FromHex(0xE34E5B);
        /// <summary>Sealed socket membrane (GDD v1.1 §2.3 "grey"): Navy lifted halfway to Ivory.</summary>
        public static readonly Color Membrane = Color.Lerp(Navy, Ivory, 0.45f);

        static Color FromHex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
