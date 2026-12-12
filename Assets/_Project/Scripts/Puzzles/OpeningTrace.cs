using System;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    // Opt-in, local Player.log only. Stops and contact are observations, not
    // judgements about intent (the shed's front door is a legitimate detour).
    sealed class OpeningTrace
    {
        readonly RoomGraphManager graph;
        readonly ScannerView scanner;
        readonly string level;
        readonly float start;
        bool moved, stopped, contact, rejected;
        float still, pushing;

        OpeningTrace(RoomGraphManager graph, string level)
        {
            this.graph = graph;
            this.level = level;
            scanner = UnityEngine.Object.FindAnyObjectByType<ScannerView>();
            start = Time.time;
        }

        public static OpeningTrace Create(RoomGraphManager graph, string id)
        {
            if (!graph || (id != Level01Autoplay.Id && id != LevelC1M02Autoplay.Id &&
                           id != Level02Autoplay.Id && id != Level03Autoplay.Id)) return null;
            return Array.IndexOf(Environment.GetCommandLineArgs(), "-openingTrace") >= 0
                ? new OpeningTrace(graph, id) : null;
        }

        public void Tick(bool free)
        {
            if (stopped && contact) return;
            var player = graph.Player;
            if (!free || !player || GamePause.IsPaused || !Application.isFocused || player.InStasis ||
                !player.IsGrounded || (scanner && scanner.IsVisible))
            {
                still = pushing = 0;
                return;
            }
            if (player.HorizontalSpeed > .5f) moved = true;
            bool stationary = player.HorizontalSpeed < .08f;
            float input = player.MoveInput.sqrMagnitude;
            still = moved && stationary && input < .01f ? still + Time.deltaTime : 0;
            pushing = stationary && input > .25f ? pushing + Time.deltaTime : 0;
            if (!stopped && still >= 1f)
            {
                stopped = true;
                Report("first_stop", "idle", still);
            }
            if (!contact && pushing >= .6f)
            {
                contact = true;
                Report("first_contact", "held_move", pushing);
            }
        }

        public void Rejected(string reason)
        {
            if (rejected) return;
            rejected = true;
            Report("first_rejection", reason, 0);
        }

        void Report(string observation, string reason, float duration)
        {
            if (!graph || !graph.Player) return;
            Vector3 p = graph.Player.FeetPosition;
            string room = graph.PlayerRoom ? graph.PlayerRoom.RoomId : "-";
            float t = Mathf.Max(0, Time.time - start - duration);
            Debug.Log(FormattableString.Invariant(
                $"[Opening] {observation} level={level} room={room} t={t:F2} x={p.x:F2} y={p.y:F2} z={p.z:F2} yaw={graph.Player.transform.eulerAngles.y:F0} reason={reason}"));
        }
    }
}
