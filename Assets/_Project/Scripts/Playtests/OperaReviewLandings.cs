using System.Collections.Generic;
using System.IO;
using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Playtests
{
    // These names refer to grounded landings in the same route used by the walking regression.
    internal sealed class OperaReviewLandings : MonoBehaviour
    {
        static readonly HashSet<string> Stops = new HashSet<string>
        {
            "Watercourt floor", "Cistern entrance", "Service stair head", "Nave landing", "Tower approach", "Roof east"
        };
        internal static bool IsStop(string name) => Stops.Contains(name);
#if NULLSPACE_OPERA_REVIEW
        PlayerMotor player;
        ParadoxWalkRoute route;
        int next;
        static string SaveKey(string stop) => "opera.review.landing." + stop;

        internal void Begin(PlayerMotor motor)
        {
            player = motor;
            route = JsonUtility.FromJson<ParadoxWalkRoute>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"OperaReviewRoute.json")));
            for (int i = route.main.Length - 2; i > 0; --i)
            {
                if (!Stops.Contains(route.names[i]) || !GameProgress.Current.HasSeen(SaveKey(route.names[i]))) continue;
                Vector3 heading = Vector3.ProjectOnPlane(route.main[i + 1] - route.main[i], Vector3.up);
                player.Teleport(route.main[i] + Vector3.up * .03f, Quaternion.LookRotation(heading));
                Debug.Log("[Opera review] restored " + route.names[i]);
                next = i + 1;
                break;
            }
        }

        void Update()
        {
            if (!player.IsGrounded || GamePause.IsPaused) return;
            for (int i = next; i < route.main.Length; ++i)
            {
                if (!Stops.Contains(route.names[i]) || (player.FeetPosition - route.main[i]).sqrMagnitude > 2.25f) continue;
                GameProgress.Current.MarkSeen(SaveKey(route.names[i]));
                Debug.Log("[Opera review] saved " + route.names[i]);
                next = i + 1;
                break;
            }
        }
#endif
    }
}
