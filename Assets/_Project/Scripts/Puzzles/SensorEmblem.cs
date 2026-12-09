using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch7 slice fix (2026-12-08, user verdict item 2): the follow spot's target drawn as its shape (the moon sensor as a
    /// large crescent round the sensor's centre), so it can be found before aiming, and its state readable at a glance:
    /// <list type="bullet">
    /// <item><see cref="EmblemState.Idle"/>: no follow-spot light on it (also when the beam lands somewhere else): a dark
    /// face with a clear outline in the colour it wants;</item>
    /// <item><see cref="EmblemState.Wrong"/>: the beam is on it with the wrong gel: the outline and face pulse in the wanted
    /// colour (the beam's own colour shows as the pool on top of it);</item>
    /// <item><see cref="EmblemState.Lit"/>: lit with the right colour: the whole crescent glows.</item>
    /// </list>
    /// Presentation only (renderers without colliders, built by the level style); reads <see cref="LightSensor"/>, never
    /// changes it. The sensor's own square stays the gameplay target; its renderer is hidden behind the emblem.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SensorEmblem : MonoBehaviour
    {
        public enum EmblemState { Idle, Wrong, Lit }

        [SerializeField] LightSensor sensor;
        [SerializeField] Renderer outline, face;
        [SerializeField] Color wanted = new Color(0.45f, 0.82f, 1f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly List<SensorEmblem> s_All = new List<SensorEmblem>();
        public static IReadOnlyList<SensorEmblem> All => s_All;
        MaterialPropertyBlock m_Block;

        public LightSensor Sensor => sensor;
        public EmblemState State { get; private set; }
        public Renderer Outline => outline;
        public Renderer Face => face;

        /// <summary>Face colour while dark: the wall's navy, a little of the wanted colour in it.</summary>
        public Color IdleFace => Color.Lerp(new Color(0.07f, 0.09f, 0.17f), wanted, 0.12f);

        public void Configure(LightSensor target, Renderer outlineRenderer, Renderer faceRenderer, Color wantedColour)
        {
            sensor = target;
            outline = outlineRenderer;
            face = faceRenderer;
            wanted = wantedColour;
        }

        void OnEnable() { if (!s_All.Contains(this)) s_All.Add(this); }
        void OnDisable() => s_All.Remove(this);

        void Update()
        {
            if (sensor == null) return;
            State = sensor.IsActive ? EmblemState.Lit : sensor.WrongColourHit ? EmblemState.Wrong : EmblemState.Idle;
            Color line, fill;
            switch (State)
            {
                case EmblemState.Lit:
                    line = new Color(1f, 0.98f, 0.92f) * 1.6f;
                    fill = wanted * 1.7f;
                    break;
                case EmblemState.Wrong:
                {
                    // 3 Hz, hard on/off between the idle look and its wanted colour: "not this colour — this one"
                    bool on = Mathf.Repeat(Time.time * 3f, 1f) < 0.5f;
                    line = on ? wanted * 1.8f : wanted;
                    fill = on ? Color.Lerp(IdleFace, wanted, 0.6f) : IdleFace;
                    break;
                }
                default:
                    line = wanted;
                    fill = IdleFace;
                    break;
            }
            Paint(outline, line);
            Paint(face, fill);
        }

        void Paint(Renderer r, Color c)
        {
            if (r == null) return;
            m_Block ??= new MaterialPropertyBlock();
            c.a = 1f;
            m_Block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(m_Block);
        }

        /// <summary>
        /// A crescent in the XY plane (normal ±Z, both windings): the disc of radius <paramref name="radius"/> round the
        /// origin minus the disc of radius <paramref name="biteRadius"/> round (<paramref name="biteOffset"/>, 0).
        /// </summary>
        public static Mesh Crescent(string name, float radius, float biteOffset, float biteRadius, int segments = 48)
        {
            // the two circles' crossing points (the tips), upper one
            float d = biteOffset;
            float a = (radius * radius - biteRadius * biteRadius + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, radius * radius - a * a));
            float outerFrom = Mathf.Atan2(h, a), biteFrom = Mathf.Atan2(h, a - d);
            var vertices = new List<Vector3>();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float o = Mathf.Lerp(outerFrom, 2f * Mathf.PI - outerFrom, t);
                float b = Mathf.Lerp(biteFrom, 2f * Mathf.PI - biteFrom, t);
                vertices.Add(new Vector3(Mathf.Cos(o) * radius, Mathf.Sin(o) * radius, 0f));
                vertices.Add(new Vector3(d + Mathf.Cos(b) * biteRadius, Mathf.Sin(b) * biteRadius, 0f));
            }
            var triangles = new List<int>();
            for (int i = 0; i < segments; i++)
            {
                int p0 = 2 * i, q0 = p0 + 1, p1 = p0 + 2, q1 = p0 + 3;
                triangles.AddRange(new[] { p0, p1, q1, p0, q1, q0 });
                triangles.AddRange(new[] { p0, q1, p1, p0, q0, q1 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Whether <paramref name="p"/> (emblem plane, metres) lies inside that crescent (for tests).</summary>
        public static bool InCrescent(Vector2 p, float radius, float biteOffset, float biteRadius) =>
            p.magnitude < radius && (p - new Vector2(biteOffset, 0f)).magnitude > biteRadius;
    }
}
