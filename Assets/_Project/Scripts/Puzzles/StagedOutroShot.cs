using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// A level's own chapter-ending shot (chapter 5, expert review B1), used by <see cref="ChapterOutroDirector"/>
    /// instead of its rise-and-orbit overview. Chapter 5's rooms are separate shells with no exterior model, so seen
    /// from outside they read as floating boxes. A staged shot never travels between rooms: it dips to black on the
    /// player's view, cuts to a fixed place inside one room, and glides slowly to a framing that it then holds.
    /// The path stays in one room's clear air (<c>LevelC5OutroPlayTests</c> sweeps it against the colliders), and room
    /// culling stays on, so only what that room can see is drawn. Poses are world space, in rooms that never move.
    /// </summary>
    public sealed class StagedOutroShot
    {
        public string Name { get; private set; }
        /// <summary>The room the whole shot stays in (its dome reveal, if any, is shown closed).</summary>
        public string RoomId { get; private set; }
        public Vector3 EyeFrom { get; private set; }
        public Vector3 EyeTo { get; private set; }
        public Vector3 LookFrom { get; private set; }
        public Vector3 LookTo { get; private set; }
        public float FieldOfView { get; private set; }
        /// <summary>This shot's glide after its cut (s); afterwards its framing is held.</summary>
        public float Glide { get; private set; } = GlideSeconds;
        /// <summary>The night ending (the outro's night music).</summary>
        public bool IsNight { get; private set; }
        /// <summary>
        /// c5-p0 P1-1: an optional short second shot in another room. Around <see cref="CodaCutAt"/> the picture dips to
        /// black again (<see cref="CodaDipSeconds"/> out, <see cref="FadeInSeconds"/> in) and cuts to it; it glides over
        /// its own <see cref="Glide"/> and holds. Null = one shot.
        /// </summary>
        public StagedOutroShot Coda { get; private set; }
        /// <summary>Seconds into the outro of the cut to <see cref="Coda"/> (black exactly then).</summary>
        public float CodaCutAt { get; private set; }
        public const float CodaDipSeconds = 0.6f;

        /// <summary>The player's view fades out until the cut at <see cref="CutSeconds"/>, then the shot fades in.</summary>
        public const float CutSeconds = 0.7f, FadeInSeconds = 0.9f;
        /// <summary>The glide after the cut; afterwards the framing is held (the chapter-complete band is up by then).</summary>
        public const float GlideSeconds = 9f;

        /// <summary>
        /// Noon in the domed hall (H1, user 2026-11-28): straight down the south axis at the mirror and the obelisk,
        /// tilting up the obelisk to the lit coffers, ending with the oculus above the chapter-complete band and the mirror below it. Frontal and symmetric, where the night shot is a
        /// diagonal from the south-east corner.
        /// </summary>
        public static readonly StagedOutroShot MonumentDay = new StagedOutroShot
        {
            Name = "monument-day", RoomId = "Room_H1",
            EyeFrom = new Vector3(0f, 1.3f, -14.2f), EyeTo = new Vector3(0f, 2f, -12.4f),
            LookFrom = new Vector3(0f, 5f, 0f), LookTo = new Vector3(0f, 13f, 1f),
            FieldOfView = 78f
        };

        /// <summary>
        /// Night under the hall's dome (H1): from the south-east corner, diagonally up the obelisk to its lit star
        /// coffers. c5-p0 P1-1 (user 2026-11-30): now only the night ending's short coda after <see cref="MonumentNight"/>.
        /// </summary>
        public static readonly StagedOutroShot MonumentNightHall = new StagedOutroShot
        {
            Name = "monument-night-hall", RoomId = "Room_H1", IsNight = true,
            EyeFrom = new Vector3(12f, 2f, -12f), EyeTo = new Vector3(11.4f, 2f, -11.4f),
            LookFrom = new Vector3(-2f, 9f, 2f), LookTo = new Vector3(-1.4f, 12f, 1.4f),
            FieldOfView = 80f, Glide = 5f
        };

        /// <summary>
        /// c5-p0 P1-1 (user 2026-11-30): the night ending's main shot is in the cenotaph (N5), where it was solved: from
        /// high in the sphere's south-west, looking down on the star disc, the sarcophagus, the ringed floor of the base
        /// under them and the lit bowl of the sphere wall all round (BoulleeNightFinale has lit it by now), drawing slowly
        /// back so more of the lit sphere opens up. Disc, sarcophagus and the ringed floor all stay above the chapter 5
        /// lower-third result bar (lead review 2026-12-01: the first framing put the rings under it and showed too little
        /// lit wall). Then the short coda in the hall (<see cref="MonumentNightHall"/>).
        /// </summary>
        public static readonly StagedOutroShot MonumentNight = new StagedOutroShot
        {
            Name = "monument-night", RoomId = "Room_N5", IsNight = true,
            EyeFrom = new Vector3(-11f, 15.4f, 91f), EyeTo = new Vector3(-12f, 16f, 90f),
            LookFrom = new Vector3(0f, -2f, 101f), LookTo = new Vector3(0f, -2.5f, 101f),
            FieldOfView = 80f,
            Coda = MonumentNightHall, CodaCutAt = CutSeconds + GlideSeconds + CodaDipSeconds,
        };

        /// <summary>
        /// Chapter 4 school outro: eye-height across the sunlit pitch looking back at the south porch and the five-storey
        /// south block facade (bookending the opening view from 501 onto the yard), framing the building clear of the
        /// completion banner.
        /// </summary>
        public static readonly StagedOutroShot School = new StagedOutroShot
        {
            Name = "school", RoomId = "Room_YARD",
            EyeFrom = new Vector3(20.5f, 1.55f, -26.2f), EyeTo = new Vector3(22.5f, 1.85f, -31.0f),
            LookFrom = new Vector3(17.5f, 8.8f, -4.0f), LookTo = new Vector3(18.5f, 9.6f, -4.0f),
            FieldOfView = 66f
        };

        /// <summary>The level's own ending shot for the level time it ends in; null = the generic overview.</summary>
        public static StagedOutroShot For(string levelId, bool night)
        {
            switch (levelId)
            {
                case "Level_C5_Monument": return night ? MonumentNight : MonumentDay;
                case "Level_C4_School": return School;
                default: return null;
            }
        }

        /// <summary>Black over the picture at <paramref name="t"/> seconds: 1 exactly at the cut.</summary>
        public static float FadeAt(float t) => t < CutSeconds
            ? Smooth(Mathf.Clamp01(t / CutSeconds))
            : 1f - Smooth(Mathf.Clamp01((t - CutSeconds) / FadeInSeconds));

        /// <summary>Black over the picture at <paramref name="t"/> seconds, with the coda's dip (pure).</summary>
        public float Fade(float t)
        {
            float f = FadeAt(t);
            if (Coda == null) return f;
            if (t < CodaCutAt) return Mathf.Max(f, Smooth(Mathf.Clamp01((t - (CodaCutAt - CodaDipSeconds)) / CodaDipSeconds)));
            return Mathf.Max(f, 1f - Smooth(Mathf.Clamp01((t - CodaCutAt) / FadeInSeconds)));
        }

        /// <summary>The shot on screen at <paramref name="t"/> seconds (this one, or its coda after the second cut).</summary>
        public StagedOutroShot ShotAt(float t) => Coda != null && t >= CodaCutAt ? Coda : this;

        /// <summary>Where the whole sequence ends up held (its last shot's end of glide).</summary>
        public StagedOutroShot Last => Coda != null ? Coda : this;

        /// <summary>Seconds into the outro when the last glide ends.</summary>
        public float EndSeconds => Coda != null ? CodaCutAt + Coda.Glide : CutSeconds + Glide;

        /// <summary>The lens at <paramref name="t"/> seconds, at or after the first cut.</summary>
        public float FieldOfViewAt(float t) => ShotAt(t).FieldOfView;

        /// <summary>The camera at <paramref name="t"/> seconds, at or after the cut (pure; the coda after its own cut).</summary>
        public Pose PoseAt(float t)
        {
            if (Coda != null && t >= CodaCutAt) return Coda.PoseAt(t - CodaCutAt + CutSeconds);
            float s = Smooth(Mathf.Clamp01((t - CutSeconds) / Glide));
            Vector3 eye = Vector3.Lerp(EyeFrom, EyeTo, s);
            return new Pose(eye, Quaternion.LookRotation(Vector3.Lerp(LookFrom, LookTo, s) - eye, Vector3.up));
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
    }
}
