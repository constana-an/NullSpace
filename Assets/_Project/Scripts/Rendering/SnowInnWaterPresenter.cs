using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 6 SnowInn_v1 hot-spring water (Ch6 P2 §9 ③; ArtBible/Chapter6_SnowInn_Direction.md §17). Replaces
    /// <see cref="GreyboxWaterPresenter"/> through <see cref="IWaterPresenter"/> only: it registers itself on the
    /// <see cref="WaterSystem"/> next to it in Awake (before the system picks a presenter) and never touches the rules.
    /// Each pool draws one surface, the generator's <c>Pool_&lt;id&gt;_Mirror</c> pane (SHD_SnowInn_Water, put on it by the
    /// SnowInn style) with its <see cref="PlanarMirror"/> as the reflection; the greybox sheet / dark body / ripple strips
    /// stay hidden. The look follows the gameplay state exactly:
    /// <list type="bullet">
    /// <item>height = <c>level</c> from the rules (the same number the solid water and the floats use);</item>
    /// <item><see cref="Disturbance"/> 1 while rippling, settling to <see cref="SettledDisturbance"/> (still broken) while
    /// the ripples die down, and to 0 only once the rules say <c>calm</c>: the reflection is readable
    /// (<see cref="ReflectionReadable"/>) exactly when the reflection discovery can fire;</item>
    /// <item>the inlet's splash rings sit where its stream meets the water.</item>
    /// </list>
    /// The reflection renders at three-quarter resolution in half floats while readable or settling (the gate's red frame
    /// through the low window is a few pixels wide at half), at a third while broken,
    /// and not at all while the pool is dry, out of view or farther than <see cref="PlanarMirror.MaxDistance"/>.
    /// Presentation only: no collider, no gameplay state.
    /// </summary>
    public sealed class SnowInnWaterPresenter : MonoBehaviour, IWaterPresenter, IWaterLooks
    {
        /// <summary>Below this disturbance the drawn reflection is sharp enough to read a door frame.</summary>
        public const float ReadableBelow = 0.12f;
        /// <summary>Disturbance while the ripples die down (not rippling, not yet calm): broken, nothing readable.</summary>
        public const float SettledDisturbance = 0.5f;
        /// <summary>Seconds from calm water to fully broken when the water starts moving / from settled to sharp when calm.</summary>
        public const float BreakSeconds = 0.25f, ClearSeconds = 0.15f;
        public const float BrokenResolution = 0.34f, SharpResolution = 0.75f;

        static readonly int DisturbId = Shader.PropertyToID("_Disturb");
        static readonly int LevelId = Shader.PropertyToID("_Level");
        static readonly int InletId = Shader.PropertyToID("_Inlet");

        sealed class PoolParts
        {
            public Transform Root, Pane;
            public Renderer Renderer;
            public PlanarMirror Mirror;
            public MaterialPropertyBlock Block;
            public float Disturb = 1f, Level;
            public bool Wet, Calm, Rippling;
            public Vector4 Inlet;
        }

        sealed class InletParts
        {
            public Transform Lever, Stream, Spout;
            public string Pool;
            public float SpoutY, Bottom;
        }

        readonly Dictionary<string, PoolParts> m_Pools = new Dictionary<string, PoolParts>();
        readonly Dictionary<string, InletParts> m_Inlets = new Dictionary<string, InletParts>();
        readonly Dictionary<string, Transform> m_Wheels = new Dictionary<string, Transform>();
        WaterSystem m_System;

        void Awake()
        {
            m_System = GetComponent<WaterSystem>();
            if (m_System != null && m_System.Presenter == null) m_System.Presenter = this;
        }

        // ------------------------------------------------------------------ probes (tests, frame-time notes)

        public bool MirrorOn(string poolId) => Pool(poolId) is PoolParts p && p.Wet && p.Calm;
        public bool RipplesOn(string poolId) => Pool(poolId) is PoolParts p && p.Wet && p.Rippling;
        public float SurfaceHeight(string poolId) =>
            Pool(poolId) is PoolParts p && p.Pane != null && p.Pane.gameObject.activeSelf ? p.Level : -1f;
        /// <summary>0 = mirror-calm … 1 = fully broken, as drawn this frame.</summary>
        public float Disturbance(string poolId) => Pool(poolId)?.Disturb ?? 1f;
        /// <summary>The drawn reflection is sharp (a door seen in it reads as a door).</summary>
        public bool ReflectionReadable(string poolId) => Pool(poolId) is PoolParts p && p.Wet && p.Disturb < ReadableBelow;
        public PlanarMirror MirrorOf(string poolId) => Pool(poolId)?.Mirror;
        public Renderer SurfaceOf(string poolId) => Pool(poolId)?.Renderer;

        // ------------------------------------------------------------------ IWaterPresenter

        static Transform Named(string name)
        {
            GameObject go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        PoolParts Pool(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (m_Pools.TryGetValue(id, out PoolParts parts)) return parts;
            parts = new PoolParts { Block = new MaterialPropertyBlock() };
            string p = "Pool_" + id;
            parts.Root = Named(p);
            if (parts.Root != null)
            {
                parts.Pane = parts.Root.Find(p + "_Mirror");
                foreach (string hide in new[] { "_Surface", "_Deep", "_Ripples" })
                {
                    Transform t = parts.Root.Find(p + hide);
                    if (t != null) t.gameObject.SetActive(false);
                }
                if (parts.Pane != null)
                {
                    parts.Renderer = parts.Pane.GetComponent<Renderer>();
                    parts.Mirror = parts.Pane.GetComponent<PlanarMirror>();
                    if (parts.Mirror != null)
                    {
                        parts.Mirror.Hdr = true;
                        parts.Mirror.ResolutionScale = BrokenResolution;
                    }
                }
            }
            m_Pools[id] = parts;
            return parts;
        }

        public void SetPool(string poolId, float level, float fullLevel, bool rippling, bool calm) =>
            Advance(poolId, level, rippling, calm, Mathf.Min(Time.deltaTime, 0.1f));

        /// <summary><see cref="SetPool"/> with an explicit time step (EditMode tests).</summary>
        public void Advance(string poolId, float level, bool rippling, bool calm, float dt)
        {
            PoolParts p = Pool(poolId);
            if (p == null || p.Pane == null) return;
            bool wet = level > 0.005f;
            p.Level = level;
            p.Rippling = rippling;
            p.Calm = calm;
            if (!wet) p.Disturb = 1f;
            else if (rippling) p.Disturb = Mathf.MoveTowards(p.Disturb, 1f, dt / BreakSeconds);
            else if (calm) p.Disturb = Mathf.MoveTowards(p.Disturb, 0f, dt / ClearSeconds);
            // dying down: from broken to "settled" over the calm wait, never sharper than that until the rules say calm
            else if (p.Disturb > SettledDisturbance)
                p.Disturb = Mathf.MoveTowards(p.Disturb, SettledDisturbance, dt * (1f - SettledDisturbance) / WaterRules.CalmSeconds);
            else p.Disturb = Mathf.MoveTowards(p.Disturb, SettledDisturbance, dt / BreakSeconds);
            p.Wet = wet;
            if (p.Pane.gameObject.activeSelf != wet) p.Pane.gameObject.SetActive(wet);
            if (!wet) return;
            p.Pane.localPosition = new Vector3(0f, level + 0.004f, 0f);
            if (p.Mirror != null)
            {
                // fewer pixels while nothing in it can be read (hysteresis: the target is not re-made every frame)
                if (p.Disturb > 0.7f && p.Mirror.ResolutionScale > BrokenResolution) p.Mirror.ResolutionScale = BrokenResolution;
                else if (p.Disturb < 0.55f && p.Mirror.ResolutionScale < SharpResolution) p.Mirror.ResolutionScale = SharpResolution;
            }
            if (p.Renderer == null) return;
            p.Renderer.GetPropertyBlock(p.Block);
            p.Block.SetFloat(DisturbId, p.Disturb);
            p.Block.SetFloat(LevelId, level);
            p.Block.SetVector(InletId, p.Inlet);
            p.Renderer.SetPropertyBlock(p.Block);
        }

        public void SetInlet(string inletId, bool open, float level)
        {
            InletParts parts = Inlet(inletId);
            if (parts.Lever != null) parts.Lever.localRotation = Quaternion.Euler(0f, 0f, open ? 90f : 0f);
            float drop = Mathf.Max(0.05f, parts.SpoutY - (parts.Bottom + level));
            if (parts.Stream != null)
            {
                if (parts.Stream.gameObject.activeSelf != open) parts.Stream.gameObject.SetActive(open);
                Vector3 scale = parts.Stream.localScale;
                parts.Stream.localScale = new Vector3(scale.x, drop, scale.z);
                parts.Stream.localPosition = new Vector3(0f, -drop * 0.5f, 0f);
            }
            PoolParts pool = Pool(parts.Pool);
            if (pool?.Root == null) return;
            Vector3 local = parts.Spout != null ? pool.Root.InverseTransformPoint(parts.Spout.position) : Vector3.zero;
            pool.Inlet = new Vector4(local.x, 0f, local.z, open && level > 0.005f ? 1f : 0f);
        }

        InletParts Inlet(string inletId)
        {
            if (m_Inlets.TryGetValue(inletId, out InletParts parts)) return parts;
            parts = new InletParts();
            string p = "PoolInlet_" + inletId;
            Transform root = Named(p);
            if (root != null) parts.Lever = root.Find(p + "_Lever");
            parts.Spout = Named(p + "_Spout");
            if (parts.Spout != null)
            {
                parts.Stream = parts.Spout.Find(p + "_Stream");
                parts.SpoutY = parts.Spout.localPosition.y;
            }
            RoomGraphManager graph = m_System != null ? m_System.Graph : null;
            (RoomLayout room, PoolInletLayout inlet) = graph?.Layout != null ? graph.Layout.FindPoolInlet(inletId) : (null, null);
            if (inlet != null)
            {
                parts.Pool = inlet.pool;
                parts.Bottom = room.pools.Find(x => x.id == inlet.pool).center.y;
            }
            m_Inlets[inletId] = parts;
            return parts;
        }

        public void SetValve(string valveId, float progress)
        {
            if (!m_Wheels.TryGetValue(valveId, out Transform wheel))
            {
                Transform root = Named("PoolValve_" + valveId);
                wheel = root != null ? root.Find($"PoolValve_{valveId}_Wheel") : null;
                m_Wheels[valveId] = wheel;
            }
            if (wheel != null) wheel.localRotation = Quaternion.Euler(0f, 0f, progress * 360f);
        }
    }
}
