using System.Collections;
using NullSpace.Props;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.UI;
using UnityEngine.UIElements;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 4 interactive props (Editor/SchoolProps.cs, Props/*.cs), driven with the player's own input (E, left mouse,
    /// crosshair): each one interacts, ends in the right state and comes back to its start on a reset.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SchoolPropsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C4_School";

        [UnityTest, Timeout(120000)]
        public IEnumerator ResetScope_OnlyHere_BellAndStarsSurviveSaveAndUndo()
        {
            yield return LoadAndSettle();
            var cp = Object.FindAnyObjectByType<CheckpointDirector>();
            var bell = SchoolProp.Find<SchoolDismissalBell>("Room_LOBBY");
            var stars = Object.FindAnyObjectByType<SchoolCampusStarsDirector>();
            var here = SchoolProp.Find<SchoolChalkboard>("Room_501");
            var elsewhere = SchoolProp.Find<SchoolCabinetDoor>("Room_N302");
            Assert.AreEqual("A", cp.CurrentZone);
            bell.ApplySaved(true);
            stars.ApplySaved(new[] { "star_501" });
            int remote = elsewhere.ResetCount, local = here.ResetCount;
            int saves = cp.SaveCount;
            Puzzle.RequestPlayerReset();
            yield return WaitUntil(() => cp.SaveCount > saves && Puzzle.State == PuzzleState.Playing, 6f);
            yield return null;
            Assert.AreEqual(local + 1, here.ResetCount);
            Assert.AreEqual(remote, elsewhere.ResetCount);
            Assert.IsTrue(bell.HasRung && cp.LastSaved.schoolBellRung);
            CollectionAssert.Contains(cp.LastSaved.schoolStars, "star_501");

            var root = Hud.GetComponent<UIDocument>().rootVisualElement;
            var saved = root.Q<Label>("save-notice");
            var pause = root.Q<Label>("pause-save");
            Assert.AreEqual(UiText.Get("hud.saved"), saved.text);
            Assert.IsTrue(saved.ClassListContains("save-notice--shown"));
            StringAssert.Contains("501", pause.text);
            Assert.IsTrue(GameMenuView.LowerThird(4));
            yield return WaitSeconds(2.2f);
            Assert.IsFalse(saved.ClassListContains("save-notice--shown"));
            Assert.AreEqual(DisplayStyle.Flex, pause.style.display.value);

            int resets = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 6f);
            yield return null;
            Assert.IsFalse(bell.HasRung || stars.IsEarned("star_501"));
            Assert.AreEqual(DisplayStyle.None, pause.style.display.value);
            Assert.AreEqual(remote + 1, elsewhere.ResetCount);
            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 6f);
            Assert.IsTrue(bell.HasRung && stars.IsEarned("star_501"));
            yield return WaitUntil(() => cp.LastSaved != null, 5f);
            Assert.IsTrue(cp.LastSaved.schoolBellRung);

            yield return LoadAndSettle();
            var restored = Object.FindAnyObjectByType<CheckpointDirector>();
            Assert.AreEqual("cp_a", restored.LoadedCheckpoint);
            Assert.IsTrue(SchoolProp.Find<SchoolDismissalBell>("Room_LOBBY").HasRung);
            Assert.IsTrue(Object.FindAnyObjectByType<SchoolCampusStarsDirector>().IsEarned("star_501"));
            var loaded = Hud.GetComponent<UIDocument>().rootVisualElement;
            Assert.AreEqual(DisplayStyle.None, loaded.Q<Label>("save-notice").resolvedStyle.display);
            StringAssert.Contains("501", loaded.Q<Label>("pause-save").text);
        }

        IEnumerator StandAt(Vector3 feet, float timeout = 3f)
        {
            Motor.Teleport(feet, Quaternion.identity);
            yield return WaitUntil(() => Motor.IsGrounded, timeout);
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Motor.IsGrounded, $"grounded at {feet}");
        }

        /// <summary>Sweeps the crosshair over a line of the strip (fractions of its width / height).</summary>
        IEnumerator Sweep(SchoolChalkboard board, Vector2 from, Vector2 to, int steps)
        {
            for (int i = 0; i <= steps; i++)
            {
                yield return AimAt(board.WorldOf(Vector2.Lerp(from, to, i / (float)steps)));
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Chalk501_TakeWriteEraseReturn_VerbsStayFree_ResetClears()
        {
            yield return LoadAndSettle();
            var board = SchoolProp.Find<SchoolChalkboard>("Room_501");
            Assert.IsNotNull(board, "501 has a chalk strip");
            Assert.AreEqual(ChalkTool.None, board.Held);
            Assert.AreEqual(0f, board.ChalkCoverage(), "the strip starts clean");
            Assert.IsNotNull(GameObject.Find("Room_501").transform.Find("Geometry/SchoolShell/SchoolBoardChalk"), "the class chalk (#48) is its own layer");

            yield return StandAt(new Vector3(-2.3f, 16f, 0.6f));
            // take a chalk from the box on the lectern
            yield return AimAt(board.Chalk.transform.position + Vector3.up * 0.02f);
            Assert.AreSame(board.Chalk, Interaction.CurrentTarget, "crosshair on the chalk box");
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(ChalkTool.Chalk, board.Held, "E takes a chalk");
            Assert.IsTrue(board.Chalk.HandVisual.gameObject.activeInHierarchy, "a stick shows in the hand");

            // write: left button held while the crosshair moves over the strip (from beside the lectern, which hides
            // the strip's low corner from the chalk-box side)
            yield return StandAt(new Vector3(-2.3f, 16f, -1.0f));
            yield return AimAt(board.WorldOf(new Vector2(0.08f, 0.5f)));
            Assert.AreSame(board, Interaction.CurrentTarget, "crosshair on the strip");
            Press(m_Mouse.leftButton);
            yield return Sweep(board, new Vector2(0.08f, 0.5f), new Vector2(0.3f, 0.6f), 12);
            Assert.IsTrue(board.Stroking, "a stroke is being drawn");
            Release(m_Mouse.leftButton);
            yield return null;
            float written = board.ChalkCoverage();
            Assert.Greater(written, 0.002f, "chalk on the strip");
            Assert.Greater(board.Sample(board.WorldOf(new Vector2(0.19f, 0.55f))).x + board.Sample(board.WorldOf(new Vector2(0.2f, 0.55f))).x, 0f, "on the line");
            // and with E held (the other way to draw)
            yield return AimAt(board.WorldOf(new Vector2(0.1f, 0.3f)));
            Press(m_Keyboard.eKey);
            yield return Sweep(board, new Vector2(0.1f, 0.3f), new Vector2(0.28f, 0.3f), 8);
            Release(m_Keyboard.eKey);
            yield return null;
            Assert.AreEqual(ChalkTool.Chalk, board.Held, "E on the strip draws, it does not put the chalk back");
            Assert.Greater(board.ChalkCoverage(), written, "E held draws too");
            written = board.ChalkCoverage();

            // holding the chalk never blocks another verb: CONNECT opens and closes
            yield return Tap(m_Keyboard.cKey);
            Assert.AreNotEqual(NullSpace.Rooms.ConnectMode.Idle, Connect.Mode, "CONNECT with the chalk in hand");
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(NullSpace.Rooms.ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(ChalkTool.Chalk, board.Held);
            Assert.AreEqual(written, board.ChalkCoverage(), "nothing drawn while CONNECT was open");

            // the eraser: wipes the player's strokes, leaves dust
            yield return AimAt(board.Eraser.transform.position + Vector3.up * 0.02f);
            Assert.AreSame(board.Eraser, Interaction.CurrentTarget, "crosshair on the eraser; ray hits: " + RayHits());
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(ChalkTool.Eraser, board.Held, "E swaps the chalk for the eraser");
            yield return AimAt(board.WorldOf(new Vector2(0.06f, 0.55f)));
            Press(m_Mouse.leftButton);
            yield return Sweep(board, new Vector2(0.06f, 0.55f), new Vector2(0.32f, 0.55f), 16);
            yield return Sweep(board, new Vector2(0.32f, 0.3f), new Vector2(0.06f, 0.3f), 16);
            Release(m_Mouse.leftButton);
            yield return null;
            Assert.Less(board.ChalkCoverage(), written * 0.5f, "the eraser takes most of the chalk off");
            Assert.Greater(board.DustCoverage(), 0.002f, "a faint dust haze is left");

            // E at nothing puts the tool back
            Camera.SetPitch(-80f);
            yield return null;
            yield return null;
            Assert.IsNull(Interaction.CurrentTarget);
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(ChalkTool.None, board.Held, "E at nothing puts the eraser back");
            Assert.IsFalse(board.Eraser.IsHeld);
            Assert.AreEqual(board.Eraser.transform, board.Eraser.HandVisual.parent, "the eraser is back on the lectern");

            // leaving the room puts it back too
            Camera.SetPitch(0f);
            yield return StandAt(new Vector3(-2.3f, 16f, 0.6f));
            yield return AimAt(board.Chalk.transform.position + Vector3.up * 0.02f);
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(ChalkTool.Chalk, board.Held);
            yield return StandAt(new Vector3(8.5f, 16f, -2f));              // 502
            yield return null;
            Assert.AreEqual(ChalkTool.None, board.Held, "walking out of 501 puts the chalk back");

            // reset: strokes gone
            yield return StandAt(new Vector3(0f, 16f, -2f));
            Assert.Greater(board.ChalkCoverage() + board.DustCoverage(), 0f);
            int resets = board.ResetCount;
            Puzzle.RequestPlayerReset();
            yield return WaitUntil(() => board.ResetCount > resets, 5f);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(0f, board.ChalkCoverage(0.01f), "reset wipes the chalk");
            Assert.AreEqual(0f, board.DustCoverage(0.001f), "and the dust");
            Assert.AreEqual(ChalkTool.None, board.Held);
        }

        IEnumerator UseAt<T>(T prop, Vector3 feet, Vector3 aim) where T : SchoolProp
        {
            yield return StandAt(feet);
            yield return AimAt(aim);
            Assert.AreSame(prop, Interaction.CurrentTarget, $"crosshair on {prop.name}");
            yield return Tap(m_Keyboard.eKey);
        }

        IEnumerator ResetPuzzle(SchoolProp prop)
        {
            int resets = prop.ResetCount;
            Puzzle.RequestPlayerReset();
            yield return WaitUntil(() => prop.ResetCount > resets, 5f);
            yield return WaitSeconds(0.5f);
        }

        static Vector3 Room(string id, Vector3 local) => GameObject.Find(id).transform.TransformPoint(local);

        [UnityTest, Timeout(120000)]
        public IEnumerator Cabinet302_DoorOpensAndCloses_ResetCloses()
        {
            yield return LoadAndSettle();
            var door = SchoolProp.Find<SchoolCabinetDoor>("Room_N302");
            Assert.IsNotNull(door, "N302 has a specimen cell");
            Assert.IsNotNull(door.transform.parent.Find("Prop_SpecimenCell/SpecimenJar"), "a specimen jar in the cell");
            Quaternion shut = door.Hinge.localRotation;
            Vector3 feet = Room("Room_N302", new Vector3(-2.1f, 0f, 2.6f));
            yield return UseAt(door, feet, door.transform.position);
            Assert.IsTrue(door.IsOpen, "E opens the cabinet door");
            yield return WaitSeconds(0.9f);
            Assert.Greater(door.Openness, 0.99f);
            Assert.Greater(Quaternion.Angle(shut, door.Hinge.localRotation), 80f, "the door swings out");
            yield return AimAt(door.transform.position);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(door.IsOpen, "E again closes it");
            yield return WaitSeconds(0.9f);
            Assert.Less(Quaternion.Angle(shut, door.Hinge.localRotation), 0.5f);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(door.IsOpen);
            yield return ResetPuzzle(door);
            Assert.IsFalse(door.IsOpen, "reset closes the door");
            Assert.Less(Quaternion.Angle(shut, door.Hinge.localRotation), 0.5f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WindowBR3_LatchThenSash_AirLouder_ResetShuts()
        {
            yield return LoadAndSettle();
            var window = SchoolProp.Find<SchoolWindowSash>("Room_BR3");
            Assert.IsNotNull(window, "BR3 has an openable bay");
            Assert.IsNotNull(window.GetComponent<NullSpace.Rooms.WindowGlass>(), "the plate is glass to gaze and light");
            Vector3 feet = Room("Room_BR3", new Vector3(0.2f, 0f, 0.25f));
            yield return StandAt(feet);
            yield return WaitSeconds(0.3f);
            float closedAir = window.AirGain;
            Quaternion shut = window.Sash.localRotation;
            yield return AimAt(window.transform.position);
            Assert.AreSame(window, Interaction.CurrentTarget);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(window.IsOpen);
            yield return WaitSeconds(0.08f);
            Assert.Greater(window.LatchOpenness, 0f, "the latch goes first");
            yield return WaitSeconds(1.0f);
            Assert.Greater(window.SashOpenness, 0.99f, "then the sash opens a crack");
            float angle = Quaternion.Angle(shut, window.Sash.localRotation);
            Assert.That(angle, Is.InRange(5f, 15f), "a crack, not wide open");
            Assert.Greater(window.AirGain, closedAir * 3f, "the courtyard gets louder");
            Assert.IsTrue(window.Air.isPlaying);
            yield return ResetPuzzle(window);
            Assert.IsFalse(window.IsOpen, "reset shuts the window");
            Assert.Less(Quaternion.Angle(shut, window.Sash.localRotation), 0.5f);
            Assert.AreEqual(0f, window.LatchOpenness, 1e-3f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Recorder504_PlayStop_ResetStops()
        {
            yield return LoadAndSettle();
            var rec = SchoolProp.Find<SchoolTapeRecorder>("Room_504");
            Assert.IsNotNull(rec, "504 has a tape recorder");
            Vector3 feet = Room("Room_504", new Vector3(0.8f, 0f, -0.8f));
            yield return UseAt(rec, feet, rec.transform.position + Vector3.up * 0.05f);
            Assert.IsTrue(rec.IsPlaying, "E plays");
            Assert.IsTrue(rec.Tape.isPlaying);
            float a0 = rec.ReelAngle;
            yield return WaitSeconds(0.5f);
            Assert.AreNotEqual(a0, rec.ReelAngle, "the reels turn");
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(rec.IsPlaying, "E again stops");
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(rec.IsPlaying);
            yield return ResetPuzzle(rec);
            Assert.IsFalse(rec.IsPlaying, "reset stops the tape");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TapsT5_OnOff_WaterShowsAndSounds_ResetTurnsOff()
        {
            yield return LoadAndSettle();
            var tap = SchoolProp.Find<SchoolTap>("Room_T5");
            Assert.IsNotNull(tap, "T5's trough taps are interactive (dressing present)");
            Assert.IsFalse(tap.StreamVisible);
            Vector3 feet = Room("Room_T5", new Vector3(tap.transform.parent.parent.InverseTransformPoint(tap.transform.position).x, 0f, 0.3f));
            yield return UseAt(tap, feet, tap.transform.position);
            Assert.IsTrue(tap.IsRunning, "E turns the tap on");
            yield return WaitSeconds(0.6f);
            Assert.IsTrue(tap.StreamVisible, "water runs");
            Assert.IsTrue(tap.WaterSound.isPlaying, "and sounds");
            yield return AimAt(tap.transform.position);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(tap.IsRunning, "E again turns it off");
            yield return WaitSeconds(0.8f);
            Assert.IsFalse(tap.StreamVisible);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(tap.IsRunning);
            yield return ResetPuzzle(tap);
            Assert.IsFalse(tap.IsRunning, "reset turns it off");
            Assert.IsFalse(tap.StreamVisible);
        }

        static string RayHits()
        {
            Transform eye = Camera.transform;
            var hits = Physics.RaycastAll(eye.position, eye.forward, 3f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            return string.Join(", ", System.Linq.Enumerable.Select(hits, h => $"{h.collider.name}@{h.distance:0.00}"));
        }

        static NullSpace.Player.InteractionController Interaction => Motor.GetComponent<NullSpace.Player.InteractionController>();
    }
}
