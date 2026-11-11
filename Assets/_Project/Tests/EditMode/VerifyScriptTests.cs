using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class VerifyScriptTests
    {
        [Test]
        public void EveryUnityTestRun_RemovesItsResultXmlBeforeRunning()
        {
            string path = Path.Combine(Application.dataPath, "../Tools/verify.sh");
            string script = File.ReadAllText(path);
            MatchCollection runs = Regex.Matches(script, @"(?m)^[ \t]*(?:t[ \t]+\d+[ \t]+)?unity[ \t]+test\b[^\r\n]*");
            Assert.Greater(runs.Count, 0, "verify.sh must contain unity test commands");
            foreach (Match run in runs)
            {
                Match output = Regex.Match(run.Value,
                    @"--output\s+(?:""(?<path>[^""]+)""|'(?<path>[^']+)'|(?<path>\S+))");
                Assert.IsTrue(output.Success, $"missing result path: {run.Value}");
                string result = output.Groups["path"].Value;
                // A literal path must be an .xml; a shell variable (run_play's "$3") is checked by the rm rule below.
                if (!result.StartsWith("$")) StringAssert.EndsWith(".xml", result);

                // Ignore blank lines and comments, but require removal immediately before this invocation.
                string previous = "";
                foreach (string line in script.Substring(0, run.Index).Split('\n'))
                    if (!string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith("#")) previous = line.Trim();
                string escaped = Regex.Escape(result);
                StringAssert.IsMatch(@"^rm[ \t]+-f[ \t]+(?:""" + escaped + @"""|'" + escaped + @"'|" + escaped
                    + @")[ \t]*(?:#.*)?$", previous,
                    $"remove {result} before {run.Value.Trim()} so stale XML cannot report a green run");
            }
        }
    }
}
