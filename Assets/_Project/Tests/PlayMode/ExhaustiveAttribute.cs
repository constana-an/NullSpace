using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Marks a slow robot test that walks a wrong route, a dead end or a full matrix of cases whose claim is also
    /// proved by the level solver (<c>Tools/LevelSolver/tests/test_level_claims.py</c>, seconds instead of minutes).
    /// Such a test runs only when the environment variable <c>NULLSPACE_TEST_EXHAUSTIVE</c> holds a regex that matches
    /// its fixture's class name: <c>.*</c> for a release-gate run (<c>Tools/verify.sh full</c>), <c>LevelC2</c> while
    /// working on chapter 2 (<c>EXHAUSTIVE=LevelC2 Tools/verify.sh play</c>). Otherwise it is reported as skipped.
    /// Main solutions, Reset and anything only the running game can show (physics, timing, input) stay untagged.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
    public sealed class ExhaustiveAttribute : NUnitAttribute, IApplyToTest
    {
        public const string EnvVar = "NULLSPACE_TEST_EXHAUSTIVE";
        public const string Category = "Exhaustive";

        public void ApplyToTest(Test test)
        {
            test.Properties.Add(PropertyNames.Category, Category);
            if (test.RunState == RunState.NotRunnable || test.RunState == RunState.Ignored) return;
            string className = test.TypeInfo != null ? test.TypeInfo.Name : test.ClassName ?? string.Empty;
            if (Selected(Environment.GetEnvironmentVariable(EnvVar), className)) return;
            test.RunState = RunState.Ignored;
            test.Properties.Set(PropertyNames.SkipReason,
                $"Exhaustive tier: set {EnvVar} to a regex matching '{className}' (Tools/verify.sh full runs them all)");
        }

        /// <summary>True when <paramref name="pattern"/> (the environment value) selects <paramref name="className"/>.</summary>
        public static bool Selected(string pattern, string className)
        {
            if (string.IsNullOrWhiteSpace(pattern)) return false;
            try { return Regex.IsMatch(className, pattern.Trim()); }
            catch (ArgumentException) { return true; } // a bad pattern must not hide tests
        }
    }
}
