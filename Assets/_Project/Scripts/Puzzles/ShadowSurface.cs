using System.Collections.Generic;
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

        [SerializeField] string surfaceId;
        [SerializeField] Renderer surfaceRenderer;
        [SerializeField] Transform collisionRoot;
        [Tooltip("Pit depth-fog sheets: same mask (chasm cells only), their own material.")]
        [SerializeField] Renderer[] fogRenderers = new Renderer[0];

        public string Id => surfaceId;
        public ShadowSurfaceModel Model { get; private set; }
        public int Step { get; private set; } = -1;
        public int PreviewStep { get; private set; } = -1;
        /// <summary>Continuous mirrors: the yaw the cells and colliders are at (NaN for a stepped mirror / before the first set).</summary>
        public float Yaw { get; private set; } = float.NaN;
        /// <summary>Continuous mirrors: the yaw the mask shows (differs from <see cref="Yaw"/> while the crank turns).</summary>
        public float ShownYaw { get; private set; } = float.NaN;
        /// <summary>Mask-only redraws while turning (tests, frame-time probes).</summary>
        public int MaskRedrawCount { get; private set; }
        /// <summary>Enabled floor colliders right now.</summary>
        public int ColliderCount { get; private set; }
        /// <summary>Recomputes so far (tests: a box push recomputes, an idle frame does not).</summary>
        public int RecomputeCount { get; private set; }
        public Texture2D Mask => m_Mask;
        public Renderer SurfaceRenderer => surfaceRenderer;

        bool[] m_Solid, m_Preview, m_Shown;
        Texture2D m_Mask;
        Color32[] m_Texels;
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
            m_Mask = new Texture2D(Model.Grid.Nx, Model.Grid.Nz, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = $"ShadowMask_{surfaceId}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            m_Block = new MaterialPropertyBlock();
        }

        /// <summary>Shows step <paramref name="step"/>: cells, colliders, mask. Forces a recompute.</summary>
        public void SetStep(int step)
        {
            Step = step;
            Recompute();
        }

        /// <summary>Continuous: cells, colliders and mask at <paramref name="yaw"/>. Forces a recompute.</summary>
        public void SetYaw(float yaw)
        {
            Yaw = yaw;
            ShownYaw = yaw;
            m_Shown = null;
            Recompute();
        }

        /// <summary>
        /// Continuous, while the crank turns: the mask shows <paramref name="yaw"/>; cells and colliders keep
        /// <see cref="Yaw"/>. Skips the work when the shown yaw moved less than <see cref="MirrorLayout.YawSample"/>.
        /// </summary>
        public void ShowYaw(float yaw, bool force = false)
        {
            if (Model == null) return;
            if (!force && !float.IsNaN(ShownYaw) && Mathf.Abs(yaw - ShownYaw) < MirrorLayout.YawSample - 1e-4f) return;
            ShownYaw = yaw;
            m_Shown = Model.SolidAtYaw(yaw, BoxCasters());
            UploadMask();
            MaskRedrawCount++;
        }

        /// <summary>§3.1.6: outlines step <paramref name="step"/> in the mask without touching the floor; −1 hides it.</summary>
        public void SetPreview(int step)
        {
            if (PreviewStep == step) return;
            PreviewStep = step;
            m_Preview = step >= 0 ? Model.Solid(step, BoxCasters()) : null;
            UploadMask();
        }

        /// <summary>Walkable at <paramref name="world"/> (x / z) now: a platform or a solid cell.</summary>
        public bool IsSolidAt(Vector3 world) => Model != null && Model.IsSolidAt(m_Solid, world);

        /// <summary>Walkable at <paramref name="world"/> in step <paramref name="step"/> with the boxes where they are.</summary>
        public bool IsSolidAt(Vector3 world, int step) => Model != null && Model.IsSolidAt(Model.Solid(step, BoxCasters()), world);

        public bool IsOnBridge(Vector3 feet) => Model != null && Model.IsOnBridge(feet);

        void LateUpdate()
        {
            // §3.1.8: boxes are casters. A pushed box moves its shadow; recompute when one moved (cheap: only the
            // polygons' bounding boxes are rasterised).
            if (Model == null || (Step < 0 && float.IsNaN(Yaw))) return;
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
            m_Solid = Model.IsContinuous ? Model.SolidAtYaw(Yaw, boxes) : Model.Solid(Step, boxes);
            if (PreviewStep >= 0) m_Preview = Model.Solid(PreviewStep, boxes);
            if (m_Shown != null && Model.IsContinuous) m_Shown = Model.SolidAtYaw(ShownYaw, boxes);
            RebuildColliders();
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
            m_Texels = Spatial.ShadowMask.Pack(Model.Grid, m_Shown ?? m_Solid, m_Preview, m_Texels);
            m_Mask.SetPixels32(m_Texels);
            m_Mask.Apply(updateMipmaps: false);
            if (surfaceRenderer != null) Feed(surfaceRenderer, preview: m_Preview != null);
            foreach (Renderer fog in fogRenderers) if (fog != null) Feed(fog, preview: false);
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
            target.SetPropertyBlock(m_Block);
        }

        void OnDestroy()
        {
            if (m_Mask != null) Destroy(m_Mask);
        }
    }
}
