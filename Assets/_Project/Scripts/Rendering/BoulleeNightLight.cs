using NullSpace.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée A6 (night dome): the compiled rooms are baked, so only the real-time objects (door frames,
    /// nameplates, membranes' frames, the player's hands, props) take the scene's main light and ambient. In the night
    /// rooms (<see cref="rooms"/>: anteroom, dome hall, exit) they must sit in the same darkness as the baked stone, in
    /// the sunlit shadow hall they keep the day values. While the camera is in a night room this sets the night
    /// ambient and a faint cool moon on the main light; elsewhere it puts back the values it found at Awake (the
    /// style's day rig). Runs before <see cref="BoulleeMirrorLight"/> (70), which overrides the main light inside the
    /// shadow hall. Presentation only: no collider, nothing gameplay reads.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class BoulleeNightLight : MonoBehaviour
    {
        [SerializeField] Light mainLight;
        [SerializeField] Bounds[] rooms = new Bounds[0];
        [SerializeField] Color ambientSky = new Color(0.035f, 0.042f, 0.065f);
        [SerializeField] Color ambientEquator = new Color(0.035f, 0.036f, 0.045f);
        [SerializeField] Color ambientGround = new Color(0.03f, 0.026f, 0.022f);
        [SerializeField] Color moonColour = new Color(0.70f, 0.78f, 1.0f);
        [SerializeField] float moonIntensity = 0.06f;

        [Header("C5M: night by the level's time (Ch5_Night_Amendment §1.7)")]
        [SerializeField] bool levelTimeNight;
        [SerializeField] Vector3 moonTravel;
        [SerializeField] Light[] lamps = new Light[0];
        [SerializeField] Color lampNightColour = new Color(1f, 0.72f, 0.45f);
        [SerializeField] float lampNightFactor = 1.1f;

        Color m_Sky, m_Equator, m_Ground, m_LightColour;
        float m_LightIntensity;
        Quaternion m_LightRotation;
        Color[] m_LampColour = new Color[0];
        float[] m_LampIntensity = new float[0];
        int m_State = -1;   // -1 unknown, 0 day, 1 night
        Camera m_Camera;

        public bool Night => m_State == 1;
        /// <summary>#64 scans: the light this rig drives and the values it writes / restores.</summary>
        public Light MainLight => mainLight;
        public Color MoonColour => moonColour;
        public float MoonIntensity => moonIntensity;
        public Vector3 MoonTravel => moonTravel;
        public Color NightAmbientSky => ambientSky;
        public Color DayColour => m_LightColour;
        public float DayIntensity => m_LightIntensity;
        public Quaternion DayRotation => m_LightRotation;
        /// <summary>Global shader float: 1 while the camera is in a night room (SHD_Boullee_Membrane's offline gauze).</summary>
        public static readonly int NightId = Shader.PropertyToID("_BoulleeNight");

        public void Configure(Light light, Bounds[] nightRooms)
        {
            mainLight = light;
            rooms = nightRooms;
        }

        /// <summary>
        /// C5M: the whole level is night while <see cref="LevelTime.LevelCurrent"/> is Night (wherever the camera is).
        /// The moon travels along <paramref name="moon"/> (zero: the main light keeps its direction); the real-time
        /// rooms' <paramref name="roomLamps"/> turn into warm lanterns (colour, intensity × factor). Presentation only.
        /// </summary>
        public void ConfigureLevelTime(Vector3 moon, float moon01, Light[] roomLamps)
        {
            levelTimeNight = true;
            moonTravel = moon;
            moonIntensity = moon01;
            lamps = roomLamps ?? new Light[0];
        }

        public bool LevelTimeNight => levelTimeNight;

        void Awake()
        {
            m_Sky = RenderSettings.ambientSkyColor;
            m_Equator = RenderSettings.ambientEquatorColor;
            m_Ground = RenderSettings.ambientGroundColor;
            if (mainLight != null)
            {
                m_LightColour = mainLight.color;
                m_LightIntensity = mainLight.intensity;
                m_LightRotation = mainLight.transform.rotation;
            }
            m_LampColour = new Color[lamps.Length];
            m_LampIntensity = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++)
                if (lamps[i] != null)
                {
                    m_LampColour[i] = lamps[i].color;
                    m_LampIntensity[i] = lamps[i].intensity;
                }
        }

        /// <summary>C5M: rooms that are night only for the ambient (the dome hall's night variant, <see
        /// cref="BoulleeHallVariant"/>): the main light there belongs to the hall's mirror (BoulleeMirrorLight, which runs
        /// after this and reflects the moon), so the moon is not written over it.</summary>
        public System.Func<Vector3, bool> AmbientOnlyNight;

        bool AmbientOnly(Vector3 p) => !InListedRoom(p) && AnyAmbientOnly(p);

        bool InNightRoom(Vector3 p) => InListedRoom(p) || AnyAmbientOnly(p) || TimeNight;

        bool TimeNight => levelTimeNight && LevelTime.LevelCurrent == TimeOfDay.Night;

        /// <summary>Every subscriber (one per hall with a night look), not just the last one a multicast call returns.</summary>
        bool AnyAmbientOnly(Vector3 p)
        {
            if (AmbientOnlyNight == null) return false;
            foreach (System.Delegate d in AmbientOnlyNight.GetInvocationList())
                if (((System.Func<Vector3, bool>)d)(p)) return true;
            return false;
        }

        bool InListedRoom(Vector3 p)
        {
            foreach (Bounds b in rooms)
                if (b.Contains(p)) return true;
            return false;
        }

        void OnEnable()
        {
            if (levelTimeNight) LevelTime.LevelChanged += OnLevelTimeChanged;
        }

        /// <summary>C5M: the films through the doors show the other rooms in the old time until re-captured.</summary>
        void OnLevelTimeChanged(TimeOfDay time)
        {
            foreach (MembraneThroughView view in FindObjectsByType<MembraneThroughView>(FindObjectsSortMode.None))
                view.MarkAllStale();
        }

        void LateUpdate()
        {
            if (m_Camera == null) m_Camera = Camera.main;
            if (m_Camera == null) return;
            EvaluateFor(m_Camera.transform.position);
        }

        /// <summary>
        /// Sets the night or day rig as if the eye were at <paramref name="eye"/>. Called every frame for the camera;
        /// A9: also by <see cref="BoulleeThroughViewRig"/> around a through-view capture, so a room is captured in its
        /// own light (then called again for the camera).
        /// </summary>
        public void EvaluateFor(Vector3 eye)
        {
            int state = InNightRoom(eye) ? 1 : 0;
            bool ambientOnly = state == 1 && AmbientOnly(eye);
            if (state == 1 && mainLight != null && !ambientOnly)
            {
                // every frame: leaving the shadow hall, BoulleeMirrorLight (70) restores its saved day light after us
                mainLight.color = moonColour;
                mainLight.intensity = moonIntensity;
                if (TimeNight && moonTravel.sqrMagnitude > 1e-6f)
                    mainLight.transform.rotation = Quaternion.LookRotation(moonTravel, Vector3.forward);
            }
            if (state == m_State) return;
            m_State = state;
            Shader.SetGlobalFloat(NightId, state);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = state == 1 ? ambientSky : m_Sky;
            RenderSettings.ambientEquatorColor = state == 1 ? ambientEquator : m_Equator;
            RenderSettings.ambientGroundColor = state == 1 ? ambientGround : m_Ground;
            bool lit = state == 1 && TimeNight;
            for (int i = 0; i < lamps.Length && i < m_LampColour.Length; i++)
                if (lamps[i] != null)
                {
                    lamps[i].color = lit ? lampNightColour : m_LampColour[i];
                    lamps[i].intensity = lit ? m_LampIntensity[i] * lampNightFactor : m_LampIntensity[i];
                }
            if (mainLight == null || ambientOnly) return;
            mainLight.color = state == 1 ? moonColour : m_LightColour;
            mainLight.intensity = state == 1 ? moonIntensity : m_LightIntensity;
            if (state == 0) mainLight.transform.rotation = m_LightRotation;
        }

        void OnDisable()
        {
            LevelTime.LevelChanged -= OnLevelTimeChanged;
            if (m_State == 1)
            {
                RenderSettings.ambientSkyColor = m_Sky;
                RenderSettings.ambientEquatorColor = m_Equator;
                RenderSettings.ambientGroundColor = m_Ground;
                if (mainLight != null)
                {
                    mainLight.color = m_LightColour;
                    mainLight.intensity = m_LightIntensity;
                    mainLight.transform.rotation = m_LightRotation;
                }
                for (int i = 0; i < lamps.Length && i < m_LampColour.Length; i++)
                    if (lamps[i] != null)
                    {
                        lamps[i].color = m_LampColour[i];
                        lamps[i].intensity = m_LampIntensity[i];
                    }
            }
            Shader.SetGlobalFloat(NightId, 0f);
            m_State = -1;
        }
    }
}
