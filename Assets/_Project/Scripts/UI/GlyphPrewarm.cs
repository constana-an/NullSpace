using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Issues #23 / #27 (2026-12-14): the UI font is a TTF (<c>Theme.uss</c> → NullSpaceSansSC), so UI Toolkit renders it
    /// through a dynamic SDF atlas and rasterises each glyph the first time any label lays it out. The first ROTATE
    /// preview / CONNECT hint of a run therefore spent 8–13 ms in <c>FontEngine.GlyphRasterizer</c> inside
    /// <c>UIElements.UpdateLayout</c> and showed a 50 ms frame (Development build, <c>-spikemarkers</c>).
    /// <para>On the first HUD of the run (level load, inside the loading hitch) a hidden label lays out every character of
    /// the current language's string table plus printable ASCII once, then removes itself after its first layout. The
    /// atlas lives on the font asset for the whole process, so this happens once per language. <c>-noglyphwarm</c>
    /// turns it off (A/B).</para>
    /// </summary>
    public static class GlyphPrewarm
    {
        public const string DisableArgument = "-noglyphwarm";
        public const string ElementName = "glyph-prewarm";

        static UiLanguage? s_Warmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Warmed = null;

        /// <summary>Did this process already warm <paramref name="language"/> (tests)?</summary>
        public static bool IsWarmed(UiLanguage language) => s_Warmed == language;

        /// <summary>Printable ASCII plus every character of every string in <paramref name="language"/>, each once.</summary>
        public static string Characters(UiLanguage language)
        {
            var set = new SortedSet<char>();
            for (char c = ' '; c <= '~'; c++) set.Add(c);
            foreach (string key in UiText.Keys)
                foreach (char c in UiText.Get(language, key))
                    if (!char.IsControl(c) && !char.IsSurrogate(c)) set.Add(c);
            return new string(set.ToArray());
        }

        /// <summary>Lay the current language's characters out once under <paramref name="root"/> (no-op when already
        /// warmed or disabled). The label is invisible and is removed after its first layout pass.</summary>
        public static void Warm(VisualElement root)
        {
            if (root == null || s_Warmed == UiText.Language) return;
            if (Environment.GetCommandLineArgs().Contains(DisableArgument)) return;
            s_Warmed = UiText.Language;
            var label = new Label(Characters(UiText.Language)) { name = ElementName, pickingMode = PickingMode.Ignore, enableRichText = false };
            label.style.position = Position.Absolute;
            label.style.left = 0;
            label.style.top = 0;
            label.style.width = 1600;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.visibility = Visibility.Hidden;
            label.RegisterCallback<GeometryChangedEvent>(_ => label.RemoveFromHierarchy());
            root.Add(label);
        }
    }
}
