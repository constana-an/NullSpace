using NullSpace.Core;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5_Night_Amendment §4.1 / §4.2: which time-gated things exist at a time (check_ch5.figure_present /
    /// surface_present). The time texts are the JSON values, lower case.
    /// </summary>
    public static class NightRules
    {
        public const string DayFigure = "day", NightFigure = "night";
        public const string BothSurface = "both", DaySurface = "day", NightSurface = "night";

        /// <summary>A figure ("day" = always, "night" = only at night) is shown, judged and solid at <paramref name="time"/>.</summary>
        public static bool FigurePresent(string figureTime, TimeOfDay time) =>
            !string.Equals(Lower(figureTime, DayFigure), NightFigure) || time == TimeOfDay.Night;

        /// <summary>A shadow surface ("both" | "day" | "night") exists at <paramref name="time"/>.</summary>
        public static bool SurfacePresent(string surfaceTime, TimeOfDay time)
        {
            string t = Lower(surfaceTime, BothSurface);
            return t == BothSurface || (t == DaySurface && time == TimeOfDay.Day) || (t == NightSurface && time == TimeOfDay.Night);
        }

        static string Lower(string value, string fallback) => string.IsNullOrEmpty(value) ? fallback : value.ToLowerInvariant();
    }
}
