using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Stuck hint (2026-11-14): <see cref="StuckSolver"/> on small synthetic levels. "Stuck" must only be reported when
    /// it is certain, so most cases here check that an uncertain situation (a red door, a cut, a rotatable room, a box,
    /// a plate, a beam that may change) counts as "may still get out".
    /// </summary>
    public class StuckSolverTests
    {
        /// <summary>Hall (spawn) → Goal through a fixed door; Hall has a floor cut down into Pit, whose cut is overhead.</summary>
        static StuckWorld Pit()
        {
            var w = new StuckWorld { PlayerRoom = "Pit", GoalRoom = "Goal" };
            w.AddRoom("Hall");
            w.AddRoom("Pit");
            w.AddRoom("Goal");
            w.AddSocket("Hall_x", "Hall");
            w.AddSocket("Goal_x", "Goal");
            w.Link("Hall_x", "Goal_x");
            StuckSocket top = w.AddSocket("Hall_c", "Hall", SocketKind.Cut);
            StuckSocket bottom = w.AddSocket("Pit_c", "Pit", SocketKind.Cut, departable: false);
            top.CutPartner = "Pit_c";
            bottom.CutPartner = "Hall_c";
            top.IsCut = bottom.IsCut = true;
            w.Link("Hall_c", "Pit_c");
            return w;
        }

        static StuckVerdict Eval(StuckWorld w) => StuckSolver.Evaluate(w);

        [Test]
        public void TrappedPit_IsStuck()
        {
            StuckVerdict v = Eval(Pit());
            Assert.IsTrue(v.Stuck, v.Reason);
            CollectionAssert.AreEquivalent(new[] { "Pit" }, v.Reachable);
        }

        [Test]
        public void SameLevel_FromTheHall_IsNotStuck()
        {
            StuckWorld w = Pit();
            w.PlayerRoom = "Hall";
            Assert.IsFalse(Eval(w).Stuck);
        }

        [Test]
        public void PlayerInGoal_NoGoal_OutsideRooms_Unjudgeable_AreNeverStuck()
        {
            StuckWorld w = Pit();
            w.PlayerRoom = "Goal";
            Assert.IsFalse(Eval(w).Stuck);
            w = Pit();
            w.GoalRoom = null;
            Assert.IsFalse(Eval(w).Stuck);
            w = Pit();
            w.PlayerRoom = null;
            Assert.IsFalse(Eval(w).Stuck);
            w = Pit();
            w.Unjudgeable = "player gravity differs";
            Assert.IsFalse(Eval(w).Stuck);
            w = Pit();
            w.Rooms["Pit"].Unjudgeable = true;
            Assert.IsFalse(Eval(w).Stuck, "exterior / open-top / sideways rooms are never judged");
        }

        [Test]
        public void PitWithRedDoorOut_IsNotStuck_WithDiscoveredTarget()
        {
            StuckWorld w = Pit();
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable);
            w.AddSocket("Hall_r", "Hall", SocketKind.Reconfigurable, departable: false); // arrival side may be high
            Assert.IsFalse(Eval(w).Stuck, "CONNECT Pit_r -> Hall_r and walk out");
        }

        static StuckWorld UndiscoveredTarget(SocketKind kind)
        {
            StuckWorld w = Pit();
            w.AddSocket("Pit_new", "Pit", kind);
            w.AddSocket("Hall_new", "Hall", kind, departable: false).Discovered = false;
            return w;
        }

        [TestCase(SocketKind.Reconfigurable)]
        [TestCase(SocketKind.Fold)]
        public void NewLinkTarget_UndiscoveredAndWithoutADiscoveryPath_IsStuck(SocketKind kind)
        {
            StuckVerdict v = Eval(UndiscoveredTarget(kind));
            Assert.IsTrue(v.Stuck, v.Reason);
            CollectionAssert.AreEquivalent(new[] { "Pit" }, v.Reachable);
        }

        [TestCase(SocketKind.Reconfigurable)]
        [TestCase(SocketKind.Fold)]
        public void NewLinkTarget_DiscoveredWindowVisibleOrOtherwiseDiscoverable_IsNotStuck(SocketKind kind)
        {
            StuckWorld w = UndiscoveredTarget(kind);
            w.Sockets["Hall_new"].Discovered = true;
            Assert.IsFalse(Eval(w).Stuck, "an already discovered target remains selectable");

            w = UndiscoveredTarget(kind);
            w.Sockets["Hall_new"].DiscoveryRooms.Add("Pit");
            Assert.IsFalse(Eval(w).Stuck, "a real window sightline from reach may reveal a target in a windowless room");

            w = UndiscoveredTarget(kind);
            w.DiscoveryUnbounded = true;
            Assert.IsFalse(Eval(w).Stuck, "shoji and reflection discovery stay an upper estimate");
        }

        [TestCase(SocketKind.Reconfigurable)]
        [TestCase(SocketKind.Fold)]
        public void CurrentLink_DoesNotRequireTargetDiscovery(SocketKind kind)
        {
            StuckWorld w = UndiscoveredTarget(kind);
            w.Link("Pit_new", "Hall_new");
            Assert.IsFalse(Eval(w).Stuck, "walking an existing link discovers the far room");
        }

        [Test]
        public void PitRedDoor_ThatCannotHelp_StaysStuck()
        {
            // Out of reach (a ceiling hatch), disabled, or of another type: none of them is a way out.
            StuckWorld w = Pit();
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable, departable: false);
            w.AddSocket("Hall_r", "Hall", SocketKind.Reconfigurable);
            Assert.IsTrue(Eval(w).Stuck, "the pit's red door is overhead");

            w = Pit();
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable).Enabled = false;
            w.AddSocket("Hall_r", "Hall", SocketKind.Reconfigurable);
            Assert.IsTrue(Eval(w).Stuck, "disabled red doors never connect");

            w = Pit();
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable).Type = "Large";
            w.AddSocket("Hall_r", "Hall", SocketKind.Reconfigurable);
            Assert.IsTrue(Eval(w).Stuck, "only red doors of the same type connect");
        }

        [Test]
        public void PitWithUncutWallCutOut_IsNotStuck()
        {
            StuckWorld w = Pit();
            StuckSocket a = w.AddSocket("Pit_w", "Pit", SocketKind.Cut);
            StuckSocket b = w.AddSocket("Goal_w", "Goal", SocketKind.Cut, departable: false);
            a.CutPartner = "Goal_w";
            b.CutPartner = "Pit_w";
            Assert.IsFalse(Eval(w).Stuck, "cut the wall and walk through");
        }

        [Test]
        public void PitWithCutOverhead_IsStuck()
        {
            StuckWorld w = Pit();
            StuckSocket a = w.AddSocket("Pit_k", "Pit", SocketKind.Cut, departable: false);
            StuckSocket b = w.AddSocket("Goal_k", "Goal", SocketKind.Cut);
            a.CutPartner = "Goal_k";
            b.CutPartner = "Pit_k";
            Assert.IsTrue(Eval(w).Stuck, "a cut in the pit's ceiling cannot be climbed through");
        }

        [Test]
        public void PitWithFoldPanel_IsNotStuck()
        {
            StuckWorld w = Pit();
            w.AddSocket("Pit_f", "Pit", SocketKind.Fold);
            w.AddSocket("Hall_f", "Hall", SocketKind.Fold, departable: false);
            Assert.IsFalse(Eval(w).Stuck, "FOLD Pit_f -> Hall_f");
        }

        [Test]
        public void RotatablePit_ThatCouldBringItsDoorDown_IsNotStuck()
        {
            StuckWorld w = Pit();
            w.Rooms["Pit"].Rotatable = true;
            w.AddSocket("Pit_x", "Pit", departable: false); // a high wall door in the current pose
            w.AddSocket("Goal_y", "Goal");
            w.Link("Pit_x", "Goal_y");
            Assert.IsFalse(Eval(w).Stuck, "some pose turns Pit_x into a low door or a floor hatch");

            w.Rooms["Pit"].Rotatable = false;
            Assert.IsTrue(Eval(w).Stuck, "the same door in a fixed room stays out of reach");
        }

        [Test]
        public void BoxInPit_IsNotStuck_BoxElsewhere_IsStuck()
        {
            StuckWorld w = Pit();
            w.AddSocket("Pit_x", "Pit", departable: false);
            w.AddSocket("Goal_y", "Goal");
            w.Link("Pit_x", "Goal_y");
            Assert.IsTrue(Eval(w).Stuck);

            w.BoxRooms.Add("Pit");
            Assert.IsFalse(Eval(w).Stuck, "stand on the box to reach the high door");

            w.BoxRooms.Clear();
            w.BoxRooms.Add("Hall");
            Assert.IsTrue(Eval(w).Stuck, "a box the player can no longer touch does not help");

            w.BoxRooms.Clear();
            w.BoxRooms.Add(null);
            Assert.IsFalse(Eval(w).Stuck, "a box outside every room is unknown: assume it helps");
        }

        [Test]
        public void BoxCirclingAnIceLoop_CountsAsUsable_Issue74()
        {
            // Same shape as the box case above: the only box is somewhere the player cannot reach or affect.
            StuckWorld w = Pit();
            w.AddSocket("Pit_x", "Pit", departable: false);
            w.AddSocket("Goal_y", "Goal");
            w.Link("Pit_x", "Goal_y");
            w.BoxRooms.Add("Hall");
            Assert.IsTrue(Eval(w).Stuck, "a parked box out of reach does not help");

            w.LoopBoxRooms.Add("Hall"); // ...but it is circling an ice loop: CONNECT re-routes it out (Issue #74)
            Assert.IsFalse(Eval(w).Stuck, "a looping box counts as a usable box");
        }

        [Test]
        public void BoxThatACutCouldDropIntoReach_Helps()
        {
            // The pit has an uncut ceiling cut under a box upstairs: cutting it drops the box into the pit.
            StuckWorld w = Pit();
            w.AddSocket("Pit_x", "Pit", departable: false);
            w.AddSocket("Goal_y", "Goal");
            w.Link("Pit_x", "Goal_y");
            w.AddRoom("Loft");
            StuckSocket a = w.AddSocket("Pit_k", "Pit", SocketKind.Cut, departable: false);
            StuckSocket b = w.AddSocket("Loft_k", "Loft", SocketKind.Cut);
            a.CutPartner = "Loft_k";
            b.CutPartner = "Pit_k";
            w.BoxRooms.Add("Loft");
            Assert.IsFalse(Eval(w).Stuck);
        }

        /// <summary>Pit whose only exit is a fixed door to the goal that a light sensor in the pit powers.</summary>
        static StuckWorld DarkPit(bool lit)
        {
            StuckWorld w = Pit();
            StuckSocket exit = w.AddSocket("Pit_x", "Pit");
            exit.Powered = lit;
            exit.PowerControlled = true;
            w.AddSocket("Goal_y", "Goal");
            w.Link("Pit_x", "Goal_y");
            w.PowerSources.Add(new StuckPowerSource { Id = "Sensor_Pit", RoomId = "Pit", Active = lit, Powers = new[] { "Pit_x" } });
            return w;
        }

        [Test]
        public void DarkPit_NothingCanChange_IsStuck_LitPit_IsNot()
        {
            Assert.IsTrue(Eval(DarkPit(lit: false)).Stuck, "frozen world: the sensor stays dark");
            Assert.IsFalse(Eval(DarkPit(lit: true)).Stuck);
        }

        [Test]
        public void DarkPit_SensorHitByABeamInsideItsDebounce_IsNotStuck()
        {
            StuckWorld w = DarkPit(lit: false);
            w.PowerSources[0].Active = true; // what StuckDetector passes for a sensor a current beam hits
            Assert.IsFalse(Eval(w).Stuck);
        }

        [Test]
        public void DarkPit_BeamThroughAVolatileRoom_MayChange_IsNotStuck()
        {
            // A sunlit room S with a red door; the pit has a red hatch overhead. Re-linking the hatch to S's red door
            // could pour light into the pit (light passes doors whatever their power or class).
            StuckWorld w = DarkPit(lit: false);
            w.AddRoom("Sun").HasApertures = true;
            w.AddSocket("Sun_r", "Sun", SocketKind.Reconfigurable);
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable, departable: false);
            w.Traces.Add(new[] { "Sun" });
            Assert.IsFalse(Eval(w).Stuck);
        }

        [Test]
        public void DarkPit_BeamThatNoActionCanReach_StaysStuck()
        {
            // Same, but the red door the pit could link to is in a dark room; the sunlit room has none.
            StuckWorld w = DarkPit(lit: false);
            w.AddRoom("Sun").HasApertures = true;
            w.AddRoom("Cellar");
            w.AddSocket("Cellar_r", "Cellar", SocketKind.Reconfigurable);
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable, departable: false);
            w.Traces.Add(new[] { "Sun" });
            StuckVerdict v = Eval(w);
            Assert.IsTrue(v.Stuck, v.Reason);
            CollectionAssert.DoesNotContain(v.LitRooms, "Pit");
        }

        [Test]
        public void DarkPit_LitRoomWithAnOpeningToTheWorld_LightIsUnbounded()
        {
            StuckWorld w = DarkPit(lit: false);
            w.AddRoom("Sun").ExteriorOpenings = 1;
            w.AddSocket("Sun_r", "Sun", SocketKind.Reconfigurable);
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable, departable: false);
            w.Traces.Add(new[] { "Sun" });
            StuckVerdict v = Eval(w);
            Assert.IsFalse(v.Stuck);
            Assert.IsTrue(v.LightUnbounded);
        }

        [Test]
        public void DarkPit_RotatableRoomInReachWithSkylight_MayLightIt()
        {
            StuckWorld w = DarkPit(lit: false);
            w.Rooms["Pit"].Rotatable = true;
            w.Rooms["Pit"].HasApertures = true;
            Assert.IsFalse(Eval(w).Stuck);
        }

        [Test]
        public void DarkPit_PlateInReach_PowersTheExit()
        {
            StuckWorld w = DarkPit(lit: false);
            w.PowerSources.Add(new StuckPowerSource { Id = "Plate_Pit", RoomId = "Pit", IsPlate = true, Powers = new[] { "Pit_x" } });
            Assert.IsFalse(Eval(w).Stuck, "the player can stand on the plate");
            w.PowerSources[1].RoomId = "Hall";
            Assert.IsTrue(Eval(w).Stuck, "a plate upstairs is out of reach");
        }

        [Test]
        public void UnpoweredDoorWithoutSource_NeverPowers_ButRedDoorsNeedPowerToo()
        {
            StuckWorld w = Pit();
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable);
            w.AddSocket("Hall_r", "Hall", SocketKind.Reconfigurable).Powered = false;
            Assert.IsTrue(Eval(w).Stuck, "the only red target is permanently offline");
        }

        [Test]
        public void ChainThroughSeveralRooms_ReachesTheGoal()
        {
            // Pit -> (red) Mid; Mid's fold panel -> any fold panel; Hall has one; Hall -> Goal.
            StuckWorld w = Pit();
            w.AddRoom("Mid");
            w.AddSocket("Pit_r", "Pit", SocketKind.Reconfigurable);
            w.AddSocket("Mid_r", "Mid", SocketKind.Reconfigurable, departable: false);
            w.AddSocket("Mid_f", "Mid", SocketKind.Fold);
            w.AddSocket("Hall_f", "Hall", SocketKind.Fold, departable: false);
            StuckVerdict v = Eval(w);
            Assert.IsFalse(v.Stuck);
            CollectionAssert.Contains(v.Reachable, "Goal");
        }

        [Test]
        public void UnknownTraceRoom_CannotBeJudged()
        {
            StuckWorld w = DarkPit(lit: false);
            w.Traces.Add(new[] { "Nowhere" });
            Assert.IsFalse(Eval(w).Stuck);
        }

        [Test]
        public void LightOnlyHatch_BlocksPlayerDeparture_EvenWithBox_ButStillTransmitsLight()
        {
            // Pit has a linked red floor hatch marked LightOnly (mirroring 403_rF -> 402_rC in Level_C4_School).
            // The player cannot leave Pit through it even when a box is in reach, yet light flowing through it
            // can still open a powered exit door elsewhere.
            var w = new StuckWorld { PlayerRoom = "Pit", GoalRoom = "Goal" };
            w.AddRoom("Pit");
            w.AddRoom("Hall");
            w.AddRoom("Goal");
            StuckSocket pitHatch = w.AddSocket("Pit_rF", "Pit", SocketKind.Reconfigurable);
            pitHatch.LightOnly = true;
            w.AddSocket("Hall_rC", "Hall", SocketKind.Reconfigurable, departable: false);
            w.Link("Pit_rF", "Hall_rC");
            w.BoxRooms.Add("Pit");
            Assert.IsTrue(Eval(w).Stuck, "light-only hatch must never count as a player departure, even with a box");

            // Now Pit also has an unpowered corridor door to Goal, powered by a light sensor in Hall.
            StuckSocket pitDoor = w.AddSocket("Pit_n", "Pit", SocketKind.Fixed);
            pitDoor.Powered = false;
            pitDoor.PowerControlled = true;
            w.AddSocket("Goal_s", "Goal", SocketKind.Fixed);
            w.Link("Pit_n", "Goal_s");
            w.PowerSources.Add(new StuckPowerSource { Id = "Sensor_Hall", RoomId = "Hall", Powers = new[] { "Pit_n" } });
            w.Traces.Add(new[] { "Pit" }); // Pit has a volatile LightOnly hatch, so light flows across Pit_rF -> Hall_rC.
            StuckVerdict v = Eval(w);
            Assert.IsFalse(v.Stuck, "light flowing through a LightOnly hatch still lights Hall and opens Pit_n");
            CollectionAssert.Contains(v.LitRooms, "Hall");
            CollectionAssert.Contains(v.Reachable, "Goal");
        }
    }
}
