using System.Collections.Generic;

namespace NullSpace.Core
{
    /// <summary>
    /// UI copy by string key, so S7C can swap this table for Unity Localization (zh / en) without touching callers.
    /// Keys are stable; values are the English text. Placeholders follow <see cref="string.Format(string, object[])"/>.
    /// Key labels ("[Tab]") are never part of the copy: callers pass them in from the active binding (v1.1 B7).
    /// Text stays ASCII until the CJK font is in.
    /// </summary>
    public static class UiText
    {
        static readonly Dictionary<string, string> s_English = new Dictionary<string, string>
        {
            // Main menu
            ["menu.title"] = "NULL SPACE",
            ["menu.subtitle"] = "VERTICAL SLICE  -  GREYBOX",
            ["menu.continue"] = "CONTINUE",
            ["menu.continueLevel"] = "CONTINUE  -  {0}",
            ["menu.newGame"] = "NEW GAME",
            ["menu.levelSelect"] = "SELECT LEVEL",
            ["menu.back"] = "BACK",
            ["menu.quit"] = "QUIT",
            ["menu.locked"] = "LOCKED",
            // Pause / completion
            ["pause.mainMenu"] = "MAIN MENU",
            ["complete.level"] = "LEVEL {0} COMPLETE",
            ["complete.endOfDemo"] = "END OF DEMO",
            // Level names (Levels_v0.2 §0.4)
            ["level.Level_01_Entry"] = "01  THE ENTRY",
            ["level.Level_02_Rotation"] = "02  THE ROTATION",
            ["level.Level_03_Connection"] = "03  THE CONNECTION",
            // First-time hints (SYS-02); {0} = binding label
            ["hint.move"] = "[{0}] MOVE   [{1}] LOOK",
            ["hint.scanSpotted"] = "DOOR SPOTTED   [{0}] SCAN",
            ["hint.scan"] = "[{0}] SCAN",
            ["hint.rotate"] = "[{0}] ROTATE",
            ["hint.connect"] = "[{0}] CONNECT",
            ["hint.mouse"] = "MOUSE",
        };

        /// <summary>Text for <paramref name="key"/>; the key itself when it is missing (visible in screenshots and tests).</summary>
        public static string Get(string key) => s_English.TryGetValue(key, out string text) ? text : key;

        public static string Get(string key, params object[] args) => string.Format(Get(key), args);

        public static bool Has(string key) => s_English.ContainsKey(key);

        public static IEnumerable<string> Keys => s_English.Keys;
    }
}
