using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1.4 one ice block (<c>rooms[].ice[]</c>): a solid <see cref="BoxCollider"/> in the room's <c>Collision/</c>
    /// (<c>Collision/Ice_&lt;id&gt;</c>: blocks the player, boxes, light and the crosshair) and a renderer
    /// <c>Geometry/Ice_&lt;id&gt;</c>. This component sits on <c>InteractionPoints/IceBlock_&lt;id&gt;</c> and only does the
    /// presentation; <see cref="SteamSystem"/> decides when it melts.
    ///
    /// Greybox look (2026-11-30, after the P1 playtest: the link steam → ice must be visible):
    /// <list type="bullet">
    /// <item>while steamed the block goes from frosty white to wet, glossy, translucent blue, cracks spread over its faces,
    /// it shrinks from the edges (a box block sinks onto its base), water drips off its underside and a little vapour
    /// rises from it; drips, creaks and a final tremble speed up towards the end;</item>
    /// <item><see cref="Melt"/>: a puff of steam, ice shards and a crash, while the block slumps and fades over
    /// <see cref="MeltAnimationSeconds"/>, then the collider goes (reduced motion: no shards / tremble, short fade);</item>
    /// <item>interrupted steam: the look eases back to frost over ~0.8 s with a white frost flash and a crackle.</item>
    /// </list>
    /// <see cref="Refreeze"/> (Reset, Undo, checkpoints) puts it back at once, silently.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IceBlock : MonoBehaviour
    {
        public const string ObjectPrefix = "IceBlock_";
        /// <summary>Name of the renderer (in <c>Geometry/</c>) and of the collider (in <c>Collision/</c>).</summary>
        public const string PartPrefix = "Ice_";
        public const float MeltAnimationSeconds = 0.5f;
        const float ReducedMeltSeconds = 0.2f;
        const float RefreezeSeconds = 0.8f, FrostFlashSeconds = 0.7f;

        static readonly Color FrostColor = new Color(0.95f, 0.97f, 1f, 0.95f);
        static readonly Color WetColor = new Color(0.36f, 0.62f, 0.92f, 0.55f);
        static readonly Color CrackColor = new Color(0.93f, 0.97f, 1f, 0.95f);

        [SerializeField] string m_Id;
        [SerializeField] string m_RoomId;
        [SerializeField] string m_Seal;
        [SerializeField] BoxCollider m_Collider;
        [SerializeField] Renderer m_Renderer;

        public string Id => m_Id;
        public string RoomId => m_RoomId;
        /// <summary>Socket id the block fills (empty for a box block).</summary>
        public string Seal => m_Seal;
        public BoxCollider Collider => m_Collider;
        public Renderer Renderer => m_Renderer;

        /// <summary>Melted (the collider is off or will be when the fade ends).</summary>
        public bool IsMelted { get; private set; }
        /// <summary>The collider still blocks (false once melted and the fade has ended).</summary>
        public bool IsSolid => m_Collider != null && m_Collider.enabled;
        /// <summary>Steam progress last reported by the rules, 0..1.</summary>
        public float ShownProgress { get; private set; }
        /// <summary>What the block shows: follows the progress up, eases back down after an interruption.</summary>
        public float DisplayProgress { get; private set; }
        /// <summary>Times the look was interrupted and froze back (tests / logs).</summary>
        public int RefreezeFlashes { get; private set; }

        sealed class Crack
        {
            public LineRenderer Line;
            public Vector3[] Unit; // points in the renderer's unit-cube space
            public float Threshold;
        }

        float m_MeltLeft, m_MeltTotal, m_Frost;
        Material m_Material, m_ShardMaterial, m_LineMaterial, m_PuffMaterial;
        Material m_DeferredSteam;
        [SerializeField] Texture2D m_PuffAtlas;
        Vector3 m_BaseScale, m_BasePosition;
        int m_ThinAxis = -1;
        RoomShell m_Shell;
        readonly List<Crack> m_Cracks = new List<Crack>();
        readonly List<Vector3> m_Scratch = new List<Vector3>();
        ParticleSystem m_Drips, m_Vapour, m_Burst, m_Shards;
        AudioSource m_Sfx;
        float m_CreakTimer = 1f, m_DripTimer = 0.5f;
        System.Random m_Random;

        public void Configure(string id, string roomId, string seal, BoxCollider collider, Renderer renderer, Texture2D puffAtlas = null)
        {
            m_Id = id;
            m_RoomId = roomId;
            m_Seal = seal ?? "";
            m_Collider = collider;
            m_Renderer = renderer;
            m_PuffAtlas = puffAtlas;
        }

        static bool ReducedMotion => ComfortSettings.Rotation == RotationComfort.ReducedMotion;

        void Awake()
        {
            m_Random = new System.Random(StableHash(m_Id ?? name));
            m_Shell = GetComponentInParent<RoomShell>();
            if (m_Renderer == null) return;
            m_Material = m_Renderer.material; // per-block instance: colour follows its own progress
            m_BaseScale = m_Renderer.transform.localScale;
            m_BasePosition = m_Renderer.transform.localPosition;
            if (!string.IsNullOrEmpty(m_Seal))
                m_ThinAxis = m_BaseScale.x <= m_BaseScale.y && m_BaseScale.x <= m_BaseScale.z ? 0 : m_BaseScale.y <= m_BaseScale.z ? 1 : 2;
            m_ShardMaterial = new Material(m_Material) { name = "IceShards" };
            SetColor(m_ShardMaterial, new Color(0.7f, 0.86f, 1f, 0.8f));
            m_Sfx = SteamMeltAudio.Source3D(gameObject, 1f, 14f);
            AudioBus.Register(m_Sfx, AudioBusId.Sfx, 1f);
            ApplyLook(0f, 0f);
        }

        // A restored melt can reach this block before the entrance warm-up does.
        internal void DeferEffects(Material steam) => m_DeferredSteam = steam;

        /// <summary>Particle material for the drips, vapour, steam puff and crack lines (the level's steam material).</summary>
        public void SetEffectsMaterial(Material steam)
        {
            if (steam == null || m_PuffMaterial != null || m_Renderer == null) return;
            m_DeferredSteam = null;
            m_PuffMaterial = SteamLook.PuffMaterial(steam, m_PuffAtlas);
            m_LineMaterial = new Material(steam) { name = "IceCracks" };
            if (m_LineMaterial.HasProperty("_BaseMap")) m_LineMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
            SetColor(m_LineMaterial, Color.white);
            BuildCracks();
            m_Drips = MakeDrips();
            m_Vapour = MakeVapour();
            m_Burst = MakeBurst();
            m_Shards = MakeShards();
        }

        void OnDestroy()
        {
            if (m_Sfx != null) AudioBus.Unregister(m_Sfx);
            foreach (Material m in new[] { m_Material, m_ShardMaterial, m_LineMaterial, m_PuffMaterial })
                if (m != null) Destroy(m);
        }

        static string ColorProperty(Material material) =>
            material == null ? null : material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;

        static void SetColor(Material material, Color c)
        {
            string property = ColorProperty(material);
            if (property != null) material.SetColor(property, c);
        }

        /// <summary>How far the steam has got (0 = solid look, 1 = about to melt). Ignored once melted.</summary>
        public void SetProgress(float progress01)
        {
            if (IsMelted) return;
            float p = Mathf.Clamp01(progress01);
            if (p > 0f && m_DeferredSteam != null) SetEffectsMaterial(m_DeferredSteam);
            if (p <= 0f && ShownProgress > 0.08f) // steam cut off mid-melt: show the ice freezing back
            {
                m_Frost = 1f;
                RefreezeFlashes++;
                PlayOneShot(SteamMeltAudio.Crackle, 0.45f, 1f);
            }
            ShownProgress = p;
            if (p >= DisplayProgress) DisplayProgress = p;
        }

        /// <summary>Starts melting: steam puff + shards + crash and a slump-and-fade (short in reduced motion); then the
        /// collider goes. <paramref name="instant"/> (checkpoint / Undo restore) skips all of it silently.</summary>
        public void Melt(bool instant = false)
        {
            if (IsMelted) return;
            IsMelted = true;
            ShownProgress = DisplayProgress = 1f;
            if (instant) { Finish(); return; }
            if (m_DeferredSteam != null) SetEffectsMaterial(m_DeferredSteam);
            EmitMeltBurst();
            PlayOneShot(SteamMeltAudio.Crash, 0.9f, 0.95f + 0.1f * (float)m_Random.NextDouble());
            m_MeltTotal = m_MeltLeft = ReducedMotion ? ReducedMeltSeconds : MeltAnimationSeconds;
        }

        /// <summary>Back to solid at once (Reset, zone reset, Undo, checkpoint load); a running fade is dropped.</summary>
        public void Refreeze()
        {
            IsMelted = false;
            m_MeltLeft = 0f;
            ShownProgress = DisplayProgress = 0f;
            m_Frost = 0f;
            if (m_Collider != null) m_Collider.enabled = true;
            if (m_Renderer != null) m_Renderer.enabled = true;
            foreach (ParticleSystem p in new[] { m_Drips, m_Vapour, m_Burst, m_Shards })
                if (p != null) p.Clear(true);
            ApplyLook(0f, 0f);
        }

        void Update()
        {
            if (m_Renderer == null) return;
            float dt = Time.deltaTime;
            if (m_MeltLeft > 0f)
            {
                m_MeltLeft -= dt;
                if (m_MeltLeft <= 0f) { Finish(); return; }
                ApplyLook(1f, 1f - m_MeltLeft / m_MeltTotal);
                SetRates(0f);
                return;
            }
            if (IsMelted) return;

            if (ShownProgress < DisplayProgress)
                DisplayProgress = Mathf.MoveTowards(DisplayProgress, ShownProgress, dt / RefreezeSeconds);
            m_Frost = Mathf.MoveTowards(m_Frost, 0f, dt / FrostFlashSeconds);
            ApplyLook(DisplayProgress, 0f);
            bool steamed = ShownProgress > 0f;
            SetRates(steamed ? DisplayProgress : 0f);
            if (steamed) Sounds(DisplayProgress, dt);
        }

        void Finish()
        {
            m_MeltLeft = 0f;
            if (m_Collider != null) m_Collider.enabled = false;
            if (m_Renderer != null) m_Renderer.enabled = false;
            foreach (Crack c in m_Cracks) c.Line.enabled = false;
            SetRates(0f);
        }

        // ---------------------------------------------------------------- look

        /// <summary><paramref name="p"/> = melt progress look (0 frost .. 1 wet), <paramref name="slump"/> = melt animation 0..1.</summary>
        void ApplyLook(float p, float slump)
        {
            if (m_Material == null || m_Renderer == null) return;
            float e = Mathf.Pow(p, 1.1f);
            Color c = Color.Lerp(FrostColor, WetColor, e);
            c = Color.Lerp(c, new Color(1f, 1f, 1f, 0.95f), m_Frost * 0.8f);
            if (slump > 0f) c.a *= 1f - slump;
            SetColor(m_Material, c);
            if (m_Material.HasProperty("_Smoothness")) m_Material.SetFloat("_Smoothness", Mathf.Lerp(0.3f, 0.97f, e) * (1f - m_Frost * 0.7f));

            Transform t = m_Renderer.transform;
            Vector3 scale = m_BaseScale;
            Vector3 position = m_BasePosition;
            if (m_ThinAxis >= 0)
            {
                // seal: shrink inside the opening (the faces stay flush with the wall / slab)
                float k = (1f - 0.08f * e) * (1f - 0.45f * slump);
                for (int i = 0; i < 3; i++) if (i != m_ThinAxis) scale[i] *= k;
            }
            else
            {
                // block: melts from the edges and sinks onto its base, then slumps flat
                float kx = (1f - 0.14f * e) * (1f + 0.06f * slump);
                float ky = (1f - 0.18f * e) * (1f - 0.85f * slump * slump);
                scale = new Vector3(m_BaseScale.x * kx, m_BaseScale.y * ky, m_BaseScale.z * kx);
                position.y -= (m_BaseScale.y - scale.y) * 0.5f;
            }
            if (p > 0.8f && slump <= 0f && !ReducedMotion)
            {
                // about to give: a fine tremble that grows over the last fifth
                float a = 0.012f * (p - 0.8f) / 0.2f;
                position += new Vector3(Mathf.PerlinNoise(Time.time * 37f, 1.3f) - 0.5f, Mathf.PerlinNoise(2.1f, Time.time * 41f) - 0.5f,
                    Mathf.PerlinNoise(Time.time * 29f, 7.7f) - 0.5f) * (2f * a);
            }
            t.localScale = scale;
            t.localPosition = position;
            UpdateCracks(slump > 0f ? 1f : p, slump);
        }

        // ---------------------------------------------------------------- cracks

        void BuildCracks()
        {
            if (m_LineMaterial == null) return;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    float du = m_BaseScale[u], dv = m_BaseScale[v];
                    if (Mathf.Min(du, dv) < 0.35f) continue; // thin edge faces: no room for a crack
                    int count = Mathf.Clamp(Mathf.RoundToInt(du * dv * 2.5f), 2, 8);
                    for (int k = 0; k < count; k++) AddCrack(axis, sign, u, v, du, dv);
                }
        }

        void AddCrack(int axis, int sign, int u, int v, float du, float dv)
        {
            float R() => (float)m_Random.NextDouble();
            float pu = (R() - 0.5f) * du * 0.7f, pv = (R() - 0.5f) * dv * 0.7f;
            float heading = R() * Mathf.PI * 2f;
            int segments = 5 + m_Random.Next(5);
            var points = new Vector3[segments + 1];
            float lift = 0.5f + 0.004f / Mathf.Max(0.01f, m_BaseScale[axis]);
            for (int i = 0; i <= segments; i++)
            {
                var unit = Vector3.zero;
                unit[axis] = sign * lift;
                unit[u] = pu / du;
                unit[v] = pv / dv;
                points[i] = unit;
                heading += (R() - 0.5f) * 1.3f;
                float step = 0.08f + 0.14f * R();
                pu = Mathf.Clamp(pu + Mathf.Cos(heading) * step, -du * 0.48f, du * 0.48f);
                pv = Mathf.Clamp(pv + Mathf.Sin(heading) * step, -dv * 0.48f, dv * 0.48f);
            }
            var go = new GameObject("Crack");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = m_LineMaterial;
            line.widthMultiplier = 0.018f + 0.016f * R();
            line.startColor = line.endColor = CrackColor;
            line.numCapVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 0;
            line.alignment = LineAlignment.TransformZ;
            line.enabled = false;
            m_Cracks.Add(new Crack { Line = line, Unit = points, Threshold = 0.06f + 0.64f * R() });
            // a line on a face must lie flat on it: point the line's Z along the face normal
            var normal = Vector3.zero;
            normal[axis] = sign;
            Vector3 into = -(m_Renderer.transform.localRotation * normal);
            go.transform.localRotation = Quaternion.LookRotation(into, Mathf.Abs(into.y) > 0.9f ? Vector3.forward : Vector3.up);
        }

        void UpdateCracks(float p, float slump)
        {
            if (m_Cracks.Count == 0) return;
            Transform r = m_Renderer.transform;
            foreach (Crack crack in m_Cracks)
            {
                float grow = Mathf.Clamp01((p - crack.Threshold) / 0.2f);
                int n = grow <= 0f ? 0 : Mathf.Max(2, Mathf.CeilToInt(grow * crack.Unit.Length));
                crack.Line.enabled = n >= 2;
                if (n < 2) { crack.Line.positionCount = 0; continue; }
                m_Scratch.Clear();
                Transform lineT = crack.Line.transform;
                for (int i = 0; i < n; i++)
                    m_Scratch.Add(lineT.InverseTransformPoint(r.parent.TransformPoint(r.localPosition + r.localRotation * Vector3.Scale(crack.Unit[i], r.localScale))));
                crack.Line.positionCount = n;
                crack.Line.SetPositions(m_Scratch.ToArray());
                Color c = CrackColor;
                c.a *= Mathf.Clamp01(grow * 2f) * (1f - slump);
                crack.Line.startColor = crack.Line.endColor = c;
            }
        }

        // ---------------------------------------------------------------- particles

        Vector3 Down => m_Shell != null && m_Shell.CellGravity.sqrMagnitude > 1e-6f ? m_Shell.CellGravity.normalized : Vector3.down;

        /// <summary>World centre and extents of the block, and its face centre along <paramref name="dir"/>.</summary>
        Bounds Box => m_Renderer.bounds;

        static float ExtentAlong(Bounds b, Vector3 dir) =>
            Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.y) * b.extents.y + Mathf.Abs(dir.z) * b.extents.z;

        /// <summary>Places an emitter on the block's face along <paramref name="dir"/>, emitting along it, covering the face.</summary>
        void PlaceOnFace(ParticleSystem system, Vector3 dir, float offset)
        {
            Bounds b = Box;
            Vector3 side = Mathf.Abs(Vector3.Dot(dir, Vector3.forward)) > 0.9f ? Vector3.up : Vector3.forward;
            var rotation = Quaternion.LookRotation(dir, side);
            system.transform.SetPositionAndRotation(b.center + dir * (ExtentAlong(b, dir) + offset), rotation);
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up;
            var shape = system.shape;
            shape.scale = new Vector3(Mathf.Max(0.05f, 2f * ExtentAlong(b, right) * 0.85f), Mathf.Max(0.05f, 2f * ExtentAlong(b, up) * 0.85f), 0.02f);
        }

        void SetRates(float p)
        {
            if (m_Drips != null)
            {
                var emission = m_Drips.emission;
                emission.rateOverTime = p > 0.1f ? 26f * p * p : 0f; // accelerating
                if (p > 0.1f) PlaceOnFace(m_Drips, Down, 0.03f);
            }
            if (m_Vapour != null)
            {
                var emission = m_Vapour.emission;
                emission.rateOverTime = p > 0.15f ? 10f * p : 0f;
                if (p > 0.15f) PlaceOnFace(m_Vapour, -Down, 0.02f);
                var force = m_Vapour.forceOverLifetime;
                Vector3 up = -Down * 0.9f;
                force.x = up.x; force.y = up.y; force.z = up.z;
            }
        }

        void Sounds(float p, float dt)
        {
            if (p > 0.08f)
            {
                m_CreakTimer -= dt;
                if (m_CreakTimer <= 0f)
                {
                    PlayOneShot(SteamMeltAudio.Creak, 0.3f + 0.4f * p, 0.85f + 0.3f * (float)m_Random.NextDouble());
                    m_CreakTimer = Mathf.Lerp(1.6f, 0.45f, p) * (0.7f + 0.6f * (float)m_Random.NextDouble());
                }
            }
            if (p > 0.15f)
            {
                m_DripTimer -= dt;
                if (m_DripTimer <= 0f)
                {
                    PlayOneShot(SteamMeltAudio.Drip, 0.25f, 0.85f + 0.4f * (float)m_Random.NextDouble());
                    m_DripTimer = 1f / (0.6f + 6f * p * p) * (0.6f + 0.8f * (float)m_Random.NextDouble());
                }
            }
        }

        void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (m_Sfx == null || clip == null || !isActiveAndEnabled) return;
            m_Sfx.pitch = pitch;
            m_Sfx.PlayOneShot(clip, volume);
        }

        void EmitMeltBurst()
        {
            if (m_Renderer == null) return;
            Bounds b = Box;
            if (m_Burst != null)
            {
                m_Burst.transform.SetPositionAndRotation(b.center, Quaternion.identity);
                var shape = m_Burst.shape;
                shape.scale = b.size;
                var force = m_Burst.forceOverLifetime;
                Vector3 up = -Down * 1.2f;
                force.x = up.x; force.y = up.y; force.z = up.z;
                m_Burst.Emit(ReducedMotion ? 6 : 22);
            }
            if (m_Shards != null && !ReducedMotion)
            {
                m_Shards.transform.SetPositionAndRotation(b.center, Quaternion.identity);
                var shape = m_Shards.shape;
                shape.scale = b.size * 0.9f;
                var force = m_Shards.forceOverLifetime;
                Vector3 g = Down * 9.81f;
                force.x = g.x; force.y = g.y; force.z = g.z;
                m_Shards.Emit(Mathf.Clamp(Mathf.RoundToInt(b.size.x * b.size.y * b.size.z * 30f) + 10, 10, 26));
            }
        }

        ParticleSystem NewSystem(string childName, Material material, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.playOnAwake = false;
            var emission = system.emission;
            emission.rateOverTime = 0f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            renderer.maxParticleSize = 4f;
            return system;
        }

        static void WorldCollision(ParticleSystem system, float bounce, float lifetimeLoss)
        {
            var collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.bounce = bounce;
            collision.dampen = 0.6f;
            collision.lifetimeLoss = lifetimeLoss;
            collision.radiusScale = 0.5f;
        }

        ParticleSystem MakeDrips()
        {
            ParticleSystem system = NewSystem("Drips", m_LineMaterial, ParticleSystemRenderMode.Stretch);
            var main = system.main;
            main.startLifetime = 1.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.08f);
            main.startColor = new Color(0.55f, 0.78f, 1f, 0.95f);
            main.maxParticles = 80;
            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            Vector3 g = Down * 9.81f;
            force.x = g.x; force.y = g.y; force.z = g.z;
            WorldCollision(system, 0f, 1f);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1.5f;
            system.Play();
            return system;
        }

        ParticleSystem MakeVapour()
        {
            ParticleSystem system = NewSystem("Vapour", m_PuffMaterial, ParticleSystemRenderMode.Billboard);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.95f, 0.96f, 0.98f, 1f);
            main.maxParticles = 40;
            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.7f;
            noise.scrollSpeed = 0.4f;
            noise.damping = true;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            FadeInOut(system, 0.4f);
            SteamLook.RandomTile(system);
            system.Play();
            return system;
        }

        ParticleSystem MakeBurst()
        {
            ParticleSystem system = NewSystem("MeltPuff", m_PuffMaterial, ParticleSystemRenderMode.Billboard);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.9f, 0.91f, 0.92f, 1f), Color.white);
            main.maxParticles = 40;
            var shape = system.shape;
            shape.randomDirectionAmount = 1f;
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 20f;
            limit.drag = 2f;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.4f;
            noise.frequency = 0.5f;
            noise.damping = true;
            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 1f, 2.6f));
            FadeInOut(system, 0.6f);
            SteamLook.RandomTile(system);
            system.Play(); // kept running with no emission: EmitMeltBurst adds the particles
            return system;
        }

        ParticleSystem MakeShards()
        {
            ParticleSystem system = NewSystem("Shards", m_ShardMaterial, ParticleSystemRenderMode.Mesh);
            var main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 40;
            var shape = system.shape;
            shape.randomDirectionAmount = 1f;
            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-4f, 4f);
            rotation.y = new ParticleSystem.MinMaxCurve(-4f, 4f);
            rotation.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f)); // they melt as they fall
            WorldCollision(system, 0.25f, 0f);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            renderer.alignment = ParticleSystemRenderSpace.World;
            system.Play(); // kept running with no emission: EmitMeltBurst adds the particles
            return system;
        }

        static void FadeInOut(ParticleSystem system, float peak)
        {
            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.12f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }
    }
}
