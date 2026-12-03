using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 5 round 3 (c5-look2-r3, 2026-11-30; user: the S3 before / after "is the clearest thing in the chapter, make
    /// every bridge say it"): one three-state language for all of the chapter's bridges (Art/Shaders/BoulleeBridgeState.hlsl).
    /// <list type="bullet">
    /// <item>every bridge figure (S3, W2 incl. the timed F_W4, the night bridges of S1 / H1 / D2 / N5): its paint is the
    /// broken preview (SHD_Boullee_AnamorphPaint <c>_Broken</c> through <see cref="BoulleePaintLook"/>), its stone tread
    /// the bridge in force, and <see cref="BoulleeBridgeState"/> lights the joins once it is real;</item>
    /// <item>every shadow / light surface (H1's shadow bridge, D2's gold band, N5's slabs): <see cref="BoulleeBridgeState"/>
    /// feeds SHD_Boullee_ShadowSurface which cells join two banks: anything else is fragments, the span joins with a
    /// light at the banks.</item>
    /// </list>
    /// Each bridge keeps its own stone / light; only the join colour is chosen per room. Renderers, materials and
    /// presentation components only: no collider, no gameplay data (fingerprint Collision/ lines unchanged).
    /// F_W1 keeps the mineral inlay trial (BoulleeInlayLook) as its paint.
    /// </summary>
    public static class BoulleeBridgeStateStyle
    {
        /// <summary>Join light per room (day, night), linear before exposure: warm white where "glowing = walkable" by day,
        /// D2's gold, moon-white at night and in N5.</summary>
        public static readonly Color WarmJoin = new Color(1.5f, 1.15f, 0.7f), GoldJoin = new Color(1.7f, 1.2f, 0.45f),
            MoonJoin = new Color(0.85f, 1.0f, 1.4f);

        /// <summary>The broken preview's paint (every bridge figure but the soft-paint ones, which keep their values).</summary>
        public const float PaintCore = 0.45f, PaintFarDim = 0.6f;

        public static (Color day, Color night) JoinColours(string roomId) => roomId switch
        {
            "Room_D2" => (GoldJoin, GoldJoin),
            "Room_N5" => (MoonJoin, MoonJoin),
            _ => (WarmJoin, MoonJoin),
        };

        public static void Decorate(LevelBuildContext ctx)
        {
            LevelLayout level = ctx.Level;
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            int figures = 0, paints = 0, surfaces = 0, doors = 0;
            if (level.figures != null && level.figures.Count > 0)
            {
                var byId = Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(f => f.gameObject.scene == scene).ToDictionary(f => f.Id);
                var visuals = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(r => r.gameObject.scene == scene && r.name.StartsWith(AnamorphGameplayBuilder.BridgePrefix, System.StringComparison.Ordinal)
                                && r.name.EndsWith("_Visual", System.StringComparison.Ordinal))
                    .ToDictionary(r => r.name);
                foreach (FigureLayout f in level.figures)
                {
                    if (f.IsDoor && byId.TryGetValue(f.id, out AnamorphFigure door) && SettledDoorPaint(f, door)) doors++;
                    if (!f.IsBridge || !byId.TryGetValue(f.id, out AnamorphFigure fig)) continue;
                    if (!visuals.TryGetValue($"{AnamorphGameplayBuilder.BridgePrefix}{f.id}_Visual", out MeshRenderer tread)) continue;
                    string room = level.FigureRoomId(f);
                    (Color day, Color night) = JoinColours(room);
                    BoulleeBridgeState state = fig.GetComponent<BoulleeBridgeState>() ?? fig.gameObject.AddComponent<BoulleeBridgeState>();
                    state.ConfigureFigure(fig, new Renderer[] { tread }, day, night);
                    figures++;
                    if (BrokenPaint(level, f, fig)) paints++;
                }
            }
            foreach (ShadowSurface s in Object.FindObjectsByType<ShadowSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (s.gameObject.scene != scene) continue;
                ShadowSurfaceLayout layout = level.shadowSurfaces?.FirstOrDefault(x => x.id == s.Id);
                if (layout == null) continue;
                (Color day, Color night) = JoinColours(layout.roomId);
                if (layout.IsLightRule && layout.roomId != "Room_N5") day = GoldJoin;
                BoulleeBridgeState state = s.GetComponent<BoulleeBridgeState>() ?? s.gameObject.AddComponent<BoulleeBridgeState>();
                state.ConfigureSurface(s, day, night);
                surfaces++;
            }
            if (figures + surfaces > 0)
                Debug.Log($"[BoulleeBridgeStateStyle] {level.levelId}: three-state bridges: {figures} figure bridge(s) " +
                          $"({paints} broken preview paint(s)), {surfaces} shadow / light surface(s), {doors} door figure(s) with a settled trace");
        }

        /// <summary>c5-bridge-flush: a door figure keeps its own paint until it is real, then the paint settles into the same
        /// faint pale-grey (limestone) trace as the bridges (SHD_Boullee_AnamorphPaint, <c>_Plain</c>: no bridge lines).</summary>
        static bool SettledDoorPaint(FigureLayout f, AnamorphFigure fig)
        {
            if (fig.GetComponent<BoulleePaintLook>() != null || fig.GetComponent<BoulleeInlayLook>() != null) return false;
            if (Shader.Find(BoulleeLevelStyle.AnamorphPaintShader) == null) return false;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}AnamorphPaintSettled_{f.id}", BoulleeLevelStyle.AnamorphPaintShader);
            mat.CopyPropertiesFromMaterial(new Material(mat.shader));
            mat.SetVector("_Eye", f.eye);
            mat.SetFloat("_Plain", 1f);
            EditorUtility.SetDirty(mat);
            fig.gameObject.AddComponent<BoulleePaintLook>().Configure(mat, onlyWhenReal: true);
            return true;
        }

        /// <summary>The figure's paint as the broken preview: the soft-paint figure's own material gets _Broken; any other
        /// bridge figure (but an inlay trial) gets a broken-paint material of its own.</summary>
        static bool BrokenPaint(LevelLayout level, FigureLayout f, AnamorphFigure fig)
        {
            if (fig.GetComponent<BoulleeInlayLook>() != null)
            {
                fig.GetComponent<BoulleeBridgeState>().ConfigureInlay();
                return true;
            }
            BoulleePaintLook look = fig.GetComponent<BoulleePaintLook>();
            if (look != null && look.Material != null)
            {
                look.Material.SetFloat("_Broken", 1f);
                EditorUtility.SetDirty(look.Material);
                return true;
            }
            if (Shader.Find(BoulleeLevelStyle.AnamorphPaintShader) == null) return false;
            Vector3 along = f.to - f.from;
            Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
            float planks = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / AnamorphGameplayBuilder.PlankStep));
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}AnamorphPaintBroken_{f.id}", BoulleeLevelStyle.AnamorphPaintShader);
            mat.CopyPropertiesFromMaterial(new Material(mat.shader));
            mat.SetVector("_Eye", f.eye);
            mat.SetVector("_From", f.from);
            mat.SetVector("_Along", along);
            mat.SetVector("_Side", side);
            mat.SetVector("_Bridge", new Vector4(f.width, AnamorphGameplayBuilder.BridgeBar, planks, 0f));
            mat.SetFloat("_Core", PaintCore);
            mat.SetFloat("_Fill", 0f);
            mat.SetFloat("_FarDim", PaintFarDim);
            mat.SetFloat("_Broken", 1f);
            EditorUtility.SetDirty(mat);
            look = fig.gameObject.AddComponent<BoulleePaintLook>();
            look.Configure(mat);
            return true;
        }
    }
}
