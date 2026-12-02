using System;
using System.Collections.Generic;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>Physics blockers plus collider-free sensor discs and socket planes. Power never gates light.</summary>
    public sealed class PhysicsBeamWorld : IBeamWorld
    {
        readonly RoomGraphManager m_Graph;
        readonly IReadOnlyList<LightSensor> m_Sensors;
        public PhysicsBeamWorld(RoomGraphManager graph, IReadOnlyList<LightSensor> sensors)
        { m_Graph = graph; m_Sensors = sensors; }

        public string RoomAt(Vector3 p)
        {
            foreach (RoomShell room in m_Graph.Rooms)
                if (room.Contains(p, room.WallThickness * 0.5f + 0.002f)) return room.RoomId;
            return null;
        }

        bool Passable(string id)
        {
            string target = m_Graph.Graph.PartnerOf(id);
            return target != null && !m_Graph.IsHeldClosed(id) && !m_Graph.IsHeldClosed(target)
                   && !m_Graph.Graph.BlocksLight(id);
        }

        public bool Raycast(Vector3 origin, Vector3 dir, float maxDistance, out BeamHit hit)
        {
            hit = default;
            float nearest = maxDistance + 1f;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, maxDistance, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit physics in hits)
            {
                Collider collider = physics.collider;
                if (collider.GetComponentInParent<PlayerMotor>() != null || collider.GetComponentInParent<WindowGlass>() != null
                    || ApertureGrate.Is(collider) || LightOnlyHatch.Is(collider)
                    || PoolWater.Is(collider)) continue; // Ch6 P2 §9.1
                string socket = m_Graph.MembraneSocketOf(collider);
                if (socket != null && Passable(socket)) continue;
                nearest = physics.distance;
                hit = new BeamHit { Kind = BeamHitKind.Blocker, Point = physics.point, Normal = physics.normal,
                    Distance = nearest };
                break;
            }
            foreach (RoomShell room in m_Graph.Rooms)
                foreach (DoorOpening opening in room.Doors)
                {
                    DoorFrame frame = room.GetDoorFrame(opening.socketId);
                    // Only departure-side intersections; the mapped ray points into the destination.
                    float facing = Vector3.Dot(dir, frame.Normal);
                    if (facing <= 1e-6f) continue;
                    float t = Vector3.Dot(frame.Center - origin, frame.Normal) / facing;
                    if (t <= 0.0001f || t > maxDistance || t >= nearest) continue;
                    Vector3 point = origin + dir * t, offset = point - frame.Center;
                    if (Mathf.Abs(Vector3.Dot(offset, frame.Right)) > frame.Width * 0.5f
                        || Mathf.Abs(Vector3.Dot(offset, frame.Up)) > frame.Height * 0.5f) continue;
                    nearest = t;
                    hit = new BeamHit { Kind = BeamHitKind.Door, Id = opening.socketId,
                        Point = point, Normal = frame.Normal, Distance = t };
                }
            foreach (LightSensor sensor in m_Sensors)
            {
                if (sensor == null || !sensor.isActiveAndEnabled || !DiscHit(origin, dir, sensor.WorldCenter,
                    sensor.WorldNormal, 0.4f, maxDistance, out float t) || t >= nearest) continue;
                nearest = t;
                hit = new BeamHit { Kind = BeamHitKind.Sensor, Id = sensor.Id,
                    Point = origin + dir * t, Normal = sensor.WorldNormal, Distance = t };
            }
            return nearest <= maxDistance;
        }

        public bool TryPassDoor(string socketId, Vector3 point, Vector3 dir, out Vector3 outPoint, out Vector3 outDir)
        {
            outPoint = point; outDir = dir;
            if (!Passable(socketId)) return false;
            if (m_Graph.Graph.IsPhysical(socketId)) { outPoint += dir * 0.001f; return true; }
            MapDoorRay(m_Graph.FrameOf(socketId), m_Graph.FrameOf(m_Graph.Graph.PartnerOf(socketId)),
                point, dir, out outPoint, out outDir);
            return true;
        }

        /// <summary>Exactly the traversal rigid map, with a 1 mm step along the outgoing ray to avoid re-hitting its plane.</summary>
        public static void MapDoorRay(in DoorFrame source, in DoorFrame target, Vector3 point, Vector3 dir,
            out Vector3 outPoint, out Vector3 outDir)
        {
            outDir = (DoorTraversalSolver.RigidRotation(source, target) * dir).normalized;
            outPoint = DoorTraversalSolver.RigidPoint(source, target, point) + outDir * 0.001f;
        }

        public static bool DiscHit(Vector3 origin, Vector3 dir, Vector3 center, Vector3 normal,
            float radius, float maxDistance, out float distance)
        {
            distance = 0f;
            float dot = Vector3.Dot(dir, normal);
            if (Mathf.Abs(dot) < 1e-6f) return false;
            distance = Vector3.Dot(center - origin, normal) / dot;
            return distance > 0.0001f && distance <= maxDistance
                && (origin + dir * distance - center).sqrMagnitude <= radius * radius;
        }
    }
}
