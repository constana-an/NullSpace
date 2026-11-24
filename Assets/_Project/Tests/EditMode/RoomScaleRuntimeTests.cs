using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5 §1.3 SCALE runtime, pure parts: the shell's scaled API (size, wall thickness, doors, Contains, FloorPoint,
    /// door frames), snapshots, the transaction's busy / level rules and Begin / SetProgress / Commit / Rollback without a
    /// player, the box-vs-box test, and the scanner / nameplate size labels. Sandbox_Scale_02's Room_S: 8 × 6 × 8 at
    /// z = 22, levels Half / One / Double, S_02 a north wall door with its sill 1.9 m up on the ledge.
    /// </summary>
    public class RoomScaleRuntimeTests
    {
        const string Json = LevelSceneGenerator.LevelsFolder + "/Sandbox_Scale_02.json";
        const float Eps = 1e-3f;

        readonly List<GameObject> m_Created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in m_Created) Object.DestroyImmediate(go);
            m_Created.Clear();
        }

        RoomShell Build(string roomId)
        {
            RoomLayout layout = LevelLayout.FromJson(File.ReadAllText(Json)).rooms.Single(r => r.roomId == roomId);
            GameObject go = GreyboxRoomBuilder.Build(layout, default);
            m_Created.Add(go);
            Physics.SyncTransforms();
            return go.GetComponent<RoomShell>();
        }

        [Test]
        public void AuthoredShell_IsExactlyAsBefore()
        {
            RoomShell s = Build("Room_S");
            Assert.IsTrue(s.IsScalable);
            Assert.AreEqual(ScaleLevel.One, s.CurrentScale);
            Assert.AreEqual(1f, s.ScaleFactor);
            CollectionAssert.AreEqual(new[] { ScaleLevel.Half, ScaleLevel.One, ScaleLevel.Double }, s.ScaleLevels.ToArray());
            Assert.AreEqual(new Vector3(8f, 6f, 8f), s.Size);
            Assert.AreEqual(0.25f, s.WallThickness, Eps);
            Assert.AreEqual(Vector3.one, s.transform.localScale);
            Assert.AreEqual(2.2f, s.WorldOpening(0).width, Eps);

            RoomShell a = Build("Room_A");
            Assert.IsFalse(a.IsScalable);
            Assert.AreEqual(0, a.ScaleLevels.Count);
        }

        [Test]
        public void HalfScale_ScalesSizeWallsDoorsAndFrames()
        {
            RoomShell s = Build("Room_S");
            s.PlaceSavedScale(ScaleLevel.Half);
            Assert.AreEqual(ScaleLevel.Half, s.CurrentScale);
            Assert.AreEqual(0.5f, s.ScaleFactor);
            Assert.AreEqual(Vector3.one * 0.5f, s.transform.localScale);
            Assert.That(Vector3.Distance(new Vector3(4f, 3f, 4f), s.Size), Is.LessThan(Eps));
            Assert.AreEqual(0.125f, s.WallThickness, Eps);
            Assert.AreEqual(new Vector3(0f, 0f, 22f), s.transform.position, "scales about the floor centre");
            Assert.That(Vector3.Distance(new Vector3(0f, 1.5f, 22f), s.PivotWorld), Is.LessThan(Eps));
            Assert.That(Vector3.Distance(new Vector3(0f, 0f, 22f), s.FloorPoint), Is.LessThan(Eps));

            for (int i = 0; i < s.Doors.Count; i++)
            {
                Assert.AreEqual(1.1f, s.WorldOpening(i).width, Eps, s.Doors[i].socketId);
                Assert.AreEqual(1.1f, s.WorldOpening(i).height, Eps, s.Doors[i].socketId);
            }
            DoorFrame high = s.GetDoorFrame("Socket_S_02");
            Assert.AreEqual(DoorClass.LowWall, high.Class, "a 0.95 m sill is within jump reach (≤ 1.0 m)");
            Assert.AreEqual(0.95f, high.Threshold, Eps, "sill rides the ledge down to half height");
            s.PlaceSavedScale(ScaleLevel.One);
            Assert.AreEqual(DoorClass.HighWall, s.GetDoorFrame("Socket_S_02").Class, "1.9 m at ×1");
            s.PlaceSavedScale(ScaleLevel.Half);
            Assert.AreEqual(1.1f, high.Width, Eps);
            DoorFrame low = s.GetDoorFrame("Socket_S_01");
            Assert.AreEqual(DoorClass.LowWall, low.Class);

            // Inside at ×1, outside at ×½ (and the interior is measured in world metres).
            Vector3 nearWall = new Vector3(3f, 1f, 22f);
            Assert.IsFalse(s.Contains(nearWall));
            Assert.IsTrue(s.Contains(new Vector3(1.9f, 1f, 22f)));
            Assert.That(Vector3.Distance(new Vector3(1.9f, -0.5f, 0f), s.InteriorOffset(new Vector3(1.9f, 1f, 22f))), Is.LessThan(Eps));
        }

        static RotationOccupant StandingAt(float x, float feetY, float z) =>
            new RotationOccupant(new Vector3(x, feetY + 0.9f, z), Vector3.up, 1.8f, 0.35f, 1.65f);

        /// <summary>
        /// 2026-11-24 (user decision): the doorway zone's depth scales with the room. Room_S at ×½ is the E2 / N4 case:
        /// the small door S_02 (1.1 m, sill 0.95 m) on the 1.25 m deep ledge (world z 22.75..24). One metre in front of
        /// the wall is clear now (the unscaled 0.8 m used to reach it); standing in the opening is still the doorway.
        /// </summary>
        [Test]
        public void DoorwayZone_ScalesWithTheRoom()
        {
            RoomShell s = Build("Room_S");
            s.PlaceSavedScale(ScaleLevel.Half);
            Assert.AreEqual(0.5f, s.ScaleFactor);
            var onLedge = StandingAt(0f, 0.96f, 23.0f);          // straight in front of S_02, 1.0 m from the wall
            var inOpening = StandingAt(0f, 0.96f, 23.8f);        // in the opening
            Assert.IsFalse(RoomRotationTransaction.IsInDoorway(s, onLedge), "×½: 1 m in front of the small door is not the doorway");
            Assert.IsTrue(RoomRotationTransaction.IsInDoorway(s, inOpening), "×½: in the opening is the doorway");

            // The depth is 0.8 m × factor: just past it is clear, just inside it is the doorway.
            float face = 22f + s.Size.z * 0.5f;                  // inner face of the north wall
            float depth = RoomRotationTransaction.DoorwayInnerDepth * s.ScaleFactor;
            Assert.IsFalse(RoomRotationTransaction.IsInDoorway(s, StandingAt(0f, 0.96f, face - depth - 0.35f - 0.02f)));
            Assert.IsTrue(RoomRotationTransaction.IsInDoorway(s, StandingAt(0f, 0.96f, face - depth - 0.35f + 0.02f)));

            // ×1 is unchanged (0.8 m), ×2 grows (1.6 m): the S_01 floor-level door on the south wall.
            s.PlaceSavedScale(ScaleLevel.One);
            float south = 22f - s.Size.z * 0.5f;
            Assert.IsTrue(RoomRotationTransaction.IsInDoorway(s, StandingAt(0f, 0.01f, south + 0.8f + 0.35f - 0.02f)), "×1: 0.8 m as before");
            Assert.IsFalse(RoomRotationTransaction.IsInDoorway(s, StandingAt(0f, 0.01f, south + 0.8f + 0.35f + 0.02f)), "×1: 0.8 m as before");
            s.PlaceSavedScale(ScaleLevel.Double);
            south = 22f - s.Size.z * 0.5f;
            Assert.IsTrue(RoomRotationTransaction.IsInDoorway(s, StandingAt(0f, 0.01f, south + 1.6f + 0.35f - 0.02f)), "×2: 1.6 m");
            Assert.IsFalse(RoomRotationTransaction.IsInDoorway(s, StandingAt(0f, 0.01f, south + 1.6f + 0.35f + 0.02f)), "×2: 1.6 m");
        }

        [Test]
        public void DoubleScale_GrowsAndResetPoseReturnsToInitial()
        {
            RoomShell s = Build("Room_S");
            s.PlaceSavedScale(ScaleLevel.Double);
            Assert.That(Vector3.Distance(new Vector3(16f, 12f, 16f), s.Size), Is.LessThan(Eps));
            Assert.AreEqual(4.4f, s.WorldOpening(0).width, Eps);
            Assert.IsTrue(s.Contains(new Vector3(7f, 10f, 29f)));
            Assert.IsTrue(s.ResetPose());
            Assert.AreEqual(ScaleLevel.One, s.CurrentScale);
            Assert.AreEqual(Vector3.one, s.transform.localScale);
        }

        [Test]
        public void Snapshot_CarriesTheScale()
        {
            RoomShell s = Build("Room_S");
            RoomShell.Snapshot one = s.TakeSnapshot();
            s.PlaceSavedScale(ScaleLevel.Half);
            RoomShell.Snapshot half = s.TakeSnapshot();
            s.RestoreSnapshot(one);
            Assert.AreEqual(ScaleLevel.One, s.CurrentScale);
            s.RestoreSnapshot(half);
            Assert.AreEqual(ScaleLevel.Half, s.CurrentScale);
            Assert.AreEqual(0.5f, s.transform.localScale.x, Eps);
        }

        [Test]
        public void PlaceSavedScale_RefusesLevelsTheRoomDoesNotAllow()
        {
            RoomShell a = Build("Room_A");
            Assert.Throws<System.FormatException>(() => a.PlaceSavedScale(ScaleLevel.Half));
            Assert.DoesNotThrow(() => a.PlaceSavedScale(ScaleLevel.One));
        }

        [Test]
        public void ScaleEvents_FireOncePerChange()
        {
            RoomShell s = Build("Room_S");
            int changed = 0;
            s.ScaleChanged += _ => changed++;
            s.PlaceSavedScale(ScaleLevel.Half);
            s.PlaceSavedScale(ScaleLevel.Half);
            s.PlaceSavedScale(ScaleLevel.One);
            Assert.AreEqual(2, changed);
        }

        [Test]
        public void Transaction_RefusesFixedRoomsSameAndUnknownLevels()
        {
            RoomShell a = Build("Room_A");
            RoomShell s = Build("Room_S");
            Assert.AreEqual(ScaleRejection.NotScalable, RoomScaleTransaction.Check(a, ScaleLevel.Half, null, out _));
            Assert.AreEqual(ScaleRejection.LevelNotAllowed, RoomScaleTransaction.Check(s, ScaleLevel.One, null, out _));
            Assert.AreEqual(ScaleRejection.None, RoomScaleTransaction.Check(s, ScaleLevel.Half, null, out _));
            Assert.AreEqual(ScaleRejection.None, RoomScaleTransaction.Check(s, ScaleLevel.Double, null, out _));
        }

        [Test]
        public void Transaction_LocksAnimatesAndCommitsExactly()
        {
            RoomShell s = Build("Room_S");
            int starting = 0, committed = 0;
            var scaling = new List<bool>();
            s.ScaleStarting += _ => starting++;
            s.ScaleCommitted += _ => committed++;
            s.ScalingChanged += (_, on) => scaling.Add(on);

            RoomScaleTransaction tx = RoomScaleTransaction.Begin(s, ScaleLevel.Half, null);
            Assert.AreEqual(ScaleTransactionState.Validated, tx.State);
            Assert.IsTrue(s.IsBusy);
            Assert.AreSame(tx, s.ActiveScale);
            Assert.AreEqual(1, starting);
            Assert.AreEqual(ScaleRejection.Locked, RoomScaleTransaction.Check(s, ScaleLevel.Double, null, out _));
            Assert.Throws<System.InvalidOperationException>(() => s.RestoreSnapshot(s.TakeSnapshot()));
            Assert.IsFalse(s.ResetPose(), "Reset waits for the change to finish");

            tx.SetProgress(0.5f);
            Assert.AreEqual(ScaleTransactionState.Animating, tx.State);
            Assert.AreEqual(Mathf.Sqrt(0.5f), s.ScaleFactor, Eps, "geometric interpolation");
            Assert.AreEqual(ScaleLevel.One, s.CurrentScale, "the level only changes on commit");

            tx.Commit();
            Assert.AreEqual(ScaleTransactionState.Committed, tx.State);
            Assert.AreEqual(ScaleLevel.Half, s.CurrentScale);
            Assert.AreEqual(0.5f, s.ScaleFactor);
            Assert.AreEqual(0.5f, s.transform.localScale.x, 0f, "exact, no accumulated error");
            Assert.IsFalse(s.IsBusy);
            Assert.AreEqual(1, committed);
            CollectionAssert.AreEqual(new[] { true, false }, scaling);
        }

        [Test]
        public void Transaction_RollbackRestoresAndRaisesNoCommit()
        {
            RoomShell s = Build("Room_S");
            int committed = 0;
            s.ScaleCommitted += _ => committed++;
            RoomScaleTransaction tx = RoomScaleTransaction.Begin(s, ScaleLevel.Double, null);
            tx.SetProgress(0.7f);
            tx.Rollback();
            Assert.AreEqual(ScaleTransactionState.RolledBack, tx.State);
            Assert.AreEqual(ScaleLevel.One, s.CurrentScale);
            Assert.AreEqual(Vector3.one, s.transform.localScale);
            Assert.IsFalse(s.IsBusy);
            Assert.AreEqual(0, committed);
            Assert.Throws<System.InvalidOperationException>(() => tx.Commit());
        }

        [Test]
        public void BoxesOverlap_SeparatingAxes()
        {
            Vector3 h = Vector3.one * 0.4f;
            Assert.IsTrue(RoomScaleTransaction.BoxesOverlap(Vector3.zero, Quaternion.identity, h, new Vector3(0.7f, 0f, 0f), Quaternion.identity, h));
            Assert.IsFalse(RoomScaleTransaction.BoxesOverlap(Vector3.zero, Quaternion.identity, h, new Vector3(0.8f, 0f, 0f), Quaternion.identity, h),
                "touching is not overlapping");
            Assert.IsFalse(RoomScaleTransaction.BoxesOverlap(Vector3.zero, Quaternion.identity, h, new Vector3(0f, 0.85f, 0f), Quaternion.identity, h));
            Quaternion turned = Quaternion.Euler(0f, 45f, 0f);
            Assert.IsTrue(RoomScaleTransaction.BoxesOverlap(Vector3.zero, Quaternion.identity, h, new Vector3(0.9f, 0f, 0f), turned, h),
                "a 45° box reaches 0.57 m");
            Assert.IsFalse(RoomScaleTransaction.BoxesOverlap(Vector3.zero, Quaternion.identity, h, new Vector3(1.0f, 0f, 0f), turned, h));
        }

        [Test]
        public void SizeLabels_ScannerAndNameplate()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(Json));
            RoomGraph g = RoomGraph.FromLayout(level);
            DoorSocketInfo s1 = g.Socket("Socket_S_01");
            Assert.AreEqual("2.2 m", NullSpace.UI.ScannerView.SizeLabel(g, s1, g.PartnerOf("Socket_S_01"), out bool mismatch).Replace("米", "m"));
            Assert.IsFalse(mismatch);
            Assert.IsNull(DoorNameplate.SizeLockLine(g, "Socket_S_01", g.PartnerOf("Socket_S_01")));
            Assert.IsNull(NullSpace.UI.ScannerView.SizeLabel(g, g.Socket("Socket_G_02"), g.PartnerOf("Socket_G_02"), out _),
                "doors between fixed-size rooms show no size");

            g.SetRoomScale("Room_S", ScaleLevel.Half);
            Assert.IsTrue(g.IsSizeLocked("Socket_S_01"));
            Assert.IsTrue(g.IsSizeLocked("Socket_A_01"), "both ends are locked");
            NullSpace.UI.ScannerView.SizeLabel(g, s1, "Socket_A_01", out mismatch);
            Assert.IsTrue(mismatch);
            Assert.AreEqual("1.1 ≠ 2.2 m", DoorNameplate.SizeLockLine(g, "Socket_S_01", "Socket_A_01"));
            Assert.AreEqual("2.2 ≠ 1.1 m", DoorNameplate.SizeLockLine(g, "Socket_A_01", "Socket_S_01"));
            Assert.IsFalse(g.IsSizeLocked("Socket_S_03"), "the ×½ small door matches the 1.1 m closet door");

            g.SetScaling("Room_S", true);
            Assert.IsTrue(g.IsSizeLocked("Socket_S_03"), "every link of a scaling room is closed");
            Assert.IsNull(DoorNameplate.SizeLockLine(g, "Socket_S_03", "Socket_B_01"), "no marker while it animates");
        }
    }
}
