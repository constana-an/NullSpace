using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// The slow tier. A test gets this tag when it walks a wrong route, a dead end or a full matrix of cases whose claim
    /// the level solver also proves (<c>Tools/LevelSolver/tests/test_level_claims.py</c>), or when it takes 20 s or
    /// more (testing policy, 2026-12-03: CLAUDE.md "测试分级"). The one exception is a level's main solution: one per
    /// level stays untagged so every `play` run still finishes every level once.
    /// Such a test runs only when the environment variable <c>NULLSPACE_TEST_EXHAUSTIVE</c> holds a regex that matches
    /// its fixture's class name: <c>.*</c> for the release gate (<c>Tools/verify.sh full</c>, also the daily full run),
    /// a chapter's classes while working on it (<c>Tools/verify.sh auto</c> sets it from the change set, or by hand:
    /// <c>EXHAUSTIVE=LevelC2 Tools/verify.sh play</c>). Otherwise it is reported as skipped.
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
