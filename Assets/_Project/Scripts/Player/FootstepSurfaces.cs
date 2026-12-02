using System;
using NullSpace.Audio;
using UnityEngine;

namespace NullSpace.Player
{
    /// <summary>What the player's feet are on, for the footstep / landing sound (2026-12-02).</summary>
    public enum FootstepSurface
    {
        Concrete,
        Stone,
        Wood,
        Carpet,
        Metal,
        Snow,
        Water,
        Ice,
        Grass
    }

    /// <summary>
    /// Explicit footstep surface on a collider (or any ancestor of it): wins over every inferred rule. Put it on
    /// art-line parts whose names say nothing (a rug, a steel deck).
    /// </summary>
    public sealed class FootstepSurfaceTag : MonoBehaviour
    {
        public FootstepSurface surface = FootstepSurface.Concrete;
    }

    /// <summary>
    /// Pure footstep-surface rules (EditMode-tested). Priority: an explicit <see cref="FootstepSurfaceTag"/> → standing
    /// on deep water → on an ice floor → a snow room's floor → a keyword in the ground collider's name (Box / Bridge =
    /// wood, Platform / Hatch / Grate = metal …) → the level style's default floor (Art_v2 tile = concrete, Comic_v2 =
    /// wood, School_v1 terrazzo = concrete with the playground on grass, Boullee_v1 = stone, SnowInn_v1 = wood).
    /// </summary>
    public static class FootstepSurfaces
    {
        /// <summary>Everything the rules look at, gathered by <see cref="PlayerFootstepAudio"/> from the ground contact.</summary>
        public readonly struct Query
        {
            public readonly string ColliderName;
            public readonly string StyleId;
            public readonly string RoomId;
            public readonly bool OnIce, OnWater, SnowRoom;
            public readonly FootstepSurface? Tagged;

            public Query(string colliderName, string styleId, string roomId, bool onIce = false, bool onWater = false,
                bool snowRoom = false, FootstepSurface? tagged = null)
            {
                ColliderName = colliderName;
                StyleId = styleId;
                RoomId = roomId;
                OnIce = onIce;
                OnWater = onWater;
                SnowRoom = snowRoom;
                Tagged = tagged;
            }
        }

        // Ordered: the first matching keyword wins (water before ice before snow …; "IceBlock" is ice, not a box).
        static readonly (string keyword, FootstepSurface surface)[] s_Keywords =
        {
            ("water", FootstepSurface.Water), ("pool", FootstepSurface.Water),
            ("ice", FootstepSurface.Ice), ("frost", FootstepSurface.Ice),
            ("snow", FootstepSurface.Snow),
            ("carpet", FootstepSurface.Carpet), ("rug", FootstepSurface.Carpet), ("tatami", FootstepSurface.Carpet),
            ("cushion", FootstepSurface.Carpet),
            ("grass", FootstepSurface.Grass), ("lawn", FootstepSurface.Grass), ("turf", FootstepSurface.Grass),
            ("metal", FootstepSurface.Metal), ("steel", FootstepSurface.Metal), ("grate", FootstepSurface.Metal),
            ("platform", FootstepSurface.Metal), ("hatch", FootstepSurface.Metal), ("lift", FootstepSurface.Metal),
            ("conveyor", FootstepSurface.Metal), ("plate", FootstepSurface.Metal), ("rail", FootstepSurface.Metal),
            ("wood", FootstepSurface.Wood), ("plank", FootstepSurface.Wood), ("crate", FootstepSurface.Wood),
            ("box", FootstepSurface.Wood), ("bridge", FootstepSurface.Wood), ("stage", FootstepSurface.Wood),
            ("engawa", FootstepSurface.Wood), ("desk", FootstepSurface.Wood), ("bench", FootstepSurface.Wood),
            ("stone", FootstepSurface.Stone), ("marble", FootstepSurface.Stone), ("granite", FootstepSurface.Stone),
            ("concrete", FootstepSurface.Concrete), ("tile", FootstepSurface.Concrete),
        };

        public static FootstepSurface Classify(in Query q)
        {
            if (q.Tagged.HasValue) return q.Tagged.Value;
            if (q.OnWater) return FootstepSurface.Water;
            if (q.OnIce) return FootstepSurface.Ice;
            FootstepSurface? named = FromName(q.ColliderName);
            if (q.SnowRoom && (!named.HasValue || IsFloorName(q.ColliderName))) return FootstepSurface.Snow;
            if (named.HasValue) return named.Value;
            return StyleDefault(q.StyleId, q.RoomId);
        }

        /// <summary>
        /// The surface a collider name implies, or null. A keyword counts only at a word start (string start, after a
        /// non-letter, or a CamelCase capital): "IceBlock" / "Floor_Ice" / "FloorHatch" match, "Device" / "Office" do not.
        /// </summary>
        public static FootstepSurface? FromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            foreach ((string keyword, FootstepSurface surface) in s_Keywords)
            {
                int at = 0;
                while ((at = name.IndexOf(keyword, at, StringComparison.OrdinalIgnoreCase)) >= 0)
                {
                    if (at == 0 || !char.IsLetter(name[at - 1]) || (char.IsUpper(name[at]) && char.IsLower(name[at - 1])))
                        return surface;
                    at++;
                }
            }
            return null;
        }

        static bool IsFloorName(string name) =>
            !string.IsNullOrEmpty(name) && name.StartsWith("Floor", StringComparison.OrdinalIgnoreCase);

        /// <summary>A style's ordinary floor.</summary>
        public static FootstepSurface StyleDefault(string styleId, string roomId)
        {
            switch (styleId)
            {
                case "Comic_v2": return FootstepSurface.Wood;
                case "SnowInn_v1": return FootstepSurface.Wood;
                case "Boullee_v1": return FootstepSurface.Stone;
                case "School_v1":
                    return roomId == "Room_YARD" ? FootstepSurface.Grass : FootstepSurface.Concrete;
                default: return FootstepSurface.Concrete; // Art_v2 floor tile, Greybox, unknown
            }
        }

        /// <summary>The level style for <paramref name="levelId"/>: its chapter's style, or a sandbox's by name.</summary>
        public static string StyleOfLevel(string levelId, string chapterStyle)
        {
            if (!string.IsNullOrEmpty(chapterStyle)) return chapterStyle;
            if (string.IsNullOrEmpty(levelId)) return null;
            if (levelId.Contains("SnowInn")) return "SnowInn_v1";
            if (levelId.Contains("Boullee")) return "Boullee_v1";
            if (levelId.Contains("School")) return "School_v1";
            if (levelId.Contains("Comic")) return "Comic_v2";
            return null;
        }

        public static SoundId SoundOf(FootstepSurface surface) => surface switch
        {
            FootstepSurface.Stone => SoundId.FootstepStone,
            FootstepSurface.Wood => SoundId.FootstepWood,
            FootstepSurface.Carpet => SoundId.FootstepCarpet,
            FootstepSurface.Metal => SoundId.FootstepMetal,
            FootstepSurface.Snow => SoundId.FootstepSnow,
            FootstepSurface.Water => SoundId.FootstepWater,
            FootstepSurface.Ice => SoundId.FootstepIce,
            FootstepSurface.Grass => SoundId.FootstepGrass,
            _ => SoundId.FootstepConcrete,
        };

        /// <summary>Per-surface pitch and level trims on the bank clip (stone / ice share the concrete clips).</summary>
        public static void Profile(FootstepSurface surface, out float pitch, out float gain)
        {
            switch (surface)
            {
                case FootstepSurface.Stone: pitch = 0.86f; gain = 1.05f; break;
                case FootstepSurface.Ice: pitch = 1.22f; gain = 0.7f; break;
                case FootstepSurface.Carpet: pitch = 1f; gain = 0.75f; break;
                case FootstepSurface.Snow: pitch = 1f; gain = 0.9f; break;
                case FootstepSurface.Water: pitch = 1f; gain = 0.8f; break;
                case FootstepSurface.Metal: pitch = 1f; gain = 0.85f; break;
                default: pitch = 1f; gain = 1f; break;
            }
        }

        /// <summary>The tag on <paramref name="collider"/> or its nearest tagged ancestor.</summary>
        public static FootstepSurface? TagOf(Collider collider)
        {
            if (collider == null) return null;
            FootstepSurfaceTag tag = collider.GetComponentInParent<FootstepSurfaceTag>();
            return tag != null ? tag.surface : (FootstepSurface?)null;
        }
    }
}
