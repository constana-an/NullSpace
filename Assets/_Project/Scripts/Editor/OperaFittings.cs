using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    // Render-only fittings. One shared plaque replaces the five overlapping
    // cuboids per label. The original name and live link retain their own transforms.
    static class OperaFittings
    {
        public static Mesh Plaque()
        {
            const float w = (Rooms.GreyboxRoomBuilder.NameplateWidth - .006f) * .5f;
            const float h = Rooms.GreyboxRoomBuilder.NameplateHeight * .5f;
            var points = new List<Vector3>();
            var grain = new List<Vector2>();
            var faces = new[] { new List<int>(), new List<int>() };
            // Viewed from -Z. Short chamfers echo the casing, with a deep
            // shadow cut just inside the lip. The text is at z=-14 mm.
            Vector3[] Ring(float inset, float cut, float z)
            {
                float x = w-inset, y = h-inset;
                return new[] {
                    new Vector3(-x+cut,y,z), new Vector3(x-cut,y,z),
                    new Vector3(x,y-cut,z), new Vector3(x,-y+cut,z),
                    new Vector3(x-cut,-y,z), new Vector3(-x+cut,-y,z),
                    new Vector3(-x,-y+cut,z), new Vector3(-x,y-cut,z)
                };
            }
            void Polygon(int slot, params Vector3[] loop)
            {
                int offset = points.Count;
                foreach (var p in loop)
                {
                    points.Add(p);
                    grain.Add(new Vector2(.5f+p.y*.86f,.5f+p.x*.73f));
                }
                for (int j=2; j<loop.Length; ++j)
                    faces[slot].AddRange(new[] {offset,offset+j-1,offset+j});
            }
            var rim = Ring(0,.112f,.001f);
            void Step(int slot, float inset, float cut, float z)
            {
                var next = Ring(inset,cut,z);
                for (int i=0; i<8; ++i)
                {
                    int j = (i+1)%8;
                    Polygon(slot, rim[i], rim[j], next[j], next[i]);
                }
                rim = next;
            }
            Step(0,0,.112f,-.008f);
            Step(1,.013f,.106f,-.0165f);
            Step(1,.034f,.095f,-.0165f);
            Step(1,.046f,.088f,-.007f);
            Step(0,.055f,.082f,-.0105f);
            Step(0,.072f,.075f,-.0105f);
            Step(1,.082f,.070f,-.0105f);
            Polygon(0,rim);
            foreach (float side in new[]{-1f,1f})
            {
                // Faceted brass pins outside the text footprint.
                float x = side*(w-.127f);
                var peak = new Vector3(x,0,-.025f);
                var corners = new[] {new Vector3(x,.075f,-.0105f),new Vector3(x+.032f,0,-.0105f),
                                     new Vector3(x,-.075f,-.0105f),new Vector3(x-.032f,0,-.0105f)};
                for (int i=0;i<4;i++) Polygon(1,corners[i],corners[(i+1)%4],peak);
            }
            var mesh = new Mesh { name = "Opera plaque", subMeshCount = 2 };
            mesh.SetVertices(points);
            mesh.SetUVs(0,grain);
            mesh.SetTriangles(faces[0],0);
            mesh.SetTriangles(faces[1],1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return OperaStageFinish.Asset("NumberPlate",mesh);
        }

        // The page rests on the horizontal seat. Refinish only the existing
        // upright board and spring, preserving the interaction box and marks.
        public static Mesh ClipMesh(bool spring)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new[] { new List<int>(), new List<int>() };
            var size = spring ? new Vector3(.12f,.035f,.02f) : new Vector3(.29f,.34f,.025f);
            void Face(int slot, params Vector3[] loop)
            {
                int first = vertices.Count;
                var normal = Vector3.Cross(loop[1]-loop[0],loop[2]-loop[0]).normalized;
                foreach (var v in loop)
                {
                    vertices.Add(v);
                    var p = Vector3.Scale(size,v);
                    float u = Mathf.Abs(normal.x) > .7f ? p.z : p.x;
                    float h = Mathf.Abs(normal.y) > .7f ? p.z : p.y;
                    uv.Add(new Vector2(h,u)*1.6f + Vector2.one*.5f);
                }
                for (int i=2; i<loop.Length; i++)
                    faces[slot].AddRange(new[] {first,first+i-1,first+i});
            }
            Vector3[] rim = null;
            void Profile(float w, float h, float cut, float z, int slot)
            {
                float dx = cut/size.x, dy = cut/size.y;
                var next = new[] {
                    new Vector3(-w+dx,h,z), new Vector3(w-dx,h,z),
                    new Vector3(w,h-dy,z), new Vector3(w,-h+dy,z),
                    new Vector3(w-dx,-h,z), new Vector3(-w+dx,-h,z),
                    new Vector3(-w,-h+dy,z), new Vector3(-w,h-dy,z)
                };
                if (rim == null)
                {
                    var back = (Vector3[])next.Clone();
                    System.Array.Reverse(back);
                    Face(slot,back);
                }
                else for (int i=0; i<8; i++)
                {
                    int j = (i+1)%8;
                    Face(slot,rim[i],rim[j],next[j],next[i]);
                }
                rim = next;
            }
            if (spring)
            {
                Profile(.5f,.5f,.006f,.5f,1);
                Profile(.5f,.5f,.006f,-.22f,1);
                Profile(.46f,.36f,.005f,-.50f,1);
                Profile(.31f,.25f,.004f,-.50f,1);
                Profile(.28f,.18f,.003f,-.36f,0);
                Face(0,rim);
            }
            else
            {
                Profile(.5f,.5f,.021f,.5f,0);
                Profile(.5f,.5f,.021f,-.27f,0);
                Profile(.481f,.484f,.018f,-.50f,0);
                Profile(.462f,.468f,.016f,-.50f,1);
                Profile(.439f,.448f,.015f,-.30f,0);
                Profile(.406f,.420f,.013f,-.30f,0);
                Profile(.397f,.412f,.012f,-.30f,1);
                Face(0,rim);
            }
            var mesh = new Mesh { subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces[0],0);
            mesh.SetTriangles(faces[1],1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return OperaStageFinish.Asset(spring ? "PageSpring" : "PageBoard",mesh);
        }

        // Each window rail keeps its unit box bounds and one material. Orient the
        // grain down the length of each piece; four shared meshes cover both walls.
        public sealed class Casements
        {
            readonly Dictionary<(bool,bool),Mesh> cache = new();

            public void Finish(Renderer renderer, Material walnut)
            {
                renderer.sharedMaterial = walnut;
                var t = renderer.transform;
                var scale = t.localScale;
                bool upright = t.name.EndsWith("_FrameR") || t.name.EndsWith("_FrameL");
                bool eastWest = upright ? scale.x > scale.z : scale.x < scale.z;
                if (!cache.TryGetValue((upright,eastWest),out var mesh))
                {
                    string key = (upright ? "CasementStile" : "CasementRail") + (eastWest ? "EW" : "NS");
                    mesh = OperaStageFinish.Asset(key, Section(key,upright,eastWest));
                    cache.Add((upright,eastWest),mesh);
                }
                renderer.GetComponent<MeshFilter>().sharedMesh = mesh;
            }

            static Mesh Section(string key, bool upright, bool eastWest)
            {
                Vector3 Point(float x,float y,float z)
                {
                    if (upright) return eastWest ? new Vector3(z,y,-x) : new Vector3(x,y,z);
                    return eastWest ? new Vector3(z,x,y) : new Vector3(y,-x,z);
                }
                // The cap is a fan. Keep the origin inside every lip's
                // inward half-plane so no triangle folds back into the jamb.
                var profile = new Vector2[] {
                    new(-.42f,-.5f), new(.42f,-.5f), new(.5f,-.473f), new(.5f,-.405f),
                    new(.46f,-.355f), new(.46f,.355f), new(.5f,.405f), new(.5f,.473f),
                    new(.42f,.5f), new(-.42f,.5f), new(-.5f,.473f), new(-.5f,.405f),
                    new(-.46f,.355f), new(-.46f,-.355f), new(-.5f,-.405f), new(-.5f,-.473f)
                };
                var pos = new List<Vector3>();
                var uv = new List<Vector2>();
                var triangles = new List<int>();
                void Add(Vector2 p,float y)
                {
                    pos.Add(Point(p.x,y,p.y));
                    uv.Add(new Vector2(.53f + .18f*p.x + .57f*p.y,y+.5f));
                }
                for (int i=0;i<profile.Length;i++)
                {
                    Vector2 a = profile[i], b = profile[(i+1)%profile.Length];
                    int n = pos.Count;
                    Add(a,-.5f); Add(a,.5f); Add(b,.5f); Add(b,-.5f);
                    triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                    foreach (float end in new[]{-.5f,.5f})
                    {
                        n = pos.Count;
                        Add(Vector2.zero,end); Add(a,end); Add(b,end);
                        uv[n] = new Vector2(.5f,.5f);
                        uv[n+1] = a + uv[n];
                        uv[n+2] = b + uv[n];
                        triangles.Add(n);
                        triangles.Add(end<0 ? n+1 : n+2);
                        triangles.Add(end<0 ? n+2 : n+1);
                    }
                }
                var result = new Mesh {name=key};
                result.SetVertices(pos);
                result.SetUVs(0,uv);
                result.SetTriangles(triangles,0);
                result.RecalculateNormals();
                result.RecalculateTangents();
                return result;
            }
        }

        // One profile spans the wall thickness, including the gap left between
        // the compiled floor and the live film. It stays put when the film opens.
        public static Mesh Threshold()
        {
            var mesh = new Mesh { name = "Walnut sill", subMeshCount = 2 };
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new[] { new List<int>(), new List<int>() };
            void Strip(float from, float y, float to, float top, int slot)
            {
                int start = points.Count;
                foreach (float x in new[] { -.5f, .5f })
                {
                    points.Add(new Vector3(x, y, from));
                    points.Add(new Vector3(x, top, to));
                    uv.Add(new Vector2(from + .5f, x + .5f));
                    uv.Add(new Vector2(to + .5f, x + .5f));
                }
                faces[slot].AddRange(new[]{start,start+1,start+2,start+2,start+1,start+3});
            }
            Strip(-.62f, -.008f, -.56f, .009f, 0);
            Strip(-.56f, .009f, -.51f, .011f, 1);
            Strip(-.51f, .011f, -.47f, .009f, 1);
            Strip(-.47f, .009f, .5f, .009f, 0);
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(faces[0], 0);
            mesh.SetTriangles(faces[1], 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return OperaStageFinish.Asset("Threshold", mesh);
        }

        public static void FitThreshold(Transform socket, float width, float depth,
            Mesh mesh, Material walnut, Material brass)
        {
            var sill = new GameObject("OperaThreshold").transform;
            sill.SetParent(socket, false);
            sill.localScale = new Vector3(width, 1, depth);
            sill.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = sill.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { walnut, brass };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Only the oval silvering can trigger a reflection. Binding PlanarMirror
        // to the shell would render another camera whenever any wall was visible.
        public static void Vanity(Transform holder, MeshFilter shell, int slot, Material silver)
        {
            var b = shell.sharedMesh.GetSubMesh(slot).bounds;
            var toRoom = holder.worldToLocalMatrix * shell.transform.localToWorldMatrix;
            var center = toRoom.MultiplyPoint3x4(b.center);
            var extent = toRoom.MultiplyVector(b.extents);
            const int sides = 48; // oval() in m4side_green
            var v = new Vector3[sides + 1];
            var triangles = new int[sides * 3];
            for (int i = 0; i < sides; ++i)
            {
                float angle = 2 * Mathf.PI * i / sides;
                v[i+1] = new Vector3(Mathf.Abs(extent.x) * Mathf.Cos(angle),
                                      Mathf.Abs(extent.y) * Mathf.Sin(angle), 0);
                triangles[i*3+1] = (i+1) % sides + 1;
                triangles[i*3+2] = i + 1;
            }
            var mesh = new Mesh { name = "Vanity silver", vertices = v, triangles = triangles };
            mesh.RecalculateNormals();
            var pane = new GameObject("Vanity silver");
            pane.transform.SetParent(holder, false);
            pane.transform.localPosition = center + Vector3.back * (Mathf.Abs(extent.z) + .002f);
            pane.AddComponent<MeshFilter>().sharedMesh = OperaStageFinish.Asset("VanityPane", mesh);
            var renderer = pane.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = silver;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var mirror = pane.AddComponent<NullSpace.Rendering.PlanarMirror>();
            mirror.Configure(renderer, Vector3.back, Vector3.zero);
            mirror.ResolutionScale = .45f;
            mirror.Hdr = true;
        }

        // The original item seats keep their interaction volumes and placement
        // anchors. Replace only the thin flat plates underneath the removable gels.
        public static void GelTrays(Transform points, Material bronze, Material brass)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new[] { new List<int>(), new List<int>() };
            int previous = 0;
            void Ring(float w, float h, float cut, int material)
            {
                int start = vertices.Count;
                float k = w-cut;
                foreach (var v in new[] { new Vector2(-k,-w), new Vector2(-w,-k), new Vector2(-w,k),
                    new Vector2(-k,w), new Vector2(k,w), new Vector2(w,k), new Vector2(w,-k), new Vector2(k,-w) })
                {
                    vertices.Add(new Vector3(v.x,h,v.y));
                    uv.Add(v+Vector2.one*.5f);
                }
                if (start > 0)
                    for (int i=0; i<8; ++i)
                    {
                        int j = (i+1)%8;
                        faces[material].AddRange(new[] { previous+i, previous+j, start+j, previous+i, start+j, start+i });
                    }
                previous = start;
            }
            Ring(.5f,-.5f,.076f,0);
            Ring(.5f,.4f,.076f,0);
            Ring(.483f,.84f,.067f,1);
            Ring(.45f,.84f,.058f,1);
            Ring(.426f,.5f,.055f,0);
            Ring(.35f,.5f,.047f,0);
            Ring(.336f,.5f,.042f,1);
            for (int i=2;i<8;i++)
            {
                faces[0].AddRange(new[] { previous, previous+i-1, previous+i });
                faces[0].AddRange(new[] { 0, i, i-1 });
            }
            var mesh = new Mesh { name = "Filter tray", subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces[0],0);
            mesh.SetTriangles(faces[1],1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh = OperaStageFinish.Asset("FilterTray",mesh);
            foreach (string id in new[] { "GelRack_1", "GelRack_2", "GelPort_13" })
            {
                var plate = points.Find($"ItemSlot_{id}/ItemSlot_{id}_Base");
                if (!plate) continue;
                plate.GetComponent<MeshFilter>().sharedMesh = mesh;
                plate.GetComponent<MeshRenderer>().sharedMaterials = new[] { bronze, brass };
            }
        }

        public static void Mount(Transform lamp, Material bronze, Material brass)
        {
            Transform hanger = lamp.Find(lamp.name+"_Hanger");
            if (!hanger) return;
            // Keep the hanger pivot and the moving head intact. A split yoke
            // carries the lamp on either side, clear of the lens in all three aims.
            void Part(string name, Vector3 p, Vector3 size, Material mat)
            {
                var t = new GameObject(name).transform;
                t.SetParent(lamp,false);
                t.localPosition = p;
                t.localScale = size;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var renderer = t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            float ceiling = hanger.localPosition.y + hanger.localScale.y*.5f;
            const float crosshead = .34f;
            if (ceiling > crosshead)
            {
                hanger.localPosition = Vector3.up*((ceiling+crosshead)*.5f);
                hanger.localScale = new Vector3(.04f,ceiling-crosshead,.04f);
            }
            hanger.GetComponent<Renderer>().sharedMaterial = bronze;
            Part("Crosshead",new Vector3(0,.34f,0),new Vector3(.44f,.062f,.084f),bronze);
            Part("Ferrule",new Vector3(0,.404f,0),new Vector3(.085f,.066f,.085f),brass);
            foreach (float side in new[]{-1f,1f})
            {
                float x = side*.189f;
                Part("Yoke",new Vector3(x,.063f,0),new Vector3(.029f,.531f,.039f),bronze);
                Part("Hub",new Vector3(x,-.142f,0),new Vector3(.052f,.056f,.053f),brass);
            }
            Part("Shoe",new Vector3(0,-.212f,0),new Vector3(.427f,.043f,.102f),bronze);
        }
    }
}
