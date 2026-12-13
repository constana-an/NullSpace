using System;
using System.Globalization;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// V12 step 03 (ice flicker): build arg <c>-iceDiag &lt;mask&gt;</c> (decimal or 0x hex) switches parts of
    /// SHD_SnowInn_Ice off, or a candidate fix on, in the same build, through the global <c>_NS_IceDiag</c> (no keywords,
    /// no new variants). Without the argument the global is 0 and the ice looks as shipped.
    /// Bits: 1 floor long-crack colour off · 2 long-crack bend of the reflection UV off · 4 lamp glare streak / specular /
    /// sheen off · 8 frost and fine-crack colour off · 16 planar reflection off in the shader (the mirror still renders;
    /// compare with <c>-noplanarmirror</c>) · 32 candidate A (screen-derivative band limit) · 64 candidate B (soft knee on
    /// reflected hot spots) · 128 frost grain off · 256 reflected hot spots off · 512 candidate C (floor sheet edge
    /// coverage: alpha falls off over the outermost pixel of each face) · 1024 integrate floor frost grain ·
    /// 2048 feather the far silhouette of the top face. 32768 and 65536 apply the same ramp with a
    /// projected lift of 0.85 and 1.1 pixels respectively. The larger lift takes precedence. Bits 4096 through
    /// 16384 are retired r10 trials. Reject them so a recorded command cannot silently change its meaning.
    /// </summary>
    public static class IceDiagnostics
    {
        public const string Argument = "-iceDiag";
        public const int LongCrackColour = 1, LongCrackBend = 2, Glare = 4, FrostAndCracks = 8, Reflection = 16,
            CandidateA = 32, CandidateB = 64, FrostGrain = 128, ReflectionHotSpots = 256, CandidateC = 512,
            FilterFloorGrain = 1024, FeatherFloorRim = 2048, LiftFloorRim = 32768, LiftFloorRimWide = 65536;
        public const int AllBits = 4095 | LiftFloorRim | LiftFloorRimWide;
        public static readonly int GlobalId = Shader.PropertyToID("_NS_IceDiag");

        /// <summary>The mask in effect (0 = shipped look).</summary>
        public static int Mask { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            Mask = Parse(Environment.GetCommandLineArgs());
            // Always written, so an Editor session never keeps a mask from an earlier run.
            Shader.SetGlobalFloat(GlobalId, Mask);
            if (Mask != 0) Debug.Log($"[IceDiag] mask={Mask} (0x{Mask:X})");
        }

        /// <summary>The mask given after <see cref="Argument"/>; 0 when absent or unreadable (an unreadable value is logged).</summary>
        public static int Parse(string[] args)
        {
            if (args == null) return 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], Argument, StringComparison.OrdinalIgnoreCase)) continue;
                string value = i + 1 < args.Length ? args[i + 1].Trim() : "";
                bool hex = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
                if (int.TryParse(hex ? value.Substring(2) : value, hex ? NumberStyles.HexNumber : NumberStyles.None,
                        CultureInfo.InvariantCulture, out int mask) && (mask & ~AllBits) == 0)
                    return mask;
                Debug.LogWarning($"[IceDiag] ignoring '{Argument} {value}': allowed mask 0x{AllBits:X}");
                return 0;
            }
            return 0;
        }
    }
}
