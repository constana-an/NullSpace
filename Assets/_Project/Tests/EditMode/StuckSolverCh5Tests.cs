using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 §1.3 / §2.3 / §3.3: the stuck check's upper estimates for scale, anamorph and shadow (P1).</summary>
    public class StuckSolverCh5Tests
    {
        static StuckVerdict Eval(StuckWorld w) => StuckSolver.Evaluate(w);

        /// <summary>Hall (player) –[size-locked link]→ Small (scalable) –→ Goal.</summary>
        static StuckWorld SizeLocked(string player)
        {
            var w = new StuckWorld { PlayerRoom = player, GoalRoom = "Goal" };
            w.AddRoom("Hall");
            w.AddRoom("Small").Scalable = true;
            w.AddRoom("Goal");
            w.AddSocket("Hall_x", "Hall");
            w.AddSocket("Small_x", "Small");
            w.Link("Hall_x", "Small_x");
            w.Sockets["Hall_x"].SizeLocked = w.Sockets["Small_x"].SizeLocked = true;
            w.AddSocket("Small_g", "Small");
            w.AddSocket("Goal_x", "Goal");
            w.Link("Small_g", "Goal_x");
            return w;
        }

        [Test]
        public void SizeLock_ToAnUnreachableScalableRoom_IsStuck()
        {
            StuckVerdict v = Eval(SizeLocked("Hall"));
            Assert.IsTrue(v.Stuck, v.Reason);
        }

        [Test]
        public void SizeLock_FromInsideTheScalableRoom_CanBeOpened()
        {
            StuckWorld w = SizeLocked("Small");
            w.Sockets["Small_g"].SizeLocked = w.Sockets["Goal_x"].SizeLocked = true;
            Assert.IsFalse(Eval(w).Stuck, "the player can resize the room they stand in");
        }

        [Test]
        public void SizeLock_ReachedFromTheScalableSide_Opens()
        {
            // Side → Small (open) → [locked] → Hall → Goal: standing in Small, the player resizes it to open the lock.
            var w = new StuckWorld { PlayerRoom = "Side", GoalRoom = "Goal" };
            w.AddRoom("Side");
            w.AddRoom("Small").Scalable = true;
            w.AddRoom("Hall");
            w.AddRoom("Goal");
            w.AddSocket("Side_s", "Side");
            w.AddSocket("Small_s", "Small");
            w.Link("Side_s", "Small_s");
            w.AddSocket("Small_h", "Small");
            w.AddSocket("Hall_s", "Hall");
            w.Link("Small_h", "Hall_s");
            w.Sockets["Small_h"].SizeLocked = w.Sockets["Hall_s"].SizeLocked = true;
            w.AddSocket("Hall_g", "Hall");
            w.AddSocket("Goal_h", "Goal");
            w.Link("Hall_g", "Goal_h");
            Assert.IsFalse(Eval(w).Stuck);
            w.Rooms["Small"].Scalable = false;
            Assert.IsTrue(Eval(w).Stuck, "control: a lock nobody can resize stays shut");
        }

        [Test]
        public void ScalableRoom_MakesEveryDoorDepartable()
        {
            StuckWorld w = SizeLocked("Small");
            w.Sockets["Small_g"].Departable = false; // a high door: ×½ ledge → ×1 carries the player up to it
            Assert.IsFalse(Eval(w).Stuck);
            w.Rooms["Small"].Scalable = false;
            Assert.IsTrue(Eval(w).Stuck, "the same room without scale: the high door is out of reach");
        }

        [Test]
        public void ConcealedSocket_CountsAsRevealed()
        {
            var w = new StuckWorld { PlayerRoom = "Hall", GoalRoom = "Goal" };
            w.AddRoom("Hall");
            w.AddRoom("Goal");
            w.AddSocket("Hall_x", "Hall").Concealed = true;
            w.AddSocket("Goal_x", "Goal");
            w.Link("Hall_x", "Goal_x");
            Assert.IsFalse(Eval(w).Stuck, "upper estimate: every figure becomes real");
        }

        [Test]
        public void FigureBridge_MakesEveryDoorDepartable()
        {
            var w = new StuckWorld { PlayerRoom = "Hall", GoalRoom = "Goal" };
            w.AddRoom("Hall");
            w.AddRoom("Goal");
            w.AddSocket("Hall_x", "Hall", departable: false); // across the pit
            w.AddSocket("Goal_x", "Goal");
            w.Link("Hall_x", "Goal_x");
            Assert.IsTrue(Eval(w).Stuck);
            w.Rooms["Hall"].HasFigureBridge = true;
            Assert.IsFalse(Eval(w).Stuck, "every bridge is assumed present");
        }

        [Test]
        public void ConcealedSocket_MakesLightVolatile()
        {
            // A beam stops at a concealed door into Dark; revealing it would light Dark's sensor, which powers the goal door.
            var w = new StuckWorld { PlayerRoom = "Hall", GoalRoom = "Goal" };
            w.AddRoom("Hall");
            w.AddRoom("Lit");
            w.AddRoom("Dark");
            w.AddRoom("Goal");
            w.AddSocket("Lit_d", "Lit", departable: false).Concealed = true;
            w.AddSocket("Dark_l", "Dark", departable: false);
            w.Link("Lit_d", "Dark_l");
            StuckSocket door = w.AddSocket("Hall_g", "Hall");
            w.AddSocket("Goal_h", "Goal");
            w.Link("Hall_g", "Goal_h");
            door.Powered = false;
            door.PowerControlled = true;
            w.PowerSources.Add(new StuckPowerSource { Id = "Sensor", RoomId = "Dark", Powers = new[] { "Hall_g" } });
            w.Traces.Add(new[] { "Lit" });
            Assert.IsFalse(Eval(w).Stuck, "light may continue through the door once it is revealed");

            w.Sockets["Lit_d"].Concealed = false;
            w.Unlink("Lit_d");
            Assert.IsTrue(Eval(w).Stuck, "control: no door, no light, no power");
        }
    }

    static class StuckWorldTestExtensions
    {
        public static void Unlink(this StuckWorld w, string id)
        {
            string partner = w.Sockets[id].Partner;
            w.Sockets[id].Partner = null;
            if (partner != null) w.Sockets[partner].Partner = null;
        }
    }
}
