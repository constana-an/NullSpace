using System.Collections.Generic;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    // As a painted flat enters the dark fly loft, keep its geometry and all
    // underside hardware visible, but take them out of the stage's visual key.
    // No render toggles, and no material clones or changes to the authored stroke.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MovingPlatform))]
    public sealed class OperaFlyLoftShade : MonoBehaviour
    {
        static readonly int Base = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int Smooth = Shader.PropertyToID("_Smoothness");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        struct Panel
        {
            public Renderer Surface;
            public int ColorSlot;
            public Color Pigment;
            public float Smoothness;
            public bool HasEmission;
            public Color Emissive;
        }

        readonly List<Panel> panels = new();
        MovingPlatform flat;
        MaterialPropertyBlock properties;
        float lastShade = -1f;

        void Awake()
        {
            flat = GetComponent<MovingPlatform>();
            properties = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.sharedMaterial) continue;
                var m = r.sharedMaterial;
                int color = m.HasProperty(Base) ? Base : m.HasProperty(ColorId) ? ColorId : -1;
                if (color == -1) continue;
                bool emissive = m.HasProperty(Emission);
                panels.Add(new Panel
                {
                    Surface = r,
                    ColorSlot = color,
                    Pigment = m.GetColor(color),
                    Smoothness = m.HasProperty(Smooth) ? m.GetFloat(Smooth) : -1f,
                    HasEmission = emissive,
                    Emissive = emissive ? m.GetColor(Emission) : Color.black
                });
            }
        }

        void LateUpdate()
        {
            var motion = flat.Motion;
            float lift = Mathf.InverseLerp(motion.StopOffset(0),motion.StopOffset(1),motion.Offset);
            // The shade appears only above the top of the working set. It has
            // the same ramp in either direction, including checkpoint restores.
            float shade = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.56f,.91f,lift));
            if (Mathf.Approximately(shade,lastShade)) return;
            lastShade = shade;
            foreach (Panel p in panels)
            {
                p.Surface.GetPropertyBlock(properties);
                Color tint = p.Pigment * Color.Lerp(Color.white,new Color(.19f,.22f,.30f,1f),shade);
                properties.SetColor(p.ColorSlot,tint);
                if (p.Smoothness >= 0f)
                    properties.SetFloat(Smooth,Mathf.Lerp(p.Smoothness,.12f,shade));
                if (p.HasEmission)
                    properties.SetColor(Emission,p.Emissive * Mathf.Lerp(1f,.08f,shade));
                p.Surface.SetPropertyBlock(properties);
            }
        }
    }
}
