using System;
using NullSpace.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    // Everything here is generated together with C7. No collider, independent shadow caster
    // or per-frame mesh rebuild. Keep generated materials outside the source art directory.
    static class OperaStageFinish
    {
        const string Root = GreyboxLevelStyle.MaterialsFolder + "/MAT_Art_C7Opera_Detail_";

        internal static T Asset<T>(string key, T source) where T : Object
        {
            string path = Root + key + (source is Material ? ".mat" : ".asset");
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(source, path);
                return source;
            }
            EditorUtility.CopySerialized(source, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(source);
            return existing;
        }

        // Keep the original theatre albedo. R/A carry independent metal and polish masks.
        // The edges pick up the light, tarnish gathers in the recesses and oil follows the grain.
        public static Material Finish(Material original, bool metal)
        {
            const int n = 256;
            string key = metal ? "HandledBrass" : "OiledOak";
            var map = new Texture2D(n,n,TextureFormat.RGBA32,true,true) { name = key + " Mask", anisoLevel = 4 };
            var pixels = new Color32[n*n];
            for (int y=0; y<n; ++y)
            for (int x=0; x<n; ++x)
            {
                float u = (x+.5f)/n, v = (y+.5f)/n;
                float edge = Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v));
                float wear = 1f-Mathf.SmoothStep(0,1,Mathf.Clamp01(edge*18f));
                float cloud = Mathf.PerlinNoise(u*5.5f,v*4.7f);
                float grain = Mathf.PerlinNoise(u*111f + cloud*2f,v*3f);
                float nick = Mathf.PerlinNoise(u*3.3f,v*146f+u*14f) > .74f ? .16f : 0;
                float polish = metal ? .31f+.36f*cloud+.19f*wear-nick : .27f+.23f*grain+.10f*cloud+.09f*wear;
                pixels[y*n+x] = new Color(metal ? .42f+.43f*cloud+.09f*wear : 0, 0, 0, polish);
            }
            map.SetPixels32(pixels);
            map.Apply(true);
            var surface = new Material(original) { name = key };
            surface.SetTexture("_MetallicGlossMap", Asset(key+"Mask", map));
            surface.SetFloat("_Smoothness",1);
            surface.EnableKeyword("_METALLICSPECGLOSSMAP");
            return Asset(key,surface);
        }

        static MeshRenderer Render(Transform parent, string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // Keep the lift skin within its original rim height. The dark stock deck
        // under the oak remains visible through the seams between the boards.
        public static void LiftDeck(Transform lift, Material timber, Material steel, Material brass)
        {
            foreach (Transform child in lift)
            {
                if (child.name.EndsWith("_Deck")) child.GetComponent<MeshRenderer>().sharedMaterial = steel;
                if (child.name.Contains("_Rim")) child.GetComponent<MeshRenderer>().enabled = false;
            }
            var oak = new System.Collections.Generic.List<CombineInstance>();
            var metal = new System.Collections.Generic.List<CombineInstance>();
            var studs = new System.Collections.Generic.List<CombineInstance>();
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var pin = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            void Bar(float x, float y, float z, float w, float h, float d)
            {
                metal.Add(new CombineInstance { mesh = cube, transform =
                    Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.identity,new Vector3(w,h,d)) });
            }
            for (int i=0; i<24; ++i)
            {
                float x = (i-11.5f)*.22f;
                oak.Add(new CombineInstance { mesh = cube, transform =
                    Matrix4x4.TRS(new Vector3(x,.09f,0),Quaternion.identity,new Vector3(.215f,.03f,3.283f)) });
            }
            foreach (int side in new[] {-1,1})
            {
                Bar(0,.075f,side*1.696f,5.491f,.066f,.101f);
                Bar(side*2.695f,.061f,0,.103f,.094f,3.286f);
                Bar(side*2.739f,-.035f,0,.021f,.12f,3.46f);
                for (int i=-6; i<=6; ++i)
                    studs.Add(new CombineInstance { mesh = pin, transform = Matrix4x4.TRS(
                        new Vector3(i*.43f,.105f,side*1.695f),Quaternion.identity,new Vector3(.039f,.005f,.039f)) });
                for (int i=-4; i<=4; ++i)
                    studs.Add(new CombineInstance { mesh = pin, transform = Matrix4x4.TRS(
                        new Vector3(side*2.696f,.105f,i*.37f),Quaternion.identity,new Vector3(.039f,.005f,.039f)) });
            }
            void Bind(string key, System.Collections.Generic.List<CombineInstance> parts, Material material)
            {
                var mesh = new Mesh { name = key };
                mesh.CombineMeshes(parts.ToArray(),true,true);
                if (parts == oak)
                {
                    // Sample the same metre-scale grain as the fixed stage. A cube's
                    // default UV would squeeze a full plank pattern into each strip.
                    var uv = mesh.uv;
                    var vertices = mesh.vertices;
                    var normals = mesh.normals;
                    for (int i=0; i<uv.Length; ++i)
                    {
                        if (normals[i].y < .99f) continue;
                        var p = vertices[i];
                        float board = Mathf.Floor(p.x/.22f);
                        uv[i] = new Vector2(p.x,p.z + Mathf.Repeat(board*.38197f,1f));
                    }
                    mesh.uv = uv;
                    mesh.RecalculateTangents();
                }
                Render(lift,key,Asset(key,mesh),material);
            }
            Bind("PitPlanks",oak,timber);
            Bind("PitChannel",metal,steel);
            Bind("PitStuds",studs,brass);
        }

        // A single continuous pleated surface. The two gold bindings follow the folds;
        // separate strips would float above the valleys as the curtain lifts.
        public static Transform Drape(Transform platform, Material velvet, Material brass, Material steel)
        {
            const int cols = 19*12+1;
            float[] rows = { 0, .046f, .098f, .175f, .224f, 1.13f, 2.6f, 3.76f };
            int faceCount = cols * rows.Length;
            var vertices = new Vector3[faceCount*2];
            var uv = new Vector2[vertices.Length];
            var red = new System.Collections.Generic.List<int>();
            var gold = new System.Collections.Generic.List<int>();
            for (int j=0; j<rows.Length; ++j)
            for (int i=0; i<cols; ++i)
            {
                float u = i/(float)(cols-1), v = rows[j]/3.76f;
                float wave = Mathf.PI*38f*u + .21f*(1-v)*Mathf.Sin(31*u);
                float ridge = .5f-.5f*Mathf.Cos(wave);
                float hem = (1-v)*(.024f*ridge + .012f*Mathf.Sin(u*29));
                int a = i+j*cols;
                vertices[a] = new Vector3((u-.5f)*6.76f, rows[j]-3.76f+hem,
                    -.069f-(.093f+.026f*(1-v))*ridge);
                uv[a] = new Vector2(u*3f,v);
                vertices[a+faceCount] = vertices[a] + Vector3.forward*.029f;
                uv[a+faceCount] = uv[a];
                if (j==0 || i==0) continue;
                var indices = j==2 || j==4 ? gold : red;
                indices.Add(a-cols-1); indices.Add(a-1); indices.Add(a);
                indices.Add(a-cols-1); indices.Add(a); indices.Add(a-cols);
                int b=a+faceCount;
                red.Add(b-cols-1);red.Add(b);red.Add(b-1);
                red.Add(b-cols-1);red.Add(b-cols);red.Add(b);
            }
            var mesh = new Mesh { name = "Pleated velvet", vertices = vertices, uv = uv, subMeshCount = 2 };
            mesh.SetTriangles(red,0);
            mesh.SetTriangles(gold,1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var wine = new Material(velvet) { name = "Fly drape worn wine velvet" };
            wine.SetColor("_BaseColor",velvet.GetColor("_BaseColor") * new Color(.41f,.31f,.43f,1));
            wine.SetFloat("_Smoothness",.25f);
            var braid = new Material(brass) { name = "Dull gold braid on fly drape" };
            braid.SetColor("_BaseColor",brass.GetColor("_BaseColor") * new Color(.69f,.62f,.53f,1));
            braid.SetFloat("_Smoothness",.36f);
            var drapeWine = Asset("DrapeWine",wine);
            var r = Render(platform,"Velvet and woven borders",Asset("Drape",mesh),drapeWine);
            r.sharedMaterials = new[] { drapeWine, Asset("DrapeBraid",braid) };
            r.transform.localPosition = new Vector3(0,1.86f,0);
            // Keep the dark batten inside the travel envelope and the end caps
            // threaded through the cloth. It follows the same fabric pivot.
            var weight = Render(r.transform, "Grand curtain lower batten",
                Resources.GetBuiltinResource<Mesh>("Cube.fbx"), steel);
            weight.transform.localPosition = new Vector3(0,-3.723f,-.097f);
            weight.transform.localScale = new Vector3(6.751f,.061f,.119f);
            foreach (int side in new[] {-1,1})
            {
                var cap = Render(r.transform, "Batten steel shoe",
                    Resources.GetBuiltinResource<Mesh>("Cube.fbx"), steel);
                cap.transform.localPosition = new Vector3(side*3.322f,-3.692f,-.113f);
                cap.transform.localScale = new Vector3(.083f,.097f,.182f);
            }
            return r.transform;
        }

        // Two fixed teasers in front of the moving cloth, not extra walls. Shape
        // their bottom edges so the lower view opens onto the actual stage.
        public static void SideMask(Transform stage, Material cloth)
        {
            var material = new Material(cloth) { name = "Charcoal fly masking" };
            material.SetColor("_BaseColor",new Color(.108f,.074f,.102f));
            material=Asset("FlyMaskMaterial",material);
            const int cols=80;
            var v=new Vector3[(cols+1)*4];
            var uv=new Vector2[v.Length];
            var tri=new int[cols*12];
            foreach (int side in new[] {-1,1})
            {
                for(int k=0;k<=cols;k++)
                {
                    float u=k/(float)cols;
                    float x=side*(4.42f+1.745f*u);
                    float y=4.53f+1.94f*Mathf.Pow(1-u,2.7f)+.027f*Mathf.Sin(70*u);
                    float z=2.43f-.13f*Mathf.Cos(70*u)-.031f*Mathf.Sin(45*u)
                        +.12f*Mathf.Pow(1-u,2);
                    int n=k*4;
                    v[n]=new Vector3(x,y,z);
                    v[n+1]=new Vector3(x,7.18f,z*.45f+1.343f);
                    v[n+2]=new Vector3(x,y,z+.034f);
                    v[n+3]=new Vector3(x,7.18f,z*.45f+1.377f);
                    uv[n]=uv[n+2]=new Vector2(u,0);
                    uv[n+1]=uv[n+3]=new Vector2(u,1);
                    if(k==0)continue;
                    int o=(k-1)*12;
                    tri[o]=n-4;tri[o+1]=n+1;tri[o+2]=n;tri[o+3]=n+1;tri[o+4]=n-4;tri[o+5]=n-3;
                    tri[o+6]=n-2;tri[o+7]=n+2;tri[o+8]=n+3;tri[o+9]=n+3;tri[o+10]=n-1;tri[o+11]=n-2;
                    if(side<0) for(int j=o;j<o+12;j+=3)(tri[j+1],tri[j+2])=(tri[j+2],tri[j+1]);
                }
                var id=side<0 ? "Fly Mask Left" : "Fly Mask Right";
                var mesh=new Mesh {name=id,vertices=v,uv=uv,triangles=tri};
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                Render(stage,id,Asset(id.Replace(" ",""),mesh),material);
            }
        }

        // A pair of grooved sheaves, retaining studs and a graduation scale. Bake the
        // small fittings into a single draw. Negative Z faces the operator at the desk.
        public static void Winch(Transform rack, Material brass)
        {
            var pieces = new System.Collections.Generic.List<CombineInstance>();
            var round = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var bar = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            void Pin(float x,float y,float z,float diameter,float depth)
            {
                pieces.Add(new CombineInstance { mesh=round,
                    transform=Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.Euler(90,0,0),
                        new Vector3(diameter,depth*.5f,diameter)) });
            }
            void Line(float x,float y,float z,float w,float h,float angle=0)
            {
                pieces.Add(new CombineInstance { mesh=bar,
                    transform=Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.Euler(0,0,angle),
                        new Vector3(w,h,.009f)) });
            }
            foreach (int sign in new[] {-1,1})
            {
                float x = sign*.17f;
                Pin(x,2.097f,-.159f,.147f,.036f);
                Pin(x,2.097f,-.198f,.047f,.048f);
                for (int i=0;i<4;i++) Line(x,2.097f,-.182f,.17f,.009f,45*i);
                foreach (float y in new[] {.90f,1.43f,2.24f}) Pin(sign*.365f,y,-.166f,.032f,.032f);
                Line(sign*.306f,1.55f,-.115f,.007f,1.232f);
                Line(x,1.946f,-.125f,.209f,.015f);
            }
            Line(0,1.465f,-.111f,.009f,1.072f);
            for (int i=0; i<=16; ++i) Line(0,1.07f+i*.038125f,-.122f,i%4==0 ? .064f : .032f,.005f);
            var mesh = new Mesh { name="Winch fittings" };
            mesh.CombineMeshes(pieces.ToArray(),true,true);
            Render(rack, "Twin sheaves and travel scale", Asset("FlyBrass",mesh), brass);
        }

        public static void Lever(Transform lever, Material oak, Material brass)
        {
            lever.Find("CueGo_Go_Desk_Post").GetComponent<MeshRenderer>().sharedMaterial = oak;
            lever.Find("CueGo_Go_Desk_Pivot/CueGo_Go_Desk_Handle").GetComponent<MeshRenderer>().sharedMaterial = brass;
            var bar = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var hardware = new System.Collections.Generic.List<CombineInstance>();
            void Band(Vector3 at, Vector3 size) => hardware.Add(new CombineInstance {
                mesh = bar, transform = Matrix4x4.TRS(at,Quaternion.identity,size) });
            // Sink the brass shoe 2 mm into the stage: the timber post ends at y=0.
            Band(Vector3.up*.025f,new Vector3(.254f,.054f,.254f));
            Band(Vector3.up*.83f,new Vector3(.228f,.047f,.228f));
            foreach (float y in new[] {.098f,.147f,.74f,.78f})
                Band(Vector3.up*y,new Vector3(.194f,.012f,.194f));
            for (int i=-1;i<=1;i++)
                Band(new Vector3(i*.041f,.445f,.091f),new Vector3(.006f,.502f,.004f));
            hardware.Add(new CombineInstance {
                mesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx"),
                transform = Matrix4x4.TRS(new Vector3(0,.9f,.045f),Quaternion.Euler(0,0,90),
                    new Vector3(.118f,.119f,.118f)) });
            var mesh = new Mesh { name = "Go lever hardware" };
            mesh.CombineMeshes(hardware.ToArray(),true,true);
            Render(lever,"Brass pivot and foot",Asset("LeverBrass",mesh),brass);
        }

        static Mesh Dust()
        {
            const int count = 124;
            var v = new Vector3[4*count];
            var seed = new Vector2[v.Length];
            var uv = new Vector2[v.Length];
            var triangles = new int[count*6];
            var rng = new System.Random(113);
            float Sample() => (float)rng.NextDouble();
            for (int i=0; i<count; ++i)
            {
                var center = new Vector3((Sample()-.5f)*2.66f,.28f+Sample()*2.87f,1.88f+Sample()*2.64f);
                var phase = new Vector2(Sample(),Sample());
                for (int j=0;j<4;++j)
                {
                    v[4*i+j] = center;
                    seed[4*i+j] = phase;
                    uv[4*i+j] = new Vector2(j%2,j/2);
                }
                int a = 4*i;
                triangles[6*i] = a; triangles[6*i+1] = a+1; triangles[6*i+2] = a+2;
                triangles[6*i+3] = a+2; triangles[6*i+4] = a+1; triangles[6*i+5] = a+3;
            }
            return Asset("Motes",new Mesh { name = "Suspended dust", vertices = v, uv = uv, uv2 = seed,
                triangles = triangles, bounds = new Bounds(new Vector3(0,1.7f,3.1f), new Vector3(3.4f,3.7f,3.4f)) });
        }

        public static void Lighting(LevelBuildContext ctx, Transform stage, Light rake)
        {
            Material Look(string name)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Shaders/SHD_Opera"+name+".shader");
                if (!shader) throw new InvalidOperationException("Missing opera shader: " + name);
                return Asset(name,new Material(shader) { name = "Opera " + name });
            }
            var floor = Render(stage,"Light at 113",Resources.GetBuiltinResource<Mesh>("Quad.fbx"),Look("Threshold"));
            floor.transform.localPosition = new Vector3(0,.005f,3.08f);
            floor.transform.localRotation = Quaternion.Euler(90,0,0);
            floor.transform.localScale = new Vector3(4.9f,3.8f,1);
            var air = Render(stage,"Dust in the rake",Dust(),Look("Motes"));
            air.enabled = floor.enabled = false;
            stage.gameObject.AddComponent<OperaDoorLight>().Configure(ctx.Graph,rake,floor,air);
        }
    }
}
