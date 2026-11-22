using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// S7C regression heuristic, deliberately not a C# parser: ignore comments and inspect string tokens (including
    /// interpolated/verbatim strings). Flag a standalone uppercase word of at least four letters, even in a mixed-case
    /// sentence. Allow bracketed log prefixes, machine identifiers (USS names, paths, copy keys), room/socket IDs and
    /// binding names. Sentence-case copy and short words are outside this loose rule; PlayMode covers actual UI text.
    /// </summary>
    public class NoHardcodedUiTextTests
    {
        const string Scripts = "Assets/_Project/Scripts/";
        static readonly Regex Tokens = new Regex(
            "//[^\\r\\n]*|/\\*[\\s\\S]*?\\*/|(?:\\$@|@\\$|@)\"(?:\"\"|[^\"])*\"|\\$?\"(?:\\\\[\\s\\S]|[^\"\\\\])*\"|'(?:\\\\.|[^'\\\\])*'");
        static readonly Regex UpperWord = new Regex(@"\b[A-Z]{4,}\b");

        [Test]
        public void UiAndFeedbackScripts_HaveNoObviousEnglishCopyLiterals()
        {
            var paths = new HashSet<string>(Directory.GetFiles(Scripts + "UI", "*.cs", SearchOption.AllDirectories));
            foreach (string path in new[]
            {
                "Rooms/CutInteraction.cs", "Rooms/ConnectController.cs", "Rooms/FoldController.cs", "Rooms/RoomRotationController.cs", "Rooms/DoorTraversalController.cs",
                "Puzzles/EndingDirector.cs", "Puzzles/PuzzleDirector.cs", "Puzzles/RoomScaleController.cs", "Puzzles/DebugToggleInteractable.cs",
                "Player/InteractionController.cs", "Core/ComfortSettings.cs"
            }) paths.Add(Scripts + path);

            var violations = new List<string>();
            foreach (string path in paths.OrderBy(p => p))
            {
                Assert.IsTrue(File.Exists(path), "scan target missing: " + path);
                string source = File.ReadAllText(path);
                foreach (Match token in Tokens.Matches(source))
                {
                    string literal = token.Value;
                    if (literal.StartsWith("//") || literal.StartsWith("/*") || literal.StartsWith("'")) continue;
                    int quote = literal.IndexOf('"');
                    string text = literal.Substring(quote + 1, literal.Length - quote - 2);
                    if (!IsObviousCopy(text)) continue;
                    // The F3 diagnostics heading is developer telemetry, not localized game copy.
                    if (Path.GetFileName(path) == "DebugOverlayView.cs" && text.StartsWith("F3 INPUT  ")) continue;
                    int line = source.Take(token.Index).Count(c => c == '\n') + 1;
                    violations.Add($"{path}:{line}: {literal}");
                }
            }
            Assert.IsEmpty(violations, "move player copy into UiStrings.json:\n" + string.Join("\n", violations));
        }

        static bool IsObviousCopy(string text)
        {
            if (Regex.IsMatch(text, @"^\[[A-Za-z][A-Za-z0-9_. -]*\]")) return false; // [HUD], [Settings], etc.
            if (Regex.IsMatch(text, @"^[A-Za-z0-9_]+(?:[./\\-]+[A-Za-z0-9_]+)+[./]?$")) return false;
            if (Regex.IsMatch(text, @"^[A-Z]+_\d+(?:_[A-Za-z0-9]+)*$")) return false;
            if (text == "WASD" || Regex.IsMatch(text, @"^F\d{1,2}$")) return false; // binding labels
            // A long all-caps word, or a phrase of two or more all-caps words ("BOX IN THE WAY" has only 3-letter words).
            return UpperWord.IsMatch(text) || Regex.IsMatch(text, @"\b[A-Z]{2,}\b(?:\s+\b[A-Z]{2,}\b)+");
        }

        [TestCase("BOX IN THE WAY", true)]
        [TestCase("EXIT BLOCKED AT {0}", true)]
        [TestCase("CONNECT: aim at a red door", true)]
        [TestCase("OFFLINE", true)]
        [TestCase("[Settings] RESET TO DEFAULTS", false)]
        [TestCase("scanner-cell--OFFLINE", false)]
        [TestCase("settings.comfort.SMOOTH", false)]
        [TestCase("R_02", false)]
        [TestCase("WASD", false)]
        [TestCase("RotateExecute", false)]
        [TestCase("[{0}] RESUME", true)]
        public void CopyHeuristic_DistinguishesCopyFromIdentifiers(string literal, bool expected)
        {
            Assert.AreEqual(expected, IsObviousCopy(literal));
        }
    }
}
