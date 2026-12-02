using System.Collections;
using NullSpace.Player;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §9 water sandbox main solution (<c>-level Sandbox_SnowInn_Water_01 -autoplay</c>, Development builds): turn the
    /// valve (pool B fills, its float rises), jump deck → float → gallery and close pool A's inlet, drop down and turn the
    /// valve back, look at the calm pool A (the door U_01 shows only in its reflection), CONNECT the drowned hatch H_01 to
    /// it, turn the valve once more and drop through the dry hatch to the EXIT.
    /// </summary>
    public class SandboxSnowInnWaterAutoplay : AutoplayRunner
    {
        public const string Id = "Sandbox_SnowInn_Water_01";
        public const string PoolA = "Pool_A", PoolB = "Pool_B", Valve = "Valve_H", Inlet = "Inlet_A", Float = "Float_B",
            Hatch = "Socket_H_01", Upper = "Socket_U_01";
        public override string LevelId => Id;

        /// <summary>World points (room H at the origin).</summary>
        public static readonly Vector3 AtValve = new Vector3(0f, 0.9f, -5.4f),
            ValveWheel = new Vector3(0f, 1.8f, -6.6f),
            BeforeFloat = new Vector3(2.2f, 0.9f, 3.1f),
            OnFloat = new Vector3(4.5f, 1.6f, 3.1f),
            FloatNorth = new Vector3(4.5f, 1.6f, 3.8f),
            OnGallery = new Vector3(4.5f, 2.5f, 5.3f),
            GalleryWest = new Vector3(4.5f, 2.5f, 6.25f),
            AtInlet = new Vector3(6.4f, 2.5f, 6.25f),
            InletSwitch = new Vector3(7.4f, 3.8f, 6.6f),
            GalleryFoot = new Vector3(1.8f, 0.9f, 6.2f),
            Lookout = new Vector3(-2.5f, 0.9f, 0.5f),
            /// <summary>Where the line from the lookout's eye meets pool A's full surface on its way to U_01.</summary>
            Bounce = new Vector3(-7.05f, 0.8f, 0.5f),
            OverHatch = new Vector3(-5.5f, 0f, 0.5f);

        protected override IEnumerator Run()
        {
            WaterSystem water = WaterSystem.Find();
            if (!Check(water != null, "level has the Water system")) yield break;
            WaterRules rules = water.Rules;
            if (!Check(rules.IsFull(PoolA) && rules.IsFed(PoolA) && m_Graph.IsSubmerged(Hatch),
                    "pool A full and rippling, hatch drowned")) yield break;

            Step("1. Valve: pool B fills and the float rises");
            yield return TurnValve(PoolB);
            if (Passed == false) yield break;

            Step("2. Deck → float → gallery, close the inlet");
            yield return WalkTo(BeforeFloat, 0.25f, 10f);
            yield return Hop(OnFloat);
            if (!Check(m_Motor.GroundSurface is MovingPlatform, $"on the float (feet {m_Motor.FeetPosition})")) yield break;
            yield return WalkTo(FloatNorth, 0.2f, 5f);
            yield return Hop(OnGallery);
            if (!Check(m_Motor.FeetPosition.y > 2.4f, $"on the gallery (feet {m_Motor.FeetPosition})")) yield break;
            yield return WalkTo(GalleryWest, 0.25f, 5f);
            yield return WalkTo(AtInlet, 0.2f, 5f);
            yield return Use(InletSwitch, "inlet");
            if (!Check(!rules.IsOpen(Inlet), "inlet closed")) yield break;

            Step("3. Down again, valve back: pool A full");
            yield return WalkTo(GalleryWest, 0.25f, 5f);
            yield return WalkTo(GalleryFoot, 0.3f, 8f);
            yield return TurnValve(PoolA);
            if (Passed == false) yield break;

            Step("4. Calm water: U_01 in its reflection");
            yield return WalkTo(Lookout, 0.15f, 10f);
            yield return Until(() => rules.IsCalm(PoolA), 3f);
            yield return Aim(Bounce);
            yield return Until(() => m_Graph.Graph.Socket(Upper).IsDiscovered, 2f);
            if (!Check(m_Graph.SourceOf(Upper) == DiscoverySource.Reflection, $"U_01 discovered by reflection ({m_Graph.SourceOf(Upper)})")) yield break;

            Step("5. CONNECT the drowned hatch (it stays shut), then drain pool A");
            yield return ConnectFromAim(Hatch, Upper);
            if (Passed == false) yield break;
            if (!Check(!m_Graph.IsTraversable(Hatch) && m_Graph.IsMembraneSolid(Hatch), "linked but drowned: shut")) yield break;
            yield return TurnValve(PoolB);
            if (Passed == false) yield break;
            if (!Check(m_Graph.IsTraversable(Hatch), "pool A dry: the hatch is open")) yield break;

            Step("6. Through the hatch, EXIT");
            yield return WalkTo(Lookout, 0.3f, 10f);
            yield return WalkTo(OverHatch, 0.2f, 6f, () => m_Traversal.IsTransitioning || InRoom("Room_U"));
            yield return Until(() => InRoom("Room_U") && !m_Traversal.IsTransitioning, 3f);
            if (!Check(InRoom("Room_U"), $"in Room_U ({PlayerRoomId})")) yield break;
            yield return Wait(0.6f);
            yield return CompleteOnGoal();
            if (Passed == false) yield break;
            Pass();
        }

        IEnumerator TurnValve(string fills)
        {
            WaterRules rules = WaterSystem.Find().Rules;
            yield return WalkTo(AtValve, 0.25f, 12f);
            yield return Use(ValveWheel, "valve");
            if (!Check(rules.IsFilling(fills), $"water heads for {fills}")) yield break;
            yield return Until(() => rules.IsFull(fills) && !PlatformSystem.AnyMoving, 8f);
            Check(rules.IsFull(fills) && !PlatformSystem.AnyMoving, $"{fills} full, float at rest");
        }

        /// <summary>A standing jump toward <paramref name="target"/>, forward held until over it and landed.</summary>
        IEnumerator Hop(Vector3 target)
        {
            float end = Time.time + 2.5f;
            bool jumped = false;
            while (Time.time < end)
            {
                Vector3 to = Vector3.ProjectOnPlane(target - m_Motor.FeetPosition, m_Motor.Up);
                float angle = TurnToward(to);
                if (jumped && to.magnitude < 0.3f) break;
                if (Mathf.Abs(angle) < 5f)
                {
                    if (!jumped) m_Motor.RequestJump();
                    jumped = true;
                    m_Motor.MoveInput = Vector2.up;
                }
                yield return null;
            }
            m_Motor.MoveInput = Vector2.zero;
            yield return Until(() => m_Motor.IsGrounded && m_Motor.Velocity.magnitude < 0.05f, 1.5f);
        }

        IEnumerator Use(Vector3 aim, string what)
        {
            yield return Aim(aim);
            yield return null;
            var interaction = m_Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            if (!Check(interaction.CurrentTarget != null, $"{what} in reach from {m_Motor.FeetPosition}")) yield break;
            interaction.TryInteract();
            m_Camera.SetPitch(0f);
        }
    }
}
