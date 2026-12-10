using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 4 subtle environmental cue (mirroring chapter 5's <see cref="ReturnCue"/>): when the player reaches the
    /// stretch of the 3F north gallery (<c>Room_N3G</c>) that sees 304's high window (<see cref="InViewBand"/>) while sunlight has already
    /// reached 304 (<c>ZoneProgress.LightReached("E")</c>) but has not yet passed 304's box (<c>!Reached("C")</c>),
    /// 304's north high window glows briefly with a warm rim and a gentle glass chime—no camera lock, no text, no
    /// colliders. Fires once per run.
    /// </summary>
    public sealed class SchoolBridgeCue : MonoBehaviour
    {
        // Room_304: centre (25.5, 8.0, 0.0), size (8.0, 3.5, 8.0); North high window: offset +2.0, elev 2.2, 2.4x0.9
        static readonly Vector3 WindowCentreLocal = new Vector3(2.0f, 2.65f, 4.0f);
        static readonly Vector2 WindowSize = new Vector2(2.4f, 0.9f);
        static readonly Color RimLit = new Color(1.45f, 1.12f, 0.58f);
        static readonly Color RimRest = new Color(0.60f, 0.56f, 0.48f);

        public const float Duration = 3.4f;

        RoomGraphManager m_Graph;
        ZoneProgress m_Progress;
        PuzzleDirector m_Puzzle;
        GameObject m_Rig;
        Material m_RimMaterial;
        Light m_Glow;
        MeshRenderer[] m_Rim;
        AudioSource m_Chime;
        AudioClip m_Clip;
        MaterialPropertyBlock m_Block;
        bool m_Spent, m_RimShowsAtRest;
        float m_Left;

        /// <summary>Renderer name of the gallery-side frame's rim (Art/Models/Parts/SM_School_304HighWindow_Frame).</summary>
        public const string RimPartName = "HighWindowCueRim";

        /// <summary>The rim renderers (the part's, or the four runtime strips).</summary>
        public MeshRenderer[] Rim => m_Rim;
        /// <summary>Where the glow and chime sit (follows the part's rim when present).</summary>
        public Transform Rig => m_Rig != null ? m_Rig.transform : null;

        static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        public bool Spent => m_Spent;

        void Start()
        {
            m_Graph = FindAnyObjectByType<RoomGraphManager>();
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Puzzle != null) m_Puzzle.PuzzleReset += OnPuzzleReset;
            BuildRig();
        }

        void OnDestroy()
        {
            if (m_Puzzle != null) m_Puzzle.PuzzleReset -= OnPuzzleReset;
            if (m_Chime != null) AudioBus.Unregister(m_Chime);
            if (m_Clip != null) Destroy(m_Clip);
            if (m_RimMaterial != null) Destroy(m_RimMaterial);
            if (m_Rig != null) Destroy(m_Rig);
        }

        void OnPuzzleReset()
        {
            m_Spent = false;
            m_Left = 0f;
            SetVisual(0f);
            if (m_Chime != null) m_Chime.Stop();
        }

        void BuildRig()
        {
            if (m_Graph == null) return;
            RoomShell r304 = null;
            foreach (RoomShell r in m_Graph.Rooms)
                if (r != null && r.RoomId == "Room_304") { r304 = r; break; }
            if (r304 == null) return;

            // A hand-made frame on the gallery side of the window (ArtParts.json: Room_G3 south wall, its diffuser named
            // HighWindowCueRim) carries the rim: light and chime move with it, and the rim shows at rest (dim) since it
            // is part of the frame; without it, four runtime strips on 304's window, hidden at rest.
            MeshRenderer partRim = null;
            foreach (RoomShell r in m_Graph.Rooms)
                if (r != null && r.RoomId == "Room_G3")
                    foreach (MeshRenderer mr in r.GetComponentsInChildren<MeshRenderer>(true))
                        if (mr.name == RimPartName) { partRim = mr; break; }

            var root = m_Rig = new GameObject("SchoolBridgeCue_304Window");
            root.transform.SetParent(r304.transform, false);
            root.transform.localPosition = WindowCentreLocal + Vector3.forward * 0.18f;
            if (partRim != null) root.transform.position = partRim.bounds.center + partRim.transform.forward * 0.3f;

            m_Glow = root.AddComponent<Light>();
            m_Glow.type = LightType.Point;
            m_Glow.range = 4.2f;
            m_Glow.color = new Color(1f, 0.85f, 0.55f);
            m_Glow.shadows = LightShadows.None;
            m_Glow.intensity = 0f;
            m_Glow.enabled = false;

            m_Chime = root.AddComponent<AudioSource>();
            m_Chime.playOnAwake = false;
            m_Chime.spatialBlend = 1f;
            m_Chime.minDistance = 4f;
            m_Chime.maxDistance = 36f;
            m_Chime.dopplerLevel = 0f;
            AudioBus.Register(m_Chime, AudioBusId.Sfx, 0.42f);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null && partRim != null)
            {
                var mat = m_RimMaterial = new Material(unlit);
                mat.SetColor(ColorId, RimRest);
                partRim.sharedMaterial = mat;
                partRim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m_Rim = new[] { partRim };
                m_RimShowsAtRest = true;
            }
            else if (unlit != null)
            {
                var mat = m_RimMaterial = new Material(unlit);
                mat.SetColor(ColorId, RimRest);
                const float bar = 0.09f;
                float hw = WindowSize.x * 0.5f, hh = WindowSize.y * 0.5f;
                var specs = new[]
                {
                    (new Vector3(0f, hh - bar * 0.5f, 0f), new Vector3(WindowSize.x, bar, 0.03f)),
                    (new Vector3(0f, -hh + bar * 0.5f, 0f), new Vector3(WindowSize.x, bar, 0.03f)),
                    (new Vector3(-hw + bar * 0.5f, 0f, 0f), new Vector3(bar, WindowSize.y, 0.03f)),
                    (new Vector3(hw - bar * 0.5f, 0f, 0f), new Vector3(bar, WindowSize.y, 0.03f)),
                };
                m_Rim = new MeshRenderer[specs.Length];
                for (int i = 0; i < specs.Length; i++)
                {
                    var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    strip.name = $"CueRim_{i}";
                    DestroyImmediate(strip.GetComponent<Collider>());
                    strip.transform.SetParent(root.transform, false);
                    strip.transform.localPosition = specs[i].Item1;
                    strip.transform.localScale = specs[i].Item2;
                    var mr = strip.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.enabled = false;
                    m_Rim[i] = mr;
                }
            }
            m_Block = new MaterialPropertyBlock();
            SetVisual(0f);
        }

        /// <summary>World x from which the north gallery sees 304's high window standing (Zone_E_v0.2 §4.2, CLAIM band
        /// x 21.9–29.1, at least 4/25 door samples from 22.9).</summary>
        public const float ViewBandMinX = 22.9f;

        /// <summary>
        /// Playtest 2026-12-07 ("304's small window takes several shuffles along the gallery to see"): the cue used to
        /// fire on entering the bridge BR3 or N3G, i.e. at N3G's west end (x ≈ 6.5) or on the bridge, from where the
        /// window cannot be seen at all, and was then spent. It now fires only where the window is actually in view: N3G
        /// east of <see cref="ViewBandMinX"/> (between N302's door and the gallery's east end).
        /// </summary>
        public static bool InViewBand(string roomId, Vector3 playerPosition) =>
            roomId == "Room_N3G" && playerPosition.x >= ViewBandMinX;

        void Update()
        {
            if (Time.deltaTime <= 0f) return;
            bool playing = m_Puzzle == null || (m_Puzzle.State == PuzzleState.Playing && !m_Puzzle.ResetPending);
            if (playing && !m_Spent && m_Graph != null && m_Progress != null && m_Graph.PlayerRoom != null)
            {
                if (m_Graph.Player != null && InViewBand(m_Graph.PlayerRoom.RoomId, m_Graph.Player.transform.position)
                    && m_Progress.LightReached("E") && !m_Progress.LightReached("C"))
                {
                    m_Spent = true;
                    m_Left = Duration;
                    TriggerChime();
                }
            }
            if (m_Left <= 0f) return;
            m_Left = Mathf.Max(0f, m_Left - Time.deltaTime);
            float u = 1f - m_Left / Duration;
            float pulse = Mathf.Sin(u * Mathf.PI);
            float doublePulse = ComfortSettings.Rotation == RotationComfort.ReducedMotion
                ? pulse
                : pulse * (0.65f + 0.35f * Mathf.Sin(u * Mathf.PI * 3f));
            SetVisual(Mathf.Clamp01(doublePulse));
        }

        void SetVisual(float k)
        {
            bool on = k > 0.01f;
            if (m_Glow != null) { m_Glow.enabled = on; m_Glow.intensity = 5.5f * k; }
            if (m_Rim == null) return;
            if (m_Block == null) m_Block = new MaterialPropertyBlock();
            m_Block.SetColor(ColorId, Color.Lerp(RimRest, RimLit, k));
            foreach (MeshRenderer r in m_Rim)
            {
                if (r == null) continue;
                r.enabled = on || m_RimShowsAtRest;
                r.SetPropertyBlock(m_Block);
            }
        }

        void TriggerChime()
        {
            if (m_Chime == null) return;
            if (m_Clip == null) m_Clip = SynthChime();
            m_Chime.PlayOneShot(m_Clip, 1f);
        }

        static AudioClip SynthChime()
        {
            const int rate = 44100;
            const float secs = 1.6f;
            int n = Mathf.CeilToInt(secs * rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t / 0.55f);
                d[i] = env * (0.68f * Mathf.Sin(2f * Mathf.PI * 659.25f * t) + 0.32f * Mathf.Sin(2f * Mathf.PI * 1318.5f * t)) * 0.65f;
            }
            var clip = AudioClip.Create("BridgeCue_Chime", n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
