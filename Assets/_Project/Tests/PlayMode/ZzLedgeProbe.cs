using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Issue #69 probe, the method of the original measurement: the player stands on the low surface facing the ledge,
    /// at 4 run-up distances, holds forward and jumps every frame for 3 s (fixed 60 steps/s in the suite); the ledge
    /// is "climbed" if the player is ever grounded within 0.1 m of its top. [Explicit]: runs only when a filter names
    /// it. Cases come from <c>TestResults/ledge_scan/probe_cases.tsv</c> (level, low x y z, high x y z, label; written
    /// by hand from the scan's summary.md, generated configuration only); results go to probe_results.tsv next to it.
    /// Measures, never fails on what it finds (only on a broken case).
    /// </summary>
    [Explicit, PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ZzLedgeProbe : LevelRobotFixture
    {
        string m_Scene = "Prototype_01";
        protected override string SceneName => m_Scene;

        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestResults", "ledge_scan"));

        struct Case { public string Level, Label; public Vector3 Low, High; }

        static List<Case> Cases()
        {
            var cases = new List<Case>();
            string file = Path.Combine(Dir, "probe_cases.tsv");
            if (!File.Exists(file)) return cases;
            foreach (string line in File.ReadAllLines(file))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] f = line.Split('\t');
                float P(int i) => float.Parse(f[i], CultureInfo.InvariantCulture);
                cases.Add(new Case
                {
                    Level = f[0], Low = new Vector3(P(1), P(2), P(3)), High = new Vector3(P(4), P(5), P(6)),
                    Label = f.Length > 7 ? f[7] : ""
                });
            }
            return cases;
        }

        [UnityTest]
        public IEnumerator ClimbEveryListedLedge()
        {
            List<Case> cases = Cases();
            // The case file is hand-written and local (TestResults is not in git): a clean tree has none. Without it
            // there is nothing to measure, so skip instead of failing a whole-suite run that happens to select it.
            if (!File.Exists(Path.Combine(Dir, "probe_cases.tsv")))
                Assert.Ignore("no probe cases (TestResults/ledge_scan/probe_cases.tsv): write them from the scan's summary.md");
            Assert.IsNotEmpty(cases, "probe_cases.tsv has no cases (TestResults/ledge_scan/probe_cases.tsv)");
            var log = new StringBuilder("level\tlabel\tdelta\trunup\thighestGrounded\tclimbed\n");
            string loaded = null;
            foreach (Case c in cases)
            {
                if (loaded != c.Level)
                {
                    m_Scene = c.Level;
                    yield return LoadAndSettle();
                    loaded = c.Level;
                }
                Vector3 dir = new Vector3(c.High.x - c.Low.x, 0f, c.High.z - c.Low.z).normalized;
                foreach (float back in new[] { 0f, 0.4f, 0.8f, 1.2f })
                {
                    Vector3 start = c.Low - dir * back;
                    Motor.Teleport(start + Vector3.up * 0.02f, Quaternion.LookRotation(dir, Vector3.up));
                    Traversal.ResetState();
                    yield return WaitSeconds(0.4f);
                    Camera.SetPitch(0f);
                    Press(m_Keyboard.wKey);
                    float highest = float.NegativeInfinity, end = RobotTime + 3f;
                    while (RobotTime < end && Puzzle.State == PuzzleState.Playing)
                    {
                        Motor.RequestJump();
                        yield return null;
                        if (Motor.IsGrounded) highest = Mathf.Max(highest, Motor.FeetPosition.y);
                    }
                    Release(m_Keyboard.wKey);
                    yield return WaitSeconds(0.3f);
                    bool climbed = highest >= c.High.y - 0.1f;
                    string row = $"{c.Level}\t{c.Label}\t{c.High.y - c.Low.y:0.00}\t{back:0.0}\t{highest:0.00}\t{(climbed ? "YES" : "no")}";
                    log.AppendLine(row);
                    Debug.Log("[LedgeProbe] " + row);
                    if (Puzzle.State != PuzzleState.Playing)
                    {
                        yield return WaitUntil(() => Puzzle.IsComplete, 4f);
                        Puzzle.RequestReset();
                        yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 3f);
                    }
                }
            }
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Path.Combine(Dir, "probe_results.tsv"), log.ToString());
        }
    }
}
