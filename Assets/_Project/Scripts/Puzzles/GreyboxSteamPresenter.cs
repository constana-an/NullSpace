using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch6 §1.4 greybox steam: a white particle column out of each exit door (<c>Steam_&lt;socketId&gt;</c>, created on
    /// first use under the <c>Steam</c> object), drifting into the room and up (against the room's cell gravity). The
    /// emitter follows the socket every frame, so it stays right in a turning room. Runtime only; the art line can
    /// replace it through <see cref="SteamSystem.Presenter"/>.
    /// </summary>
    public sealed class GreyboxSteamPresenter : MonoBehaviour, ISteamPresenter
    {
        public const string EmitterPrefix = "Steam_";

        RoomGraphManager m_Graph;
        Material m_Material;
        Texture2D m_Puff;
        readonly Dictionary<string, ParticleSystem> m_Emitters = new Dictionary<string, ParticleSystem>();

        public void Init(RoomGraphManager graph, Material material)
        {
            m_Graph = graph;
            m_Material = material;
        }

        /// <summary>The emitter of an exit socket (null if it never flowed).</summary>
        public ParticleSystem Emitter(string exitSocketId) => m_Emitters.TryGetValue(exitSocketId, out ParticleSystem p) ? p : null;

        public void SetFlowing(string exitSocketId, bool on)
        {
            ParticleSystem system = Emitter(exitSocketId);
            if (system == null)
            {
                if (!on) return;
                system = Create(exitSocketId);
                if (system == null) return;
            }
            Place(exitSocketId, system);
            if (on) system.Play();
            else system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void LateUpdate()
        {
            foreach (KeyValuePair<string, ParticleSystem> pair in m_Emitters)
                if (pair.Value != null && pair.Value.isEmitting) Place(pair.Key, pair.Value);
        }

        void Place(string socketId, ParticleSystem system)
        {
            if (m_Graph == null || m_Graph.RoomOf(socketId) == null) return;
            DoorFrame frame = m_Graph.FrameOf(socketId);
            Vector3 into = -frame.Normal; // the socket's forward points out of its room
            system.transform.SetPositionAndRotation(frame.Center + into * 0.1f, Quaternion.LookRotation(into, frame.Up));
            var force = system.forceOverLifetime;
            Vector3 up = -frame.Gravity.normalized;
            force.x = up.x * 0.9f; force.y = up.y * 0.9f; force.z = up.z * 0.9f;
        }

        ParticleSystem Create(string socketId)
        {
            if (m_Graph == null || m_Graph.RoomOf(socketId) == null) return null;
            DoorFrame frame = m_Graph.FrameOf(socketId);
            var go = new GameObject(EmitterPrefix + socketId);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startColor = new Color(1f, 1f, 1f, 0.55f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = system.emission;
            emission.rateOverTime = 45f;

            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone; // emits along local +Z = into the room
            shape.angle = 20f;
            shape.radius = Mathf.Min(frame.Width, frame.Height) * 0.35f;

            var force = system.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;

            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));

            var color = system.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.15f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (m_Material != null)
            {
                var material = new Material(m_Material);
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", Puff());
                renderer.sharedMaterial = material;
            }
            m_Emitters[socketId] = system;
            return system;
        }

        /// <summary>A soft round puff (generated, so the greybox needs no texture asset).</summary>
        Texture2D Puff()
        {
            if (m_Puff != null) return m_Puff;
            const int n = 64;
            m_Puff = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SteamPuff" };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            m_Puff.SetPixels32(pixels);
            m_Puff.Apply(false, true);
            return m_Puff;
        }

        void OnDestroy()
        {
            if (m_Puff != null) Destroy(m_Puff);
        }
    }
}
