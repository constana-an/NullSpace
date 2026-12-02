using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// C5M (Level_C5_Monument H1, user decision 2026-11-25): a hall with a day look and a night look, chosen by the door
    /// the camera came in through. Entering through a "night" door (H1: the crypt door Socket_H1_D) shows the night
    /// shell (a second compiled bake, <c>Room_H1@Night</c>), the night grade, a cool sun shaft and beam, and the mirror
    /// reflects moonlight; any other door shows the day look. Nothing changes while the camera stays inside. A capture
    /// of the hall through one of its doors (through-view films) shows the look that door leads into; any other capture
    /// (reflection probes) keeps the current look. Presentation only: gameplay (the sun, the mirror's light path, the
    /// shadow surfaces) is the same in both looks; no collider.
    /// Ch5_Night_Amendment §1.7: in a level with a night (<see cref="LevelTime.Level"/> installed) the look simply
    /// follows <see cref="LevelTime.LevelCurrent"/> / <see cref="LevelTime.LevelChanged"/> (the gameplay owns the
    /// switch); the door judgement above is only the fallback for levels without one (the Boullée sandboxes).
    /// </summary>
    [DefaultExecutionOrder(50)]   // before the night light (60), the mirror light (70) and the room grades (80)
    public sealed class BoulleeHallVariant : MonoBehaviour
    {
        public const string ObjectName = "BoulleeHallVariant";
        /// <summary>How close the camera / a capture point must be to a door opening's centre to count as "came
        /// through it" (a seamless crossing puts the camera on the door's centre plane).</summary>
        public const float DoorReach = 2.5f;

        [SerializeField] RoomShell room;
        [SerializeField] Bounds hall;
        [SerializeField] Renderer[] dayParts = new Renderer[0];
        [SerializeField] Renderer[] nightParts = new Renderer[0];
        [SerializeField] GameObject dayGrade;
        [SerializeField] GameObject nightGrade;
        [SerializeField] Vector4 nightGradeValue = new Vector4(0f, 1f, 1f, 0f);
        [SerializeField] Vector3[] doors = new Vector3[0];     // opening centres (world; the hall never rotates)
        [SerializeField] bool[] doorNight = new bool[0];
        [SerializeField] Renderer[] tinted = new Renderer[0];      // sun shaft, reflected beam (own material instances)
        [SerializeField] string[] tintProperty = new string[0];
        [SerializeField] Color[] tintDay = new Color[0];
        [SerializeField] Color[] tintNight = new Color[0];
        [SerializeField] BoulleeMirrorLight mirrorLight;
        [SerializeField] Color mirrorNightColour = new Color(0.62f, 0.72f, 1f);
        [SerializeField] float mirrorNightIntensity = 0.6f;
        [SerializeField] BoulleeNightLight nightLight;
        [SerializeField] BoulleeProbeCapture probes;
        [Tooltip("C5M: at night the night light leaves the main light to this hall (its mirror light); off for halls without one")]
        [SerializeField] bool ambientOnlyNight = true;
        [Header("C5M: gameplay renderers that draw a baked part (Stone_ blocks, Conceal_ infills): mesh + material per look")]
        [SerializeField] MeshFilter[] swapFilters = new MeshFilter[0];
        [SerializeField] Mesh[] swapDayMesh = new Mesh[0];
        [SerializeField] Mesh[] swapNightMesh = new Mesh[0];
        [SerializeField] Material[] swapDayMaterial = new Material[0];
        [SerializeField] Material[] swapNightMaterial = new Material[0];

        Material[] m_Tints = new Material[0];
        Color m_MirrorDayColour;
        float m_MirrorDayIntensity;
        bool m_Night, m_Applied, m_WasInside, m_CaptureSaved, m_SavedNight;
        Camera m_Camera;

        public bool Night => m_Night;
        public BoulleeMirrorLight MirrorLight => mirrorLight;
        /// <summary>Whether the night light leaves the main light to this hall at night (only with a mirror light, #64).</summary>
        public bool AmbientOnlyNight => ambientOnlyNight && mirrorLight != null;
        public string RoomId => room != null ? room.RoomId : null;
        public Bounds Hall => hall;
        /// <summary>The night grade for the through-view (x = EV, y = saturation, z = contrast factors, w = vignette).</summary>
        public Vector4 NightGrade => nightGradeValue;

        public void Configure(RoomShell shell, Bounds bounds, Renderer[] day, Renderer[] night, GameObject dayVolume,
            GameObject nightVolume, Vector4 nightGradeValues, Vector3[] doorCentres, bool[] nightDoors)
        {
            room = shell;
            hall = bounds;
            dayParts = day;
            nightParts = night;
            dayGrade = dayVolume;
            nightGrade = nightVolume;
            nightGradeValue = nightGradeValues;
            doors = doorCentres;
            doorNight = nightDoors;
        }

        public void ConfigureTints(Renderer[] renderers, string[] properties, Color[] day, Color[] night)
        {
            tinted = renderers;
            tintProperty = properties;
            tintDay = day;
            tintNight = night;
        }

        /// <summary>
        /// C5M: renderers that stay the same object in both looks (a fixture block, a concealed door's infill: other code
        /// finds them by name and hides them) but draw the look's own baked mesh and material. The day pair is what the
        /// renderer has now.
        /// </summary>
        public void ConfigureSwaps(MeshFilter[] filters, Mesh[] nightMeshes, Material[] nightMaterials)
        {
            swapFilters = filters ?? new MeshFilter[0];
            swapNightMesh = nightMeshes ?? new Mesh[0];
            swapNightMaterial = nightMaterials ?? new Material[0];
            swapDayMesh = new Mesh[swapFilters.Length];
            swapDayMaterial = new Material[swapFilters.Length];
            for (int i = 0; i < swapFilters.Length; i++)
            {
                swapDayMesh[i] = swapFilters[i].sharedMesh;
                swapDayMaterial[i] = swapFilters[i].GetComponent<Renderer>().sharedMaterial;
            }
        }

        public int SwapCount => swapFilters.Length;

        public void ConfigureLights(BoulleeMirrorLight mirror, Color nightColour, float nightIntensity, BoulleeNightLight night,
            BoulleeProbeCapture probeCapture)
        {
            mirrorLight = mirror;
            mirrorNightColour = nightColour;
            mirrorNightIntensity = nightIntensity;
            nightLight = night;
            probes = probeCapture;
        }

        /// <summary>C5M: false for a look without a mirror light (a run-time room, or a static night look with no mirror
        /// hall: S1, W1, W2, E1, D3): the night light keeps the moon there (#64).</summary>
        public void ConfigureAmbientOnly(bool on) => ambientOnlyNight = on;

        void Awake()
        {
            if (mirrorLight != null)
            {
                m_MirrorDayColour = mirrorLight.Colour;
                m_MirrorDayIntensity = mirrorLight.Intensity;
            }
            if (nightLight != null && AmbientOnlyNight) nightLight.AmbientOnlyNight += InNightHall;
            m_Tints = new Material[tinted.Length];
            for (int i = 0; i < tinted.Length; i++) m_Tints[i] = tinted[i] != null ? tinted[i].material : null;
            Apply(LevelTime.Level != null && LevelTime.LevelCurrent == TimeOfDay.Night);
            LevelTime.LevelChanged += OnLevelTimeChanged;
        }

        void OnDestroy()
        {
            LevelTime.LevelChanged -= OnLevelTimeChanged;
            if (nightLight != null && AmbientOnlyNight) nightLight.AmbientOnlyNight -= InNightHall;
            if (m_Applied) Apply(false);
        }

        bool InNightHall(Vector3 p) => m_Night && hall.Contains(p);

        void OnLevelTimeChanged(TimeOfDay time)
        {
            if (ForceNightRoom != null && ForceNightRoom == RoomId) return;
            SetNight(time == TimeOfDay.Night);
        }

        /// <summary>True when the level's time drives the look (a level with a night).</summary>
        public static bool LevelTimeDriven => LevelTime.Level != null;

        /// <summary>Whether any of this hall's doors leads into the night look (the time-switch hall, H1).</summary>
        bool HasNightDoor
        {
            get
            {
                foreach (bool n in doorNight) if (n) return true;
                return false;
            }
        }

        /// <summary>Preview / capture hook (AgentScripts, art review): forces the night look of the named room until
        /// cleared. Interim until the gameplay line's global level time drives the looks (Ch5_Night_Amendment §1.7).</summary>
        public static string ForceNightRoom;

        void Update()
        {
            if (ForceNightRoom != null)
            {
                if (ForceNightRoom == RoomId) { SetNight(true); return; }
            }
            if (LevelTimeDriven)
            {
                // the event is the switch; this only catches an install after Awake (scene load order)
                SetNight(LevelTime.LevelCurrent == TimeOfDay.Night);
                return;
            }
            if (m_Camera == null) m_Camera = Camera.main;
            if (m_Camera == null) return;
            Vector3 eye = m_Camera.transform.position;
            bool inside = hall.Contains(eye);
            if (inside && !m_WasInside)
            {
                // through a door: that door's look; anything else (a respawn, a teleport) keeps the current one
                bool? night = NightDoorNear(eye);
                if (night.HasValue) SetNight(night.Value);
            }
            m_WasInside = inside;
        }

        /// <summary>Night / day by the nearest door within <see cref="DoorReach"/> of <paramref name="p"/>; null when
        /// no door is that close (a respawn or a capture from inside keeps the current look).</summary>
        public bool? NightDoorNear(Vector3 p)
        {
            int best = -1;
            float bestD = DoorReach;
            for (int i = 0; i < doors.Length; i++)
            {
                float d = Vector3.Distance(doors[i], p);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best >= 0 && best < doorNight.Length ? doorNight[best] : (bool?)null;
        }

        /// <summary>Switches the look (the probes of the hall are captured again for it).</summary>
        public void SetNight(bool night)
        {
            if (m_Applied && night == m_Night) return;
            Apply(night);
            if (probes != null && room != null) probes.MarkRoom(room);
        }

        void Apply(bool night)
        {
            m_Night = night;
            m_Applied = true;
            foreach (Renderer r in dayParts) if (r != null) r.enabled = !night;
            foreach (Renderer r in nightParts) if (r != null) r.enabled = night;
            if (dayGrade != null) dayGrade.SetActive(!night);
            if (nightGrade != null) nightGrade.SetActive(night);
            for (int i = 0; i < swapFilters.Length; i++)
            {
                if (swapFilters[i] == null) continue;
                swapFilters[i].sharedMesh = night ? swapNightMesh[i] : swapDayMesh[i];
                if (swapFilters[i].TryGetComponent(out Renderer sr)) sr.sharedMaterial = night ? swapNightMaterial[i] : swapDayMaterial[i];
            }
            for (int i = 0; i < m_Tints.Length; i++)
                if (m_Tints[i] != null && i < tintProperty.Length)
                    m_Tints[i].SetColor(tintProperty[i], night ? tintNight[i] : tintDay[i]);
            if (mirrorLight != null)
                mirrorLight.SetLook(night ? mirrorNightColour : m_MirrorDayColour, night ? mirrorNightIntensity : m_MirrorDayIntensity);
        }

        /// <summary>Through-view / probe capture of <paramref name="captured"/> from <paramref name="position"/>: a
        /// capture through one of this hall's doors shows the look that door leads into.</summary>
        public void BeginCapturePose(RoomShell captured, Vector3 position)
        {
            if (captured != room || room == null) return;
            bool? night = NightDoorNear(position);
            if (night == null) return;
            // level time: only the time-switch hall looks different through its doors (arriving there sets the
            // time); any other hall is filmed in the level's current time
            if (LevelTimeDriven && !HasNightDoor) return;
            m_SavedNight = m_Night;
            m_CaptureSaved = true;
            if (night.Value != m_Night) Apply(night.Value);
        }

        public void EndCapturePose()
        {
            if (!m_CaptureSaved) return;
            m_CaptureSaved = false;
            if (m_SavedNight != m_Night) Apply(m_SavedNight);
        }
    }
}
