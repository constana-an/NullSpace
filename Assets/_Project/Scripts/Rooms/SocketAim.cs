using System;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Rooms
{
    /// <summary>Shared crosshair test against a socket's doorway plane and the solids in front of it.</summary>
    public static class SocketAim
    {
        public const float AimMargin = 0.3f;

        public static string FindAimed(Camera cam, RoomShell room, Func<string, bool> filter, float maxDistance)
        {
            if (cam == null || room == null) return null;
            Vector3 origin = cam.transform.position, direction = cam.transform.forward;
            string best = null;
            float bestDistance = maxDistance;
            foreach (DoorOpening door in room.Doors)
            {
                if (filter != null && !filter(door.socketId)) continue;
                DoorFrame frame = room.GetDoorFrame(door.socketId);
                if (!Intersects(origin, direction, frame, bestDistance, out float distance)) continue;
                // The socket's own wall starts half a wall before its plane. Preserve CONNECT's occlusion margin.
                float occlusionDistance = distance - frame.Thickness - 0.05f;
                // A light-only hatch's glass plate fills the opening above its plane: it does not hide the hatch.
                if (occlusionDistance > 0f && Physics.Raycast(origin, direction, out RaycastHit hit, occlusionDistance, ~0,
                        QueryTriggerInteraction.Ignore) && !LightOnlyHatch.Is(hit.collider)) continue;
                best = door.socketId;
                bestDistance = distance;
            }
            return best;
        }

        public static bool Intersects(Vector3 origin, Vector3 direction, DoorFrame frame, float maxDistance,
            out float distance)
        {
            distance = 0f;
            float denominator = Vector3.Dot(direction, frame.Normal);
            // Ch6 §3.4: only a door facing the eye (looking into it, along its forward) — a standing door's far face
            // shares the plane with the near one. Wall doors seen from their own room always pass.
            if (denominator < 1e-3f) return false;
            distance = Vector3.Dot(frame.Center - origin, frame.Normal) / denominator;
            if (distance <= 0f || distance >= maxDistance) return false;
            Vector3 local = origin + direction * distance - frame.Center;
            return Mathf.Abs(Vector3.Dot(local, frame.Right)) <= frame.Width * 0.5f + AimMargin
                   && Mathf.Abs(Vector3.Dot(local, frame.Up)) <= frame.Height * 0.5f + AimMargin;
        }
    }
}
