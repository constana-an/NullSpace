using NullSpace.Core;

namespace NullSpace.Playtests
{
    /// <summary>
    /// V12 step 06: switches and density for the two ambient effects of the sanctuary
    /// (night-street lamp dust, water-court mist). Pure logic, covered by EditMode tests.
    /// Command line: <c>-nov12fx</c> turns both off, <c>-nov12dust</c> / <c>-nov12mist</c> one each.
    /// </summary>
    public readonly struct V12FxOptions
    {
        public const string AllOffFlag = "-nov12fx";
        public const string DustOffFlag = "-nov12dust";
        public const string MistOffFlag = "-nov12mist";

        public readonly bool Dust, Mist;

        public V12FxOptions(bool dust, bool mist) { Dust = dust; Mist = mist; }

        public static readonly V12FxOptions Default = new V12FxOptions(true, true);

        /// <summary>Exact, case-insensitive match of each flag. Null or empty args = both on.</summary>
        public static V12FxOptions Parse(string[] args)
        {
            bool all = false, dust = false, mist = false;
            if (args != null)
                foreach (string a in args)
                {
                    if (string.IsNullOrEmpty(a)) continue;
                    if (Is(a, AllOffFlag)) all = true;
                    else if (Is(a, DustOffFlag)) dust = true;
                    else if (Is(a, MistOffFlag)) mist = true;
                }
            return new V12FxOptions(!all && !dust, !all && !mist);
        }

        static bool Is(string a, string flag) => string.Equals(a, flag, System.StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Share of the authored particle budget. Performance detail halves both; reduced motion
        /// removes the drifting dust (many small moving points) and halves the slow mist.
        /// </summary>
        public static float DustDensity(DisplaySettings.DetailMode detail, RotationComfort comfort) =>
            comfort == RotationComfort.ReducedMotion ? 0f
            : detail == DisplaySettings.DetailMode.Performance ? 0.5f : 1f;

        public static float MistDensity(DisplaySettings.DetailMode detail, RotationComfort comfort)
        {
            float d = detail == DisplaySettings.DetailMode.Performance ? 0.5f : 1f;
            return comfort == RotationComfort.ReducedMotion ? d * 0.5f : d;
        }

        /// <summary>Drift speed scale; reduced motion keeps the mist almost still.</summary>
        public static float MotionScale(RotationComfort comfort) =>
            comfort == RotationComfort.ReducedMotion ? 0.4f : 1f;
    }
}
