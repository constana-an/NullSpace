using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §7.2 sandbox main solution (<c>-level Sandbox_SnowInn_Shoji_01 -autoplay</c>, Development builds: Release
    /// has no sandboxes): pick up the lantern, set it on stand LS_A_E, look at the door frame that appears on the lit
    /// east shoji (B_01 is discovered: no window anywhere), CONNECT A_01 → B_01, walk through A_01 into B, EXIT.
    /// </summary>
    public class SandboxSnowInnShojiAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_Shoji_01";
        public const string Lamp = "Lamp_1", StandEast = "LS_A_E", StandNorth = "LS_A_N", StandRotating = "LS_R_1";
        public const string ShojiEast = "Shoji_A_E", ShojiNorth = "Shoji_A_N";
        public const string Source = "Socket_A_01", Target = "Socket_B_01", BoxBehind = "Box_C_1", BoxHere = "Box_A_1";
        public override string LevelId => Id;

        /// <summary>World points of the sandbox (A at the origin, B east, C north, R at x −20).</summary>
        public static readonly Vector3 LampFloor = new Vector3(-1.5f, 0f, -2f),
            NearLamp = new Vector3(-1.5f, 0f, -0.9f),
            StandE = new Vector3(2.9f, 0f, -2.4f),
            NearStandE = new Vector3(2.0f, 0f, -1.4f),
            StandN = new Vector3(-1.6f, 0f, 2.9f),
            NearStandN = new Vector3(-0.7f, 0f, 2.0f),
            ViewEast = new Vector3(1.0f, 0f, 0f),
            DoorOnEastPaper = new Vector3(3.95f, 1.1f, 0f),
            ViewNorth = new Vector3(1.0f, 0f, 1.2f),
            BoxOnNorthPaper = new Vector3(1.0f, 0.5f, 3.95f),
            BeforeA01 = new Vector3(0f, 0f, -3.2f),
            BeyondA01 = new Vector3(0f, 0f, -6f);

        /// <summary>Stand top / lantern body aim points.</summary>
        public static Vector3 StandTop(Vector3 stand) => stand + Vector3.up * 0.1f;
        public static Vector3 LampBody(Vector3 feet) => feet + Vector3.up * 0.3f;

        protected override IEnumerator Run()
        {
            ShojiSystem shoji = ShojiSystem.Find();
            if (!Check(shoji != null, "level has the Shoji system")) yield break;
            if (!Check(!shoji.Carrying && shoji.Location(Lamp).Place == LampPlace.Floor, "the lantern starts on the floor")) yield break;
            if (!Check(!shoji.IsLit(ShojiEast) && !shoji.IsLit(ShojiNorth), "both shoji dark at the start")) yield break;
            if (!Check(!m_Graph.Graph.Socket(Target).IsDiscovered, "B_01 undiscovered at the start")) yield break;

            Step("1. Pick up the lantern");
            yield return Use(NearLamp, LampBody(LampFloor), () => shoji.Carrying, "picked up");
            if (Passed == false) yield break;

            Step("2. Set it on the east stand: the east shoji lights up and shows B_01's frame");
            yield return Use(NearStandE, StandTop(StandE), () => shoji.Location(Lamp).Place == LampPlace.Socket, "set on LS_A_E");
            if (Passed == false) yield break;
            if (!Check(shoji.IsLit(ShojiEast), "east shoji lit")) yield break;
            if (!Check(shoji.Outlines(ShojiEast).Any(o => o.Kind == ShojiOutlineKind.Door && o.TargetId == Target),
                    "B_01's frame on the east shoji")) yield break;

            Step("3. Look at the frame on the paper: B_01 is discovered");
            yield return WalkTo(ViewEast, 0.3f, 8f);
            yield return Aim(DoorOnEastPaper);
            yield return Until(() => m_Graph.Graph.Socket(Target).IsDiscovered, 3f);
            m_Camera.SetPitch(0f);
            if (!Check(m_Graph.Graph.Socket(Target).IsDiscovered, "B_01 discovered on the shoji")) yield break;
            if (!Check(m_Graph.SourceOf(Target) == NullSpace.Rooms.DiscoverySource.Shoji, "discovery source = shoji")) yield break;

            Step("4. CONNECT A_01 -> B_01");
            yield return ConnectFromAim(Source, Target);
            if (Passed == false) yield break;

            Step("5. Through A_01 into B, EXIT");
            yield return WalkTo(BeforeA01, 0.3f, 8f);
            yield return WalkThrough(BeyondA01, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_B"), $"player in Room_B (in {PlayerRoomId})")) yield break;
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        /// <summary>Walks to <paramref name="from"/>, puts the crosshair on <paramref name="aim"/> and presses interact through the player's ray.</summary>
        protected IEnumerator Use(Vector3 from, Vector3 aim, System.Func<bool> done, string what)
        {
            yield return WalkTo(from, 0.25f, 10f);
            yield return Aim(aim);
            yield return null;
            var interaction = m_Motor.GetComponent<InteractionController>();
            if (!Check(interaction != null, "player has an InteractionController")) yield break;
            interaction.RefreshTarget();
            IInteractable target = interaction.CurrentTarget;
            if (!Check(target != null, $"{what}: something offered (aim {aim})")) yield break;
            interaction.TryInteract();
            m_Camera.SetPitch(0f);
            Check(done(), $"{what} (target {target.Verb})");
        }
    }
}
