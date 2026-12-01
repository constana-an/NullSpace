using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1.4 greybox steam (2026-11-30 rework after the P1 playtest, where a straight white column read as a sunbeam).
    /// Per exit door, <c>Steam_&lt;socketId&gt;</c> under the <c>Steam</c> object:
    /// <list type="bullet">
    /// <item>billowing grey-white cloud puffs pushed out of the <b>lower half / threshold</b> of the opening, braked by drag
    /// so they run a metre or so into the room, then rise against the room's cell gravity while they swell, turn, drift
    /// sideways (turbulence) and thin out — never a straight column, never glowing;</item>
    /// <item><c>Wisps</c>: a little vapour curling off the door frame;</item>
    /// <item><c>Hiss</c>: a 3D looping hiss at the door (fades in / out with the flow).</item>
    /// </list>
    /// The emitters follow the socket every frame, so they stay right in a turning room. Runtime only; the art line can
    /// replace the whole thing through <see cref="SteamSystem.Presenter"/>.
    /// </summary>
    public sealed class GreyboxSteamPresenter : MonoBehaviour, ISteamPresenter
    {
        public const string EmitterPrefix = "Steam_";
        public const string WispsName = "Wisps";
        const float HissVolume = 0.55f, HissFadeSeconds = 0.6f;

        sealed class Exit
        {
            public ParticleSystem Clouds;
            public ParticleSystem Wisps;
            public AudioSource Hiss;
            public bool On;
            public float Level;
            public Vector2 Drift;
        }

        RoomGraphManager m_Graph;
        Material m_Template;
        Material m_Puffs;
        readonly Dictionary<string, Exit> m_Exits = new Dictionary<string, Exit>();

        public void Init(RoomGraphManager graph, Material material)
        {
            m_Graph = graph;
            m_Template = material;
        }

        /// <summary>The cloud emitter of an exit socket (null if it never flowed).</summary>
        public ParticleSystem Emitter(string exitSocketId) => m_Exits.TryGetValue(exitSocketId, out Exit e) ? e.Clouds : null;

        /// <summary>The hiss loop of an exit socket (null if it never flowed).</summary>
        public AudioSource HissSource(string exitSocketId) => m_Exits.TryGetValue(exitSocketId, out Exit e) ? e.Hiss : null;

        public void SetFlowing(string exitSocketId, bool on)
        {
            if (!m_Exits.TryGetValue(exitSocketId, out Exit exit))
            {
                if (!on) return;
                exit = Create(exitSocketId);
                if (exit == null) return;
            }
            exit.On = on;
            Place(exitSocketId, exit);
            if (on)
            {
                exit.Clouds.Play(true);
                if (exit.Hiss != null && !exit.Hiss.isPlaying) exit.Hiss.Play();
            }
            else exit.Clouds.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            foreach (KeyValuePair<string, Exit> pair in m_Exits)
            {
                Exit exit = pair.Value;
                if (exit.Clouds == null) continue;
                if (exit.On || exit.Clouds.IsAlive(true)) Place(pair.Key, exit);
                if (exit.Hiss == null) continue;
                exit.Level = Mathf.MoveTowards(exit.Level, exit.On ? 1f : 0f, dt / HissFadeSeconds);
                exit.Hiss.volume = HissVolume * exit.Level * AudioBus.Effective(AudioBusId.Sfx);
                if (exit.Level <= 0f && exit.Hiss.isPlaying) exit.Hiss.Stop();
            }
        }

        /// <summary>
        /// Emitter pose: on the room side of the opening, its forward = into the room, its up = the in-plane direction
        /// most against gravity; the box shape covers the lower ~45 % of a wall door (the threshold side) or the whole of a
        /// hatch. Buoyancy and drift are world-space forces from the room's cell gravity.
        /// </summary>
        void Place(string socketId, Exit exit)
        {
            if (m_Graph == null || m_Graph.RoomOf(socketId) == null) return;
            DoorFrame frame = m_Graph.FrameOf(socketId);
            Vector3 into = -frame.Normal; // the socket's forward points out of its room
            Vector3 down = frame.Gravity.sqrMagnitude > 1e-6f ? frame.Gravity.normalized : Vector3.down;
            Vector3 planeUp = Vector3.ProjectOnPlane(-down, into);
            bool wall = planeUp.sqrMagnitude > 0.25f;
            planeUp = wall ? planeUp.normalized : frame.Up;
            Vector3 planeRight = Vector3.Cross(planeUp, into);
            float across = Mathf.Abs(Vector3.Dot(planeRight, frame.Right)) > 0.5f ? frame.Width : frame.Height;
            float tall = Mathf.Abs(Vector3.Dot(planeUp, frame.Up)) > 0.5f ? frame.Height : frame.Width;
            float band = wall ? tall * 0.45f : tall;
            Vector3 origin = frame.Center + into * (frame.Thickness * 0.5f + 0.05f);
            if (wall) origin += planeUp * (band * 0.5f - tall * 0.5f);

            exit.Clouds.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(into, planeUp));
            var shape = exit.Clouds.shape;
            shape.scale = new Vector3(across * 0.8f, band * 0.9f, 0.05f);

            Vector3 up = -down;
            Vector3 force3 = up * 1.3f + exit.Drift.x * planeRight + exit.Drift.y * into;
            var force = exit.Clouds.forceOverLifetime;
            force.x = new ParticleSystem.MinMaxCurve(force3.x);
            force.y = new ParticleSystem.MinMaxCurve(force3.y);
            force.z = new ParticleSystem.MinMaxCurve(force3.z);

            if (exit.Wisps != null)
            {
                exit.Wisps.transform.SetPositionAndRotation(frame.Center + into * (frame.Thickness * 0.5f + 0.02f),
                    Quaternion.LookRotation(into, planeUp));
                var wshape = exit.Wisps.shape;
                wshape.scale = new Vector3(across, tall, 0.02f);
                var wforce = exit.Wisps.forceOverLifetime;
                wforce.x = new ParticleSystem.MinMaxCurve(up.x * 0.5f);
                wforce.y = new ParticleSystem.MinMaxCurve(up.y * 0.5f);
                wforce.z = new ParticleSystem.MinMaxCurve(up.z * 0.5f);
            }
        }

        Exit Create(string socketId)
        {
            if (m_Graph == null || m_Graph.RoomOf(socketId) == null) return null;
            if (m_Puffs == null) m_Puffs = SteamLook.PuffMaterial(m_Template);
            var go = new GameObject(EmitterPrefix + socketId);
            go.transform.SetParent(transform, false);
            var exit = new Exit
            {
                Clouds = go.AddComponent<ParticleSystem>(),
                // a steady, door-specific sideways lean (deterministic per id, so screenshots and runs repeat)
                Drift = new Vector2((StableHash(socketId) % 256 / 255f - 0.5f) * 0.5f, 0.1f)
            };
            exit.Clouds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ConfigureClouds(exit.Clouds);
            SetupRenderer(go, m_Puffs, 0f);

            var wispsGo = new GameObject(WispsName);
            wispsGo.transform.SetParent(go.transform, false);
            exit.Wisps = wispsGo.AddComponent<ParticleSystem>();
            exit.Wisps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ConfigureWisps(exit.Wisps);
            SetupRenderer(wispsGo, m_Puffs, -1f);

            exit.Hiss = SteamMeltAudio.Source3D(go, 1.5f, 16f);
            exit.Hiss.loop = true;
            exit.Hiss.clip = SteamMeltAudio.Hiss;
            exit.Hiss.volume = 0f;

            m_Exits[socketId] = exit;
            return exit;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        static void ConfigureClouds(ParticleSystem system)
        {
            var main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.9f, 0.91f, 0.92f, 1f), new Color(1f, 1f, 1f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = system.emission;
            emission.rateOverTime = 30f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box; // emits along local +Z = into the room
            shape.randomDirectionAmount = 0.15f;

            // Drag brakes the outward push (≈1.2 m run), buoyancy then lifts the puffs: a plume that bends upward.
            var limit = system.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 20f;
            limit.dampen = 0f;
            limit.drag = 1.6f;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;

            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.35f;
            noise.octaveCount = 2;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var rotation = system.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            var size = system.sizeOverLifetime;
            size.enabled = true;
            var swell = new AnimationCurve(new Keyframe(0f, 0.7f, 0f, 3f), new Keyframe(0.35f, 1.8f), new Keyframe(1f, 3f, 1.2f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, swell);

            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.93f, 0.95f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.45f, 0.08f), new GradientAlphaKey(0.3f, 0.45f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            // Steam stays in the room: it pools under the ceiling and slides along walls instead of leaking through them.
            var collision = system.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.bounce = 0f;
            collision.dampen = 0.5f;
            collision.lifetimeLoss = 0.12f;
            collision.radiusScale = 0.35f;

            SteamLook.RandomTile(system);
        }

        static void ConfigureWisps(ParticleSystem system)
        {
            var main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.95f, 0.96f, 0.98f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var emission = system.emission;
            emission.rateOverTime = 9f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.BoxEdge; // the outline of the opening = the door frame

            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;

            var noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 0.8f;
            noise.scrollSpeed = 0.5f;
            noise.damping = true;

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2.2f));

            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.3f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            SteamLook.RandomTile(system);
        }

        static void SetupRenderer(GameObject go, Material material, float sortingFudge)
        {
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.sortingFudge = sortingFudge;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 4f;
            if (material != null) renderer.sharedMaterial = material;
        }

        void OnDestroy()
        {
            if (m_Puffs != null) Destroy(m_Puffs);
        }
    }
}
