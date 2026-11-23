using System.Collections.Generic;
using System.Linq;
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
            view.RendererIndex = -1;   // the player camera uses the pipeline's default renderer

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
                boxes.Add(ArtBox(root));
            }
            var rig = new GameObject(BoulleeThroughViewRig.ObjectName).AddComponent<BoulleeThroughViewRig>();
            rig.Configure(view, ids.ToArray(), ev.ToArray(), sat.ToArray(), boxes.ToArray(),
                Object.FindAnyObjectByType<BoulleeNightLight>(FindObjectsInactive.Include),
                Object.FindAnyObjectByType<BoulleeMirrorLight>(FindObjectsInactive.Include),
                Object.FindObjectsByType<BoulleeDomeReveal>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID));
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

        /// <summary>World bounds of the room's compiled art (the shell, plus the dome rings when the dome is split).</summary>
        static Bounds ArtBox(Transform root)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            var b = new Bounds();
            bool any = false;
            if (geometry != null)
                foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name != BoulleeLevelStyle.ShellName && !r.name.StartsWith(BoulleeLevelStyle.DomeRingPrefix)) continue;
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
            return any ? b : new Bounds();
        }
    }
}
