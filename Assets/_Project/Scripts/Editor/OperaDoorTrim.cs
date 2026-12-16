using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // Replace the original unit cubes in place. The graph keeps its three frame renderers
    // (four for the hatch), so hiding a passage also hides the inlays. No new colliders.
    sealed class OperaDoorTrim
    {
        const int Lacquer = 0, Walnut = 1, Brass = 2;
        readonly Material[] m_Finishes;
        readonly bool m_Fixed;
        readonly Dictionary<(bool head, bool eastWest, bool hatch), Mesh> m_Meshes = new();

        public OperaDoorTrim(Material lacquer, Material walnut, Material brass, bool fixedDoor = false)
        {
            m_Finishes = new[] { lacquer, walnut, brass };
            m_Fixed = fixedDoor;
        }

        public void Apply(Renderer part, bool hatch = false)
        {
            bool head = hatch || part.name.EndsWith("_Head");
            if (!head && !part.name.EndsWith("_JambL") && !part.name.EndsWith("_JambR")) return;
            var size = part.transform.localScale;
            bool eastWest = head ? size.x < size.z : size.x > size.z;
            if (!m_Meshes.TryGetValue((head, eastWest, hatch), out Mesh mesh))
            {
                string key = (m_Fixed ? "Fixed" : "") + (hatch ? "Hatch" : head ? "Lintel" : "Stile")
                    + (eastWest ? "EW" : "NS");
                mesh = OperaStageFinish.Asset(key, Carve(key, head, eastWest, hatch));
                m_Meshes.Add((head, eastWest, hatch), mesh);
            }
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.sharedMaterials = m_Finishes;
        }

        Mesh Carve(string name, bool head, bool eastWest, bool hatch)
        {
            // Nominal millimetres. On the 150 mm jamb, 350 mm deep, keep 90 mm of
            // uninterrupted lacquer. The opposite face mirrors the same joinery.
            float length = hatch && !eastWest ? 2500 : head ? 2200 : 2350;
            var verts = new List<Vector3>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            Vector3 Point(Vector2 p, float depth)
            {
                float u = p.x / 150, v = p.y / length - .5f, w = depth / 350;
                // Rotate the head profile into the horizontal slab without exceeding its thickness.
                if (hatch) return eastWest ? new Vector3(-u,w,v) : new Vector3(v,w,-u);
                if (head) return eastWest ? new Vector3(w,u,v) : new Vector3(v,u,w);
                return eastWest ? new Vector3(w,v,u) : new Vector3(u,v,w);
            }

            // Each ring runs counterclockwise on the front. Duplicate vertices at
            // hard edges so that the fillets catch a thin highlight in grazing light.
            void Face(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool reverse)
            {
                int k = verts.Count;
                verts.Add(a); verts.Add(reverse ? d : b); verts.Add(c); verts.Add(reverse ? b : d);
                faces[slot].AddRange(new[] { k,k+1,k+2, k,k+2,k+3 });
            }

            void Relief(int slot, float back, float front, float inset, params Vector2[] corners)
            {
                Vector2 mid = (corners[0] + corners[2]) * .5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    bool flip = (head ^ eastWest) ^ (side < 0);
                    Vector3 Top(int i) => Point(Vector2.Lerp(corners[i], mid, inset), side * front);
                    Face(slot, Top(0), Top(1), Top(2), Top(3), flip);
                    for (int i = 0; i < 4; ++i)
                    {
                        int j = (i+1)%4;
                        Face(slot, Point(corners[i], side*back), Point(corners[j], side*back),
                            Top(j), Top(i), flip);
                    }
                }
            }

            void Rail(int slot, float x, float half, float from, float to, float back, float front, float bevel)
            {
                // Bevel along the length only, so a long rail never tapers at the ends.
                for (int side = -1; side <= 1; side += 2)
                {
                    bool flip = (head ^ eastWest) ^ (side < 0);
                    Vector3 P(float u, float v, float d)
                    {
                        // A 2 mm undercut leaves the foot seated on its centre line.
                        // At the fire door the back edge overhangs the ceiling of box 03.
                        if (m_Fixed && !head && v == 0 && d > 0) v = 2;
                        return Point(new Vector2(x+u,v), side*d);
                    }
                    float h = half - bevel;
                    Face(slot, P(-h,from,front), P(h,from,front), P(h,to,front), P(-h,to,front), flip);
                    foreach (int edge in new[] { -1, 1 })
                        Face(slot, P(edge*half,from,back), P(edge*half,to,back),
                            P(edge*h,to,front), P(edge*h,from,front), flip ^ (edge < 0));
                    // On shared walls the two lintels overlap in depth. Both end cuts
                    // expose the same walnut core, including the ends of the thin inlays.
                    int cap = head && m_Fixed ? Walnut : slot;
                    if (from > 0 || head || m_Fixed) Face(cap, P(-half,from,back), P(half,from,back), P(h,from,front), P(-h,from,front), flip);
                    if (to < length || head || m_Fixed) Face(cap, P(-half,to,back), P(-h,to,front), P(h,to,front), P(half,to,back), flip);
                }
            }

            Rail(Walnut, 0,75, 0,length, 0,142,0);
            float low = head ? 0 : 138, high = head ? length : length-146;
            Rail(Lacquer, 0,52, low,high, 141,160,7);
            foreach (int edge in new[] { -1, 1 })
            {
                Rail(Brass, edge*57,4, low,high, 141,155,1.5f);
                Rail(Walnut, edge*69,6, low,high, 141,151,2);
            }
            if (!head)
            {
                Rail(Walnut, 0,74, 1,131, 141,165,6);
                Rail(Brass, 0,73, 111,123, 164,169,2);
                Rail(Brass, 0,72, 130,141, 154,166,2);
            }

            // Corner blocks and a smaller lozenge above the door.
            float centre = head ? length*.5f : length-75;
            void Square(int slot, float radius, float back, float front) =>
                Relief(slot, back,front,.07f, new(-radius,centre-radius), new(radius,centre-radius),
                    new(radius,centre+radius), new(-radius,centre+radius));
            void Diamond(int slot, float radius, float back, float front) =>
                Relief(slot, back,front,.17f, new(0,centre-radius), new(radius,centre),
                    new(0,centre+radius), new(-radius,centre));
            if (!head)
            {
                Square(Walnut,74,141,157);
                Square(Brass,63,156,161);
                Square(Lacquer,56,160,165);
            }
            // Fixed doors use the round medallion of the foyer instead of a red door's diamond.
            if (m_Fixed)
            {
                const int count = 12;
                for (int side = -1; side <= 1; side += 2)
                {
                    bool flip = (head ^ eastWest) ^ (side < 0);
                    Vector3 Rim(int i, float radius, float height)
                    {
                        float a = i * (2 * Mathf.PI / count);
                        return Point(new Vector2(Mathf.Cos(a)*radius, centre + Mathf.Sin(a)*radius), side*height);
                    }
                    for (int i = 0; i < count; i++)
                    {
                        int j = i+1;
                        float back = head ? 158 : 164;
                        Face(Brass, Rim(i,41,back), Rim(j,41,back), Rim(j,34,170), Rim(i,34,170), flip);
                        Face(Walnut, Rim(i,34,170), Rim(j,34,170), Rim(j,22,168), Rim(i,22,168), flip);
                        // The domed stud is faceted so a moving light picks out its rim.
                        int k = verts.Count;
                        verts.Add(Rim(i,22,168));
                        verts.Add(Rim(j,22,168));
                        verts.Add(Rim(i,0,175));
                        faces[Brass].Add(k);
                        faces[Brass].Add(k + (flip ? 2 : 1));
                        faces[Brass].Add(k + (flip ? 1 : 2));
                    }
                }
            }
            else
            {
                Diamond(Brass,head ? 43 : 49,head ? 158 : 164,169);
                Diamond(Walnut,32,168,171);
                Diamond(Brass,21,170,175);
            }
            // Tapered leaf inlays flank the centre boss, like the fan on the box pilasters.
            if (head)
                foreach (int s in new[] { -1, 1 })
                {
                    float y = centre+s*98;
                    Relief(Brass,159,164,.12f, new(0,y-50), new(9,y), new(0,y+50), new(-9,y));
                    foreach (int t in new[] { -1, 1 })
                    {
                        float u = t*21;
                        Relief(Brass,159,164,.12f, new(u,y-32),new(u+5,y),new(u,y+32),new(u-5,y));
                    }
                }
            var uv = new List<Vector2>(verts.Count);
            foreach (Vector3 p in verts)
            {
                float along = head ? (eastWest ? p.z : p.x) : p.y;
                float across = head ? p.y : (eastWest ? p.x : p.z);
                float depth = eastWest ? p.x : p.z;
                if (hatch)
                {
                    across = eastWest ? -p.x : -p.z;
                    depth = p.y;
                }
                uv.Add(new Vector2(across*.23f + Mathf.Abs(depth)*.19f + .5f, along*length/950));
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; ++i) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
