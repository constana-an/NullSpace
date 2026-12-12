using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Props;
using NullSpace.Rooms;
using NullSpace.UI;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Chapter 4 tactile finale bell mounted beside <c>Room_LOBBY</c>'s south exit door (<c>x=-1.62, y=1.4, z=-6.92</c>,
    /// clear of both the exit doorframe and the south-west window). Dormant while <c>Sensor_LOBBY</c> is unlit; once
    /// sunlight illuminates the hall, players can ring the school dismissal bell as an intentional celebratory finale
    /// ritual (audio bell chime + warm golden pulse) without ever blocking speedruns or autoplay.
    /// </summary>
    public sealed class SchoolDismissalBell : SchoolProp
    {
        static readonly Vector3 LobbyLocalPos = new Vector3(-1.62f, 1.40f, -6.92f);
        static readonly Color LockedColor = new Color(0.26f, 0.24f, 0.24f, 1f);
        static readonly Color ReadyColor = new Color(1.45f, 1.15f, 0.45f, 1f);
        static readonly Color RungColor = new Color(1.70f, 1.48f, 0.85f, 1f);

        [SerializeField] Renderer indicator;
        [SerializeField] Light pulseLight;
        [SerializeField] Transform hammerPivot;

        LightSensor m_Sensor;
        ZoneProgress m_Progress;
        HUDController m_Hud;
        Material m_IndicatorMat, m_HousingMat;
        MaterialPropertyBlock m_Block;
        AudioSource m_Audio;
        AudioClip m_ChimeA, m_ChimeB;
        bool m_Rung;
        float m_PulseLeft;
        float m_HammerLeft;

        public bool IsPowered => (m_Sensor != null && m_Sensor.IsActive) || (m_Progress != null && m_Progress.LightReached("L"));
        // The bell is saved with campus stars, including when the lobby itself is reset.
        protected override bool ResetWithZone => false;
        public bool HasRung => m_Rung;
        public int RingCount { get; private set; }

        public override string Verb => UiText.Get(IsPowered ? "school.prop.bell.ring" : "school.prop.bell.locked");

        public void ConfigureParts(Renderer indicatorRenderer, Light light, Transform hammer)
        {
            indicator = indicatorRenderer;
            pulseLight = light;
            hammerPivot = hammer;
        }

        public static SchoolDismissalBell Attach(RoomGraphManager graph)
        {
            if (graph == null) return null;
            RoomShell lobby = null;
            foreach (RoomShell r in graph.Rooms)
                if (r != null && r.RoomId == "Room_LOBBY") { lobby = r; break; }
            if (lobby == null) return null;

            var existing = Find<SchoolDismissalBell>("Room_LOBBY");
            if (existing != null) return existing;

            var host = new GameObject("SchoolDismissalBell");
            host.transform.SetParent(lobby.transform, false);
            host.transform.localPosition = LobbyLocalPos;
            var box = host.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(0.28f, 0.36f, 0.16f);
            var bell = host.AddComponent<SchoolDismissalBell>();
            bell.RoomId = "Room_LOBBY";
            bell.BuildVisuals();
            return bell;
        }

        void BuildVisuals()
        {
            m_HousingMat = SchoolRuntimeMesh.CreateUnlitMaterial(new Color(0.18f, 0.17f, 0.16f, 1f));
            m_IndicatorMat = SchoolRuntimeMesh.CreateUnlitMaterial(LockedColor);
            SchoolRuntimeMesh.AddBox(transform, "Housing", Vector3.zero, new Vector3(0.22f, 0.30f, 0.08f), m_HousingMat);
            indicator = SchoolRuntimeMesh.AddBox(transform, "BrassBell", new Vector3(0f, 0.04f, 0.055f),
                new Vector3(0.13f, 0.13f, 0.04f), m_IndicatorMat);

            var glowGo = new GameObject("BellPulse");
            glowGo.transform.SetParent(transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 0.04f, 0.25f);
            pulseLight = glowGo.AddComponent<Light>();
            pulseLight.type = LightType.Point;
            pulseLight.color = new Color(1f, 0.88f, 0.56f);
            pulseLight.range = 6f;
            pulseLight.intensity = 0f;
            pulseLight.shadows = LightShadows.None;
            pulseLight.enabled = false;
        }

        protected override void Start()
        {
            base.Start();
            m_Progress = FindAnyObjectByType<ZoneProgress>();
            m_Hud = FindAnyObjectByType<HUDController>();
            foreach (LightSensor s in FindObjectsByType<LightSensor>(FindObjectsSortMode.None))
                if (s != null && s.Id == "Sensor_LOBBY") { m_Sensor = s; break; }
            if (m_Sensor != null) m_Sensor.ActiveChanged += OnSensorChanged;
            if (m_Progress != null) m_Progress.Changed += RefreshVisuals;
            m_Audio = SchoolRuntimeMesh.AddChimeSource(transform, 0.58f, 4f, 42f);
            m_ChimeA = SchoolRuntimeMesh.SynthBellTone(523.25f, 1046.5f, 1.35f);
            m_ChimeB = SchoolRuntimeMesh.SynthBellTone(659.25f, 1318.5f, 1.55f);
            RefreshVisuals();
        }

        protected override void OnDestroy()
        {
            if (m_Sensor != null) m_Sensor.ActiveChanged -= OnSensorChanged;
            if (m_Progress != null) m_Progress.Changed -= RefreshVisuals;
            if (m_Audio != null) AudioBus.Unregister(m_Audio);
            if (m_ChimeA != null) Destroy(m_ChimeA);
            if (m_ChimeB != null) Destroy(m_ChimeB);
            if (m_HousingMat != null) Destroy(m_HousingMat);
            if (m_IndicatorMat != null) Destroy(m_IndicatorMat);
            base.OnDestroy();
        }

        void OnSensorChanged(IPowerSource _, bool __) => RefreshVisuals();

        public override void Interact()
        {
            if (!IsPowered)
            {
                // The source is on the Sfx bus already (AddChimeSource): no pitch change, no second bus factor.
                if (m_Audio != null) m_Audio.PlayOneShot(PropAudio.WindowLatch, 0.5f);
                m_Hud?.ShowInfoToast(() => UiText.Get("school.lobby.bell.needLight"), 2.8f);
                return;
            }
            m_Rung = true;
            RingCount++;
            m_PulseLeft = 2.6f;
            m_HammerLeft = 1.6f;
            NullSpace.Audio.SchoolMusicDirector.Active?.NotifyBellRung();
            if (m_Audio != null)
            {
                if (m_ChimeA != null) m_Audio.PlayOneShot(m_ChimeA, 0.9f);
                if (m_ChimeB != null)
                {
                    m_Audio.clip = m_ChimeB;
                    m_Audio.PlayScheduled(AudioSettings.dspTime + 0.18);
                }
            }
            m_Hud?.ShowInfoToast(() => UiText.Get("school.lobby.bell.rung"), 3.2f);
            RefreshVisuals();
            FindAnyObjectByType<CheckpointDirector>()?.ResaveCurrentIfAny();
            Debug.Log("[Props] school dismissal bell rung");
        }

        public void ApplySaved(bool rung)
        {
            m_Rung = rung;
            RefreshVisuals();
        }

        void Update()
        {
            if (hammerPivot != null && m_HammerLeft > 0f)
            {
                m_HammerLeft = Mathf.Max(0f, m_HammerLeft - Time.deltaTime);
                float t = 1.6f - m_HammerLeft;
                float swing = Mathf.Sin(t * 28f) * Mathf.Exp(-2.2f * t) * 26f;
                hammerPivot.localRotation = Quaternion.Euler(0f, 0f, swing);
                if (m_HammerLeft <= 0f) hammerPivot.localRotation = Quaternion.identity;
            }
            if (pulseLight == null) return;
            if (m_PulseLeft > 0f)
            {
                m_PulseLeft = Mathf.Max(0f, m_PulseLeft - Time.deltaTime);
                float t = m_PulseLeft / 2.6f;
                pulseLight.enabled = true;
                pulseLight.intensity = 4.5f * Mathf.Sin(t * Mathf.PI);
            }
            else if (pulseLight.enabled)
            {
                pulseLight.enabled = false;
                pulseLight.intensity = 0f;
            }
            else if (IsPowered && !m_Rung)
            {
                float wave = 0.78f + 0.22f * Mathf.Sin(Time.time * 3f);
                Color c = ReadyColor * wave;
                c.a = 1f;
                SchoolRuntimeMesh.SetColor(indicator, c, ref m_Block);
            }
        }

        void RefreshVisuals()
        {
            if (indicator == null) return;
            Color c = !IsPowered ? LockedColor : m_Rung ? RungColor : ReadyColor;
            SchoolRuntimeMesh.SetColor(indicator, c, ref m_Block);
        }

        public override void ResetProp()
        {
            m_Rung = false;
            m_PulseLeft = 0f;
            m_HammerLeft = 0f;
            if (hammerPivot != null) hammerPivot.localRotation = Quaternion.identity;
            if (pulseLight != null) { pulseLight.enabled = false; pulseLight.intensity = 0f; }
            RefreshVisuals();
        }
    }
}
