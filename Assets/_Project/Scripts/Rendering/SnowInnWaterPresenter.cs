using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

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
        static readonly int ShallowId = Shader.PropertyToID("_ShallowColor");
        static readonly int DeepId = Shader.PropertyToID("_DeepColor");
        static readonly int AbsorbId = Shader.PropertyToID("_Absorb");
        static readonly int SkyId = Shader.PropertyToID("_FallbackSky");
        static readonly int CalmReflectId = Shader.PropertyToID("_CalmReflect");
        static readonly int ReflectMinId = Shader.PropertyToID("_ReflectMin");
        static readonly int ReflectTintId = Shader.PropertyToID("_ReflectTint");
        static readonly int FrostId = Shader.PropertyToID("_FrostColor");
        static readonly int FrostWidthId = Shader.PropertyToID("_FrostWidth");
        static readonly int RippleScaleId = Shader.PropertyToID("_RippleScale");
        const float PondSharpResolution = 0.90f;
#if UNITY_EDITOR
        static bool CaptureMode => !Application.isPlaying &&
            System.Environment.GetEnvironmentVariable("NULLSPACE_C6_E3_CAPTURE") == "1";
#endif

        sealed class PoolParts
        {
            public Transform Root, Pane;
            public Renderer Renderer;
            public PlanarMirror Mirror;
            public MaterialPropertyBlock Block;
            public float Disturb = 1f, Level;
            public bool Wet, Calm, Rippling;
            public Vector4 Inlet;
            public bool IsPond;
            public Transform Vapour;
#if UNITY_EDITOR
            public Transform CaptureIce;
#endif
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
        Material m_VapourMaterial;
        Texture2D m_VapourTexture;
        Mesh m_VapourMesh;
#if UNITY_EDITOR
        Material m_CaptureIceMaterial;
#endif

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
                var room = parts.Root.GetComponentInParent<RoomShell>();
                parts.IsPond = room != null && room.RoomId == "Room_POND";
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
            bool frozen = p.IsPond && m_System != null && m_System.IsFrozen(poolId);
            string act = p.IsPond ? PondAct() : null;
#if UNITY_EDITOR
            if (p.IsPond && CaptureMode)
            {
                if (wet && System.Environment.GetEnvironmentVariable("NULLSPACE_C6_E3_RIPPLES") == "1")
                {
                    rippling = true;
                    calm = false;
                }
                bool previewFrozen = wet && act == SnowInnActLook.Night && poolId == "Pool_B";
                SyncCaptureIce(p, previewFrozen, level);
                frozen |= previewFrozen;
            }
#endif
            if (frozen) calm = false;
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
            if (p.IsPond && p.Vapour != null && (!wet || frozen || act != SnowInnActLook.Dawn))
                p.Vapour.gameObject.SetActive(false);
            if (!wet) return;
            p.Pane.localPosition = new Vector3(0f, level + 0.004f, 0f);
            if (p.Mirror != null)
            {
                // fewer pixels while nothing in it can be read (hysteresis: the target is not re-made every frame)
                if (p.Disturb > 0.7f && p.Mirror.ResolutionScale > BrokenResolution) p.Mirror.ResolutionScale = BrokenResolution;
                else if (p.Disturb < 0.55f)
                {
                    float sharp = p.IsPond ? PondSharpResolution : SharpResolution;
                    if (p.Mirror.ResolutionScale < sharp) p.Mirror.ResolutionScale = sharp;
                }
                // Follow the existing resolution hysteresis, before the red frame becomes readable.
                p.Mirror.PreserveClarity = p.Mirror.ResolutionScale >= SharpResolution;
            }
            if (p.Renderer == null) return;
            p.Renderer.GetPropertyBlock(p.Block);
            p.Block.SetFloat(DisturbId, p.Disturb);
            p.Block.SetFloat(LevelId, level);
            p.Block.SetVector(InletId, p.Inlet);
            if (p.IsPond)
            {
                // The existing ice slab already has the correct level, silhouette and gameplay collider.
                // Do not draw liquid a millimetre above it or let the mirror render through the ice.
                p.Renderer.enabled = !frozen;
                if (p.Mirror != null) p.Mirror.enabled = !frozen;
                ApplyPondLook(p.Block, act);
                // Only the dawn viewing pocket at the low window loses direct specular glare.
                // Keep the actual mirrored gate, its tint and the discovery thresholds untouched.
                Vector3 slit = p.Root.TransformPoint(new Vector3(3f, 2.55f, 0f));
                p.Block.SetVector("_ClueLook", new Vector4(slit.x, slit.y, slit.z,
                    poolId == "Pool_A" && act == SnowInnActLook.Dawn ? 1f : 0f));
                if (!frozen && act == SnowInnActLook.Dawn)
                    SyncVapour(p, level);
            }
            p.Renderer.SetPropertyBlock(p.Block);
        }

        static string PondAct()
        {
            SnowInnActLook look = SnowInnActLook.Active;
#if UNITY_EDITOR
            if (!Application.isPlaying && look == null)
                look = FindAnyObjectByType<SnowInnActLook>();
#endif
            return look != null && !string.IsNullOrEmpty(look.AppliedAct) ? look.AppliedAct : ActDirector.CurrentActId;
        }

        // Palette, optical depth and mirror quality only. Neither this profile nor the mist participates in discovery.
        static void ApplyPondLook(MaterialPropertyBlock block, string act)
        {
            bool n = act == SnowInnActLook.Night, d = act == SnowInnActLook.Dawn;
            block.SetColor(ShallowId, n ? new Color(.21f, .44f, .51f) : d ? new Color(.49f, .66f, .67f) : new Color(.42f, .60f, .59f));
            block.SetColor(DeepId, n ? new Color(.043f, .126f, .166f) : d ? new Color(.14f, .28f, .32f) : new Color(.12f, .25f, .26f));
            block.SetColor(SkyId, n ? new Color(.10f, .15f, .22f) : d ? new Color(.47f, .55f, .59f) : new Color(.39f, .27f, .22f));
            block.SetColor(ReflectTintId, n ? new Color(.74f, .92f, .98f) : d ? new Color(.91f, .97f, .99f) : new Color(1f, .89f, .78f));
            block.SetColor(FrostId, d ? new Color(.89f, .94f, .96f) : new Color(.75f, .83f, .87f));
            block.SetFloat(AbsorbId, n ? 1.65f : d ? 1.26f : 1.42f);
            block.SetFloat(CalmReflectId, .87f);
            block.SetFloat(ReflectMinId, n ? .34f : .32f);
            block.SetFloat(FrostWidthId, d ? .026f : .020f);
            block.SetFloat(RippleScaleId, .071f);
            block.SetFloat("_ChopGlare", n || d ? .62f : .90f);
        }

        void SyncVapour(PoolParts p, float level)
        {
            if (p.Vapour == null)
            {
                if (m_VapourMaterial == null && !MakeVapourAssets()) return;
                var go = new GameObject("PondDawnVapour");
                go.hideFlags = HideFlags.DontSave;
                go.transform.SetParent(p.Root, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = m_VapourMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = m_VapourMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                p.Vapour = go.transform;
            }
            p.Vapour.localPosition = Vector3.up * (level + .02f);
            // Thin wisps next to the short banks only; the west reflection sightline stays empty.
            p.Vapour.localScale = new Vector3(p.Pane.localScale.x, 1f, p.Pane.localScale.z);
            p.Vapour.gameObject.SetActive(true);
        }

        bool MakeVapourAssets()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return false;
            m_VapourTexture = new Texture2D(64, 16, TextureFormat.RGBA32, false, true)
                { name = "Pond mist attenuation", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[64 * 16];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 64; x++)
                {
                    float u = x / 63f, v = y / 15f;
                    float shape = Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v);
                    float flow = .55f + .24f * Mathf.Sin(u * 31f + v * 3f) + .17f * Mathf.Sin(u * 51f - v * 5f);
                    pixels[y * 64 + x] = new Color32(217, 233, 233, (byte)Mathf.RoundToInt(32f * shape * flow));
                }
            m_VapourTexture.SetPixels32(pixels);
            m_VapourTexture.Apply(false, true);
            m_VapourMaterial = new Material(shader) { name = "Pond dawn vapour", hideFlags = HideFlags.DontSave, renderQueue = (int)RenderQueue.Transparent + 10 };
            m_VapourMaterial.SetTexture("_BaseMap", m_VapourTexture);
            m_VapourMaterial.SetColor("_BaseColor", Color.white);
            m_VapourMaterial.SetFloat("_Surface", 1f);
            m_VapourMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m_VapourMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m_VapourMaterial.SetFloat("_ZWrite", 0f);
            m_VapourMaterial.SetFloat("_Cull", (float)CullMode.Off);
            m_VapourMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m_VapourMaterial.SetOverrideTag("RenderType", "Transparent");
            m_VapourMesh = new Mesh { name = "Pond edge-only wisps", hideFlags = HideFlags.DontSave };
            m_VapourMesh.vertices = new[]
            {
                new Vector3(-.43f,.025f,.38f), new Vector3(.40f,.025f,.38f), new Vector3(-.43f,.18f,.425f), new Vector3(.40f,.18f,.425f),
                new Vector3(-.30f,.015f,-.40f), new Vector3(.45f,.015f,-.40f), new Vector3(-.30f,.13f,-.445f), new Vector3(.45f,.13f,-.445f),
            };
            m_VapourMesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one, Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            m_VapourMesh.triangles = new[] { 0, 1, 2, 1, 3, 2, 4, 5, 6, 5, 7, 6 };
            m_VapourMesh.RecalculateBounds();
            return true;
        }

#if UNITY_EDITOR
        // ArtCapture takes fixed-camera edit-mode images and doesn't run WaterSystem. This preview has no collider.
        void SyncCaptureIce(PoolParts p, bool show, float level)
        {
            if (show && p.CaptureIce == null)
            {
                var go = new GameObject("PondIceCaptureOnly") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(p.Root, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = p.Pane.GetComponent<MeshFilter>().sharedMesh;
                var mr = go.AddComponent<MeshRenderer>();
                if (m_CaptureIceMaterial == null)
                {
                    m_CaptureIceMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave };
                    m_CaptureIceMaterial.SetColor("_BaseColor", new Color(.71f, .83f, .90f));
                    m_CaptureIceMaterial.SetFloat("_Smoothness", .4f);
                }
                mr.sharedMaterial = GetComponent<WaterSystem>()?.GardenIceLook ?? m_CaptureIceMaterial;
                p.CaptureIce = go.transform;
            }
            if (p.CaptureIce == null) return;
            if (show)
            {
                float thickness = Mathf.Clamp(level, .02f, .12f);
                p.CaptureIce.localScale = new Vector3(p.Pane.localScale.x, thickness, p.Pane.localScale.z);
                p.CaptureIce.localPosition = Vector3.up * (level - thickness * .5f + .003f);
            }
            p.CaptureIce.gameObject.SetActive(show);
        }
#endif

        void OnDestroy()
        {
            Release(m_VapourMaterial);
            Release(m_VapourMesh);
            Release(m_VapourTexture);
#if UNITY_EDITOR
            Release(m_CaptureIceMaterial);
#endif
        }

        static void Release(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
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
