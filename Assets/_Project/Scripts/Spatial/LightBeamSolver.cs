using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    public interface IBeamWorld
    {
        bool Raycast(Vector3 origin, Vector3 dir, float maxDistance, out BeamHit hit);
        bool TryPassDoor(string socketId, Vector3 point, Vector3 dir, out Vector3 outPoint, out Vector3 outDir);
        /// <summary>The room containing a segment's origin, or null if unavailable.</summary>
        string RoomAt(Vector3 p);
    }

    public enum BeamHitKind { Blocker, Sensor, Door }

    public struct BeamHit
    {
        public BeamHitKind Kind;
        public Vector3 Point;
        public Vector3 Normal;
        public string Id;
        public float Distance;
    }

    public struct BeamSegment
    {
        public Vector3 From, To;
        public string RoomId;
    }

    public sealed class BeamTrace
    {
        public IReadOnlyList<BeamSegment> Segments { get; }
        public string LitSensor { get; }

        internal BeamTrace(List<BeamSegment> segments, string litSensor)
        {
            Segments = segments.AsReadOnly();
            LitSensor = litSensor;
        }
    }

    /// <summary>Centre-ray tracing only. The world filters colliders and supplies rigid door mappings.</summary>
    public static class LightBeamSolver
    {
        public const int MaxDoorHops = 4;
        public const float FacingThreshold = 0.2f;
        public const float MaxLength = 60f;

        public static bool ApertureAdmits(Vector3 apertureOutwardNormal, Vector3 sunDirection) =>
            Vector3.Dot(apertureOutwardNormal.normalized, -sunDirection.normalized) > FacingThreshold;

        public static BeamTrace Trace(Vector3 origin, Vector3 dir, IBeamWorld world)
        {
            var segments = new List<BeamSegment>();
            string litSensor = null;
            float remaining = MaxLength;
            int hops = 0;
            dir = dir.normalized;
            while (remaining > 0f && dir.sqrMagnitude > 0f)
            {
                bool hitSomething = world.Raycast(origin, dir, remaining, out BeamHit hit);
                float distance = hitSomething ? Mathf.Clamp(hit.Distance, 0f, remaining) : remaining;
                segments.Add(new BeamSegment
                {
                    From = origin, To = hitSomething && hit.Distance <= remaining ? hit.Point : origin + dir * distance,
                    RoomId = world.RoomAt(origin)
                });
                remaining -= distance;
                if (!hitSomething || hit.Distance > distance) break;
                if (hit.Kind == BeamHitKind.Sensor)
                {
                    if (Vector3.Dot(hit.Normal.normalized, -dir) > FacingThreshold) litSensor = hit.Id;
                    break;
                }
                if (remaining <= 0f || hit.Kind != BeamHitKind.Door || hops >= MaxDoorHops
                    || !world.TryPassDoor(hit.Id, hit.Point, dir, out Vector3 outPoint, out Vector3 outDir)) break;
                hops++;
                origin = outPoint;
                dir = outDir.normalized;
            }
            return new BeamTrace(segments, litSensor);
        }
    }
}
