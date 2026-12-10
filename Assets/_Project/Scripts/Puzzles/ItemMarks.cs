namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 (slice debug 2026-12-08, concept v0.2 §0 rule 5: numbers and symbols, never words): what is printed on an item
    /// for its <c>code</c>. Cue pages and gels carry a symbol the bundled UI font has; tag / ticket numbers print as they are.
    /// </summary>
    public static class ItemMarks
    {
        public static string Mark(string kind, string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            switch (kind + ":" + code)
            {
                case "score:moon": return "◐";    // ◐
                case "score:door": return "∩";    // ∩ (an arch)
                case "score:street": return "≡";  // ≡
                case "score:curtain": return "♫"; // ♫
                case "gel:amber": return "☀";     // ☀
                case "gel:moonblue": return "◐";  // ◐
                case "programme:mss": return "◐★★"; // moon, star, star: the green salon painting's middle row (P6)
                default: return code;
            }
        }

        /// <summary>Every symbol <see cref="Mark"/> can print (the font subset keeps them).</summary>
        public static readonly string[] Symbols = { "◐", "∩", "≡", "♫", "☀", "★" };
    }
}
