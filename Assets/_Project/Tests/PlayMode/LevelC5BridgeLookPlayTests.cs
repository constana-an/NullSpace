using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// c5-bridge-flush (user playtest 2026-12-02). Bridge ends: every figure bridge's renderer ends flush with its banks
    /// (no part of the slab stands proud of the floor it rests on) while its BoxCollider keeps the generator's size.
    /// Paint: a revealed bridge's paint settles into the faint trace (fades after the reveal, snaps on a state set,
    /// back to the preview when gone); a door figure keeps its own paint until real.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC5BridgeLookPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        static AnamorphFigure Figure(string id) => AnamorphSystem.Find().Figure(id);

        [UnityTest]
        [Exhaustive] // 25 s under load (2026-12-03)
        public IEnumerator BridgeEnds_FlushWithTheBanks_CollidersUnchanged()
        {
            yield return LoadAndSettle();
            var figures = Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => f.IsBridge).ToList();
            Assert.That(figures.Count, Is.GreaterThanOrEqualTo(9)); // F_D_N gave way to the moon well (2026-12-07)
            var report = new List<string>();
            var failures = new List<string>();
            int trimmed = 0;
            foreach (AnamorphFigure f in figures)
            {
                var box = f.Bridge.GetComponent<BoxCollider>();
                var filter = f.Bridge.transform.Find(f.Bridge.name + "_Visual").GetComponent<MeshFilter>();
                Assert.AreEqual(0.25f, box.size.y, 1e-4f, $"{f.Id} collider thickness");
                Assert.AreEqual(Vector3.zero, box.center, $"{f.Id} collider centre");
                if (filter.sharedMesh.name.EndsWith("_Trimmed")) trimmed++;
            }
            var checkedIds = new HashSet<string>();
            foreach (TimeOfDay time in new[] { TimeOfDay.Day, TimeOfDay.Night })
            {
                NightDirector.Active.SetTimeForTest(time);
                yield return WaitSeconds(0.3f);
                foreach (AnamorphFigure f in figures)
                {
                    if (time == TimeOfDay.Night) f.SetNightState(true, true);
                    f.SetRealImmediate(true);
                }
                Physics.SyncTransforms();
                yield return null;
                foreach (AnamorphFigure f in figures)
                {
                    if (!f.Bridge.activeInHierarchy || checkedIds.Contains(f.Id)) continue; // night-only figure by day
                    checkedIds.Add(f.Id);
                    CheckEnds(f, report, failures);
                }
            }
            Debug.Log("[LevelC5BridgeLook] " + string.Join("\n", report));
            Assert.IsEmpty(failures, string.Join("; ", failures));
            Assert.That(checkedIds.Count, Is.GreaterThanOrEqualTo(figures.Count - 1), "bridges checked: " + string.Join(",", checkedIds));
            Assert.That(trimmed, Is.GreaterThanOrEqualTo(figures.Count - 1), "trimmed plank renderers");
        }

        static void CheckEnds(AnamorphFigure f, List<string> report, List<string> failures)
        {
            Transform visual = f.Bridge.transform.Find(f.Bridge.name + "_Visual");
            Mesh mesh = visual.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(f.Bridge.name + "_Trimmed", mesh.name, $"{f.Id}: the plank renderer is trimmed");
            Vector3 axis = f.Bridge.transform.forward;
            Vector3 centre = f.Bridge.transform.position;
            // each end: the highest renderer vertex resting over a bank must not stand above it
            foreach (int sign in new[] { -1, 1 })
            {
                float worst = float.NegativeInfinity;
                string at = "";
                foreach (Vector3 v in mesh.vertices.Distinct())
                {
                    Vector3 w = visual.TransformPoint(v);
                    if (Vector3.Dot(w - centre, axis) * sign < 0f) continue;
                    if (!Support(w + Vector3.up * 0.6f, f.Bridge, out float ground)) continue;
                    if (ground < w.y - 0.6f) continue; // the vertex hangs over the pit: not resting on a bank
                    float proud = w.y - ground;
                    if (proud > worst) { worst = proud; at = $"{w}"; }
                }
                string end = sign < 0 ? "from" : "to";
                report.Add($"{f.Id} {end}: highest renderer vertex over a bank {worst:+0.000;-0.000} m at {at}");
                if (worst > 0.012f) failures.Add($"{f.Id} {end} end stands proud of the bank by {worst:0.000} m at {at}");
            }
        }

        static bool Support(Vector3 from, GameObject ignore, out float y)
        {
            y = float.NaN;
            float best = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(ignore.transform) || h.collider.GetComponentInParent<PlayerMotor>() != null) continue;
                if (h.distance < best) { best = h.distance; y = h.point.y; }
            }
            return best < float.MaxValue;
        }

        [UnityTest]
        [Exhaustive] // 23 s under load (2026-12-03)
        public IEnumerator BridgePaint_SettlesAfterTheReveal_SnapsOnSet_PreviewWhenGone()
        {
            yield return LoadAndSettle();
            AnamorphFigure f = Figure("F_S2");
            BoulleePaintLook look = f.GetComponent<BoulleePaintLook>();
            Assert.IsNotNull(look, "F_S2 paint look");
            Assert.IsFalse(look.SettleOnly);
            Assert.AreEqual(0f, look.Settled, "not real: the preview");

            // a real reveal: from the eye
            Motor.Teleport(f.Eye - Vector3.up * 1.65f, Quaternion.identity);
            yield return WaitSeconds(0.3f);
            yield return AimAt(f.LookPoint);
            yield return WaitUntil(() => f.IsReal, 4f);
            Assert.IsTrue(f.IsReal, $"F_S2 real (distance {f.LastDistance:0.00}, angle {f.LastAngle:0.0})");
            yield return null;
            Assert.That(look.Settled, Is.LessThan(0.3f), "the trace fades in after the reveal flash");
            yield return WaitSeconds(BoulleePaintLook.SettleDelay + BoulleePaintLook.SettleSeconds + 0.2f);
            Assert.AreEqual(1f, look.Settled, 1e-3f, "settled");
            Material m = f.Paint.First(r => r != null).sharedMaterial;
            Assert.AreEqual(1f, m.GetFloat("_Settled"), 1e-3f);

            // gone: the preview at once; a state set (Reset / Undo / load) snaps to the settled trace
            f.SetRealImmediate(false);
            yield return null;
            Assert.AreEqual(0f, look.Settled, "gone: the preview");
            f.SetRealImmediate(true);
            yield return null;
            Assert.AreEqual(1f, look.Settled, 1e-3f, "set real: snaps");
        }

        [UnityTest]
        [Exhaustive] // 22 s under load (2026-12-03)
        public IEnumerator DoorPaint_OwnPaintUntilReal_ThenTheTrace()
        {
            yield return LoadAndSettle();
            AnamorphFigure f = Figure("F_S1");
            BoulleePaintLook look = f.GetComponent<BoulleePaintLook>();
            Assert.IsNotNull(look, "F_S1 door paint look");
            Assert.IsTrue(look.SettleOnly);
            Renderer paint = f.Paint.First(r => r != null);
            Material own = paint.sharedMaterial;
            yield return null;
            Assert.IsFalse(look.Applied, "not real: the door keeps its own paint");
            Assert.AreSame(own, paint.sharedMaterial);
            f.SetRealImmediate(true);
            yield return null;
            Assert.IsTrue(look.Applied);
            Assert.AreEqual(1f, look.Settled, 1e-3f);
            Assert.AreEqual(1f, paint.sharedMaterial.GetFloat("_Plain"));
            f.SetRealImmediate(false);
            yield return null;
            Assert.IsFalse(look.Applied, "concealed again: its own paint");
            Assert.AreSame(own, paint.sharedMaterial);
        }
    }
}
