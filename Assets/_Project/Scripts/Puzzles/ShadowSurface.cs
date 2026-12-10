using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3.3 one shadow surface at runtime: from its mirror's current step (and the boxes in its room, §3.1.8) it
    /// computes the solid cells (<see cref="ShadowSurfaceModel"/>), merges them into 0.3 m thick BoxColliders under its
    /// <c>Collision</c> child and writes the same cells into the mask texture its renderer's shader reads (R = solid,
    /// G = previewed step, B = chasm). Picture and floor come from one array, never from a shadow map.
    /// Built by the level generator (<c>ShadowBridgeBuilder</c>); the model is rebuilt from the level JSON at Awake.
    ///
    /// Continuous mirrors (Ch5_Mirror_Continuous_Amendment §1.3–4): <see cref="SetYaw"/> applies a yaw to cells,
    /// colliders and mask; while the crank turns, <see cref="ShowYaw"/> redraws only the mask (the picture follows the
    /// mirror, the floor stays as it was until the crank is released and <see cref="SetYaw"/> runs with the final yaw).
    /// </summary>
    [DefaultExecutionOrder(20)] // after MovableBody (10): sees this frame's box positions
    public class ShadowSurface : MonoBehaviour
    {
        public const float FloorThickness = 0.3f;
        public const string CollisionName = "Collision";
        public const string FloorPrefix = "ShadowFloor_";
        /// <summary>A box moving less than this does not recompute the surface.</summary>
        const float BoxMoveEpsilon = 0.005f;

        static readonly int MaskId = Shader.PropertyToID("_ShadowMask");
        static readonly int MaskRectId = Shader.PropertyToID("_ShadowMaskRect");
        static readonly int MaskSizeId = Shader.PropertyToID("_ShadowMaskSize");
        static readonly int LightSolidId = Shader.PropertyToID("_LightSolid");
        static readonly int PreviewOnId = Shader.PropertyToID("_PreviewOn");
        static readonly int PolysId = Shader.PropertyToID("_ShadowPolys");
        static readonly int PolyCountId = Shader.PropertyToID("_ShadowPolyCount");

        [SerializeField] string surfaceId;
        [SerializeField] Renderer surfaceRenderer;
        [SerializeField] Transform collisionRoot;
        [Tooltip("Pit depth-fog sheets: same mask (chasm cells only), their own material.")]
        [SerializeField] Renderer[] fogRenderers = new Renderer[0];

        public string Id => surfaceId;
        public ShadowSurfaceModel Model { get; private set; }
        /// <summary>The yaw the cells and colliders are at (NaN before the first set).</summary>
        public float Yaw { get; private set; } = float.NaN;
        /// <summary>The yaw the mask shows (differs from <see cref="Yaw"/> while the crank turns).</summary>
        public float ShownYaw { get; private set; } = float.NaN;
        /// <summary>Mask-only redraws while turning (tests, frame-time probes).</summary>
        public int MaskRedrawCount { get; private set; }
        /// <summary>Actual GPU uploads of the discrete cell mask texture (skips duplicate cell states).</summary>
        public int MaskUploadCount { get; private set; }
        /// <summary>Enabled floor colliders right now.</summary>
        public int ColliderCount { get; private set; }
        /// <summary>Recomputes so far (tests: a box push recomputes, an idle frame does not).</summary>
        public int RecomputeCount { get; private set; }
        public Texture2D Mask => m_Mask;
        public Renderer SurfaceRenderer => surfaceRenderer;
        /// <summary>Ch5 night §4.2: the surface exists at the current level time (always true in levels without a night).</summary>
        public bool IsPresent => Model == null || Model.PresentNow;
        /// <summary>
        /// Ch5 night §2.3: the surface exists but its mirror catches no light at the committed yaw — the whole surface is
        /// fog (no cell solid, nothing to stand on). Art reads this (and <see cref="ShownFog"/> while the crank turns).
        /// </summary>
        public bool IsFog => Model != null && Model.PresentNow && !float.IsNaN(Yaw) && !Model.HasLightAtYaw(Yaw);
        /// <summary>Fog at the yaw the picture shows (differs from <see cref="IsFog"/> while the crank turns).</summary>
        public bool ShownFog => Model != null && Model.PresentNow && !float.IsNaN(ShownYaw) && !Model.HasLightAtYaw(ShownYaw);
        /// <summary>The level time the surface is judged at (Day unless the night director set it).</summary>
        public TimeOfDay CurrentTime => Model != null ? Model.CurrentTime : TimeOfDay.Day;
        /// <summary>Raised after a time change re-evaluated the surface (art: presence / fog may have changed).</summary>
        public event System.Action<ShadowSurface> TimeApplied;

        bool[] m_Solid, m_Shown, m_UploadedMaskCells;
        Texture2D m_Mask;
        Color32[] m_Texels;
        // B2 fix: the shadow polygons of the mask's cells (Spatial/ShadowEdgeField), for the night slab's analytic edge
        Texture2D m_Polys;
        Color[] m_PolyTexels;
        int m_PolyCount;
        int m_UploadedPolyCount = -1;
        float m_UploadedPolyYaw = float.NaN;
        MaterialPropertyBlock m_Block;
        readonly List<BoxCollider> m_Colliders = new List<BoxCollider>();
        readonly List<(MovableBody body, Vector3 position)> m_Boxes = new List<(MovableBody, Vector3)>();
        RoomGraphManager m_Graph;

        /// <summary>Generator (edit mode): identity and the parts it built.</summary>
        public void Configure(string id, Renderer renderer, Transform collision, Renderer[] fog)
        {
            surfaceId = id;
            surfaceRenderer = renderer;
            collisionRoot = collision;
            fogRenderers = fog ?? new Renderer[0];
        }

        /// <summary>Runtime model from the level JSON (the same file the scene was generated from).</summary>
        public void Bind(LevelLayout level, RoomGraphManager graph)
        {
            ShadowSurfaceLayout layout = level.shadowSurfaces.Find(s => s.id == surfaceId);
            if (layout == null) throw new System.FormatException($"Level '{level.levelId}': no shadow surface '{surfaceId}'.");
            Model = new ShadowSurfaceModel(level, layout);
            m_Graph = graph;
            if (collisionRoot == null)
            {
                collisionRoot = new GameObject(CollisionName).transform;
                collisionRoot.SetParent(transform, false);
            }
            m_UploadedMaskCells = null; // a new texture: the next upload is real
            m_UploadedPolyCount = -1;
            m_Mask = new Texture2D(Model.Grid.Nx, Model.Grid.Nz, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = $"ShadowMask_{surfaceId}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            m_Block = new MaterialPropertyBlock();
            m_Polys = new Texture2D(Spatial.ShadowEdgeField.Width, Spatial.ShadowEdgeField.MaxPolygons, TextureFormat.RGBAFloat,
                mipChain: false, linear: true)
            {
                name = $"ShadowPolys_{surfaceId}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            m_PolyTexels = Spatial.ShadowEdgeField.NewTexels();
        }

        /// <summary>B2 fix: shadow polygons packed for the shader (0 = none: the mask-only edge). Tests.</summary>
        public int EdgePolygonCount => m_PolyCount;
        public Color[] EdgePolygonTexels => m_PolyTexels;

        /// <summary>Cells, colliders and mask at <paramref name="yaw"/>. Forces a recompute.</summary>
        public void SetYaw(float yaw)
        {
            Yaw = yaw;
            ShownYaw = yaw;
            m_Shown = null;
            Recompute();
        }

        /// <summary>
        /// While the crank turns: the mask shows <paramref name="yaw"/>; cells and colliders keep <see cref="Yaw"/>.
        /// Skips the work when the shown yaw moved less than <see cref="MirrorLayout.YawSample"/>.
        /// </summary>
        public void ShowYaw(float yaw, bool force = false)
        {
            if (Model == null) return;
            if (!force && !float.IsNaN(ShownYaw) && Mathf.Abs(yaw - ShownYaw) < MirrorLayout.YawSample - 1e-4f) return;
            ShownYaw = yaw;
            m_Shown = Model.SolidNow(yaw, BoxCasters());
            UploadMask();
            MaskRedrawCount++;
        }

        /// <summary>Walkable at <paramref name="world"/> (x / z) now: a platform or a solid cell.</summary>
        public bool IsSolidAt(Vector3 world) => Model != null && Model.IsSolidAt(m_Solid, world);

        public bool IsOnBridge(Vector3 feet) => Model != null && Model.PresentNow && Model.IsOnBridge(feet);

        /// <summary>
        /// Ch5 night: judges the surface at <paramref name="time"/> from now on (presence §4.2, the moon's reflection,
        /// fog §2.3) and recomputes cells, colliders, mask and look at once. Only the night director calls it.
        /// </summary>
        public void SetTime(TimeOfDay time)
        {
            if (Model == null) return;
            Model.CurrentTime = time;
            if (!float.IsNaN(Yaw)) Recompute();
            TimeApplied?.Invoke(this);
        }

        /// <summary>
        /// Zone_D_Night_MoonRelay §3.3: the well feeding this surface's mirror turned lit / dark; recomputes at once (the
        /// mirror system calls it, and raises <see cref="TimeApplied"/> so the art re-reads fog).
        /// </summary>
        public void SetWellLit(bool lit)
        {
            if (Model == null || Model.WellLit == lit) return;
            Model.WellLit = lit;
            if (!float.IsNaN(Yaw)) Recompute();
            TimeApplied?.Invoke(this);
        }

        void LateUpdate()
        {
            // §3.1.8: boxes are casters. A pushed box moves its shadow; recompute when one moved (cheap: only the
            // polygons' bounding boxes are rasterised).
            if (Model == null || float.IsNaN(Yaw)) return;
            if (BoxesMoved()) Recompute();
        }

        bool BoxesMoved()
        {
            int k = 0;
            foreach (MovableBody body in MovableBody.All)
            {
                if (body == null || !InMyRoom(body)) continue;
                if (k >= m_Boxes.Count || m_Boxes[k].body != body
                    || (m_Boxes[k].position - body.transform.position).sqrMagnitude > BoxMoveEpsilon * BoxMoveEpsilon) return true;
                k++;
            }
            return k != m_Boxes.Count;
        }

        bool InMyRoom(MovableBody body)
        {
            RoomShell room = body.Room;
            if (room == null && m_Graph != null) room = m_Graph.FindRoomContaining(body.transform.position);
            return room != null && room.RoomId == Model.RoomId;
        }

        List<(Vector3 center, Vector3 size)> BoxCasters()
        {
            var casters = new List<(Vector3, Vector3)>();
            foreach (MovableBody body in MovableBody.All)
                if (body != null && InMyRoom(body)) casters.Add((body.transform.position, Vector3.one * body.Size));
            return casters;
        }

        void Recompute()
        {
            m_Boxes.Clear();
            foreach (MovableBody body in MovableBody.All)
                if (body != null && InMyRoom(body)) m_Boxes.Add((body, body.transform.position));
            List<(Vector3 center, Vector3 size)> boxes = BoxCasters();
            m_Solid = Model.SolidNow(Yaw, boxes);
            if (m_Shown != null) m_Shown = Model.SolidNow(ShownYaw, boxes);
            RebuildColliders();
            // a full recompute (yaw set, time, a box moved) can move the shadow polygons and the light's solidity
            // without changing a cell: repack the polygons and re-feed the renderers (only ShowYaw skips duplicates)
            m_UploadedPolyCount = -1;
            m_UploadedMaskCells = null;
            UploadMask();
            RecomputeCount++;
        }

        void RebuildColliders()
        {
            var grid = Model.Grid;
            List<RectInt> rects = Spatial.ShadowBridgeMath.MergeRects(m_Solid, grid.Nx, grid.Nz);
            float c = grid.Cell;
            for (int k = 0; k < rects.Count; k++)
            {
                if (k == m_Colliders.Count)
                {
                    var go = new GameObject(FloorPrefix + k);
                    go.transform.SetParent(collisionRoot, false);
                    m_Colliders.Add(go.AddComponent<BoxCollider>());
                }
                BoxCollider box = m_Colliders[k];
                RectInt r = rects[k];
                // World-space placement: the surface object sits at the world origin of its room's frame (fixed rooms).
                box.transform.position = new Vector3(grid.X0 + (r.x + r.width * 0.5f) * c, Model.Y - FloorThickness * 0.5f,
                    grid.Z0 + (r.y + r.height * 0.5f) * c);
                box.transform.rotation = Quaternion.identity;
                box.size = new Vector3(r.width * c, FloorThickness, r.height * c);
                box.enabled = true;
            }
            for (int k = rects.Count; k < m_Colliders.Count; k++) m_Colliders[k].enabled = false;
            ColliderCount = rects.Count;
            Physics.SyncTransforms();
        }

        void UploadMask()
        {
            if (m_Mask == null || m_Solid == null) return;
            bool[] active = m_Shown ?? m_Solid;
            bool maskChanged = !CellsMatch(m_UploadedMaskCells, active);
            if (maskChanged)
            {
                if (m_UploadedMaskCells == null || m_UploadedMaskCells.Length != active.Length)
                    m_UploadedMaskCells = new bool[active.Length];
                System.Array.Copy(active, m_UploadedMaskCells, active.Length);
                m_Texels = Spatial.ShadowMask.Pack(Model.Grid, active, null, m_Texels);
                m_Mask.SetPixels32(m_Texels);
                m_Mask.Apply(updateMipmaps: false);
                MaskUploadCount++;
            }
            bool polyChanged = false;
            if (m_Polys != null)
            {
                // the same yaw, light and casters as the mask's cells (presentation only: never the colliders)
                float yaw = m_Shown != null ? ShownYaw : Yaw;
                int prevCount = m_PolyCount;
                bool yawUnchanged = !maskChanged && m_UploadedPolyCount >= 0
                    && ((float.IsNaN(yaw) && float.IsNaN(m_UploadedPolyYaw)) || (!float.IsNaN(yaw) && Mathf.Approximately(yaw, m_UploadedPolyYaw)));
                if (!yawUnchanged)
                {
                    m_PolyCount = Spatial.ShadowEdgeField.Pack(float.IsNaN(yaw) ? null : Model.ShadowsNow(yaw, BoxCasters()), Model.Grid.Cell, m_PolyTexels);
                    if (m_PolyCount > 0 || prevCount > 0 || m_UploadedPolyCount < 0)
                    {
                        m_Polys.SetPixels(m_PolyTexels);
                        m_Polys.Apply(updateMipmaps: false);
                        polyChanged = true;
                    }
                    m_UploadedPolyYaw = yaw;
                    m_UploadedPolyCount = m_PolyCount;
                }
            }
            if (maskChanged || polyChanged)
            {
                if (surfaceRenderer != null) Feed(surfaceRenderer, preview: false);
                foreach (Renderer fog in fogRenderers) if (fog != null) Feed(fog, preview: false);
            }
            ApplyTimeLook();
        }

        static bool CellsMatch(bool[] a, bool[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // Ch5 night look (greybox; the art line restyles it). Touched only once the surface has been judged at night or
        // is time-gated, so day-only levels keep their renderers exactly as generated.
        Material m_GridMaterial;
        static Material s_FogMaterial;
        bool m_TimeLookApplied;

        void ApplyTimeLook()
        {
            if (Model == null || (!m_TimeLookApplied && Model.CurrentTime == TimeOfDay.Day && Model.TimeText == Spatial.NightRules.BothSurface)) return;
            m_TimeLookApplied = true;
            bool present = Model.PresentNow;
            bool fog = present && !float.IsNaN(ShownYaw) && !Model.HasLightAtYaw(ShownYaw);
            if (surfaceRenderer != null)
            {
                surfaceRenderer.enabled = present;
                if (m_GridMaterial == null) m_GridMaterial = surfaceRenderer.sharedMaterial;
                Material wanted = fog ? FogMaterial() : m_GridMaterial;
                if (wanted != null && surfaceRenderer.sharedMaterial != wanted) surfaceRenderer.sharedMaterial = wanted;
            }
            foreach (Renderer r in fogRenderers) if (r != null) r.enabled = present;
        }

        /// <summary>§2.3 greybox fog: a faint cold grey, translucent, no grid.</summary>
        public static Material FogMaterial()
        {
            if (s_FogMaterial != null) return s_FogMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            var m = new Material(shader) { name = "MAT_Night_Fog_Greybox", renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent };
            m.SetColor("_BaseColor", new Color(0.72f, 0.78f, 0.86f, 0.22f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return s_FogMaterial = m;
        }

        void Feed(Renderer target, bool preview)
        {
            var grid = Model.Grid;
            target.GetPropertyBlock(m_Block);
            m_Block.SetTexture(MaskId, m_Mask);
            m_Block.SetVector(MaskRectId, new Vector4(grid.X0, grid.Z0, grid.Nx * grid.Cell, grid.Nz * grid.Cell));
            m_Block.SetVector(MaskSizeId, new Vector4(grid.Nx, grid.Nz, 1f / grid.Nx, 1f / grid.Nz));
            m_Block.SetFloat(LightSolidId, Model.LightIsSolid ? 1f : 0f);
            m_Block.SetFloat(PreviewOnId, preview ? 1f : 0f);
            if (m_Polys != null)
            {
                m_Block.SetTexture(PolysId, m_Polys);
                m_Block.SetFloat(PolyCountId, m_PolyCount);
            }
            target.SetPropertyBlock(m_Block);
        }

        void OnDestroy()
        {
            if (m_Mask != null) Destroy(m_Mask);
            if (m_Polys != null) Destroy(m_Polys);
        }
    }
}
