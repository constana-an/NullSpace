using System;
using UnityEngine;

namespace NullSpace.Core
{
    /// <summary>GDD v1.1 §1.5 / B1: how a ROTATE is shown.</summary>
    public enum RotationComfort
    {
        /// <summary>1.2 s ease-in-out (default).</summary>
        Smooth,
        /// <summary>0.6 s ease-in-out.</summary>
        Fast,
        /// <summary>0.25 s fade to black, instant cut, 0.25 s fade in.</summary>
        ReducedMotion
    }

    /// <summary>
    /// Player comfort options, persisted in PlayerPrefs until a settings menu exists.
    /// </summary>
    public static class ComfortSettings
    {
        const string RotationKey = "NullSpace.RotationComfort";

        static RotationComfort? s_Rotation;

        public static event Action<RotationComfort> RotationComfortChanged;

        public static RotationComfort Rotation
        {
            get
            {
                if (!s_Rotation.HasValue)
                {
                    int stored = PlayerPrefs.GetInt(RotationKey, (int)RotationComfort.Smooth);
                    s_Rotation = Enum.IsDefined(typeof(RotationComfort), stored) ? (RotationComfort)stored : RotationComfort.Smooth;
                }
                return s_Rotation.Value;
            }
            set
            {
                if (s_Rotation == value) return;
                s_Rotation = value;
                PlayerPrefs.SetInt(RotationKey, (int)value);
                RotationComfortChanged?.Invoke(value);
            }
        }

        public static RotationComfort CycleRotation()
        {
            Rotation = (RotationComfort)(((int)Rotation + 1) % 3);
            return Rotation;
        }

        /// <summary>Short ASCII label for the HUD (CJK font not ready yet).</summary>
        public static string Label(RotationComfort comfort)
        {
            switch (comfort)
            {
                case RotationComfort.Fast: return "FAST 0.6s";
                case RotationComfort.ReducedMotion: return "REDUCED MOTION (fade)";
                default: return "SMOOTH 1.2s";
            }
        }
    }
}
