using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Puzzles
{
    /// <summary>Ch7 stage machinery §3: a beam that is not the sun (a follow spot). Colour "" = white.</summary>
    public interface IBeamSource
    {
        string Id { get; }
        /// <summary>False = no beam now.</summary>
        bool TryGetBeam(out Vector3 origin, out Vector3 direction, out string color);
    }

    [DefaultExecutionOrder(45)]
    public class LightBeamSystem : MonoBehaviour
    {
        static readonly List<IBeamSource> s_Sources = new List<IBeamSource>();
        public static void Register(IBeamSource source) { if (!s_Sources.Contains(source)) s_Sources.Add(source); }
        public static void Unregister(IBeamSource source) => s_Sources.Remove(source);
        /// <summary>Ch7 §3.1.4: sensors a coloured source hit with the wrong colour in the last evaluation (ids).</summary>
        public IReadOnlyCollection<string> WrongColour => m_WrongColour;
        readonly HashSet<string> m_WrongColour = new HashSet<string>(StringComparer.Ordinal);
        MaterialPropertyBlock m_Tint;
        [SerializeField] RoomGraphManager graph;
        [SerializeField] Vector3 sunDirection = Vector3.down;
        [SerializeField] Material beamMaterial;
        // Optional local receiver for a practical lamp. The near light moves with
        // the lens. It replaces the floating decal only on this particular surface.
        [Serializable]
        sealed class NearLight
        {
            public FollowSpot source;
            public Collider receiver;
            public Light lamp;
            public bool projectToBase;
            [NonSerialized] public bool lit;
        }
        [SerializeField] List<NearLight> nearLights = new List<NearLight>();

        public void ConfigureNearLight(FollowSpot source, Collider receiver, Light lamp, bool projectToBase = false)
        {
            nearLights.Add(new NearLight { source = source, receiver = receiver, lamp = lamp, projectToBase = projectToBase });
        }

        NearLight FindNearLight(IBeamSource source)
        {
            foreach (var entry in nearLights)
                if (entry.lamp && entry.receiver && ReferenceEquals(source, entry.source)) return entry;
            return null;
        }

        public Material BeamMaterial { get => beamMaterial; set => beamMaterial = value; }
        readonly List<BeamTrace> m_Traces = new List<BeamTrace>();
        readonly List<LightSensor> m_Sensors = new List<LightSensor>();
        readonly List<GameObject> m_Visuals = new List<GameObject>();
        readonly List<Mesh> m_Meshes = new List<Mesh>();
        readonly HashSet<string> m_Lit = new HashSet<string>();
        PhysicsBeamWorld m_World;
        SunOcclusion m_Occlusion;
        readonly Dictionary<string, RoomShell> m_RoomById = new Dictionary<string, RoomShell>();
        readonly HashSet<string> m_Occluded = new HashSet<string>();
        bool m_Started;
        public IReadOnlyList<BeamTrace> Traces => m_Traces;
        /// <summary>Ch4 X2: sun-facing apertures that the last evaluation found blocked by another room (ids).</summary>
        public IReadOnlyCollection<string> OccludedApertures => m_Occluded;
        /// <summary>Ch4 X2: the level has <c>sun.occlusion: true</c>.</summary>
        public bool OcclusionEnabled => m_Occlusion != null;
        /// <summary>
        /// The light travel direction beams use now: <c>sun.direction</c>, or at night (Ch5 night §2.1) the moon.
        /// </summary>
        public Vector3 CurrentSun => m_HasNight && LevelTime.LevelCurrent == TimeOfDay.Night ? m_Moon : sunDirection;
        bool m_HasNight;
        Vector3 m_Moon;
        // Ch5 night §4.5: per-aperture occlusion (null = every aperture when sun.occlusion, the Ch4 behaviour).
        HashSet<string> m_OccludingApertures;
        public event Action Recomputed;

        public void Configure(RoomGraphManager manager, Vector3 sun, Material material)
        { graph = manager; sunDirection = sun.normalized; beamMaterial = material; }

        /// <summary>
        /// Ch7 playtest review 2026-12-21: a door's through-view is a cube captured in the room beyond, drawn as if
        /// everything stood on that room's walls; a follow spot's shaft and pool, which stand in the middle of the room,
        /// came out as a slanted rod with a round head (the stalls seen through door 104). Captures leave them out; seen
        /// from inside the room they are as before. True brings the old captures back (evidence probes only).
        /// </summary>
        public static bool SpotsInThroughViews;

        int m_SpotFrom, m_SpotTo;
        readonly List<Renderer> m_CaptureHidden = new List<Renderer>();

        void OnEnable()
        {
            NullSpace.Rendering.MembraneThroughView.CaptureStarting += HideSpotsForCapture;
            NullSpace.Rendering.MembraneThroughView.CaptureEnded += ShowSpotsAfterCapture;
        }

        void OnDisable()
        {
            NullSpace.Rendering.MembraneThroughView.CaptureStarting -= HideSpotsForCapture;
            NullSpace.Rendering.MembraneThroughView.CaptureEnded -= ShowSpotsAfterCapture;
            ShowSpotsAfterCapture(null);
        }

        void HideSpotsForCapture(RoomShell room, Vector3 position)
        {
            if (SpotsInThroughViews) return;
            for (int i = m_SpotFrom; i < m_SpotTo && i < m_Visuals.Count; i++)
                if (m_Visuals[i] != null && m_Visuals[i].activeSelf && m_Visuals[i].TryGetComponent(out Renderer r) && !r.forceRenderingOff)
                {
                    r.forceRenderingOff = true;
                    m_CaptureHidden.Add(r);
                }
        }

        void ShowSpotsAfterCapture(RoomShell room)
        {
            foreach (Renderer r in m_CaptureHidden) if (r != null) r.forceRenderingOff = false;
            m_CaptureHidden.Clear();
        }

        void Start()
        {
            if (graph == null) graph = FindAnyObjectByType<RoomGraphManager>();
            m_Sensors.AddRange(FindObjectsByType<LightSensor>(FindObjectsSortMode.None));
            m_World = new PhysicsBeamWorld(graph, m_Sensors);
            foreach (RoomShell room in graph.Rooms) room.Rotated += OnRotated;
            // Ch4 X2: only levels with sun.occlusion build the layout model; everything else behaves exactly as before.
            if (graph.Layout != null && graph.Layout.sun != null && graph.Layout.sun.occlusion)
            {
                m_Occlusion = SunOcclusion.FromLayout(graph.Layout);
                foreach (RoomShell room in graph.Rooms) m_RoomById[room.RoomId] = room;
            }
            // Ch5 night: the moon, and per-aperture occlusion with the rooms' current scale. Levels without a night keep
            // the code path above untouched.
            if (graph.Layout != null && graph.Layout.HasNight)
            {
                m_HasNight = true;
                m_Moon = graph.Layout.LightDirection(TimeOfDay.Night);
                if (m_Occlusion == null && graph.Layout.NeedsSunOcclusionModel)
                {
                    m_Occlusion = SunOcclusion.FromLayout(graph.Layout);
                    foreach (RoomShell room in graph.Rooms) m_RoomById[room.RoomId] = room;
                }
                if (m_Occlusion != null && !graph.Layout.sun.occlusion)
                {
                    m_OccludingApertures = new HashSet<string>(StringComparer.Ordinal);
                    foreach (RoomLayout room in graph.Layout.rooms)
                        if (room.apertures != null)
                            foreach (ApertureLayout a in room.apertures)
                                if (graph.Layout.ApertureTestsOcclusion(a)) m_OccludingApertures.Add(a.id);
                }
            }
            m_Started = true;
            // Level start: no debounce, so beam-powered doors never flash OFFLINE for the first 0.1 s.
            Recompute(immediate: true);
        }

        void FixedUpdate() => Evaluate(Time.fixedDeltaTime, false);
        void OnRotated(RoomShell _) => Recompute();

        /// <summary>Reset may bypass debounce after restoring all poses, objects and the graph snapshot.</summary>
        public void Recompute(bool immediate = false) => Evaluate(0f, immediate);

        void Evaluate(float dt, bool immediate)
        {
            if (!m_Started) return;
            foreach (RoomShell room in graph.Rooms)
                if (room.IsBusy) return; // mid-turn or mid-scale (Ch5): trace once it settles
            Physics.SyncTransforms();
            m_Traces.Clear(); m_Lit.Clear(); m_Occluded.Clear(); m_WrongColour.Clear();
            int visualIndex = 0;
            Vector3 sun = CurrentSun;
            foreach (RoomShell room in graph.Rooms)
                foreach (RoomAperture aperture in room.Apertures)
                {
                    if (!LightBeamSolver.ApertureAdmits(room.transform.TransformDirection(aperture.LocalOutwardNormal), sun)) continue;
                    Vector3 origin = room.transform.TransformPoint(aperture.LocalCenter);
                    if (IsOccluded(room, aperture, origin, sun))
                    {
                        m_Occluded.Add(aperture.Id);
                        continue;
                    }
                    BeamTrace trace = LightBeamSolver.Trace(origin, sun, m_World);
                    m_Traces.Add(trace);
                    LightSensorHit(trace, ""); // Ch7 §3.1.4 (2026-12-08): sunlight is white; a coloured sensor ignores it
                    for (int i = 0; i < trace.Segments.Count; i++)
                        DrawSegment(ref visualIndex, $"LightBeam_{aperture.Id}_{i}", trace.Segments[i]);
                    if (trace.Segments.Count > 0)
                        DrawSpot(ref visualIndex, $"LightBeam_{aperture.Id}_Hit", trace);
                }
            // Ch7 stage machinery §3: follow spots, each with its gel's colour; a sensor that asks for a colour only
            // takes a beam of that colour.
            foreach (var entry in nearLights) entry.lit = false;
            m_SpotFrom = visualIndex;
            foreach (IBeamSource source in s_Sources)
            {
                if (source == null || !source.TryGetBeam(out Vector3 origin, out Vector3 dir, out string colour)) continue;
                BeamTrace trace = LightBeamSolver.Trace(origin, dir, m_World);
                m_Traces.Add(trace);
                LightSensorHit(trace, colour);
                int first = visualIndex;
                var localLamp = FindNearLight(source);
                bool hitsReceiver = localLamp != null && trace.Segments.Count == 1 && trace.LitSensor == null &&
                    localLamp.receiver.bounds.SqrDistance(trace.Segments[0].To) < .0001f;
                for (int i = 0; i < trace.Segments.Count; i++)
                {
                    // BeamSegment is a value type. Extend the visible prism back
                    // to the glass without changing the trace or the sensor hit.
                    var segment = trace.Segments[i];
                    if (localLamp != null && i == 0) segment.From = localLamp.lamp.transform.position;
                    if (hitsReceiver && localLamp.projectToBase)
                    {
                        // A slot's pick volume stands above the desk. Only extend the
                        // drawn shaft to its base plane, leaving the ray hit intact.
                        var seat = localLamp.receiver.transform;
                        var plane = new Plane(seat.up, seat.position);
                        if (plane.Raycast(new Ray(origin, dir), out float distance))
                            segment.To = origin + dir * distance;
                    }
                    DrawSegment(ref visualIndex, $"LightBeam_{source.Id}_{i}", segment);
                }
                int pool = visualIndex;
                if (hitsReceiver)
                {
                    localLamp.lit = true;
                    localLamp.lamp.color = BeamColour(colour);
                }
                else if (trace.Segments.Count > 0)
                    DrawSpot(ref visualIndex, $"LightBeam_{source.Id}_Hit", trace, SpotPoolSize);
                Tint(first, visualIndex, BeamColour(colour));
                // slice fix 2026-12-08: the pool where a follow spot lands is large and dense, so an off-aim beam visibly
                // lights some other surface (the target stays dark) and a wrong gel shows its colour on the target
                // review 2026-12-21: on the sensor it lights the pool thins out (the sensor's own glow says so), so what is
                // painted there still reads: door 107's number sits on the pit lintel's sensor
                if (visualIndex > pool) Tint(pool, visualIndex, trace.LitSensor != null && m_Lit.Contains(trace.LitSensor)
                    ? LitPoolColour(colour) : PoolColour(colour));
            }
            m_SpotTo = visualIndex;
            foreach (var entry in nearLights)
                if (entry.lamp && entry.lamp.enabled != entry.lit) entry.lamp.enabled = entry.lit;
            for (int i = visualIndex; i < m_Visuals.Count; i++) m_Visuals[i].SetActive(false);
            foreach (LightSensor sensor in m_Sensors)
                if (sensor != null)
                {
                    sensor.Sample(m_Lit.Contains(sensor.Id), dt, immediate);
                    sensor.SetWrongColour(m_WrongColour.Contains(sensor.Id) && !m_Lit.Contains(sensor.Id));
                }
            graph.RecomputePowered(); // snapshot restore can change power without changing the sensor's lit state
            Recomputed?.Invoke();
        }

        /// <summary>Ch7: the beam's look by gel (white / amber / moon blue).</summary>
        /// <summary>A sensor that asks for a colour only takes a beam of that colour ("" = white: the sun, an empty spot).</summary>
        void LightSensorHit(BeamTrace trace, string colour)
        {
            if (trace.LitSensor == null) return;
            LightSensor hit = m_Sensors.Find(s => s != null && s.Id == trace.LitSensor);
            if (hit == null || string.IsNullOrEmpty(hit.RequiredColor) || hit.RequiredColor == colour) m_Lit.Add(trace.LitSensor);
            else m_WrongColour.Add(trace.LitSensor);
        }

        public static Color BeamColour(string colour) => colour switch
        {
            // slice playtest 2026-12-08: at 0.3 the moon-blue beam read as white across the stage; denser and more saturated
            "amber" => new Color(1f, 0.62f, 0.2f, 0.45f),
            "moonblue" => new Color(0.2f, 0.72f, 1f, 0.45f),
            _ => new Color(1f, 0.97f, 0.9f, 0.25f),
        };

        /// <summary>Edge (m) of the pool of light where a follow spot's beam lands (the sun's hit stays 0.38).</summary>
        public const float SpotPoolSize = 1.0f;

        /// <summary>The landing pool's look: the beam colour, much denser than the shaft.</summary>
        public static Color PoolColour(string colour)
        {
            Color c = BeamColour(colour);
            c.a = 0.9f;
            return c;
        }

        /// <summary>The pool on a sensor the beam lights: the beam colour, thin enough to read a sign under it.</summary>
        public static Color LitPoolColour(string colour)
        {
            Color c = BeamColour(colour);
            c.a = 0.2f;
            return c;
        }

        void Tint(int from, int to, Color colour)
        {
            m_Tint ??= new MaterialPropertyBlock();
            m_Tint.SetColor("_BaseColor", colour);
            for (int i = from; i < to && i < m_Visuals.Count; i++)
                if (m_Visuals[i].TryGetComponent(out Renderer r)) r.SetPropertyBlock(m_Tint);
        }

        bool IsOccluded(RoomShell room, RoomAperture aperture, Vector3 origin, Vector3 sun)
        {
            if (m_Occlusion == null) return false;
            if (!m_HasNight) return m_Occlusion.IsOccluded(room.RoomId, origin, sun, WorldToLocal, SunDoorState, out _);
            if (m_OccludingApertures != null && !m_OccludingApertures.Contains(aperture.Id)) return false;
            return m_Occlusion.IsOccluded(room.RoomId, origin, sun, WorldToLocalAtOne, ScaleFactor, SunDoorState, out _);
        }

        Matrix4x4 WorldToLocal(string roomId) => m_RoomById[roomId].transform.worldToLocalMatrix;

        /// <summary>Ch5 night §4.5: the room's pose at ×1 (a scaled shell's transform carries its scale factor).</summary>
        Matrix4x4 WorldToLocalAtOne(string roomId)
        {
            Transform t = m_RoomById[roomId].transform;
            return Matrix4x4.TRS(t.position, t.rotation, Vector3.one).inverse;
        }

        float ScaleFactor(string roomId) => m_RoomById.TryGetValue(roomId, out RoomShell room) ? room.ScaleFactor : 1f;

        /// <summary>X2 door states, with the same rule as <see cref="PhysicsBeamWorld"/>: power never gates light.</summary>
        SunOpeningState SunDoorState(string socketId)
        {
            RoomGraph g = graph.Graph;
            if (g.IsPhysical(socketId)) return SunOpeningState.Open;
            string partner = g.PartnerOf(socketId);
            return partner != null && !graph.IsHeldClosed(socketId) && !graph.IsHeldClosed(partner) && !g.BlocksLight(socketId)
                ? SunOpeningState.LightInOnly : SunOpeningState.Closed;
        }

        GameObject Visual(ref int index, string objectName, bool spot)
        {
            if (index == m_Visuals.Count)
            {
                var go = new GameObject(objectName);
                go.transform.SetParent(transform, false);
                Mesh mesh = CreateMesh(spot);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = beamMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                m_Visuals.Add(go); m_Meshes.Add(mesh);
            }
            GameObject visual = m_Visuals[index++];
            // Pool slots may change from a prism to a spot as the number of door hops changes.
            bool wasSpot = visual.GetComponent<MeshFilter>().sharedMesh.vertexCount == 4;
            if (wasSpot != spot)
            {
                int slot = index - 1;
                Destroy(m_Meshes[slot]);
                m_Meshes[slot] = CreateMesh(spot);
                visual.GetComponent<MeshFilter>().sharedMesh = m_Meshes[slot];
            }
            visual.name = objectName; visual.SetActive(true);
            return visual;
        }

        void DrawSegment(ref int index, string objectName, BeamSegment segment)
        {
            Vector3 delta = segment.To - segment.From;
            GameObject go = Visual(ref index, objectName, false);
            go.transform.SetPositionAndRotation((segment.From + segment.To) * 0.5f,
                delta.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(delta) : Quaternion.identity);
            go.transform.localScale = new Vector3(0.3f, 0.3f, delta.magnitude);
        }

        void DrawSpot(ref int index, string objectName, BeamTrace trace, float size = 0.38f)
        {
            BeamSegment last = trace.Segments[trace.Segments.Count - 1];
            Vector3 dir = (last.To - last.From).normalized;
            if (!m_World.Raycast(last.From, dir, Vector3.Distance(last.From, last.To) + 0.02f, out BeamHit hit)) return;
            GameObject go = Visual(ref index, objectName, true);
            go.transform.SetPositionAndRotation(hit.Point + hit.Normal * 0.012f, Quaternion.LookRotation(hit.Normal));
            go.transform.localScale = Vector3.one * size;
        }

        static Mesh CreateMesh(bool spot)
        {
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.AddRange(new[] { a, b, c, d });
                uv.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            if (spot) Quad(new Vector3(-0.5f,-0.5f,0), new Vector3(0.5f,-0.5f,0), new Vector3(0.5f,0.5f,0), new Vector3(-0.5f,0.5f,0));
            else
                for (int side = 0; side < 4; side++)
                {
                    Quaternion turn = Quaternion.AngleAxis(side * 90f, Vector3.forward);
                    Quad(turn * new Vector3(-0.5f,-0.5f,-0.5f), turn * new Vector3(0.5f,-0.5f,-0.5f),
                        turn * new Vector3(0.5f,-0.5f,0.5f), turn * new Vector3(-0.5f,-0.5f,0.5f));
                }
            var mesh = new Mesh { name = spot ? "LightBeam_HitMesh" : "LightBeam_PrismMesh" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            return mesh;
        }

        void OnDestroy()
        {
            if (m_Started && graph != null)
                foreach (RoomShell room in graph.Rooms) if (room != null) room.Rotated -= OnRotated;
            foreach (Mesh mesh in m_Meshes) if (mesh != null) Destroy(mesh);
        }
    }
}
