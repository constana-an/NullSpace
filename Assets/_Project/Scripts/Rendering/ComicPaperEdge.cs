using NullSpace.Core;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Rendering
{
    // A turned edge rides over the two-colour sheet. The graph owns visibility,
    // the hold owns time. Only the two selected panels change their vertex buffers.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class ComicPaperEdge : MonoBehaviour
    {
        [SerializeField] string socketId;
        [SerializeField] float width, height, front;
        static readonly Color32 Ink = Linear(74, 68, 74), Light = Linear(255, 251, 231),
            Back = Linear(238, 204, 146), Shade = Linear(181, 147, 111), Seal = Linear(194, 57, 46);
        static Color32 Linear(byte r, byte g, byte b) => ((Color)new Color32(r, g, b, 255)).linear;

        FoldController fold;
        Mesh paper;
        const int MaxQuads = 64;
        readonly Vector3[] vertices = new Vector3[MaxQuads * 4];
        readonly Color32[] colours = new Color32[MaxQuads * 4];
        readonly int[] indices = new int[MaxQuads * 6];
        int count;
        float lastPhase = -1;
        int lastStep = -1;

        public void Configure(string id, float w, float h, float z)
        {
            socketId = id; width = w; height = h; front = z;
            var mesh = new Mesh { name = "Comic_Edge_" + id };
            Draw(mesh, 0, 0);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void Start()
        {
            fold = FindAnyObjectByType<FoldController>();
            if (fold) fold.MarkedPanels.Add(socketId);
        }

        void LateUpdate()
        {
            if (fold == null) return;
            int step = 0;
            if (fold.Mode == FoldMode.SelectSource && fold.AimedPanel == socketId) step = 1;
            if (fold.Mode == FoldMode.SelectTarget || fold.Mode == FoldMode.Folding)
                step = fold.Source == socketId ? 1 : fold.Target == socketId ? 2 : 0;
            float phase = 0;
            if (step != 0 && fold.Mode == FoldMode.Folding && ComfortSettings.Rotation != RotationComfort.ReducedMotion)
                phase = Mathf.SmoothStep(0, 1, Mathf.Clamp01((fold.FoldProgress - (step - 1) * FoldController.TargetStart) / (1f - FoldController.TargetStart)));
            if (lastStep == step && lastPhase == phase) return;
            lastStep = step;
            lastPhase = phase;
            if (!paper && step == 0) return;
            if (!paper)
            {
                paper = new Mesh { name = "Comic_TurningEdge" };
                paper.MarkDynamic();
                GetComponent<MeshFilter>().sharedMesh = paper;
            }
            Draw(paper, phase, step);
        }

        void OnDestroy()
        {
            if (fold) fold.MarkedPanels.Remove(socketId);
            if (paper) Destroy(paper);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 bottom, Color32 top)
        {
            int v = count * 4, i = count++ * 6;
            vertices[v] = a; vertices[v+1] = b; vertices[v+2] = c; vertices[v+3] = d;
            colours[v] = colours[v+1] = bottom;
            colours[v+2] = colours[v+3] = top;
            indices[i] = v; indices[i+1] = v+1; indices[i+2] = v+2;
            indices[i+3] = v; indices[i+4] = v+2; indices[i+5] = v+3;
        }

        // t runs from the red corner (0), through the score (1), to the opposite tip (2).
        // Each strip is clipped to the rectangle, even for a non-square opening.
        Vector3 P(float t, float u, float lift)
        {
            t = Mathf.Clamp(t, .002f, 1.998f);
            float x = Mathf.Lerp(Mathf.Max(t - 1, 0), Mathf.Min(t, 1), u);
            return new Vector3((x - .5f) * width, (.5f - t + x) * height, front + Mathf.Max(0, t - 1) * .06f - lift);
        }

        void Band(float a, float b, float h, float k, Color32 c, Color32 d, float l = 0, float r = 1) =>
            Quad(P(a,l,h), P(a,r,h), P(b,r,k), P(b,l,k), c, d);

        void Draw(Mesh mesh, float phase, int step)
        {
            count = 0;
            Band(.98f, .998f, .003f, .011f, Light, Light);
            Band(.998f, 1.022f, .011f, .003f, Shade, Back);
            for (int i = 0; i < 16; i++)
                Band(.995f, 1.005f, .012f, .012f, step == 0 ? Ink : Seal, step == 0 ? Ink : Seal, .022f + i * .061f, .055f + i * .061f);

            float tip = .42f / Mathf.Min(width, height);
            // The lifted red corner retains its independent beam flash.
            // Offset the cast shadow down and right, leaving the red tab free to flash.
            Vector3 baseLeft = P(tip, 0, .003f), baseRight = P(tip, 1, .003f);
            Vector3 corner = P(tip * 2.30f, .48f, .003f);
            Quad(baseLeft, baseRight, corner, corner, Shade, Shade);
            Band(tip * .92f, tip * .99f, .005f, .005f, Back, Back);
            if (step != 0)
                for (int i = 0; i < step; i++)
                {
                    float a = tip * 2.45f + i * .041f;
                    Band(a, a + .023f, .01f, .01f, Seal, Seal, .31f, .69f);
                }

            // Cast shadow, rounded rim and returning lip. The same curl rests at the
            // bottom right until the upper leaf sweeps over it.
            if (phase < .83f) TurnedTip();
            if (phase > 0)
            {
                float edge = Mathf.Lerp(tip, 1.999f, phase);
                Band(.005f, Mathf.Min(edge, 1), .023f, .023f, Light, Light);
                if (edge > 1) Band(1, edge, .023f, .023f, Light, Light);
                Curl(edge);
            }
            mesh.Clear();
            mesh.SetVertices(vertices, 0, 4 * count);
            mesh.SetColors(colours, 0, 4 * count);
            mesh.SetTriangles(indices, 0, 6 * count, 0);
            mesh.RecalculateNormals();
        }

        void TurnedTip()
        {
            // Keep both ends pinned. A shadow on the underside, a narrow curved
            // fold and a triangular flap with a high centre describe the paper thickness.
            Vector3 a = P(1.81f, .008f, .005f), b = P(1.81f, .992f, .005f);
            Vector3 tip = P(1.656f, .5f, .076f);
            // A single hard shade step and a pale edge keep the corner distinct on
            // both the lit and the lavender sides without a real-time shadow.
            Vector3 shadow = P(1.57f, .57f, .003f);
            Quad(a, b, shadow, shadow, Shade, Shade);
            Vector3 mid = P(1.84f, .5f, .036f);
            Quad(a, b, mid, mid, Shade, Shade);
            Vector3 left = Vector3.Lerp(a, mid, .13f), right = Vector3.Lerp(b, mid, .13f);
            Quad(a, left, tip, tip, Light, Light);
            Quad(mid, right, tip, left, Back, Back);
            Quad(right, b, tip, tip, Light, Light);
            Band(1.842f, 1.863f, .005f, .005f, Ink, Ink, .04f, .96f);
        }

        void Curl(float edge)
        {
            const float radius = .077f;
            Band(edge, edge + radius * 1.72f, .032f, .005f, Shade, Back);
            float t = edge, h = .024f;
            for (int i = 1; i <= 9; ++i)
            {
                float a = i * Mathf.PI / 10;
                float next = edge + radius * Mathf.Sin(a);
                float y = .024f + radius * (1 - Mathf.Cos(a)) * .56f;
                Color32 c = i <= 3 ? Shade : i <= 6 ? Back : Light;
                float margin = .004f * i;
                Band(t, next, h, y, c, c, margin, 1 - margin);
                t = next; h = y;
            }
            Band(t, t - .01f, h, h, Ink, Ink, .036f, .964f);
        }
    }
}
