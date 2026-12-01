using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 P2 §8.5 greybox snow, runtime only (the art line replaces it through <see cref="SnowSystem.Presenter"/>):
    /// <list type="bullet">
    /// <item><c>SnowSource_&lt;socket&gt;</c>: a light flurry always drifting onto each eave collector (the source door), so
    /// the player sees where snow gathers;</item>
    /// <item><c>SnowFall_&lt;socket&gt;</c>: white flakes and clumps pouring down out of an exit door while snow falls through it
    /// (a ceiling hatch: the whole opening; a wall door: off the lintel, inward and down);</item>
    /// <item>the bucket rig the generator built (<c>InteractionPoints/SnowBucket_&lt;id&gt;</c>): the bucket body hangs lower as its
    /// platform rises, the snow inside rises to the red mark, the mark lights when full, and the two rope runs (pulley → bucket,
    /// pulley → platform hook) follow every frame; a dump throws a burst of snow out of the bucket with a whoosh.</item>
    /// </list>
    /// </summary>
    public sealed class GreyboxSnowPresenter : MonoBehaviour, ISnowPresenter
    {
        public const string FallPrefix = "SnowFall_", SourcePrefix = "SnowSource_";
        const int SampleRate = 22050;
        static AudioClip s_Thunk, s_Whoosh;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        sealed class Rig
        {
            public Transform Body, Snow, Mark, RopeA, RopeC, PulleyA, PulleyB, Hook;
            public Renderer[] MarkRenderers;
            public Color MarkColor;
            public float InnerHeight;
            public bool Full;
            public AudioSource Audio;
            public ParticleSystem Burst;
        }

        SnowSystem m_System;
        RoomGraphManager m_Graph;
        Material m_Material;
        readonly Dictionary<string, ParticleSystem> m_Falls = new Dictionary<string, ParticleSystem>();
        readonly Dictionary<string, Rig> m_Rigs = new Dictionary<string, Rig>();
        MaterialPropertyBlock m_Block;

        /// <summary>Tests: the flake emitter of an exit door (null if snow never fell out of it).</summary>
        public ParticleSystem FallEmitter(string exitSocketId) => m_Falls.TryGetValue(exitSocketId, out ParticleSystem p) ? p : null;
        public int DumpCount { get; private set; }
        /// <summary>Tests: local y of the bucket body below its hang point (0 = empty and up).</summary>
        public float BodyDrop(string bucketId) => m_Rigs.TryGetValue(bucketId, out Rig r) && r.Body != null ? -r.Body.localPosition.y : 0f;
        /// <summary>Tests: height of the snow inside the bucket (m).</summary>
        public float SnowHeight(string bucketId) => m_Rigs.TryGetValue(bucketId, out Rig r) && r.Snow != null && r.Snow.gameObject.activeSelf ? r.Snow.localScale.y : 0f;

        public void Init(SnowSystem system, RoomGraphManager graph, Material material, IEnumerable<string> sources)
        {
            m_System = system;
            m_Graph = graph;
            m_Material = material;
            foreach (string socket in sources) CreateSourceFlurry(socket);
            foreach (string id in system.BucketIds) BindRig(id);
        }

        // ---------------------------------------------------------------- falling snow

        public void SetFalling(string exitSocketId, bool on)
        {
            if (!m_Falls.TryGetValue(exitSocketId, out ParticleSystem fall))
            {
                if (!on) return;
                fall = CreateEmitter(FallPrefix + exitSocketId, 60f, new Vector2(1.2f, 2.0f), 0.35f);
                if (fall == null) return;
                m_Falls[exitSocketId] = fall;
            }
            PlaceAtExit(exitSocketId, fall);
            CatchInBucket(exitSocketId, fall);
            if (on) fall.Play(true);
            else fall.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>
        /// A bucket hangs under this exit (its <c>from</c> lists it): the flakes pour only over the bucket's width and die on
        /// a plane at the bucket's bottom (it moves with the bucket), so the snow visibly lands in it instead of falling
        /// through (the bucket has no collider).
        /// </summary>
        void CatchInBucket(string exitSocketId, ParticleSystem fall)
        {
            foreach (KeyValuePair<string, Rig> pair in m_Rigs)
            {
                SnowBucketLayout layout = m_System.LayoutOf(pair.Key);
                if (layout?.from == null || !layout.from.Contains(exitSocketId) || pair.Value.Body == null) continue;
                var shape = fall.shape;
                Vector3 scale = shape.scale;
                shape.scale = new Vector3(Mathf.Min(scale.x, LevelLayout.BucketSide * 0.7f), Mathf.Min(scale.y, LevelLayout.BucketSide * 0.7f), scale.z);
                var collision = fall.collision;
                collision.type = ParticleSystemCollisionType.Planes;
                collision.SetPlane(0, pair.Value.Body);
                collision.lifetimeLoss = 1f;
                collision.bounce = 0f;
                return;
            }
        }

        void CreateSourceFlurry(string socketId)
        {
            if (m_Graph == null || m_Graph.RoomOf(socketId) == null) return;
            ParticleSystem flurry = CreateEmitter(SourcePrefix + socketId, 14f, new Vector2(2.0f, 3.0f), 0.15f);
            DoorFrame frame = m_Graph.FrameOf(socketId);
            Vector3 down = frame.Gravity.sqrMagnitude > 1e-6f ? frame.Gravity.normalized : Vector3.down;
            // From high above the collector, drifting down onto it (a floor hatch: onto the opening; a wall door: onto its sill).
            Vector3 target = frame.Category == DoorCategory.Wall ? frame.LowestPoint - frame.Normal * 0.6f : frame.Center;
            flurry.transform.SetPositionAndRotation(target - down * 2.6f, Quaternion.LookRotation(down, frame.Right));
            var shape = flurry.shape;
            shape.scale = new Vector3(frame.Width * 0.9f, frame.Width * 0.9f, 0.05f);
            flurry.Play(true);
        }

        /// <summary>
        /// Flakes out of an exit: a ceiling hatch rains over its whole opening; a wall door spills off its lintel into the
        /// room. Emits along local +Z.
        /// </summary>
        void PlaceAtExit(string socketId, ParticleSystem fall)
        {
            if (m_Graph == null || m_Graph.RoomOf(socketId) == null) return;
            DoorFrame frame = m_Graph.FrameOf(socketId);
            Vector3 into = -frame.Normal;
            Vector3 down = frame.Gravity.sqrMagnitude > 1e-6f ? frame.Gravity.normalized : Vector3.down;
            var shape = fall.shape;
            if (frame.Category == DoorCategory.Wall)
            {
                Vector3 top = frame.LowestPoint - down * (frame.VerticalHalfExtent * 2f - 0.15f) + into * (frame.Thickness * 0.5f + 0.1f);
                fall.transform.SetPositionAndRotation(top, Quaternion.LookRotation((into * 0.6f + down).normalized, -down));
                shape.scale = new Vector3(frame.Width * 0.8f, 0.1f, 0.05f);
            }
            else
            {
                fall.transform.SetPositionAndRotation(frame.Center + into * (frame.Thickness * 0.5f + 0.05f),
                    Quaternion.LookRotation(into, frame.Up));
                shape.scale = new Vector3(frame.Width * 0.8f, frame.Height * 0.8f, 0.05f);
            }
        }

        ParticleSystem CreateEmitter(string name, float rate, Vector2 life, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.94f, 0.96f, 1f, 1f), Color.white);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.randomDirectionAmount = 0.1f;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.6f;
            noise.damping = true;
            var collision = ps.collision; // flakes settle on floors (and in the bucket? no: it has no collider — they pass through)
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.bounce = 0f;
            collision.dampen = 1f;
            collision.lifetimeLoss = 0.6f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (m_Material != null) renderer.sharedMaterial = m_Material;
            return ps;
        }

        // ---------------------------------------------------------------- bucket rig

        void BindRig(string bucketId)
        {
            Transform root = FindDeep(m_Graph != null ? m_Graph.transform.root : null, "SnowBucket_" + bucketId);
            if (root == null)
                foreach (GameObject go in FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                    if (go.name == "SnowBucket_" + bucketId) { root = go.transform; break; }
            if (root == null) { Debug.LogWarning($"[Snow] bucket '{bucketId}' has no rig in the scene."); return; }
            string p = "SnowBucket_" + bucketId;
            var rig = new Rig
            {
                Body = root.Find(p + "_Body"),
                PulleyA = root.Find(p + "_PulleyA"),
                PulleyB = root.Find(p + "_PulleyB"),
                RopeA = root.Find(p + "_RopeA"),
                RopeC = root.Find(p + "_RopeC"),
            };
            if (rig.Body != null)
            {
                rig.Snow = rig.Body.Find(p + "_Snow");
                rig.Mark = rig.Body.Find(p + "_Mark");
                if (rig.Mark != null)
                {
                    rig.MarkRenderers = rig.Mark.GetComponentsInChildren<Renderer>();
                    Renderer first = rig.MarkRenderers.Length > 0 ? rig.MarkRenderers[0] : null;
                    rig.MarkColor = first != null && first.sharedMaterial != null ? first.sharedMaterial.GetColor(BaseColor) : Color.red;
                }
                rig.InnerHeight = LevelLayout.BucketHeight - 0.12f;
            }
            MovingPlatform platform = m_System.PlatformOf(bucketId);
            if (platform != null) rig.Hook = platform.transform.Find($"Platform_{platform.Id}_Hook");
            rig.Audio = root.gameObject.AddComponent<AudioSource>();
            rig.Audio.spatialBlend = 1f;
            rig.Audio.minDistance = 2f;
            rig.Audio.maxDistance = 20f;
            rig.Audio.playOnAwake = false;
            rig.Burst = CreateEmitter(p + "_Dump", 0f, new Vector2(1.0f, 1.6f), 1.0f);
            rig.Burst.transform.SetParent(rig.Body != null ? rig.Body : root, false);
            var burstEmission = rig.Burst.emission;
            burstEmission.rateOverTime = 0f;
            m_Rigs[bucketId] = rig;
        }

        public void SetBucket(string bucketId, float fill, bool full, float sink)
        {
            if (!m_Rigs.TryGetValue(bucketId, out Rig rig)) return;
            if (rig.Body != null) rig.Body.localPosition = Vector3.down * (sink * LevelLayout.BucketDrop);
            if (rig.Snow != null)
            {
                float h = Mathf.Clamp01(fill) * rig.InnerHeight;
                rig.Snow.gameObject.SetActive(h > 0.005f);
                rig.Snow.localPosition = new Vector3(0f, 0.06f + h * 0.5f, 0f); // above the bottom board
                Vector3 s = rig.Snow.localScale;
                rig.Snow.localScale = new Vector3(s.x, Mathf.Max(0.001f, h), s.z);
            }
            if (full != rig.Full)
            {
                rig.Full = full;
                if (rig.MarkRenderers != null)
                    foreach (Renderer r in rig.MarkRenderers)
                    {
                        m_Block ??= new MaterialPropertyBlock();
                        r.GetPropertyBlock(m_Block);
                        m_Block.SetColor(BaseColor, full ? new Color(1f, 0.76f, 0.48f) : rig.MarkColor);
                        r.SetPropertyBlock(m_Block);
                    }
                if (full && rig.Audio != null) rig.Audio.PlayOneShot(Thunk(), 0.6f * AudioBus.Effective(AudioBusId.Sfx));
            }
            if (rig.PulleyA != null && rig.RopeA != null && rig.Body != null)
                Stretch(rig.RopeA, rig.PulleyA.position, rig.Body.position + rig.Body.up * LevelLayout.BucketHeight);
            if (rig.PulleyB != null && rig.RopeC != null && rig.Hook != null)
                Stretch(rig.RopeC, rig.PulleyB.position, rig.Hook.position);
        }

        public void Dumped(string bucketId)
        {
            DumpCount++;
            if (!m_Rigs.TryGetValue(bucketId, out Rig rig)) return;
            if (rig.Burst != null) rig.Burst.Emit(60);
            if (rig.Audio != null) rig.Audio.PlayOneShot(Whoosh(), 0.7f * AudioBus.Effective(AudioBusId.Sfx));
        }

        /// <summary>A thin rope box from <paramref name="a"/> to <paramref name="b"/> (world; the rope's parent is unscaled).</summary>
        static void Stretch(Transform rope, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f) { rope.gameObject.SetActive(false); return; }
            rope.gameObject.SetActive(true);
            rope.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(d / length, Mathf.Abs(d.y) > 0.9f * length ? Vector3.forward : Vector3.up));
            Vector3 s = rope.localScale;
            rope.localScale = new Vector3(s.x, s.y, length);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        static AudioClip Thunk()
        {
            if (s_Thunk != null) return s_Thunk;
            int n = SampleRate / 3;
            var data = new float[n];
            var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 14f);
                data[i] = env * (0.7f * Mathf.Sin(2f * Mathf.PI * 90f * t) + 0.3f * (float)(rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 40f));
            }
            s_Thunk = AudioClip.Create("SnowBucketThunk", n, 1, SampleRate, false);
            s_Thunk.SetData(data, 0);
            return s_Thunk;
        }

        static AudioClip Whoosh()
        {
            if (s_Whoosh != null) return s_Whoosh;
            int n = (int)(SampleRate * 0.7f);
            var data = new float[n];
            var rng = new System.Random(5);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                lp += 0.15f * ((float)(rng.NextDouble() * 2 - 1) - lp);
                data[i] = lp * Mathf.Sin(Mathf.PI * t) * 1.6f;
            }
            s_Whoosh = AudioClip.Create("SnowDumpWhoosh", n, 1, SampleRate, false);
            s_Whoosh.SetData(data, 0);
            return s_Whoosh;
        }
    }
}
