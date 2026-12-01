using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;

namespace NullSpace.Rendering
{
    /// <summary>
    /// Chapter 5 round 3 (c5-look2-r3, 2026-11-30; Art/Shaders/BoulleeBridgeState.hlsl): one bridge's three states for
    /// its shaders. A figure bridge (S3, W2 incl. the timed one, the night bridges of H1 / D2 / N5) is in force while its
    /// figure is real; a shadow / light surface (H1's shadow bridge, D2's gold band, N5's slabs) while its committed
    /// cells (not a crank preview, not fog, present now) join two different banks. Each frame the tread renderers get
    /// <c>_BridgeJoin</c> (<see cref="BridgeStateClock"/>) and the join colour of the time of day; a surface also gets
    /// <c>_BridgeMap</c> (R = cells of a span that joins two banks, G = nearness of those cells to a bank) and
    /// <c>_BridgeOn</c>. Merged into each renderer's property block after the gameplay wrote its own (order 200, a late
    /// Update so a capture in the same frame sees it). Reads gameplay state only; colliders and rules untouched.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class BoulleeBridgeState : MonoBehaviour
    {
        static readonly int JoinId = Shader.PropertyToID("_BridgeJoin"), JoinColourId = Shader.PropertyToID("_JoinColour"),
            MapId = Shader.PropertyToID("_BridgeMap"), OnId = Shader.PropertyToID("_BridgeOn"),
            BrokenId = Shader.PropertyToID("_Broken");
        /// <summary>Cells (Chebyshev) over which the join light fades from a bank into the span.</summary>
        public const int JoinCells = 7;

        [SerializeField] AnamorphFigure figure;
        [SerializeField] ShadowSurface surface;
        [SerializeField] Renderer[] treads = new Renderer[0];
        /// <summary>The figure's paint is the mineral inlay (SHD_Boullee_AnamorphInlay keeps its material when real):
        /// _Broken = 1 on the paint renderers (baked at run time) while not real.</summary>
        [SerializeField] bool inlayPaint;
        [SerializeField] Color dayJoin = new Color(1.5f, 1.15f, 0.7f), nightJoin = new Color(0.9f, 1.05f, 1.4f);

        readonly BridgeStateClock m_Clock = new BridgeStateClock();
        MaterialPropertyBlock m_Block;
        Texture2D m_Map;
        int m_SeenUpload = -1;
        bool m_Connected, m_Started;

        public BridgeStateClock.Phase Phase => m_Clock.State;
        public float Join => m_Clock.Join;
        public bool InForce { get; private set; }
        /// <summary>The surface's committed cells join two banks (surfaces only; tests and shots).</summary>
        public bool SpanJoinsBanks => m_Connected;
        public Texture2D Map => m_Map;
        public string BridgeId => figure != null ? figure.Id : surface != null ? surface.Id : name;

        public void ConfigureFigure(AnamorphFigure fig, Renderer[] tread, Color day, Color night)
        {
            figure = fig;
            surface = null;
            treads = tread;
            dayJoin = day;
            nightJoin = night;
        }

        /// <summary>The figure's inlay paint is broken while the bridge is not real.</summary>
        public void ConfigureInlay() => inlayPaint = true;
        public bool InlayPaint => inlayPaint;

        public void ConfigureSurface(ShadowSurface s, Color day, Color night)
        {
            surface = s;
            figure = null;
            treads = new Renderer[0];
            dayJoin = day;
            nightJoin = night;
        }

        void Update()
        {
            bool inForce = figure != null ? figure.IsReal : surface != null && SurfaceInForce();
            if (!m_Started)
            {
                m_Started = true;
                if (inForce) m_Clock.SettleJoined(); else m_Clock.Tick(false, 0f);
            }
            else m_Clock.Tick(inForce, Time.deltaTime);
            InForce = inForce;
            Color colour = LevelTime.LevelCurrent == TimeOfDay.Night ? nightJoin : dayJoin;
            m_Block ??= new MaterialPropertyBlock();
            if (surface != null) Apply(surface.SurfaceRenderer, colour);
            else foreach (Renderer r in treads) Apply(r, colour);
            if (inlayPaint && figure != null && figure.Paint != null)
            foreach (Renderer r in figure.Paint)
            {
                if (r == null) continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat(BrokenId, inForce ? 0f : 1f);
                r.SetPropertyBlock(m_Block);
            }
        }

        void Apply(Renderer r, Color colour)
        {
            if (r == null) return;
            r.GetPropertyBlock(m_Block);
            m_Block.SetFloat(JoinId, m_Clock.Join);
            m_Block.SetColor(JoinColourId, colour);
            if (surface != null && m_Map != null)
            {
                m_Block.SetTexture(MapId, m_Map);
                m_Block.SetFloat(OnId, 1f);
            }
            r.SetPropertyBlock(m_Block);
        }

        bool SurfaceInForce()
        {
            if (surface.Model == null || surface.Mask == null) return false;
            if (surface.MaskUploadCount != m_SeenUpload || m_Map == null) Rebuild();
            if (!surface.IsPresent || surface.ShownFog) return false;
            bool committed = float.IsNaN(surface.ShownYaw) ? float.IsNaN(surface.Yaw)
                : !float.IsNaN(surface.Yaw) && Mathf.Abs(surface.ShownYaw - surface.Yaw) < 1e-3f;
            return committed && m_Connected;
        }

        /// <summary>The span map from the mask's committed / shown cells (R) and the grid's banks.</summary>
        void Rebuild()
        {
            m_SeenUpload = surface.MaskUploadCount;
            var grid = surface.Model.Grid;
            int nx = grid.Nx, nz = grid.Nz, n = nx * nz;
            Color32[] px = surface.Mask.GetPixels32();
            var solid = new bool[n];
            for (int i = 0; i < n && i < px.Length; i++) solid[i] = grid.IsChasm[i] && px[i].r > 127;
            float c = grid.Cell;
            // a border cell of the surface's area may meet a bank that lies outside the area (D2, N5): the platform
            // half a cell beyond the border
            string Beyond(int i, int j)
            {
                Vector2 p = grid.CenterOf(i, j);
                string b = null;
                if (i == 0) b ??= grid.PlatformAt(p + new Vector2(-c, 0f));
                if (i == nx - 1) b ??= grid.PlatformAt(p + new Vector2(c, 0f));
                if (j == 0) b ??= grid.PlatformAt(p + new Vector2(0f, -c));
                if (j == nz - 1) b ??= grid.PlatformAt(p + new Vector2(0f, c));
                return b;
            }
            byte[] map = SpanMap(nx, nz, grid.IsChasm, solid, (i, j) => grid.PlatformAt(grid.CenterOf(i, j)), out m_Connected, Beyond);
            if (m_Map == null || m_Map.width != nx || m_Map.height != nz)
            {
                if (m_Map != null) Destroy(m_Map);
                m_Map = new Texture2D(nx, nz, TextureFormat.RGBA32, mipChain: false, linear: true)
                    { name = $"BridgeMap_{surface.Id}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            var texels = new Color32[n];
            for (int i = 0; i < n; i++) texels[i] = new Color32(map[i * 2], map[i * 2 + 1], 0, 255);
            m_Map.SetPixels32(texels);
            m_Map.Apply(updateMipmaps: false);
        }

        /// <summary>
        /// Pure: per cell (index i + j nx) two bytes, R = 255 on a solid chasm cell whose walkable region (banks + solid
        /// cells, 4-connected) holds cells of two or more different banks, G = its nearness to a bank (255 next to one,
        /// 0 from <see cref="JoinCells"/> away). <paramref name="joins"/> = any such cell. <paramref name="beyond"/> (optional)
        /// names the bank just outside a border cell of the area (null = none): a solid border cell touches it.
        /// </summary>
        public static byte[] SpanMap(int nx, int nz, bool[] chasm, bool[] solid, System.Func<int, int, string> bankAt, out bool joins,
            System.Func<int, int, string> beyond = null)
        {
            var edge = new string[nx * nz];
            if (beyond != null)
                for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                    if (i == 0 || j == 0 || i == nx - 1 || j == nz - 1)
                        edge[i + j * nx] = beyond(i, j);
            int n = nx * nz;
            var region = new int[n];
            for (int i = 0; i < n; i++) region[i] = -1;
            var spans = new List<bool>();
            var queue = new Queue<int>();
            var banks = new HashSet<string>();
            bool Walk(int k) => !chasm[k] || solid[k];
            for (int s = 0; s < n; s++)
            {
                if (region[s] >= 0 || !Walk(s)) continue;
                int id = spans.Count;
                banks.Clear();
                bool hasSolid = false;
                region[s] = id;
                queue.Enqueue(s);
                while (queue.Count > 0)
                {
                    int k = queue.Dequeue();
                    int i = k % nx, j = k / nx;
                    if (chasm[k])
                    {
                        hasSolid = true;
                        if (edge[k] != null) banks.Add(edge[k]);
                    }
                    else banks.Add(bankAt(i, j) ?? "?");
                    if (i > 0) Visit(k - 1);
                    if (i < nx - 1) Visit(k + 1);
                    if (j > 0) Visit(k - nx);
                    if (j < nz - 1) Visit(k + nx);
                }
                spans.Add(hasSolid && banks.Count >= 2);

                void Visit(int k)
                {
                    if (region[k] >= 0 || !Walk(k)) return;
                    region[k] = id;
                    queue.Enqueue(k);
                }
            }
            var bytes = new byte[n * 2];
            var dist = new int[n];
            joins = false;
            for (int k = 0; k < n; k++)
            {
                dist[k] = int.MaxValue;
                if (chasm[k] && solid[k] && region[k] >= 0 && spans[region[k]])
                {
                    bytes[k * 2] = 255;
                    joins = true;
                }
            }
            // nearness to a bank over the span's cells (8-neighbour steps from the bank cells next to it)
            for (int k = 0; k < n; k++)
                if (!chasm[k]) { dist[k] = 0; queue.Enqueue(k); }
                else if (edge[k] != null && bytes[k * 2] != 0) { dist[k] = 1; queue.Enqueue(k); }
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                if (dist[k] >= JoinCells) continue;
                int i = k % nx, j = k / nx;
                for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int a = i + di, b = j + dj;
                    if ((di == 0 && dj == 0) || a < 0 || b < 0 || a >= nx || b >= nz) continue;
                    int q = a + b * nx;
                    if (bytes[q * 2] == 0 || dist[q] <= dist[k] + 1) continue;
                    dist[q] = dist[k] + 1;
                    queue.Enqueue(q);
                }
            }
            for (int k = 0; k < n; k++)
                if (bytes[k * 2] != 0 && dist[k] <= JoinCells)
                    bytes[k * 2 + 1] = (byte)Mathf.RoundToInt(255f * (1f - (dist[k] - 1) / (float)JoinCells));
            return bytes;
        }

        void OnDestroy()
        {
            if (m_Map != null) Destroy(m_Map);
        }
    }
}
