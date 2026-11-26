using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5_Night_Amendment §4.3 / §10 A night stars, pure logic (ch5_model.star_moves / sensor_stars). A star is judged
    /// only at night. A trigger star lights when the player's feet are inside its goal-style box. A sensor star lights
    /// only on the edge a player action at night causes: <c>when: lit</c> = its sensor goes dark → lit, <c>when: dark</c>
    /// = lit → dark. The time switch itself, a level / checkpoint load, a respawn and a zone reset never count (an
    /// already-lit sensor at nightfall gives nothing). Lit stars stay lit (<see cref="NightStarSet"/>) until a full restart.
    /// </summary>
    public static class NightStarRules
    {
        /// <summary>Feet tolerance below the box bottom (ch5_model.star_moves: c.y − 0.05).</summary>
        public const float BottomTolerance = 0.05f;
        const float Eps = 1e-6f;

        /// <summary>
        /// The feet point is inside a trigger box. <paramref name="feetFromRoomPosition"/> = world feet − the room's
        /// <see cref="RoomLayout.position"/> (a scaled room: the feet at the current scale, the box stays as written).
        /// </summary>
        public static bool TriggerContains(RoomBoxLayout trigger, Vector3 feetFromRoomPosition)
        {
            if (trigger == null) return false;
            Vector3 c = trigger.center, half = trigger.size * 0.5f, q = feetFromRoomPosition;
            return Mathf.Abs(q.x - c.x) <= half.x + Eps && Mathf.Abs(q.z - c.z) <= half.z + Eps
                   && q.y >= c.y - BottomTolerance && q.y <= c.y + 2f * half.y + Eps;
        }

        /// <summary>A trigger star lights now: at night, not lit yet, the player in its room with the feet in the box.</summary>
        public static bool TriggerLights(NightStarLayout star, TimeOfDay time, bool alreadyLit, string playerRoomId,
            Vector3 feetFromRoomPosition)
        {
            if (star == null || !star.HasTrigger || alreadyLit || time != TimeOfDay.Night) return false;
            return string.Equals(playerRoomId, star.trigger.roomId, StringComparison.Ordinal)
                   && TriggerContains(star.trigger, feetFromRoomPosition);
        }

        /// <summary>
        /// §10 A edge rule for a sensor star. <paramref name="wasLit"/> / <paramref name="nowLit"/> are the sensor's own
        /// state before and after the change; <paramref name="causedByPlayerAction"/> is false for the time switch, loads,
        /// respawns and zone resets; both frames must be night.
        /// </summary>
        public static bool SensorEdgeLights(bool wasLit, bool nowLit, bool wantsLit, bool causedByPlayerAction,
            TimeOfDay before, TimeOfDay after)
        {
            if (!causedByPlayerAction || before != TimeOfDay.Night || after != TimeOfDay.Night) return false;
            return wantsLit ? !wasLit && nowLit : wasLit && !nowLit;
        }

        /// <summary>
        /// The sensor stars not lit yet that one change lights (ch5_model.sensor_stars). <paramref name="litBefore"/> /
        /// <paramref name="litAfter"/> give each sensor's own state (before latching) around the change.
        /// </summary>
        public static List<string> SensorStarsLit(IEnumerable<NightStarLayout> stars, NightStarSet lit,
            Func<string, bool> litBefore, Func<string, bool> litAfter, bool causedByPlayerAction, TimeOfDay before, TimeOfDay after)
        {
            var result = new List<string>();
            if (stars == null) return result;
            foreach (NightStarLayout star in stars)
            {
                if (star == null || !star.HasSensor || (lit != null && lit.Contains(star.id))) continue;
                if (SensorEdgeLights(litBefore(star.sensor), litAfter(star.sensor), star.WantsLit, causedByPlayerAction, before, after))
                    result.Add(star.id);
            }
            result.Sort(StringComparer.Ordinal);
            return result;
        }
    }

    /// <summary>§4.3 / §4.8: the lit night stars; they stay lit (zone resets and loads keep them) until <see cref="Clear"/>.</summary>
    public sealed class NightStarSet
    {
        readonly HashSet<string> m_Lit = new HashSet<string>(StringComparer.Ordinal);

        public int Count => m_Lit.Count;
        public bool Contains(string id) => id != null && m_Lit.Contains(id);

        /// <summary>Lights a star; false if it was lit already.</summary>
        public bool Light(string id) => id != null && m_Lit.Add(id);

        /// <summary>§1.4 full restart.</summary>
        public void Clear() => m_Lit.Clear();

        /// <summary>Snapshot load: exactly these stars lit.</summary>
        public void Restore(IEnumerable<string> ids)
        {
            m_Lit.Clear();
            if (ids != null) foreach (string id in ids) Light(id);
        }

        /// <summary>The lit ids, sorted.</summary>
        public List<string> Sorted()
        {
            var ids = new List<string>(m_Lit);
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>Every star in <paramref name="required"/> is lit (a night figure's <c>requires</c>).</summary>
        public bool ContainsAll(IEnumerable<string> required)
        {
            if (required == null) return true;
            foreach (string id in required) if (!Contains(id)) return false;
            return true;
        }
    }
}
