using System.Collections;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §6.2 sandbox main solution (<c>-level Sandbox_SnowInn_Footprints_01 -autoplay</c>, Development builds:
    /// Release has no sandboxes): walk out of the lantern's start circle across the snow onto the copper plate (the
    /// trail is recorded), walk back into the circle, ring the bell, watch the prints sink up to the plate (the ghost
    /// holds it: the wooden gate Y_02 opens), then walk to the gate yourself and through it to the EXIT in E.
    /// </summary>
    public class SandboxSnowInnFootprintsAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_Footprints_01";
        public const string Trail = "FP_Y_1", Plate = "Plate_Y_1", Gate = "Socket_Y_02";
        public override string LevelId => Id;

        /// <summary>World points of the sandbox (Y at the origin, E at (4, 0, −14)).</summary>
        public static readonly Vector3 Lantern = new Vector3(-5f, 0f, -4f),
            InCircle = new Vector3(-4.2f, 0f, -3.3f),
            OnPlate = new Vector3(5f, 0f, 2.8f),
            BeforeGate = new Vector3(4f, 0f, -4.6f),
            BeyondGate = new Vector3(4f, 0f, -7.5f),
            VerandaWest = new Vector3(-5f, 0f, 5f),
            VerandaEast = new Vector3(5f, 0f, 5f);

        protected override IEnumerator Run()
        {
            FootprintSystem footprints = FootprintSystem.Find();
            if (!Check(footprints != null, "level has the Footprints system")) yield break;
            if (!Check(footprints.Phase(Trail) == FootprintPhase.Empty, "no prints at the start")) yield break;
            if (!Check(!m_Graph.Graph.IsPowered(Gate), "the wooden gate Y_02 is shut at the start")) yield break;

            Step("1. Out of the start circle across the snow onto the copper plate: the trail is recorded");
            yield return WalkTo(OnPlate, 0.3f, 12f, () => footprints.Phase(Trail) == FootprintPhase.Recorded);
            yield return Until(() => footprints.Phase(Trail) == FootprintPhase.Recorded, 2f);
            if (!Check(footprints.Phase(Trail) == FootprintPhase.Recorded,
                    $"trail recorded (phase {footprints.Phase(Trail)}, break {footprints.Rules(Trail).LastBreak})")) yield break;
            int prints = footprints.Rules(Trail).Prints.Count;
            if (!Check(prints >= 10, $"a print every {FootprintRules.Stride} m ({prints} prints)")) yield break;

            Step("2. Back into the start circle and ring the bell");
            yield return RingBell(footprints);
            if (Passed == false) yield break;

            Step("3. The prints sink one by one up to the plate: the ghost holds it, the gate opens");
            float duration = footprints.Rules(Trail).ReplayDuration;
            yield return Until(() => footprints.Phase(Trail) == FootprintPhase.Held, duration + 2f);
            if (!Check(footprints.Phase(Trail) == FootprintPhase.Held, $"replay reached the plate (phase {footprints.Phase(Trail)})")) yield break;
            yield return Until(() => m_Graph.Graph.IsPowered(Gate), 1f);
            if (!Check(m_Graph.Graph.IsPowered(Gate), "the ghost on Plate_Y_1 powers the gate")) yield break;

            Step("4. The other way: to the gate and through it into E");
            yield return WalkTo(BeforeGate, 0.3f, 10f);
            yield return WalkThrough(BeyondGate, m_Traversal.TraversalCount + 1, 10f);
            if (!Check(InRoom("Room_E"), $"player in Room_E (in {PlayerRoomId})")) yield break;

            Step("5. EXIT");
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        /// <summary>Into the start circle, crosshair on the lantern, interact through the player's own ray.</summary>
        protected IEnumerator RingBell(FootprintSystem footprints)
        {
            yield return WalkTo(InCircle, 0.2f, 15f);
            yield return Aim(Lantern + Vector3.up * 0.8f);
            yield return null;
            var interaction = m_Motor.GetComponent<InteractionController>();
            if (!Check(interaction != null, "player has an InteractionController")) yield break;
            interaction.RefreshTarget();
            if (!Check(interaction.CurrentTarget is FootprintBell, $"the bell is offered (target {interaction.CurrentTarget})")) yield break;
            int before = footprints.RingCount;
            interaction.TryInteract();
            m_Camera.SetPitch(0f);
            Check(footprints.RingCount == before + 1 && footprints.Phase(Trail) == FootprintPhase.Replaying,
                $"the bell starts the replay (phase {footprints.Phase(Trail)})");
        }
    }
}
