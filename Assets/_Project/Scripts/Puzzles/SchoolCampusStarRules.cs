using System;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Pure rules and coordinates for Chapter 4's 5 optional cross-floor Campus Stars (mirroring Chapter 5's Night Stars):
    /// each activates a previously unused school room (<c>101</c>, <c>202</c>, <c>302</c>, <c>N301</c>, <c>501</c>) with
    /// an interactive optical/spatial micro-puzzle and feeds the <c>Room_LOBBY</c> constellation board.
    /// </summary>
    public static class SchoolCampusStarRules
    {
        public const int TotalStars = 5;

        public enum StarKind { StepInteract = 0, SightHold = 1, StillnessSun = 2 }

        public struct StarSpec
        {
            public string Id;
            public string RoomId;
            public string LabelKey;
            public StarKind Kind;
            public Vector3 LocalPos;
            public int TargetSteps;
            public float Radius;
            public float HoldSeconds;
        }

        public static readonly StarSpec[] Specs =
        {
            // 1F Porter's Room: turn brass prism on Desk_101 (y=0.80 top) toward Shelf_101 receptor (2 clicks -> align).
            new StarSpec
            {
                Id = "star_101", RoomId = "Room_101", LabelKey = "school.star.101", Kind = StarKind.StepInteract,
                LocalPos = new Vector3(2.0f, 0.94f, 3.2f), TargetSteps = 2
            },
            // 2F Class 10-2: stand on rear center aisle looking West so split chalkboard aperture rings lock in view.
            new StarSpec
            {
                Id = "star_202", RoomId = "Room_202", LabelKey = "school.star.202", Kind = StarKind.SightHold,
                LocalPos = new Vector3(3.45f, 0.015f, 0.0f), Radius = 0.95f, HoldSeconds = 0.6f
            },
            // 3F Class 11-2 ("静"): stand still in the south window sunspot to complete the window sundial.
            new StarSpec
            {
                Id = "star_302", RoomId = "Room_302", LabelKey = "school.star.302", Kind = StarKind.StillnessSun,
                LocalPos = new Vector3(2.0f, 0.015f, -3.45f), Radius = 1.0f, HoldSeconds = 1.0f
            },
            // 3F North Biology Lab: click microscope objective turret 3 steps into crisp optical focus on LabBench_N301_W01.
            new StarSpec
            {
                Id = "star_N301", RoomId = "Room_N301", LabelKey = "school.star.n301", Kind = StarKind.StepInteract,
                LocalPos = new Vector3(-0.4f, 0.99f, -1.8f), TargetSteps = 3
            },
            // 5F Class 12-1 (revisitable from Q5 -> G5): dial classroom clock 3 steps from exam countdown to 17:00 after-school chime.
            new StarSpec
            {
                Id = "star_501", RoomId = "Room_501", LabelKey = "school.star.501", Kind = StarKind.StepInteract,
                LocalPos = new Vector3(-0.3f, 1.55f, 3.92f), TargetSteps = 3
            },
        };

        public static bool Find(string starId, out StarSpec spec)
        {
            foreach (StarSpec s in Specs)
                if (s.Id == starId) { spec = s; return true; }
            spec = default;
            return false;
        }

        /// <summary>True when horizontal distance from feet to spot &lt;= radius and look (if needed) aligns.</summary>
        public static bool EvaluateStance(StarSpec spec, Vector3 localFeet, Vector3 localForward, float horizontalSpeed)
        {
            float dx = localFeet.x - spec.LocalPos.x;
            float dz = localFeet.z - spec.LocalPos.z;
            if (dx * dx + dz * dz > spec.Radius * spec.Radius) return false;
            if (Mathf.Abs(localFeet.y) > 0.6f) return false;
            if (spec.Kind == StarKind.SightHold)
            {
                Vector3 flatFwd = new Vector3(localForward.x, 0f, localForward.z);
                if (flatFwd.sqrMagnitude < 1e-4f) return false;
                return Vector3.Dot(flatFwd.normalized, Vector3.left) > 0.85f;
            }
            if (spec.Kind == StarKind.StillnessSun)
                return horizontalSpeed < 0.12f;
            return false;
        }
    }
}
