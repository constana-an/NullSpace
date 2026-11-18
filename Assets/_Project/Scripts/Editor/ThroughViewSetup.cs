using NullSpace.Rendering;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Through-view films for the chapter 3 (Comic_v2) and chapter 4 (School_v1) styles, reusing chapter 1's Art_v2
    /// mechanism (<see cref="MembraneThroughView"/> in PartnerDoor mode + SHD_MembraneView): a connected, passable film
    /// shows the partner room, veiled in the chapter's film colour from a distance, clear within
    /// <see cref="Look.ClearNear"/> of the door so the seamless crossing lines up with the real room. Only the open film
    /// changes; the sealed / offline films and the door dressing (comic swing leaves + pale-cyan rim, school pocket
    /// leaves + warm-white film) are each style's own. Presentation only: a material and one scene object, no collider.
    /// </summary>
    public static class ThroughViewSetup
    {
        /// <summary>Film look per style (SHD_MembraneView properties).</summary>
        public struct Look
        {
            public Color Film, Edge, Ring;
            public float See, Tint, ClearNear, ClearFar, EdgeGlow, EdgeWidth, Sheen, Exposure;
            /// <summary>0 = glow edge (chapters 1, 2, 4), 1 = flat rim band + ring line (chapter 3 comic).</summary>
            public int EdgeMode;
        }

        /// <summary>Chapter 3: the comic film's pale-cyan rim with its ring, white core as the veil.</summary>
        public static Look Comic => new Look
        {
            Film = ComicLevelStyle.MembraneCore, Edge = ComicLevelStyle.MembraneRim, Ring = ComicLevelStyle.MembraneRing,
            See = 0.6f, Tint = 0.25f, ClearNear = 1.6f, ClearFar = 5f, EdgeGlow = 0f, EdgeWidth = 0.32f, Sheen = 0.15f,
            Exposure = 1f, EdgeMode = 1,
        };

        /// <summary>Chapter 4: the warm-white film as a soft veil with a warm-white glowing edge.</summary>
        public static Look School => new Look
        {
            Film = SchoolFilm, Edge = SchoolFilm, Ring = SchoolFilm,
            See = 0.6f, Tint = 0.3f, ClearNear = 1.6f, ClearFar = 5f, EdgeGlow = 1.2f, EdgeWidth = 0.08f, Sheen = 0.2f,
            Exposure = 1f, EdgeMode = 0,
        };

        /// <summary>= SchoolObjects' open film colour (warm white).</summary>
        public static readonly Color SchoolFilm = new Color(1f, 0.965f, 0.86f);

        /// <summary>Cube edge: as chapter 1 (a film fills the screen at a crossing).</summary>
        public const int CubeSize = ArtLevelStyle.ThroughViewCubeSize;

        /// <summary>SHD_MembraneView material <paramref name="name"/> with <paramref name="look"/>.</summary>
        public static Material Material(string name, Look look)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(name, ArtLevelStyle.MembraneViewShader);
            mat.SetColor("_BaseColor", look.Film);
            mat.SetColor("_EdgeColor", look.Edge);
            mat.SetColor("_RingColor", look.Ring);
            mat.SetFloat("_See", look.See);
            mat.SetFloat("_Tint", look.Tint);
            mat.SetFloat("_ClearNear", look.ClearNear);
            mat.SetFloat("_ClearFar", look.ClearFar);
            mat.SetFloat("_EdgeGlow", look.EdgeGlow);
            mat.SetFloat("_EdgeWidth", look.EdgeWidth);
            mat.SetFloat("_Sheen", look.Sheen);
            mat.SetFloat("_ViewExposure", look.Exposure);
            mat.SetFloat("_EdgeMode", look.EdgeMode);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Open films use <paramref name="open"/>; adds the scene's <see cref="MembraneThroughView"/> (PartnerDoor),
        /// capturing with the player camera's renderer <paramref name="rendererIndex"/> (-1 = pipeline default).
        /// </summary>
        public static MembraneThroughView Install(LevelBuildContext ctx, Material open, int rendererIndex)
        {
            ctx.Graph.MembraneOpen = open;
            var view = new GameObject(MembraneThroughView.ObjectName).AddComponent<MembraneThroughView>();
            view.Graph = ctx.Graph;
            view.Mode = MembraneThroughView.CaptureMode.PartnerDoor;
            view.CubeSize = CubeSize;
            view.RendererIndex = rendererIndex;
            return view;
        }
    }
}
