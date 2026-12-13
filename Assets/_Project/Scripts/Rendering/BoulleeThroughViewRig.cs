using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 Boullée through-view (A9, ArtBible/Ch5_A9_Plan.md P0): the chapter's connected membranes show the room
    /// on the other side, as in chapters 1-4 (<see cref="MembraneThroughView"/>, PartnerDoor), with three chapter
    /// specifics wired through the view's optional hooks:
    /// <list type="bullet">
    /// <item>each room is captured in its own light: around every capture the night rig (moon + night ambient) and the
    /// shadow hall's mirror sun are evaluated for the capture point, then for the camera again (night, mirror, night: the
    /// night rig re-applies the moon after the mirror light restores its saved day light, as it does every frame);</item>
    /// <item>each room keeps its own grade: a film gets its partner room's (<c>_ViewGrade</c>: exposure EV, saturation
    /// factor) and the camera's current one is the global <c>_BoulleeEyeGrade</c>; SHD_Boullee_Membrane scales the
    /// view by 2^(view - eye) and its saturation by view / eye, so the sunlit shadow hall seen from the night hall is
    /// neither burnt white nor greyed by the night grade, nor the night hall seen from the shadow hall a black hole;</item>
    /// <item>the dome hall's art reaches far above its 4 m gameplay box: the box projection uses the compiled shell's
    /// bounds; and a capture of the hall during the closing moment (A8) records its end state, never a half-closed
    /// dome (<see cref="BoulleeDomeReveal.BeginCapturePose"/>).</item>
    /// </list>
    /// Presentation only: no collider, nothing gameplay reads.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class BoulleeThroughViewRig : MonoBehaviour
    {
        public const string ObjectName = "BoulleeThroughViewRig";
        public static readonly int EyeGradeId = Shader.PropertyToID("_BoulleeEyeGrade");
        /// <summary>A14 (Ch5_A14_Plan P1.2): 1 while a film / probe capture renders. The shadow bridge drops its thin
        /// screen-space lines there (edge lip, contact band, preview dashes): at the cube's resolution they aliased into
        /// a jagged dark / blue rule that vanished in the swap frame.</summary>
        public static readonly int CapturingId = Shader.PropertyToID("_BoulleeCapturing");

        [SerializeField] MembraneThroughView view;
        [SerializeField] string[] roomIds = new string[0];
        [SerializeField] float[] roomEV = new float[0];
        [SerializeField] float[] roomSaturation = new float[0];
        [SerializeField] float[] roomContrast = new float[0];   // A10: URP contrast (-100..100) of the room's grade
        [SerializeField] float[] roomVignette = new float[0];   // A10: vignette intensity of the room's grade
        [SerializeField] Bounds[] roomBoxes = new Bounds[0];
        [SerializeField] BoulleeNightLight nightLight;
        [Tooltip("#64: every mirror hall's light; each film is captured in the light of the hall it shows")]
        [SerializeField] BoulleeMirrorLight[] mirrorLights = new BoulleeMirrorLight[0];
        [SerializeField] BoulleeDomeReveal[] domes = new BoulleeDomeReveal[0];
        [SerializeField] BoulleeHallVariant[] variants = new BoulleeHallVariant[0];   // C5M: day / night halls

        Vector4 m_Eye = new Vector4(0f, 1f, 1f, 0f);
        bool m_Capturing;

        public MembraneThroughView View => view;
        public BoulleeMirrorLight[] MirrorLights => mirrorLights;
        public BoulleeNightLight NightLight => nightLight;
        /// <summary>The camera's grade last frame (x = exposure EV, y = saturation factor).</summary>
        public Vector4 EyeGrade => m_Eye;
        /// <summary>The bloom intensity the player camera rendered with last frame (A11: tests that the room volumes keep
        /// the level's bloom).</summary>
        public float EyeBloom { get; private set; }

        public void Configure(MembraneThroughView through, string[] ids, float[] ev, float[] saturation, Bounds[] boxes,
            BoulleeNightLight night, BoulleeMirrorLight[] mirrors, BoulleeDomeReveal[] domeReveals)
        {
            view = through;
            roomIds = ids;
            roomEV = ev;
            roomSaturation = saturation;
            roomBoxes = boxes;
            roomContrast = new float[ids.Length];
            roomVignette = new float[ids.Length];
            nightLight = night;
            mirrorLights = mirrors ?? new BoulleeMirrorLight[0];
            domes = domeReveals;
        }

        /// <summary>A10 (Ch5_A10_Plan P1.4): each room's contrast and vignette, so the film at a crossing matches the
        /// room it shows in every part of the grade (the step after a night -> day crossing was contrast 10 -> 14 and
        /// vignette 0.3 -> 0.2).</summary>
        /// <summary>C5M: halls with a day and a night look: a capture through one of their doors shows the look that
        /// door leads into, and their grade follows the look.</summary>
        public void ConfigureVariants(BoulleeHallVariant[] hallVariants) => variants = hallVariants ?? new BoulleeHallVariant[0];

        public void ConfigureGradeExtras(float[] contrast, float[] vignette)
        {
            roomContrast = contrast;
            roomVignette = vignette;
        }

        int IndexOf(RoomShell room) => room != null ? System.Array.IndexOf(roomIds, room.RoomId) : -1;

        /// <summary>A room's grade: x = post exposure (EV, 0 without one), y = saturation factor (1 + saturation / 100),
        /// z = contrast factor (1 + contrast / 100), w = vignette intensity.</summary>
        public Vector4 GradeOf(RoomShell room)
        {
            if (room != null)
                foreach (BoulleeHallVariant v in variants)
                    if (v != null && v.Night && v.RoomId == room.RoomId) return v.NightGrade;
            int i = IndexOf(room);
            float ev = i >= 0 && i < roomEV.Length ? roomEV[i] : 0f;
            float sat = i >= 0 && i < roomSaturation.Length ? roomSaturation[i] : 1f;
            float con = i >= 0 && i < roomContrast.Length ? roomContrast[i] : 0f;
            float vig = i >= 0 && i < roomVignette.Length ? roomVignette[i] : 0f;
            return new Vector4(ev, sat, 1f + con / 100f, vig);
        }

        public Bounds BoxOf(RoomShell room)
        {
            int i = IndexOf(room);
            if (i >= 0 && i < roomBoxes.Length && roomBoxes[i].size.sqrMagnitude > 0f) return roomBoxes[i];
            Vector3 size = room.transform.rotation * room.Size;
            return new Bounds(room.PivotWorld, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
        }

        void Awake()
        {
            if (view == null) return;
            view.ViewGradeOf = GradeOf;
            view.ViewBoxOf = BoxOf;
        }

        void OnEnable()
        {
            MembraneThroughView.CaptureStarting += OnCaptureStarting;
            MembraneThroughView.CaptureEnded += OnCaptureEnded;
        }

        void OnDisable()
        {
            MembraneThroughView.CaptureStarting -= OnCaptureStarting;
            MembraneThroughView.CaptureEnded -= OnCaptureEnded;
            Shader.SetGlobalVector(EyeGradeId, new Vector4(0f, 1f, 1f, 0f));
            Shader.SetGlobalFloat(CapturingId, 0f);
        }

        void LateUpdate()
        {
            // the grade stack the player camera rendered with (global Boullée volumes, weights faded per room)
            VolumeStack stack = VolumeManager.instance.stack;
            ColorAdjustments colour = stack != null ? stack.GetComponent<ColorAdjustments>() : null;
            Vignette vignette = stack != null ? stack.GetComponent<Vignette>() : null;
            Bloom bloom = stack != null ? stack.GetComponent<Bloom>() : null;
            EyeBloom = bloom != null && bloom.active ? bloom.intensity.value : 0f;
            bool on = colour != null && colour.active;
            m_Eye = new Vector4(on ? colour.postExposure.value : 0f, on ? 1f + colour.saturation.value / 100f : 1f,
                on ? 1f + colour.contrast.value / 100f : 1f, vignette != null && vignette.active ? vignette.intensity.value : 0f);
            if (!m_Capturing) Shader.SetGlobalVector(EyeGradeId, m_Eye);
        }

        void OnCaptureStarting(RoomShell room, Vector3 position) => BeginCapture(room, position);
        void OnCaptureEnded(RoomShell room) => EndCapture(room);

        /// <summary>
        /// Sets the scene up for a capture of <paramref name="room"/> from <paramref name="position"/> (the light rigs for
        /// that room, the dome's end state, that room's eye grade); <see cref="EndCapture"/> restores the camera's.
        /// Used around the through-view's captures and the chapter's reflection probes (<see cref="BoulleeProbeCapture"/>).
        /// </summary>
        public void BeginCapture(RoomShell room, Vector3 position)
        {
            m_Capturing = true;
            Shader.SetGlobalFloat(CapturingId, 1f);
            foreach (BoulleeHallVariant v in variants) if (v != null) v.BeginCapturePose(room, position);
            // the capture point is on the door's centre plane, outside the room's interior bounds the light rigs test:
            // evaluate them just inside the captured room
            Evaluate(room != null ? Inside(room, position) : position);
            foreach (BoulleeDomeReveal d in domes) if (d != null) d.BeginCapturePose(room, position);
            // films inside the captured room show their partners relative to that room's exposure
            Shader.SetGlobalVector(EyeGradeId, room != null ? GradeOf(room) : m_Eye);
        }

        public void EndCapture(RoomShell room)
        {
            // A door can look into a different time of day. Restore the player's hall first:
            // EndCapturePose reads NightLook to select the sky, ring clips and light for this very frame.
            foreach (BoulleeHallVariant v in variants) if (v != null) v.EndCapturePose();
            foreach (BoulleeDomeReveal d in domes) if (d != null) d.EndCapturePose();
            Camera cam = Camera.main;
            if (cam != null) Evaluate(cam.transform.position);
            Shader.SetGlobalVector(EyeGradeId, m_Eye);
            Shader.SetGlobalFloat(CapturingId, 0f);
            m_Capturing = false;
        }

        static Vector3 Inside(RoomShell room, Vector3 p)
        {
            Vector3 size = room.transform.rotation * room.Size;
            var b = new Bounds(room.PivotWorld, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) - Vector3.one * 0.3f);
            return b.ClosestPoint(p);
        }

        void Evaluate(Vector3 eye)
        {
            if (nightLight != null) nightLight.EvaluateFor(eye);
            // #64: every hall's mirror light; the one whose hall holds the point takes the main light (the others put
            // back / hand over what they held, BoulleeMirrorLight)
            foreach (BoulleeMirrorLight m in mirrorLights) if (m != null) m.EvaluateFor(eye);
            if (nightLight != null) nightLight.EvaluateFor(eye);
        }
    }
}
