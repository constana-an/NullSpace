using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Rendering;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 5 Boullée through-view (A9, ArtBible/Ch5_A9_Plan.md P0): installs chapter 1's PartnerDoor
    /// <see cref="MembraneThroughView"/> for a level with compiled Boullée rooms, keeping the chapter's own membrane
    /// (SHD_Boullee_Membrane open state: the alabaster veil from a distance, clear within 1.6 m, see the shader), and the
    /// <see cref="BoulleeThroughViewRig"/> that captures each room in its own light and grade and gives the dome hall
    /// its real box. Runs after the night rig, the shadow hall and the door style (it needs their objects).
    /// Presentation only: scene objects, no collider, no gameplay data.
    /// </summary>
    public static class BoulleeThroughViewSetup
    {
        /// <summary>Cube edge: as chapters 1-4 (a film fills the screen at a crossing).</summary>
        public const int CubeSize = ArtLevelStyle.ThroughViewCubeSize;

        public static void Install(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (compiled.Count == 0 || ctx.Graph == null) return;
            var view = new GameObject(MembraneThroughView.ObjectName).AddComponent<MembraneThroughView>();
            view.Graph = ctx.Graph;
            view.Mode = MembraneThroughView.CaptureMode.PartnerDoor;
            view.CubeSize = CubeSize;
            view.RendererIndex = BoulleeLevelStyle.HallRenderer();   // the player camera's renderer (A15.2: no SSAO)

            bool anyNight = compiled.Values.Any(c => c.Manifest.night);
            var ids = new List<string>();
            var ev = new List<float>();
            var sat = new List<float>();
            var boxes = new List<Bounds>();
            foreach (var pair in compiled)
            {
                if (!ctx.Rooms.TryGetValue(pair.Key, out Transform root)) continue;
                ids.Add(pair.Key);
                ev.Add(ExposureOf(pair.Value.Manifest, anyNight));
                sat.Add(SaturationOf(pair.Value.Manifest, anyNight));
                // C5M: a room that scales / turns has no fixed art box (the rig falls back to the shell's current box)
                boxes.Add(pair.Value.Manifest.dynamic ? new Bounds() : ArtBox(root));
            }
            var rig = new GameObject(BoulleeThroughViewRig.ObjectName).AddComponent<BoulleeThroughViewRig>();
            // #64: every mirror hall's light (Level_C5_Monument has three), each evaluated for the capture point: a film
            // of a mirror hall is captured in that hall's mirror sun / moon, whichever hall it is. Only this scene's.
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            rig.Configure(view, ids.ToArray(), ev.ToArray(), sat.ToArray(), boxes.ToArray(),
                BoulleeLevelStyle.InScene<BoulleeNightLight>(scene).FirstOrDefault(),
                BoulleeLevelStyle.InScene<BoulleeMirrorLight>(scene).OrderBy(m => m.name, System.StringComparer.Ordinal)
                    .ThenBy(m => m.Hall.center.x).ThenBy(m => m.Hall.center.z).ToArray(),
                Object.FindObjectsByType<BoulleeDomeReveal>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID));
            var contrast = new float[ids.Count];
            var vignette = new float[ids.Count];
            for (int i = 0; i < ids.Count; i++)
                (contrast[i], vignette[i]) = GradeExtras(ctx.Rooms[ids[i]]);
            rig.ConfigureGradeExtras(contrast, vignette);
            InstallProbes(rig);
        }

        /// <summary>
        /// A10 (P1.4): the contrast and vignette the camera sees in a room: the level volume's, overridden by the room's
        /// own grade volume (the <see cref="BoulleeRoomGrade"/> whose bounds hold the room's centre).
        /// </summary>
        static (float contrast, float vignette) GradeExtras(Transform root)
        {
            var shell = root.GetComponent<RoomShell>();
            Vector3 centre = shell != null ? shell.PivotWorld : root.position;
            float con = 0f, vig = 0f;
            void Apply(UnityEngine.Rendering.VolumeProfile p)
            {
                if (p == null) return;
                if (p.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments c) && c.contrast.overrideState) con = c.contrast.value;
                if (p.TryGet(out UnityEngine.Rendering.Universal.Vignette v) && v.intensity.overrideState) vig = v.intensity.value;
            }
            foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v.GetComponent<BoulleeRoomGrade>() == null && v.isGlobal) Apply(v.sharedProfile);
            foreach (var g in Object.FindObjectsByType<BoulleeRoomGrade>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (g.Room.Contains(centre)) Apply(g.GetComponent<UnityEngine.Rendering.Volume>().sharedProfile);
            return (con, vig);
        }

        /// <summary>
        /// A10 (Ch5_A10_Plan P0.1): the room probes and the mirror probes become Custom probes filled at run time by
        /// <see cref="BoulleeProbeCapture"/> (real-time probes are off in the quality settings, so as Realtime / OnAwake they
        /// never rendered and everything polished reflected the sky). A mirror probe hides its mirror while it renders.
        /// </summary>
        static void InstallProbes(BoulleeThroughViewRig rig)
        {
            var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderBy(p => p.name, System.StringComparer.Ordinal).ThenBy(p => p.transform.position.x).ThenBy(p => p.transform.position.z)
                .ToArray();
            if (probes.Length == 0) return;
            var hide = new Transform[probes.Length];
            for (int i = 0; i < probes.Length; i++)
            {
                probes[i].mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
                if (probes[i].name.StartsWith("Mirror_")) hide[i] = probes[i].transform.parent;
            }
            var mirrors = Object.FindObjectsByType<MirrorController>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderBy(m => m.name, System.StringComparer.Ordinal).ToArray();
            var go = new GameObject(BoulleeProbeCapture.ObjectName);
            var capture = go.AddComponent<BoulleeProbeCapture>();
            capture.Configure(rig, probes, hide, mirrors);
            capture.RendererIndex = BoulleeLevelStyle.HallRenderer();
        }

        /// <summary>
        /// The room's grade exposure (EV), as <see cref="BoulleeLevelStyle"/> sets the per-room volumes up: in a night
        /// level the dome hall +0.9, the other night rooms 0, the sunlit shadow hall -0.35 (dusk); in a day level the hall
        /// +0.4; everything else the level grade's 0.
        /// </summary>
        public static float ExposureOf(BoulleeCompiledRoom.ManifestData m, bool nightLevel)
        {
            bool hall = m.sunTravel != null && m.sunTravel.sqrMagnitude > 1e-6f && m.report.oculus.r > 0f;
            if (nightLevel)
            {
                if (m.night) return hall ? BoulleeLevelStyle.NightHallExposure : BoulleeLevelStyle.NightRoomExposure;
                return m.realtimeSun ? BoulleeLevelStyle.DuskExposure : 0f;
            }
            return hall ? BoulleeLevelStyle.DayHallExposure : 0f;
        }

        /// <summary>The room's grade saturation as a factor: the night grades' -14 % in a night level's night rooms, 1 elsewhere.</summary>
        public static float SaturationOf(BoulleeCompiledRoom.ManifestData m, bool nightLevel) =>
            nightLevel && m.night ? 1f + BoulleeLevelStyle.NightSaturation / 100f : 1f;

        /// <summary>World bounds of the room's compiled art (the shell, plus the dome rings when the dome is split, plus a roof part).</summary>
        static Bounds ArtBox(Transform root)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            var b = new Bounds();
            bool any = false;
            if (geometry != null)
                foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name != BoulleeLevelStyle.ShellName && r.name != BoulleeLevelStyle.RoofName   // C5M N5: the sphere's upper half
                        && !r.name.StartsWith(BoulleeLevelStyle.DomeRingPrefix)) continue;
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
            return any ? b : new Bounds();
        }
    }
}
