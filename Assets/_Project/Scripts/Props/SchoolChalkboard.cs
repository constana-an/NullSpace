using NullSpace.Core;
using NullSpace.Player;
using UnityEngine;

namespace NullSpace.Props
{
    public enum ChalkTool { None, Chalk, Eraser }

    /// <summary>
    /// The free strip at the bottom of a chapter 4 blackboard (Room_501) the player may write on. Holding the chalk
    /// (taken from the lectern's chalk box, <see cref="SchoolChalkPickup"/>), Interact or the primary button held with
    /// the crosshair on the strip draws grainy chalk; holding the eraser wipes the player's strokes and leaves a faint
    /// dust haze. The player's layer is its own small texture (RG8: R = chalk, G = eraser dust) on a quad in front of
    /// the class chalk (<c>SchoolBoardChalk</c>, Issue #48), which it never touches. Interact with nothing under the
    /// crosshair puts the tool back; leaving the room puts it back too. Holding a tool never blocks another verb
    /// (drawing only reads input while the player's input is free). Reset clears the strokes.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SchoolChalkboard : SchoolProp
    {
        [SerializeField] int width = 2048, height = 232;
        [SerializeField] Renderer layer;
        [SerializeField] BoxCollider surface;
        [SerializeField] SchoolChalkPickup chalk;
        [SerializeField] SchoolChalkPickup eraser;
        /// <summary>Chalk dab radius (m) and eraser footprint (m).</summary>
        [SerializeField] float chalkRadius = 0.0055f;
        [SerializeField] Vector2 eraserSize = new Vector2(0.12f, 0.05f);

        static readonly int ChalkTex = Shader.PropertyToID("_ChalkTex");

        Texture2D m_Tex;
        byte[] m_Data;
        bool m_Dirty;
        bool m_Stroking;
        Vector2 m_Last;               // last dab, pixels
        float m_Carry;                // chalk dust carried on the eraser felt
        float m_Speed;                // m/s of the current stroke (sound)
        AudioSource m_Scratch;
        PlayerInputController m_Input;
        MaterialPropertyBlock m_Block;

        public ChalkTool Held { get; private set; }
        public int Width => width;
        public int Height => height;
        public Vector2 SizeMeters => new Vector2(transform.lossyScale.x, transform.lossyScale.y);
        public Texture2D Texture => m_Tex;
        public BoxCollider Surface => surface;
        public SchoolChalkPickup Chalk => chalk;
        public SchoolChalkPickup Eraser => eraser;
        /// <summary>Dabs laid since load (tests).</summary>
        public int DabCount { get; private set; }
        /// <summary>Is a stroke being drawn this frame (tests, sound).</summary>
        public bool Stroking => m_Stroking;
        /// <summary>Tests: treat the use input as held (no device needed).</summary>
        public bool ForceUseHeld { get; set; }

        public void Configure(int w, int h, Renderer layerRenderer, BoxCollider collider, SchoolChalkPickup chalkPickup, SchoolChalkPickup eraserPickup)
        {
            width = w; height = h; layer = layerRenderer; surface = collider; chalk = chalkPickup; eraser = eraserPickup;
        }

        public override string Verb => UiText.Get(Held == ChalkTool.Eraser ? "prop.board.erase" : "prop.board.write");
        public override bool CanInteract => isActiveAndEnabled && Held != ChalkTool.None;

        /// <summary>E on the strip: drawing is driven by the held input in Update; the press itself only claims the key.</summary>
        public override void Interact() { }

        void Awake()
        {
            m_Data = new byte[width * height * 2];
            m_Tex = new Texture2D(width, height, TextureFormat.RG16, false, true)
            {
                name = "PlayerChalk", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 2,
            };
            Upload();
            m_Block = new MaterialPropertyBlock();
            if (layer != null)
            {
                layer.GetPropertyBlock(m_Block);
                m_Block.SetTexture(ChalkTex, m_Tex);
                layer.SetPropertyBlock(m_Block);
            }
            m_Scratch = PropAudio.Source(gameObject, 0.8f, 10f, loop: true);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (m_Tex != null) Destroy(m_Tex);
        }

        // ------------------------------------------------------------------------------------------ tools

        public void Take(ChalkTool tool)
        {
            if (Held == tool) return;
            if (Held != ChalkTool.None) Return();
            Held = tool;
            PickupOf(tool)?.SetHeld(true, HandAnchor());
            PropAudio.OneShot(m_Scratch, PropAudio.Tap, 0.6f, tool == ChalkTool.Chalk ? 1.3f : 0.9f);
            Debug.Log($"[Props] chalk take={tool} room={roomId}");
        }

        public void Return()
        {
            if (Held == ChalkTool.None) return;
            ChalkTool was = Held;
            Held = ChalkTool.None;
            EndStroke();
            PickupOf(was)?.SetHeld(false, null);
            PropAudio.OneShot(m_Scratch, PropAudio.Tap, 0.6f, was == ChalkTool.Chalk ? 1.3f : 0.9f);
            Debug.Log($"[Props] chalk return={was} room={roomId}");
        }

        SchoolChalkPickup PickupOf(ChalkTool tool) => tool == ChalkTool.Chalk ? chalk : tool == ChalkTool.Eraser ? eraser : null;

        Transform HandAnchor()
        {
            PlayerInputController input = InputController();
            return input != null && input.PlayerCamera != null ? input.PlayerCamera.transform : null;
        }

        PlayerInputController InputController()
        {
            if (m_Input == null) m_Input = FindAnyObjectByType<PlayerInputController>();
            return m_Input;
        }

        public override void ResetProp()
        {
            Return();
            Clear();
        }

        public void Clear()
        {
            System.Array.Clear(m_Data, 0, m_Data.Length);
            m_Carry = 0f;
            Upload();
        }

        // ------------------------------------------------------------------------------------------ input

        void Update()
        {
            if (Held == ChalkTool.None)
            {
                EndStroke();
                return;
            }
            PlayerInputController input = InputController();
            if (input == null) return;
            if (!PlayerInRoom(input.transform.position))
            {
                Return();                                    // walked out: the tool goes back to the tray
                return;
            }
            if (input.InteractUnclaimed)
            {
                Return();                                    // Interact at nothing: put it back
                return;
            }
            bool free = input.BlockReason.Length == 0;
            bool use = free && (ForceUseHeld || input.UseHeld);
            if (use && AimedPoint(input, out Vector3 world)) Stroke(world);
            else EndStroke();
            float target = m_Stroking ? Mathf.Clamp01(m_Speed / 0.6f) : 0f;
            PropAudio.LoopGain(m_Scratch, Held == ChalkTool.Eraser ? PropAudio.EraserRub : PropAudio.ChalkScratch,
                target * (Held == ChalkTool.Eraser ? 0.35f : 0.28f));
            if (m_Dirty) Upload();
        }

        bool PlayerInRoom(Vector3 p)
        {
            var shell = GetComponentInParent<NullSpace.Rooms.RoomShell>();
            return shell == null || shell.Contains(p, 0.1f);
        }

        bool AimedPoint(PlayerInputController input, out Vector3 point)
        {
            point = default;
            InteractionController ray = input.Interaction;
            if (ray == null || ray.ViewOrigin == null || surface == null) return false;
            float reach = ray.Tuning != null ? ray.Tuning.interactDistance : 2.5f;
            var hits = Physics.RaycastAll(ray.ViewOrigin.position, ray.ViewOrigin.forward, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            Collider nearest = null;
            foreach (RaycastHit h in hits)
            {
                if (h.collider == ray.OwnCollider || h.distance >= best) continue;
                best = h.distance;
                nearest = h.collider;
                point = h.point;
            }
            return nearest == surface;
        }

        // ------------------------------------------------------------------------------------------ painting

        /// <summary>Board-local pixel of a world point (x right, y up; may be outside the strip).</summary>
        public Vector2 PixelOf(Vector3 world)
        {
            Vector3 l = transform.InverseTransformPoint(world);
            return new Vector2((l.x + 0.5f) * width, (l.y + 0.5f) * height);
        }

        public Vector3 WorldOf(Vector2 uv) => transform.TransformPoint(new Vector3(uv.x - 0.5f, uv.y - 0.5f, 0f));

        /// <summary>Continues (or starts) the current stroke to a world point on the strip.</summary>
        public void Stroke(Vector3 world)
        {
            Vector2 p = PixelOf(world);
            float pxPerM = width / Mathf.Max(0.01f, SizeMeters.x);
            if (!m_Stroking)
            {
                m_Stroking = true;
                m_Last = p;
                m_Speed = 0f;
                Dab(p);
                return;
            }
            float dist = Vector2.Distance(p, m_Last);
            float meters = dist / pxPerM;
            m_Speed = Mathf.Lerp(m_Speed, meters / Mathf.Max(1e-4f, Time.deltaTime), 0.35f);
            float step = Held == ChalkTool.Eraser ? 3f : Mathf.Max(0.8f, chalkRadius * pxPerM * 0.45f);
            int n = Mathf.Max(1, Mathf.CeilToInt(dist / step));
            for (int i = 1; i <= n; i++) Dab(Vector2.Lerp(m_Last, p, i / (float)n));
            m_Last = p;
        }

        public void EndStroke()
        {
            m_Stroking = false;
            m_Speed = 0f;
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }

        void Dab(Vector2 c)
        {
            DabCount++;
            float pxPerM = width / Mathf.Max(0.01f, SizeMeters.x);
            if (Held == ChalkTool.Eraser) { Erase(c, pxPerM); return; }
            float r = chalkRadius * pxPerM;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - r)), x1 = Mathf.Min(width - 1, Mathf.CeilToInt(c.x + r));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - r)), y1 = Mathf.Min(height - 1, Mathf.CeilToInt(c.y + r));
            float jitter = Hash(DabCount, 7) * 0.25f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - c.x) * (x - c.x) + (y - c.y) * (y - c.y)) / r;
                    if (d > 1f) continue;
                    float f = 1f - d * d;
                    // the board's tooth: chalk only catches where the slate stands proud (a fixed grain per pixel),
                    // so the stroke edge breaks up and a slow second pass fills a little more
                    float tooth = Hash(x, y);
                    if (f < tooth * 0.85f + 0.05f + jitter * (1f - f)) continue;
                    int i = (y * width + x) * 2;
                    int v = m_Data[i] + (int)(255f * (0.35f + 0.5f * f));
                    m_Data[i] = (byte)Mathf.Min(255, v);
                    m_Dirty = true;
                }
        }

        void Erase(Vector2 c, float pxPerM)
        {
            float hw = eraserSize.x * 0.5f * pxPerM, hh = eraserSize.y * 0.5f * pxPerM;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - hw)), x1 = Mathf.Min(width - 1, Mathf.CeilToInt(c.x + hw));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - hh)), y1 = Mathf.Min(height - 1, Mathf.CeilToInt(c.y + hh));
            float removedSum = 0f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = (y * width + x) * 2;
                    int chalkV = m_Data[i];
                    int removed = chalkV - (int)(chalkV * 0.25f);
                    removedSum += removed;
                    // dust: some of what came off, plus a whisper of what the felt carries (the smear trail)
                    float dust = m_Data[i + 1] + removed * 0.32f + m_Carry * (0.6f + 0.4f * Hash(x, y + 911));
                    m_Data[i] = (byte)(chalkV - removed);
                    m_Data[i + 1] = (byte)Mathf.Min(70, dust);
                    if (removed > 0 || m_Carry > 0.05f) m_Dirty = true;
                }
            float area = Mathf.Max(1f, (x1 - x0 + 1) * (y1 - y0 + 1));
            m_Carry = Mathf.Min(6f, m_Carry * 0.92f + removedSum / area * 0.25f);
        }

        void Upload()
        {
            m_Tex.LoadRawTextureData(m_Data);
            m_Tex.Apply(false, false);
            m_Dirty = false;
        }

        /// <summary>Fraction of the strip carrying chalk above <paramref name="threshold"/> (0..1 of full).</summary>
        public float ChalkCoverage(float threshold = 0.25f) => Coverage(0, threshold);

        /// <summary>Fraction of the strip with eraser dust above <paramref name="threshold"/>.</summary>
        public float DustCoverage(float threshold = 0.02f) => Coverage(1, threshold);

        float Coverage(int channel, float threshold)
        {
            int count = 0, limit = Mathf.RoundToInt(threshold * 255f);
            for (int i = channel; i < m_Data.Length; i += 2) if (m_Data[i] > limit) count++;
            return count / (float)(width * height);
        }

        /// <summary>Chalk / dust at a world point (0..1), for tests.</summary>
        public Vector2 Sample(Vector3 world)
        {
            Vector2 p = PixelOf(world);
            int x = Mathf.Clamp(Mathf.RoundToInt(p.x), 0, width - 1), y = Mathf.Clamp(Mathf.RoundToInt(p.y), 0, height - 1);
            int i = (y * width + x) * 2;
            return new Vector2(m_Data[i] / 255f, m_Data[i + 1] / 255f);
        }
    }
}
