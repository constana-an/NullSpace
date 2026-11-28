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
        public Vector3 EyeFrom { get; private set; }
        public Vector3 EyeTo { get; private set; }
        public Vector3 LookFrom { get; private set; }
        public Vector3 LookTo { get; private set; }
        public float FieldOfView { get; private set; }

        /// <summary>The player's view fades out until the cut at <see cref="CutSeconds"/>, then the shot fades in.</summary>
        public const float CutSeconds = 0.7f, FadeInSeconds = 0.9f;
        /// <summary>The glide after the cut; afterwards the framing is held (the chapter-complete band is up by then).</summary>
        public const float GlideSeconds = 9f;

        /// <summary>Noon in the cenotaph sphere (N5): from the sarcophagus up to the star holes ("stars at noon").</summary>
        public static readonly StagedOutroShot MonumentDay = new StagedOutroShot
        {
            Name = "monument-day",
            EyeFrom = new Vector3(-11f, 2.2f, 91.5f), EyeTo = new Vector3(-12f, 3f, 90f),
            LookFrom = new Vector3(3f, 4f, 106f), LookTo = new Vector3(3f, 16.5f, 107f),
            FieldOfView = 75f
        };

        /// <summary>
        /// Night under the hall's dome (H1): up the obelisk to its lit star coffers. N5's star holes are dark at night,
        /// so the sphere has nothing to look up at.
        /// </summary>
        public static readonly StagedOutroShot MonumentNight = new StagedOutroShot
        {
            Name = "monument-night",
            EyeFrom = new Vector3(12f, 2f, -12f), EyeTo = new Vector3(11f, 2f, -11f),
            LookFrom = new Vector3(-2f, 9f, 2f), LookTo = new Vector3(-1f, 13.5f, 1f),
            FieldOfView = 80f
        };

        /// <summary>The level's own ending shot for the level time it ends in; null = the generic overview.</summary>
        public static StagedOutroShot For(string levelId, bool night) =>
            levelId == "Level_C5_Monument" ? night ? MonumentNight : MonumentDay : null;

        /// <summary>Black over the picture at <paramref name="t"/> seconds: 1 exactly at the cut.</summary>
        public static float FadeAt(float t) => t < CutSeconds
            ? Smooth(Mathf.Clamp01(t / CutSeconds))
            : 1f - Smooth(Mathf.Clamp01((t - CutSeconds) / FadeInSeconds));

        /// <summary>The camera at <paramref name="t"/> seconds, at or after the cut (pure).</summary>
        public Pose PoseAt(float t)
        {
            float s = Smooth(Mathf.Clamp01((t - CutSeconds) / GlideSeconds));
            Vector3 eye = Vector3.Lerp(EyeFrom, EyeTo, s);
            return new Pose(eye, Quaternion.LookRotation(Vector3.Lerp(LookFrom, LookTo, s) - eye, Vector3.up));
        }

        static float Smooth(float x) => x * x * (3f - 2f * x);
    }
}
