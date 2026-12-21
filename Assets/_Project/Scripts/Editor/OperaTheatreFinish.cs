using System;
using System.Collections.Generic;
using NullSpace.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    // P11. All fittings use room space, metres. Only generated visual meshes are replaced;
    // no change to the imported model, moving scenery, sensor logic or collision.
    static class OperaTheatreFinish
    {
        enum Finish { Sun, Rope, Moon, Workshop, BoxTextiles, MoonScenic, MoonFly }

        sealed class Relief
        {
            readonly List<Vector3> points = new();
            readonly List<Vector3> fibre = new();
            readonly List<int>[] faces;
            public Relief(int slots)
            {
                faces = new List<int>[slots];
                for (int i = 0; i < slots; i++) faces[i] = new List<int>();
            }

            public void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                for (int j = 0; j < 4; ++j) fibre.Add(Vector3.zero);
                faces[slot].AddRange(new[] {i,i+1,i+2, i+2,i+3,i});
            }

            public void Tri(int slot, Vector3 a, Vector3 b, Vector3 c)
            {
                int i=points.Count;
                points.Add(a); points.Add(b); points.Add(c);
                for(int j=0;j<3;j++) fibre.Add(Vector3.zero);
                faces[slot].AddRange(new[]{i,i+1,i+2});
            }

            public void Margin(float a,float b,float c,float d)
            {
                int i=fibre.Count-4;
                fibre[i++]=Vector3.right*a; fibre[i++]=Vector3.right*b;
                fibre[i++]=Vector3.right*c; fibre[i]=Vector3.right*d;
            }

            // Sweep a cable around a rail in the XY plane, with small varying depth.
            // Neighbouring rings share vertices. This keeps the coil smooth but
            // preserves the hard cast edges of the fittings.
            public void Cable(int slot, Func<float, Vector3> path, float radius, int steps, int sides = 8)
            {
                float run = 0;
                Vector3 previous = path(0);
                for (int j = 0; j <= steps; ++j)
                {
                    float u = (float)j / steps;
                    Vector3 p = path(u);
                    run += Vector3.Distance(p, previous);
                    previous = p;
                    Vector3 axis = (path(u + .0001f) - path(u - .0001f)).normalized;
                    Vector3 tangent = Vector3.Cross(axis, Vector3.forward).normalized;
                    if (tangent.sqrMagnitude < .5f) tangent = Vector3.right;
                    Vector3 normal = Vector3.Cross(axis, tangent);
                    int root = points.Count;
                    for (int k = 0; k < sides; ++k)
                    {
                        float v = k * 2 * PI / sides;
                        points.Add(p + radius * (Cos(v)*tangent + Sin(v)*normal));
                        fibre.Add(new Vector3(run,Cos(v),Sin(v)));
                        if (j == 0) continue;
                        int a = root + k, b = root + (k + 1) % sides;
                        faces[slot].AddRange(new[] {a-sides,b-sides,b, b,a,a-sides});
                    }
                }
            }

            public MeshRenderer Place(Transform parent, string name, string key, Finish finish, params string[] palette)
            {
                var mesh = new Mesh { name = name };
                var all = new List<int>();
                var colours = new Color32[points.Count];
                for (int i = 0; i < faces.Length; i++)
                {
                    ColorUtility.TryParseHtmlString(palette[i], out Color paint);
                    paint = paint.linear;
                    paint.a = i * .125f;
                    foreach (int vertex in faces[i]) colours[vertex] = paint;
                    all.AddRange(faces[i]);
                }
                mesh.SetVertices(points);
                mesh.SetUVs(0,fibre);
                mesh.SetColors(colours);
                mesh.SetTriangles(all,0);
                mesh.RecalculateNormals();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = OperaStageFinish.Asset(key, mesh);
                var r = go.AddComponent<MeshRenderer>();
                var surface = new Material(Shader.Find("NullSpace/SHD_C7_Fittings")) {name = key + " finish"};
                surface.SetFloat("_Finish",(float)finish);
                r.sharedMaterial = OperaStageFinish.Asset(key+"Finish",surface);
                r.shadowCastingMode = ShadowCastingMode.Off;
                return r;
            }
        }

        // One hooded score lamp; don't repeat it down the whole pit.
        public static void PitScorePractical(Transform shell)
        {
            var parts=new Relief(3);
            const float x=-4.67f, z=.92f;
            parts.Cable(0,t=>new Vector3(x-.21f+.30f*t,
                1.11f+.56f*t-.29f*t*t,z+.15f+.12f*t),.012f,24);
            parts.Cable(1,t=>new Vector3(x-.235f+.47f*t,1.405f,z+.258f),.013f,24);
            for(int k=0;k<20;k++)
            {
                float a=k*PI/20,b=(k+1)*PI/20;
                Vector3 Hood(float t,float u)=>new Vector3(x+u*.235f,
                    1.405f+.076f*Sin(t),z+.258f+.066f*Cos(t));
                var A=Hood(a,-1);var B=Hood(b,-1);
                var C=Hood(b,1);var D=Hood(a,1);
                parts.Quad(1,A,B,C,D);
                parts.Quad(0,D,C,B,A);
            }
            var left=new Vector3(x-.206f,1.409f,z+.21f);
            var right=left+Vector3.right*.412f;
            parts.Quad(2,left,right,right+Vector3.forward*.093f,left+Vector3.forward*.093f);
            parts.Place(shell,"Single hooded score lamp","PitScoreLamp",Finish.BoxTextiles,"#35271B","#886B42","#DFAD70");
        }

        // Two near-side silhouettes only: the grandstand still shares one architectural rhythm.
        public static void StallsBoxStories(Transform shell)
        {
            const float x = 7.695f;
            var tied = new Relief(2);
            Vector3 Drape(float u, float v)
            {
                float pinch = 1 - .72f * Exp(-Pow((v-.57f)/.15f, 2));
                return new Vector3(x + .11f*v + .045f*Cos(u*PI*11)*pinch,
                    5.88f-1.75f*v + .095f*Pow(u,2)*v,
                    -7.25f-.91f + .21f*v*v + u*.71f*pinch);
            }
            for(int u=0;u<28;u++)
                for(int v=0;v<20;v++)
                    tied.Quad(0,Drape(u/28f,v/20f),Drape(u/28f,(v+1)/20f),
                        Drape((u+1)/28f,(v+1)/20f),Drape((u+1)/28f,v/20f));
            tied.Cable(1,u => Drape(u,.57f)-Vector3.right*.045f,.014f,18);
            tied.Cable(1,v => Drape(.51f,.57f)+new Vector3(-.037f,-.27f*v,.12f*v*v),.012f,15);
            tied.Place(shell,"First box gathered velvet","StallsBoxGather",Finish.BoxTextiles,"#65303A","#A08246");

            var second = new Relief(3);
            Vector3 Shawl(float u,float v) => new Vector3(x+.16f+.20f*v+.022f*Cos(u*PI*8),
                5.10f-.72f*v-.14f*Sin(u*PI)*v+.12f*u,
                -2.62f+u*.40f+.11f*v);
            for(int u=0;u<16;u++)
                for(int v=0;v<10;v++)
                    second.Quad(v==9?1:0,Shawl(u/16f,v/10f),Shawl(u/16f,(v+1)/10f),
                        Shawl((u+1)/16f,(v+1)/10f),Shawl((u+1)/16f,v/10f));
            // Folded programme leaning against the sill, left of the shawl.
            var a=new Vector3(x+.14f,4.31f,-2.97f);
            var b=a+Vector3.forward*.21f;
            var h=new Vector3(.09f,.28f,.035f);
            second.Quad(2,a,b,b+h,a+h);
            second.Quad(1,a+h,b+h,(a+b)*.5f+h*1.11f,a+h);
            second.Place(shell,"Second box shawl and programme","StallsBoxProgramme",Finish.BoxTextiles,
                "#355550","#A3844C","#BEA783");
        }

        // A shallow acoustic hood on the existing rear wall. Its front sweeps
        // back in the middle to frame the stage before the vault opens overhead.
        public static void StallsCanopy(Transform shell)
        {
            const string kit="Assets/_Project/Art/Chapter7/OperaReference/Materials/M_C7R_";
            Material Source(string n) => UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(kit+n+".mat");
            var wood=Source("WorkOak");
            var edge=Source("PatinatedTrim");
            var felt=Source("Black");
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var inds=new[] { new List<int>(),new List<int>(),new List<int>() };
            void Quad(int m,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int o=points.Count;
                points.AddRange(new[]{a,b,c,d});
                Vector3 n=Vector3.Cross(b-a,d-a);
                Vector2 Uv(Vector3 p) => Mathf.Abs(n.x)>Mathf.Abs(n.z)&&Mathf.Abs(n.x)>Mathf.Abs(n.y)
                    ? new Vector2(p.z*.62f,p.y*.58f) : Mathf.Abs(n.y)>Mathf.Abs(n.z)
                    ? new Vector2(p.z*.62f,p.x*.35f) : new Vector2(p.x*.42f,p.y*.72f);
                uv.AddRange(new[]{Uv(a),Uv(b),Uv(c),Uv(d)});
                inds[m].AddRange(new[]{o,o+1,o+2,o+2,o+3,o});
            }
            const float half=2.85f, back=-12.970f;
            Vector3 Lip(float x)
            {
                float t=x/half;
                // Narrower in the hall than against the back wall. The west
                // clue window stays visible over the side in the legal lookout.
                return new Vector3(.59f*x,2.81f+.057f*t*t,-8.78f-1.04f*t*t);
            }
            for(int k=0;k<100;k++)
            {
                float x1=Lerp(-half,half,k/100f),x2=Lerp(-half,half,(k+1)/100f);
                Vector3 a=Lip(x1), b=Lip(x2);
                var c=new Vector3(x1,a.y+.69f,back); var d=new Vector3(x2,b.y+.69f,back);
                Quad(0,c,d,b,a);
                Quad(0,a,b,b+Vector3.up*.253f,a+Vector3.up*.253f);
                Quad(2,c+Vector3.up*.38f,a+Vector3.up*.31f,b+Vector3.up*.31f,d+Vector3.up*.38f);
                var seam=new Vector3(0,.05f,.006f);
                Quad(1,a+seam,b+seam,b+seam+Vector3.up*.024f,a+seam+Vector3.up*.024f);
                Quad(0,a+Vector3.up*.253f,b+Vector3.up*.253f,b+Vector3.up*.31f,a+Vector3.up*.31f);
            }
            for(int i=-2;i<=2;i++)
            {
                // Dark timber lining seams run toward the auditorium, not along the wall.
                float x=i*1.04f;
                Vector3 a=Lip(x-.018f),b=Lip(x+.018f);
                Quad(2,new Vector3(x-.018f,a.y+.638f,back+.02f),new Vector3(x+.018f,b.y+.638f,back+.02f),
                    b+new Vector3(0,-.021f,-.082f),a+new Vector3(0,-.021f,-.082f));
            }
            foreach (int side in new[]{-1,1})
            {
                Vector3 a=Lip(half*side);
                // Close the side and lead the cantilever back into the back wall, not the aisle.
                var b=new Vector3(half*side,a.y+.69f,back);
                if(side>0) Quad(0,a,b,b+Vector3.up*.38f,a+Vector3.up*.31f);
                else Quad(0,b,a,a+Vector3.up*.31f,b+Vector3.up*.38f);
                Vector3 g=new Vector3(half*side,.0f,back+.02f), h=g-Vector3.right*(side*.27f);
                Vector3 u=Vector3.up;
                if(side>0) Quad(0,h,g,g+u*3.61f,h+u*3.61f);
                else Quad(0,g,h,h+u*3.61f,g+u*3.61f);
            }
            var mesh=new Mesh{name="Stalls entrance hood",subMeshCount=3};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);
            for(int i=0;i<3;i++)mesh.SetTriangles(inds[i],i);
            mesh.RecalculateNormals();mesh.RecalculateTangents();
            var go=new GameObject("Stalls entrance hood");go.transform.SetParent(shell,false);
            go.AddComponent<MeshFilter>().sharedMesh=OperaStageFinish.Asset("StallsEntryHood",mesh);
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterials=new[]{wood,edge,felt};
            r.shadowCastingMode=ShadowCastingMode.Off;
        }

        // A work curtain screens half the cabinet from the entrance. It hangs
        // wholly over the existing, solid counter; no loose cloth in the aisle.
        // Re-review 2026-12-21: its hem rides at about 2.4 m (was 1.35 m), so the
        // row of compartments reads whole from the entrance; same width.
        public const float CloakCurtainHem = 2.4f;

        public static void CloakDivider(Transform shell)
        {
            const string kit="Assets/_Project/Art/Chapter7/OperaReference/Materials/M_C7R_";
            Material Source(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(kit+name+".mat");
            var cloth=new Material(Source("Curtain")) { name = "Cloakroom velvet" };
            cloth.SetColor("_BaseColor",new Color(.255f,.080f,.071f));
            cloth.SetFloat("_Cull",0);
            cloth.SetFloat("_Metallic",0);
            cloth.SetFloat("_Smoothness",.075f);
            cloth.SetFloat("_SpecularHighlights",0);
            cloth.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            cloth=OperaStageFinish.Asset("CloakDividerVelvet",cloth);
            const int cols=120,rows=20;
            var vertices=new Vector3[(cols+1)*(rows+1)];
            var uv=new Vector2[vertices.Length];
            var tri=new int[cols*rows*6];
            Vector3 Panel(float u,float t)
            {
                float scallop=.21f*Pow(u,7)+.064f*Sin(10*u)+.021f*Sin(46*u);
                float phase=2*PI*(u*11+.13f*Sin(12*u)+.33f*Sin(8*u)*(1-t));
                float x=-2.473f+2.951f*u-.159f*(1-t)*Pow(u,4);
                float z=-.066f+.066f*Sin(phase)*(1-.22f*t)+.022f*Sin(11*u);
                return new Vector3(x,Lerp(CloakCurtainHem+scallop,3.43f,t),z);
            }
            for(int j=0;j<=rows;j++)
            for(int k=0;k<=cols;k++)
            {
                float u=k/(float)cols,t=j/(float)rows;
                int i=j*(cols+1)+k;
                vertices[i]=Panel(u,t);
                uv[i]=new Vector2(u*1.7f,t*.91f);
                if (j==0 || k==0) continue;
                int o=((j-1)*cols+k-1)*6;
                tri[o]=i-cols-2;tri[o+1]=i-1;tri[o+2]=i;
                tri[o+3]=i;tri[o+4]=i-cols-1;tri[o+5]=i-cols-2;
            }
            var mesh=new Mesh{name="Cloak counter curtain",vertices=vertices,uv=uv,triangles=tri};
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            var curtain=new GameObject("Cloak counter curtain");
            curtain.transform.SetParent(shell,false);
            curtain.AddComponent<MeshFilter>().sharedMesh=OperaStageFinish.Asset("CloakDivider",mesh);
            var r=curtain.AddComponent<MeshRenderer>();
            r.sharedMaterial=cloth;
            r.shadowCastingMode=ShadowCastingMode.Off;
            var fit=new Relief(1);
            fit.Cable(0,t=>new Vector3(Lerp(-2.51f,.55f,t),3.492f,-.067f),.021f,32,12);
            fit.Cable(0,t=>new Vector3(.529f+Sin(t*PI)*.016f,3.492f+Cos(t*PI)*.027f,-.067f),.011f,12);
            for (int j=0;j<=11;j++)
            {
                int ring=j;
                fit.Cable(0,t=>new Vector3(-2.441f+ring*.2604f,3.475f+Cos(t*2*PI)*.029f,-.066f+Sin(t*2*PI)*.034f),
                    .008f,16,6);
            }
            fit.Place(shell,"Cloak curtain rod","CloakRod",Finish.Sun,"#A36B39");
            var cord=new Relief(1);
            cord.Cable(0,u=>Panel(u,.012f)+.006f*Vector3.back,.006f,120,6);
            cord.Place(shell,"Cloak woven hem","CloakHem",Finish.Workshop,"#55282C");
        }

        // The old amber cube read as a missing texture. Keep its exact plane, diameter,
        // LightSensor, renderer and material changes, including wrong-gel feedback.
        public static void Sun(Transform shell)
        {
            Transform lens = shell.parent.Find("Sensor_Sensor_Badge");
            if (lens == null) return;
            const int steps = 96;
            const float tau = PI * 2;
            var points = new Vector3[steps + 1];
            var triangles = new int[steps * 3];
            points[0] = new Vector3(0, 0, .5f);
            for (int j = 0; j < steps; ++j)
            {
                float a = j * tau / steps;
                points[j+1] = new Vector3(.5f * Cos(a), .5f * Sin(a), .5f);
                triangles[3*j+1] = j+1;
                triangles[3*j+2] = (j+1) % steps + 1;
            }
            var disk = new Mesh { name = "Amber signal", vertices = points, triangles = triangles };
            disk.RecalculateNormals();
            lens.GetComponent<MeshFilter>().sharedMesh = OperaStageFinish.Asset("AmberSignal", disk);

            var relief = new Relief(3);
            // The centre of the cast bezel follows the working badge, not a stage-camera pose.
            Vector3 centre = shell.InverseTransformPoint(lens.position);
            Vector3 Polar(float angle, float radius, float depth) =>
                centre + new Vector3(radius * Cos(angle), radius * Sin(angle), depth);
            void Turn(int slot, float inner, float outer, float back, float front)
            {
                for (int j = 0; j < steps; ++j)
                {
                    float a = j * tau / steps, b = (j+1) * tau / steps;
                    relief.Quad(slot, Polar(a,inner,back), Polar(a,outer,front),
                                      Polar(b,outer,front), Polar(b,inner,back));
                }
            }
            Turn(2,.400f,.413f,.003f,.062f);
            Turn(0,.413f,.437f,.062f,.087f);
            Turn(1,.437f,.482f,.087f,.050f);
            Turn(2,.482f,.568f,.050f,.045f);
            Turn(0,.568f,.586f,.045f,.078f);
            Turn(1,.586f,.618f,.078f,.044f);
            Turn(2,.618f,.638f,.044f,-.016f);
            for (int j = 0; j < 24; j++)
            {
                float a = tau*j/24, w = .094f;
                float radius = j%2 == 0 ? .81f : .695f;
                relief.Quad(0, Polar(a,.49f,.051f), Polar(a-w,.57f,.047f),
                               Polar(a,radius,.074f), Polar(a,.582f,.105f));
                relief.Quad(1, Polar(a,.49f,.051f), Polar(a,.582f,.105f),
                               Polar(a,radius,.074f), Polar(a+w,.57f,.047f));
            }
            relief.Place(shell, "Sun bezel", "FireCurtain", Finish.Sun, "#FAD695", "#B56E39", "#124746");
        }

        // North wall, under the practical at 13.11 m, directly over the coiled line
        // already on the packing case. Keep its profile inside the existing beam reveal.
        public static void RopeRail(Transform shell)
        {
            var rig = new Relief(5);
            void Board(int slot, Vector3 centre, Vector3 half)
            {
                Vector3 x = Vector3.right*half.x, y = Vector3.up*half.y, z = Vector3.forward*half.z;
                void Pair(Vector3 a, Vector3 b, Vector3 c)
                {
                    rig.Quad(slot,centre-a-b+c,centre+a-b+c,centre+a+b+c,centre-a+b+c);
                    rig.Quad(slot,centre-a+b-c,centre+a+b-c,centre+a-b-c,centre-a-b-c);
                }
                Pair(x,y,z); Pair(y,z,x); Pair(z,x,y);
            }
            Board(0, new Vector3(12.82f,2.077f,1.395f), new Vector3(.866f,.092f,.033f));
            Board(1, new Vector3(12.82f,2.16f,1.358f), new Vector3(.878f,.012f,.014f));
            Board(1, new Vector3(12.82f,1.994f,1.359f), new Vector3(.873f,.009f,.012f));
            for (int j = 0; j < 5; ++j)
            {
                float x = 12.14f + .34f*j;
                Board(2, new Vector3(x,2.076f,1.351f), new Vector3(.035f,.068f,.014f));
                rig.Cable(1,u => new Vector3(x,2.051f+.115f*u*u*u,1.348f-.123f*u), .018f, 9);
                if (j == 1 || j == 4) continue;
                float length = j == 0 ? 1.08f : j == 2 ? .80f : .605f;
                // Each hank has a different drop. The belaying turn pinches its neck;
                // a short tail hangs free with a dark whipping rather than a new prompt.
                for (int k = 0; k < 4; ++k)
                {
                    int layer = k;
                    Vector3 Coil(float u)
                    {
                        float a = 2*PI*u;
                        float t = .5f - .5f*Cos(a);
                        float w = .079f + .012f*layer + .029f*t - .047f*Exp(-95*(t-.17f)*(t-.17f));
                        return new Vector3(x + Sin(a)*w + .046f*Cos(j*3)*t + .016f*Sin(4*a+j)*t,
                            2.091f + .006f*layer - (length + layer*.026f)*t,
                            1.321f-.023f*layer+.010f*Sin(2*a+j)+.021f*t);
                    }
                    rig.Cable(k%3 == 0 ? 4 : 3, Coil, .0134f, 40);
                }
                rig.Cable(4, u => new Vector3(x + .083f*Cos(6*PI*u), 2.116f-length*.17f-.067f*u,
                                         1.286f+.068f*Sin(6*PI*u)), .0127f, 48);
                Vector3 End(float t) => new Vector3(x+.08f+.049f*Sin(t*4), 2.062f-length*(.16f+.57f*t),1.233f+.017f*Sin(7*t));
                rig.Cable(3, End, .013f, 16);
                rig.Cable(2, u => End(.92f+.08f*u), .016f, 4);
            }
            rig.Place(shell, "Fly ropes", "PinRail", Finish.Rope,
                "#784627", "#CA9059", "#513433", "#D1B386", "#B19469");
        }

        // The front of each profile is painted, the back covered by the next flat.
        // At the cart we see the reverse: the same sawn edge and timber stretcher.
        // Both are less than one beam reveal deep. No extra walkable surface.
        static void Scenery(Relief r, int ink, Func<float,Vector3> lower,
                            Func<float,float> height, float depth, bool reverse = false)
        {
            const int steps = 80;
            Vector3 Edge(float t) => lower(t) + Vector3.up*height(t);
            Vector3 thick = (reverse ? Vector3.back : Vector3.forward)*depth;
            for (int k=0;k<steps;k++)
            {
                float u = (float)k/steps, v = (float)(k+1)/steps;
                Vector3 a = lower(u), b = Edge(u), c = Edge(v), d = lower(v);
                r.Quad(ink,a,b,c,d);
                r.Margin(height(u),0,0,height(v));
                r.Quad(7,b,b+thick,c+thick,c);
                r.Quad(6,a,d,d+thick,a+thick);
                if (k==0) r.Quad(6,a,a+thick,b+thick,b);
                if (k==steps-1) r.Quad(6,d,c,c+thick,d+thick);
            }
        }

        // Silver-edged cut cloth. Share the actual profiles with the wall by the cart,
        // not a copy of the moon image or another light cue.
        static float Breaker(float t, int plane, int side)
        {
            float x = t + .054f*side;
            float Arc(float u, float k) => Exp(-Pow((x-u)/k,2));
            return plane switch
            {
                0 => 3.13f+2.35f*Sqrt(1-(t-1)*(t-1)*.97f),
                1 => 2.38f+1.71f*t+.75f*Arc(.68f,.20f)+.41f*Arc(.34f,.135f),
                2 => 1.51f+1.19f*t+.85f*Arc(.46f,.20f)+.33f*Arc(.14f,.125f),
                3 => .81f+1.01f*t+.56f*Arc(.73f,.187f)-.20f*Arc(.33f,.16f),
                _ => .42f+.47f*t+.23f*Cos(x*7.91f+2.6f)
            };
        }

        // The stage has three real depths here: the lip, the painted cheek/soffit
        // and the canvas. The fixed frame stays outside the live 2.2 m door.
        // It shares the wings' casein paint, not the cue's emissive material.
        public static void MoonProscenium(Transform stage)
        {
            var frame = new Relief(8);
            // The facing, arris and jamb use the same stations. No patch
            // meets the arch at a separate T-junction or leaves a pinhole.
            var ring = new List<(Vector3 Front, Vector3 Back, Vector2 Out)>();
            const float spring = 2.787f;
            void Leg(int side, bool ascending)
            {
                for(int j=0;j<35;j++)
                {
                    float t=(ascending ? j : 34-j)/35f;
                    float y=Lerp(.019f,spring+side*.043f,t);
                    float dz=Lerp(4.921f,4.655f,SmoothStep(0f,1f,
                        InverseLerp(2.13f,spring+side*.043f,y)));
                    ring.Add((new Vector3(side*1.815f,y,dz),
                              new Vector3(side*1.604f,Lerp(.019f,2.943f+side*.043f,t),4.985f),
                              new Vector2(side,0)));
                }
            }
            Leg(-1,true);
            for(int j=0;j<=104;j++)
            {
                float a=j*PI/104, t=-Cos(a), arch=Sin(a);
                Vector2 tangent=new Vector2(1.815f*arch,.83f*Cos(a)+.043f*arch);
                ring.Add((new Vector3(1.815f*t,spring+.83f*arch+.043f*t,4.655f-.048f*arch),
                          new Vector3(1.604f*t,2.943f+.657f*arch+.043f*t,4.985f),
                          new Vector2(-tangent.y,tangent.x).normalized));
            }
            Leg(1,false);

            Vector3 A(int i,int profile)
            {
                var s=ring[i];
                Vector3 outwards=s.Out;
                float rise=Max(0,s.Out.y);
                float width=.648f-.141f*rise;
                return profile switch
                {
                    0 => s.Front,
                    1 => s.Front+outwards*.067f+Vector3.back*.036f,
                    2 => s.Front+outwards*.135f+Vector3.back*.020f,
                    3 => s.Front+outwards*(width-.021f)+Vector3.forward*.034f,
                    4 => s.Front+outwards*width+Vector3.forward*.061f,
                    5 => s.Back+outwards*(width+(1-rise)*.211f)+Vector3.forward*.020f,
                    _ => s.Back
                };
            }
            int[] ink={6,7,2,7,3,0,4};
            for(int j=0;j<ring.Count-1;j++)
            for(int k=0;k<7;k++)
            {
                int n=(k+1)%7;
                // Order follows the contour from the bottom left to the right.
                // Face direction follows the contour: inner surfaces point
                // toward the opening, not into the carved timber.
                frame.Quad(ink[k],A(j,k),A(j,n),A(j+1,n),A(j+1,k));
                if(k==2) frame.Margin(0,.46f,.46f,0);
            }
            // Close the ends with a real triangle fan, not quads that duplicate vertices.
            foreach(int i in new[]{0,ring.Count-1})
            {
                var end = new[] {A(i,0),A(i,1),A(i,2),A(i,3),A(i,4),A(i,5),A(i,6)};
                Vector3 middle=(end[0]+end[3]+end[5]+end[6])*.25f;
                for(int k=0;k<7;k++)
                {
                    Vector3 a=end[k],b=end[(k+1)%7];
                    if(i==0) frame.Tri(0,middle,b,a);
                    else frame.Tri(0,middle,a,b);
                }
            }
            frame.Place(stage,"Painted door proscenium","P25MoonProscenium",Finish.MoonScenic,
                "#373B42","#4F6069","#443D42","#393539","#25292F","#B6C8CF","#7B685B","#675247");
        }

        // Five paint planes behind the lift's entire sweep. At the edges waves
        // key into a distant shore, rather than mirroring the same gold stripes.
        public static void MoonWings(Transform shell)
        {
            var r = new Relief(8);
            foreach (int side in new[] {-1,1})
            for (int p=0;p<5;++p)
            {
                float U(float t) => side==1 ? t : 1-t;
                float Seal(float t, float c, float w) => Exp(-Pow(Abs(t-c)/w,2.4f));
                float Rise(float t)
                {
                    float fade = Sqrt(Clamp01(t));
                    return p switch
                    {
                        0 => 2.54f+1.95f*fade+.44f*Seal(t,side<0?.63f:.89f,.30f),
                        1 => 1.93f+1.02f*fade+.95f*Seal(t,side<0?.46f:.79f,.22f),
                        2 => 1.07f+1.49f*fade+.30f*Seal(t,side<0?.39f:.83f,.19f),
                        3 => .46f+.46f*fade+.53f*Seal(t,side<0?.57f:.29f,.21f),
                        _ => .18f+.39f*fade+.28f*Seal(t,side<0?.22f:.66f,.20f)
                    };
                }
                Scenery(r,p,t => new Vector3(side*(2.47f+3.61f*U(t)),.005f,
                                4.984f-.049f*p-.014f*U(t)),
                             t => Rise(U(t)),.013f);
            }
            r.Place(shell, "MoonWings", "MoonWings", Finish.MoonScenic,
                    "#323C55", "#485968", "#314B5B", "#263F4C", "#172D3F", "#B1C0C7", "#393E42", "#515560");
        }

        // Lower dry cutouts in front of the actual canvas. They travel with
        // the original infill, and vanish together to leave the same 113.
        public static void MoonWater(Transform holder)
        {
            var water = new Relief(8);
            float Crest(float x, int p)
            {
                float Hill(float centre,float width) => Exp(-Pow((x-centre)/width,2));
                return p switch
                {
                    0 => .88f+.70f*Hill(-1.45f,.69f)+.57f*Hill(1.49f,.58f)+.049f*Sin(x*4.33f-.54f),
                    1 => .61f+.53f*Hill(-1.29f,.65f)+.27f*Hill(1.28f,.55f)+.038f*Cos(x*3.8f+.3f),
                    2 => .35f+.27f*Hill(-1.03f,.57f)+.43f*Hill(1.52f,.65f)+.032f*Cos(x*5.4f+1.13f),
                    _ => .14f+.18f*Hill(-1.51f,.51f)+.23f*Hill(1.14f,.53f)+.027f*Cos(x*5.92f-.7f)
                };
            }
            float X(float t) => -1.634f+3.268f*t;
            float Depth(float x,int p) => 4.948f-.088f*p - (.017f+.007f*p)*Pow(x/1.634f,2);
            for (int j=0;j<4;j++)
            {
                int plane = j;
                Scenery(water,plane+1,t => new Vector3(X(t),.006f,Depth(X(t),plane)),
                        t => Crest(X(t),plane),.009f);
            }
            // Silver breaks rather than stacked bands. They sit on the
            // corresponding cutout faces instead of floating in the opening.
            for(int j=0;j<9;j++)
            {
                float x=.105f+.074f*Sin(2.44f*j);
                float y=.774f-.075f*j;
                float halfWidth=.079f+.021f*j+.027f*Cos(4.29f*j);
                int layer = j<2 ? 0 : j<5 ? 1 : j<8 ? 2 : 3;
                Vector3 P(float t,float h)
                {
                    float ax=x+(t*2-1)*halfWidth;
                    return new Vector3(ax,y+.006f*Sin(5*t+j)+h*Sin(t*PI)*(.0045f+.00094f*j),
                        Depth(ax,layer)-.004f);
                }
                for(int n=0;n<9;n++)
                {
                    float u=n/9f,v=(n+1)/9f;
                    water.Quad(5,P(u,-1),P(u,1),P(v,1),P(v,-1));
                }
            }
            water.Place(holder,"Moonlit inlet","MoonInlet",Finish.MoonScenic,
                "#353F56", "#5C6D89", "#41596F", "#2A465A", "#142E40", "#BBCBD3", "#333943", "#58616A");
        }

        // Two travelling side wings, not a second moon. The dark upper cloth
        // still fills each original 3.6 x 4 m flat. The sawn, sloping lower
        // profiles are built out of it and turn inward at the working edge.
        // Nothing here moves independently of the original fly rig.
        public static void DescendingShore(Transform leaf, int side)
        {
            var r=new Relief(8);
            float U(float t)=>side>0 ? t : 1-t;
            float X(float u)=>side*(-1.791f+3.584f*u);
            float Bay(float u,float c,float w)=>Exp(-Pow(Abs(u-c)/w,2.3f));
            float Upper(float u) => -1.997f+3.978f-.03f*Sin(u*PI);
            float Crest(float u,int p)
            {
                float grade = SmoothStep(0,1,u);
                float longHill = Bay(u,side>0?.77f:.44f,side>0?.38f:.26f);
                float bluff = Bay(u,side>0?.31f:.78f,.18f);
                return p switch
                {
                    0 => Upper(u)+1.997f,
                    1 => .56f+1.55f*grade+1.48f*longHill+.18f*bluff,
                    2 => .29f+1.08f*grade+.57f*longHill+.72f*bluff,
                    3 => .16f+.89f*grade+.48f*Bay(u,side>0?.55f:.65f,.23f),
                    _ => .108f+.44f*grade+.23f*Bay(u,side>0?.76f:.29f,.21f)
                };
            }
            float Ground(float u) => -1.987f+.016f*Sin(u*PI);
            float D(float u,int p)=>-.114f-.016f*p-.010f*Bay(u,.72f,.25f)
                -.004f*Sin(PI*u);
            for(int j=0;j<5;j++)
            {
                int plane=j;
                Scenery(r,plane,t=>new Vector3(X(U(t)),Ground(U(t)),D(U(t),plane)),
                    t=>Crest(U(t),plane),.008f);
            }
            // Visible from 110 with the wing at three-quarter angle, a narrow
            // painted wood edge turns back to the existing fly set. No faux glow.
            Vector3 P(float t,int k)
            {
                float y=-1.991f+3.974f*t;
                float n=.037f*(.72f+.28f*Sin(PI*t));
                return k switch
                {
                    0 => new Vector3(side*(-1.79f+n),y,-.199f+.057f*SmoothStep(0,1,t)),
                    1 => new Vector3(-1.797f*side,y,-.137f+.016f*t),
                    _ => new Vector3(-1.797f*side,y,.081f)
                };
            }
            for (int i=0;i<36;i++)
            {
                float u=i/36f,v=(i+1)/36f;
                for (int j=0;j<2;j++)
                {
                    int slot=j==0?6:7;
                    if(side>0) r.Quad(slot,P(u,j),P(v,j),P(v,j+1),P(u,j+1));
                    else r.Quad(slot,P(u,j+1),P(v,j+1),P(v,j),P(u,j));
                }
            }

            var f=r.Place(leaf,"Shore flat face",side<0?"P26LShoreFace":"P26RShoreFace",Finish.MoonFly,
                "#263142","#4B6171","#364E5B","#254254","#163143","#A5B8C1","#6C6054","#322D2D");
            f.sharedMaterial.SetFloat("_ScenicCheek",side);
            UnityEditor.EditorUtility.SetDirty(f.sharedMaterial);
        }

        // Same rear stretcher language as m4back_store.exposed_stretcher. The
        // inspection side fits clear of the trunking and the +X conduit drop.
        public static void CartReturn(Transform shell)
        {
            var r = new Relief(8);
            const float x = 5.29f, floor = .638f, z = -1.384f;
            const float width = 2.69f;
            const float rise = .716f;
            float Crest(float t) => rise*Breaker(t,2,1);
            Scenery(r,5,t => new Vector3(x+width*(1-t),floor,z),t => Crest(1-t),.025f,true);
            void Brace(int slot, Vector2 start, Vector2 end, float w, float front, float deep)
            {
                Vector3 a = new Vector3(x+start.x,floor+start.y,front);
                Vector3 b = new Vector3(x+end.x,floor+end.y,front);
                Vector3 normal = Vector3.Cross(b-a,Vector3.forward).normalized*(w*.5f);
                Vector3 back = Vector3.back*deep;
                Vector3 A=a-normal, B=a+normal, C=b+normal, D=b-normal;
                r.Quad(slot,A,B,C,D);
                r.Quad(6,A+back,B+back,B,A);
                r.Quad(6,B+back,C+back,C,B);
                r.Quad(6,C+back,D+back,D,C);
                r.Quad(6,D+back,A+back,A,D);
            }
            void Strut(float a,float b,float c,float d,float w) =>
                Brace(7,new Vector2(a,b),new Vector2(c,d),w,z+.058f,.058f);
            Strut(0,.064f,width,.064f,.102f);
            float[] bars={.059f,1.086f,2.635f};
            foreach (float u in bars)
            {
                Strut(u,.116f,u,Crest(u/width)-.06f,.083f);
                Brace(6,new Vector2(u-.05f,.051f),new Vector2(u+.05f,.051f),.104f,z+.071f,.013f);
            }
            Strut(.101f,.173f,1.044f,1.54f,.069f);
            Strut(1.129f,1.546f,2.592f,.162f,.069f);
            // Sawn offcut on a second batten. It is face-out; the painted
            // edge is what the player saw next to the moon.
            Scenery(r,2,t => new Vector3(x+.77f+(1-t)*2.65f,floor,-1.275f),
                         t => .36f*Breaker(1-t,3,-1),.024f,true);
            foreach (float u in new[]{.062f,1.085f,2.64f,3.35f})
            {
                Brace(6,new Vector2(u,-.062f),new Vector2(u,.003f),.061f,-1.266f,.166f);
                Brace(6,new Vector2(u,-.22f),new Vector2(u,-.062f),.061f,-1.381f,.047f);
            }
            // Two keeper straps fold back over the painted scrap. A narrow
            // brass pin and head catch the light at arm's length.
            void Stud(float u, float y, float front,float radius)
            {
                Vector3 Origin(float a,float r0,float depth) =>
                    new Vector3(x+u+Cos(a)*r0,floor+y+Sin(a)*r0,front+depth);
                for(int i=0;i<10;i++)
                {
                    float a=(i+.5f)*PI/5,b=(i+1.5f)*PI/5;
                    r.Quad(7,Origin(a,radius,-.003f),Origin(b,radius,-.003f),
                             Origin(b,radius*.69f,.003f),Origin(a,radius*.69f,.003f));
                }
                for(int j=0;j<4;j++)
                {
                    float a=(j+.5f)*PI/5, side=(9.5f-j)*PI/5;
                    r.Quad(7,Origin(a,radius*.69f,.003f),Origin(a+PI/5,radius*.69f,.003f),
                             Origin(side-PI/5,radius*.69f,.003f),Origin(side,radius*.69f,.003f));
                }
            }
            foreach (float u in new[] { 1.085f,2.64f })
            {
                float h=.36f*Breaker((u-.77f)/2.65f,3,-1);
                Brace(6,new Vector2(u,h+.055f),new Vector2(u,h+.093f),.046f,-1.259f,.070f);
                Brace(7,new Vector2(u,-.012f),new Vector2(u,h+.055f),.032f,-1.257f,.014f);
                Stud(u,h-.055f,-1.257f,.010f);
                Stud(u,.066f,-1.257f,.010f);
            }
            foreach (float u in bars)
            {
                float high = Crest(u/width)-.117f;
                for(int j=0;j<7;j++)
                    Stud(u,Lerp(.39f,high,j/6f),z+.058f,.012f);
                Brace(6,new Vector2(u,high-.081f),new Vector2(u,high-.037f),.103f,z+.07f,.012f);
                Stud(u,high-.059f,z+.07f,.013f);
            }
            r.Place(shell, "Reverse moon flat", "ReverseFlat", Finish.Workshop,
                 "#283756", "#536D89", "#2F6072", "#17445B", "#0F3047", "#C7B298", "#49352D", "#99623E");
        }

        // Split only the original paving submesh. The mirror now culls to the floor
        // rather than the whole foyer. Reuse the exact triangles, UV0, baked UVs,
        // normals and tangents, with no second floor, collision, or depth bias.
        public static void Marble(MeshFilter shell, int slot, Material paving, float centreZ)
        {
            var source = shell.sharedMesh;
            var indices = source.GetTriangles(slot);
            var lookup = new Dictionary<int,int>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var uv0 = new List<Vector2>();
            var lightUv = new List<Vector2>();
            var positions = source.vertices;
            var n = source.normals;
            var t = source.tangents;
            var uv = source.uv;
            var uv2 = source.uv2;
            for (int i = 0; i < indices.Length; i++)
            {
                int old = indices[i];
                if (!lookup.TryGetValue(old, out int next))
                {
                    lookup.Add(old, next = vertices.Count);
                    vertices.Add(positions[old]); normals.Add(n[old]);
                    tangents.Add(t[old]); uv0.Add(uv[old]); lightUv.Add(uv2[old]);
                }
                indices[i] = next;
            }
            var slab = new Mesh { name="Foyer paving" };
            slab.SetVertices(vertices);
            slab.SetNormals(normals);
            slab.SetTangents(tangents);
            slab.SetUVs(0,uv0);
            slab.SetUVs(1,lightUv);
            slab.SetTriangles(indices, 0);
            var body = UnityEngine.Object.Instantiate(source);
            body.name = "Shell without paving";
            body.SetTriangles(Array.Empty<int>(), slot, false);
            shell.sharedMesh = OperaStageFinish.Asset("FoyerShell",body);
            var go = new GameObject("Honed marble");
            go.transform.SetParent(shell.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = OperaStageFinish.Asset("HonedMarble",slab);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = paving;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var mirror = go.AddComponent<PlanarMirror>();
            mirror.Configure(r, Vector3.up, Vector3.up*r.localBounds.max.y);
            mirror.ResolutionScale = .25f;
            mirror.Hdr = true;
            go.AddComponent<OperaMarbleView>().Configure(centreZ);
        }
    }
}
