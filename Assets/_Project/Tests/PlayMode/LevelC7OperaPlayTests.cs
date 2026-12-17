using System.Collections;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using A = NullSpace.Puzzles.LevelC7OperaAutoplay;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch7 big level <c>Level_C7_Opera</c> (P2b, generator <c>Tools/LevelSolver/gen_c7_opera.py</c>), act 0 序曲: the
    /// robot's main solution (P1 tag 07 -> locker 07 -> ticket -> gate -> stalls; P2 mezzanine red door -> box-level
    /// corridor), and the cloakroom's "open a box, get an item": the ticket cannot be picked through locker 07's closed
    /// door; tag 07 on its holder slides it up; the tag taken back closes it. Act 1 and the intermission (2026-12-09):
    /// the robot plays on through act 1 (the 「月」 page into its holder powers the work door) and the intermission to the
    /// fly stair; focused tests for the page holder, the pit lintel latch, the cube's rotate-to-hatch (P5) and the
    /// painting's hidden door (P6).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC7OperaPlayTests : LevelRobotFixture
    {
        protected override string SceneName => A.Id;

        [UnityTest]
        public IEnumerator StageBadge_SignalChangesAndReturnsOnTheSameLens()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE");
            var lens = stage.GetComponentsInChildren<LightSensor>(true).Single(l => l.name == "Sensor_Sensor_Badge");
            var pane = lens.GetComponent<Renderer>();
            var mesh = lens.GetComponent<MeshFilter>().sharedMesh;
            var idle = pane.sharedMaterial;
            Assert.AreEqual("amber",lens.RequiredColor);
            Assert.IsFalse(lens.IsActive);
            Assert.Less(Vector3.Distance(pane.bounds.center, lens.WorldCenter),.01f);
            Assert.Greater(Vector3.Dot(lens.WorldNormal,lens.transform.forward),.99f);
            lens.Sample(true, 0, true);
            Assert.IsTrue(lens.IsActive);
            Assert.AreNotEqual(idle, pane.sharedMaterial);
            lens.Sample(false, 0, true);
            Assert.IsFalse(lens.IsActive);
            Assert.AreSame(idle, pane.sharedMaterial);
            Assert.AreSame(mesh, lens.GetComponent<MeshFilter>().sharedMesh);
        }

        [UnityTest]
        public IEnumerator OperaReturn_Reveals108AndKeepsTheLensAndFloorNonBlocking()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE");
            var plate = stage.GetComponentsInChildren<NullSpace.Rooms.DoorNameplate>(true)
                .Single(p => p.transform.parent.name == "Socket_STAGE_S");
            var letters = plate.GetComponentsInChildren<TextMesh>(true);
            Assert.IsNotEmpty(letters);
            foreach (var text in letters)
                Assert.Greater(stage.transform.InverseTransformPoint(text.transform.position).z, -4.89f,
                    "108 cannot sit inside the fire curtain");
            var lens = stage.GetComponentsInChildren<LightSensor>(true).Single(l => l.name == "Sensor_Sensor_Badge");
            var face = lens.GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(face.vertexCount, 32);
            Assert.Less(Mathf.Abs(face.bounds.size.x * lens.transform.localScale.x - .8f), .001f);
            var foyer = Graph.Rooms.Single(r => r.RoomId == "Room_FOYER");
            var floor = foyer.GetComponentsInChildren<PlanarMirror>(true).Single();
            Assert.IsNull(floor.GetComponent<Collider>());
            Assert.LessOrEqual(floor.ResolutionScale, .25f);
            Assert.IsNotNull(floor.Gate);
            var view = new GameObject("Lobby reflection probe");
            try
            {
                var eye = view.AddComponent<UnityEngine.Camera>();
                eye.enabled = false;
                view.transform.position = foyer.transform.position + Vector3.up * 1.6f;
                Assert.IsTrue(floor.Gate(eye));
                view.transform.position += Vector3.forward * 12.55f;
                Assert.IsFalse(floor.Gate(eye), "Do not redraw the lobby from the stalls");
            }
            finally { UnityEngine.Object.Destroy(view); }
            Assert.AreEqual(1, floor.GetComponent<Renderer>().sharedMaterials.Length);
            Assert.IsTrue(floor.GetComponent<Renderer>().sharedMaterial.HasProperty("_ReflectionTex"));
            var passage = Graph.Rooms.Single(r => r.RoomId == "Room_XCORR");
            var rack = passage.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Fly ropes");
            Assert.IsNull(rack.GetComponent<Collider>());
            Assert.Greater(rack.bounds.min.z - passage.transform.position.z, 1.20f);
            var flat = passage.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name == "Reverse moon flat");
            Assert.IsNull(flat.GetComponent<Collider>());
            Assert.Less(flat.bounds.max.z - passage.transform.position.z, -1.24f,
                "The workshop flat must stay within the beam reveal, not in the cart lane");
            Assert.Greater(flat.bounds.min.x - passage.transform.position.x, 5.05f);
            Assert.Less(flat.bounds.max.x - passage.transform.position.x, 10.43f);
            Assert.Less(flat.bounds.max.y - passage.transform.position.y, 2.78f,
                "The flat cannot reach through the service pipe");
            var wings = stage.GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == "MoonWings");
            Assert.IsNull(wings.GetComponent<Collider>());
            Assert.IsTrue(wings.sharedMesh.vertices.All(v => Mathf.Abs(v.x) >= 2.46f && v.z >= 4.765f && v.z < 5f),
                "The cutouts cannot cover the painted opening or protrude through the north wall");
        }

        [UnityTest]
        public IEnumerator OperaP25_SceneryHasARecessWithoutCuttingTheMoonOrDoor()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE").transform;
            var frame = stage.Find("Painted door proscenium");
            var holder = stage.Find("Geometry/ConcealPanel_Socket_STAGE_Paint/Painted scenery flat");
            var wings = stage.Find("Geometry/OperaShell/MoonWings");
            Assert.IsNotNull(frame);
            Assert.IsNotNull(holder);
            Assert.IsNotNull(wings);
            Bounds B(Transform t) => t.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.Greater(B(frame).size.z,.34f,"The cheeks must have an actual camera-independent depth.");
            // The trim duplicates vertices for sharp normals/coating. Fold only coincident
            // points for this audit: an unclosed shoulder was visible in the two trial meshes.
            var frameMesh = frame.GetComponent<MeshFilter>().sharedMesh;
            var vertices = frameMesh.vertices;
            var ix = frameMesh.triangles;
            var weld = new System.Collections.Generic.Dictionary<Vector3Int,int>();
            var edges = new System.Collections.Generic.Dictionary<(int,int),(int Total,int Balance)>();
            int Key(int i)
            {
                var p=Vector3Int.RoundToInt(vertices[i]*100000f);
                if(!weld.TryGetValue(p,out int n)) weld.Add(p,n=weld.Count);
                return n;
            }
            void Edge(int a,int b)
            {
                var k=(Mathf.Min(a,b),Mathf.Max(a,b));
                edges.TryGetValue(k,out var e);
                edges[k]=(e.Total+1,e.Balance+(a<b?1:-1));
            }
            for(int i=0;i<ix.Length;i+=3)
            {
                int a=Key(ix[i]),b=Key(ix[i+1]),c=Key(ix[i+2]);
                Assert.IsTrue(a!=b && b!=c && c!=a,"No degenerate casing faces.");
                Edge(a,b); Edge(b,c); Edge(c,a);
            }
            Assert.IsTrue(edges.Values.All(e=>e.Total==2 && e.Balance==0),
                "The scenic head and jamb must be a continuous, consistently wound closed shell.");
            Assert.Greater(B(wings).size.z,.19f,"The side flats must not collapse to the original wall planes.");
            Assert.Greater(B(holder.Find("Moonlit inlet")).size.z,.24f);
            foreach(var a in new[]{frame,holder,wings})
                Assert.IsEmpty(a.GetComponentsInChildren<Collider>(true));
            foreach(var fly in stage.GetComponentsInChildren<MovingPlatform>(true).Where(k=>k.Id.StartsWith("Fly_Moon")))
            {
                var box = fly.GetComponent<BoxCollider>();
                float track = stage.InverseTransformPoint(fly.transform.TransformPoint(box.center)).z + box.size.z*.5f;
                Assert.Greater(B(wings).min.z-track,.160f,"Do not invade the two lift envelopes.");
            }

            var visuals = new[]{frame,wings,holder.Find("Moonlit inlet")}.Select(t =>
            {
                var m=t.GetComponent<MeshFilter>().sharedMesh;
                return (Points:m.vertices, Indices:m.triangles);
            }).ToArray();
            bool Clips(Vector3 p,Vector3 q,int count)
            {
                Vector3 ray=q-p;
                for(int k=0;k<count;k++)
                {
                    var (pts,idx)=visuals[k];
                    for(int i=0;i<idx.Length;i+=3)
                    {
                        Vector3 o=pts[idx[i]], e1=pts[idx[i+1]]-o, e2=pts[idx[i+2]]-o;
                        Vector3 u=Vector3.Cross(ray,e2), s=p-o;
                        float det=Vector3.Dot(e1,u);
                        if(Mathf.Abs(det)<1e-7f) continue;
                        float a=Vector3.Dot(s,u)/det;
                        if(a<0f || a>1f) continue;
                        Vector3 v=Vector3.Cross(s,e1);
                        float b=Vector3.Dot(ray,v)/det, z=Vector3.Dot(e2,v)/det;
                        if(b>=0 && a+b<=1 && z>.001f && z<.999f) return true;
                    }
                }
                return false;
            }
            var lens=stage.GetComponentsInChildren<SensorEmblem>(true).Single(m=>m.Sensor.Id=="Sensor_Moon");
            var cue=stage.InverseTransformPoint(lens.Sensor.WorldCenter);
            foreach(float dx in new[]{-.36f,0,.36f})
            {
                var eye=new Vector3(.28f+dx,1.61f,.26f);
                foreach(float dx2 in new[]{-.25f,0,.25f})
                foreach(float dy in new[]{-.25f,0,.25f})
                    Assert.IsFalse(Clips(eye,new Vector3(.1f+dx2,2.40f+dy,4.965f),3),
                        "Centre-stage view must resolve the painted disc, not the rim.");
                foreach(var q in new[]{new Vector3(4.3f+dx,1.61f,-2.31f),eye})
                    Assert.IsFalse(Clips(q,cue,3),"The original blue crescent stays usable.");
                foreach(float y in new[]{.26f,1.14f,1.97f})
                {
                    // In these samples the movable painting is absent, as after GO.
                    var end = new Vector3(dx*2.62f,y,5.27f);
                    Assert.IsFalse(Clips(eye,end,2),"113 remains visually open to the whole standard aperture.");
                }
            }
        }

        [UnityTest]
        public IEnumerator OperaP19_UprightMoonAndClearHornAt108()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE").transform;
            var panel = stage.Find("Geometry/ConcealPanel_Socket_STAGE_Paint/Painted scenery flat");
            Assert.IsNotNull(panel);
            Assert.IsEmpty(panel.GetComponentsInChildren<Collider>(true));
            var sky = panel.Find("Painted canvas").GetComponent<MeshFilter>().sharedMesh;
            var uv = sky.uv;
            var y = sky.vertices;
            var low = Enumerable.Range(0, y.Length).OrderBy(i => y[i].y).First();
            var high = Enumerable.Range(0, y.Length).OrderBy(i => y[i].y).Last();
            Assert.Greater(uv[high].y, uv[low].y, "The sky was upside down on the old cube.");
            // The original painted moon is 145 px below the top of a 512 px canvas.
            float moon = (1f-145f/512-uv[low].y)/(uv[high].y-uv[low].y);
            Assert.That(moon, Is.InRange(.55f,.81f), "Keep the moon above the inlet.");
            Assert.IsNotNull(panel.Find("Moonlit inlet"), "All of the cut scenery must leave with the infill.");

            var mark = stage.GetComponentsInChildren<SensorEmblem>(true).Single(m => m.Sensor.Id == "Sensor_Moon");
            Vector3 target = mark.transform.InverseTransformPoint(mark.Sensor.WorldCenter);
            Assert.That(target.x, Is.EqualTo(-.625f).Within(.005f));
            Assert.That(target.y, Is.EqualTo(0f).Within(.005f));
            Assert.Greater(mark.Outline.bounds.size.y,1.2f, "The cue must still read from the seats.");
            var flat = stage.GetComponentsInChildren<MovingPlatform>(true).Single(m => m.Id == "Fly_MoonR");
            var box = flat.GetComponent<BoxCollider>();
            // The high stop is at y=9. At the low stop the board is meant to
            // fall into view, so use the authored high stop, not the current act.
            var eye = new Vector3(4.3f,1.61f,-2.54f);
            var top = stage.InverseTransformPoint(mark.Outline.bounds.max);
            float rear = flat.transform.localPosition.z + box.center.z + box.size.z*.5f;
            float atRear = Mathf.Lerp(eye.y,top.y,(rear-eye.z)/(top.z-eye.z));
            Assert.Less(atRear,9f-box.size.y*.5f-.02f, "The raised flat clipped the crescent on exiting 108.");
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator OperaP27_110HasOneOpeningWithoutLosingTheUpperMask()
        {
            yield return LoadAndSettle();
            var stage=Graph.Rooms.Single(r=>r.RoomId=="Room_STAGE").transform;
            var shell=stage.Find("Geometry/OperaShell/Shell");
            var mesh=shell.GetComponent<MeshFilter>().sharedMesh;
            var mats=shell.GetComponent<MeshRenderer>().sharedMaterials;
            var slot=System.Array.FindIndex(mats,m=>m && m.name.EndsWith("_M_C7R_m3stageReturnLinen"));
            Assert.That(slot,Is.InRange(0,mesh.subMeshCount-1));
            using var snapshot=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            var data=snapshot[0];
            using var points=new Unity.Collections.NativeArray<Vector3>(data.vertexCount,Unity.Collections.Allocator.Temp);
            using var idx=new Unity.Collections.NativeArray<int>(data.GetSubMesh(slot).indexCount,Unity.Collections.Allocator.Temp);
            data.GetVertices(points);
            data.GetIndices(idx,slot);
            var pos=new Vector3[points.Length];
            for(int i=0;i<pos.Length;i++)pos[i]=stage.InverseTransformPoint(shell.TransformPoint(points[i]));
            Assert.Greater(idx.Length/3,10000);
            bool Clips(Vector3 a,Vector3 b)
            {
                var d=b-a;
                for(int i=0;i<idx.Length;i+=3)
                {
                    var o=pos[idx[i]];var e1=pos[idx[i+1]]-o;var e2=pos[idx[i+2]]-o;
                    var u=Vector3.Cross(d,e2);var q=a-o;
                    float det=Vector3.Dot(e1,u);
                    if(Mathf.Abs(det)<1e-7f)continue;
                    float alpha=Vector3.Dot(q,u)/det;
                    if(alpha<0f || alpha>1f)continue;
                    var w=Vector3.Cross(q,e1);
                    float beta=Vector3.Dot(d,w)/det, t=Vector3.Dot(e2,w)/det;
                    if(beta>=0f && alpha+beta<=1f && t>.001f && t<.999f)return true;
                }
                return false;
            }
            // Don't simply remove the curtain: at rig height the gathered leg still masks.
            Assert.IsTrue(Clips(new Vector3(7.42f,5.7f,-.88f),new Vector3(7.42f,5.7f,4.2f)));
            var eye=new Vector3(9.77f,1.61f,-.88f);
            foreach(float lane in new[]{-.32f,0,.32f})
            {
                var viewpoint=eye+Vector3.right*lane;
                foreach(float y in new[]{.57f,1.31f,1.92f,2.96f})
                    Assert.IsFalse(Clips(viewpoint,new Vector3(0,y,4.95f)),"Keep 113 in the opening from the real side-stage turn.");
                foreach(float y in new[]{2.56f,3.21f,3.87f,4.53f})
                    Assert.IsFalse(Clips(viewpoint,new Vector3(3.62f,y,4.30f)),"Show the right flying flat while it is still moving.");
            }
            var path=new[]{new Vector3(10.71f,0,-2.98f),new Vector3(9.77f,0,-.88f),
                new Vector3(7.83f,0,.36f),new Vector3(.24f,0,.82f)};
            for(int k=0;k<path.Length-1;k++)
            foreach(float dx in new[]{-.25f,0,.25f})
            foreach(float dz in new[]{-.25f,0,.25f})
            foreach(float y in new[]{.18f,.90f,1.60f})
            {
                var o=new Vector3(dx,y,dz);
                Assert.IsFalse(Clips(path[k]+o,path[k+1]+o),"The operator should not walk through the new cloth.");
            }
        }

        [UnityTest]
        public IEnumerator OperaP24_108WingFramesTheRevealAndKeepsTheCue()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE").transform;
            var shell = stage.Find("Geometry/OperaShell/Shell");
            var mesh = shell.GetComponent<MeshFilter>().sharedMesh;
            var mats = shell.GetComponent<MeshRenderer>().sharedMaterials;
            int slot = System.Array.FindIndex(mats, m=>m && m.name.EndsWith("_M_C7R_m3stageWingVelvet"));
            Assert.That(slot, Is.InRange(0, mesh.subMeshCount-1));
            // This large FBX stays non-readable in the player. As in the
            // editor's ArtBake, snapshot its geometry without changing import settings.
            using var snapshot = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            var data = snapshot[0];
            using var sourcePoints = new Unity.Collections.NativeArray<Vector3>(data.vertexCount,Unity.Collections.Allocator.Temp);
            using var indices = new Unity.Collections.NativeArray<int>(data.GetSubMesh(slot).indexCount,Unity.Collections.Allocator.Temp);
            data.GetVertices(sourcePoints);
            data.GetIndices(indices,slot);
            var points = new Vector3[sourcePoints.Length];
            for (int i=0;i<points.Length;i++) points[i]=stage.InverseTransformPoint(shell.TransformPoint(sourcePoints[i]));
            int[] idx=indices.ToArray();
            bool EastLeg(Vector3 p) => p.x > 2f && p.x < 8.7f && p.z > -2.7f && p.z < 0;
            var tris = Enumerable.Range(0,idx.Length/3).Select(i=>i*3)
                .Select(i=>(A:points[idx[i]], B:points[idx[i+1]], C:points[idx[i+2]]))
                .Where(t=>EastLeg(t.A) && EastLeg(t.B) && EastLeg(t.C)).ToArray();
            Assert.Greater(tris.Length,6000);
            bool Clips(Vector3 eye,Vector3 end)
            {
                var ray=end-eye;
                foreach(var tri in tris)
                {
                    Vector3 e1=tri.B-tri.A,e2=tri.C-tri.A,u=Vector3.Cross(ray,e2),m=eye-tri.A;
                    float det=Vector3.Dot(e1,u);
                    if (Mathf.Abs(det)<1e-7f) continue;
                    float a=Vector3.Dot(m,u)/det;
                    if (a<0f || a>1) continue;
                    Vector3 v=Vector3.Cross(m,e1);
                    float b=Vector3.Dot(ray,v)/det;
                    if (b<0f || a+b>1f) continue;
                    float t=Vector3.Dot(e2,v)/det;
                    if (t>.001f && t<.999f) return true;
                }
                return false;
            }
            var disc = new Vector3(.10f,2.40f,4.965f);
            var target = stage.GetComponentsInChildren<SensorEmblem>(true).Single(m=>m.Sensor.Id=="Sensor_Moon");
            var moonCue=stage.InverseTransformPoint(target.Sensor.WorldCenter);
            foreach(float dx in new[]{-.35f,0,.35f})
            {
                var first=new Vector3(4.30f+dx,1.61f,-2.31f);
                var centre=new Vector3(.28f+dx,1.61f,.26f);
                Assert.IsTrue(Clips(first,disc+Vector3.right*.18f),"The real leg gives an opening view without showing the whole moon.");
                Assert.IsFalse(Clips(centre,disc),"After walking round, the complete moon belongs to the far stage again.");
                foreach(var eye in new[]{first,new Vector3(3.51f+dx,1.61f,-1.81f),
                    new Vector3(2.57f+dx,1.61f,-1.21f),centre})
                    Assert.IsFalse(Clips(eye,moonCue),"Keep the technical moon target distinct and in reach of the eye.");
                foreach(float y in new[]{.2f,.91f,1.68f})
                {
                    first.y=centre.y=y;
                    Assert.IsFalse(Clips(first,centre),"The walker goes round, not through, the soft wing.");
                }
            }
        }
#endif

        [UnityTest]
        public IEnumerator OperaP22_EntryRevealKeepsThe108PlaqueAndOpeningClear()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE").transform;
            var shell = stage.Find("Geometry/OperaShell/Shell");
            Assert.IsNotNull(shell);
            var mesh = shell.GetComponent<MeshFilter>().sharedMesh;
            var mats = shell.GetComponent<MeshRenderer>().sharedMaterials;
            int slot = System.Array.FindIndex(mats, m => m && m.name.EndsWith("_M_C7R_m3stage108Reveal"));
            Assert.That(slot, Is.InRange(0, mesh.subMeshCount-1));
            var bounds = mesh.GetSubMesh(slot).bounds;
            Assert.Greater(bounds.size.sqrMagnitude,1f);
            var lo = stage.InverseTransformPoint(shell.TransformPoint(bounds.min));
            var hi = stage.InverseTransformPoint(shell.TransformPoint(bounds.max));
            Assert.Greater(Mathf.Max(lo.z,hi.z)-Mathf.Min(lo.z,hi.z),.115f);
            Assert.Less(Mathf.Max(lo.z,hi.z),-4.845f,"The reveal stays inside the original wall skin.");
            var props = stage.Find("Collision/ArtProps");
            Assert.IsNotNull(props);
            Assert.AreEqual(71,props.GetComponentsInChildren<BoxCollider>(true).Length,
                "Do not let the room's prop voxelizer create new collision on the 108 route.");
            var plate = stage.GetComponentsInChildren<NullSpace.Rooms.DoorNameplate>(true)
                .Single(p => p.transform.parent.name == "Socket_STAGE_S");
            var number=plate.GetComponentsInChildren<TextMesh>(true).Single(t=>t.text=="108");
            Assert.Less(Mathf.Max(lo.y,hi.y), stage.InverseTransformPoint(number.transform.position).y-.35f);
            Assert.IsEmpty(shell.GetComponents<Collider>(), "No collider on the new return or the imported stage shell.");
        }

        [UnityTest]
        public IEnumerator OperaP21_LoftOnlyShadesParkedScenery()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE").transform;
            foreach (string id in new[] {"Fly_MoonL", "Fly_MoonR"})
            {
                var flat = stage.GetComponentsInChildren<MovingPlatform>(true).Single(m => m.Id == id);
                var shade = flat.GetComponent<OperaFlyLoftShade>();
                Assert.IsNotNull(shade, id);
                var painted = flat.transform.Find($"Platform_{id}_Sky").GetComponent<MeshRenderer>();
                Assert.IsTrue(painted.enabled, "Do not hide either piece of scenery while it is parked.");
                var material = painted.sharedMaterial;
                int color = Shader.PropertyToID(material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color");
                Color baseline = material.GetColor(color);
                var block = new MaterialPropertyBlock();
                var box = flat.GetComponent<BoxCollider>();
                Vector3 lowWorld = Vector3.zero;
                foreach (int stop in new[] {0, 1, 0})
                {
                    flat.Snap(stop);
                    yield return null;
                    painted.GetPropertyBlock(block);
                    Assert.AreSame(material, painted.sharedMaterial);
                    Assert.IsTrue(painted.enabled && box.enabled, id);
                    if (stop == 0)
                    {
                        Assert.AreEqual(baseline.r,block.GetColor(color).r,.001f);
                        lowWorld = flat.transform.position;
                    }
                    else
                    {
                        Assert.Less(block.GetColor(color).r,baseline.r*.30f);
                        Assert.AreEqual(flat.Motion.StopOffset(1) - flat.Motion.StopOffset(0),
                            (flat.transform.position-lowWorld).y,.002f,"No shortening or skipping of the original fly travel.");
                    }
                }
                Assert.AreEqual(baseline.r,material.GetColor(color).r,.001f,"Do not modify shared stage materials.");
            }
        }

        [UnityTest]
        public IEnumerator OperaP26_ShoreWingsFollowTheirRealTravelAndClear113()
        {
            yield return LoadAndSettle();
            var stage=Graph.Rooms.Single(r=>r.RoomId=="Room_STAGE").transform;
            var block=new MaterialPropertyBlock();
            var tint=Shader.PropertyToID("_BaseColor");
            foreach(string id in new[]{"Fly_MoonL","Fly_MoonR"})
            {
                var fly=stage.GetComponentsInChildren<MovingPlatform>(true).Single(p=>p.Id==id);
                var skin=fly.transform.Find("Shore flat face");
                Assert.IsNotNull(skin,id);
                var r=skin.GetComponent<MeshRenderer>();
                var m=skin.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(r.enabled,id);
                Assert.IsNull(skin.GetComponent<Collider>());
                Assert.That(m.bounds.size.z,Is.InRange(.26f,.30f),"The return must read in profile.");
                Assert.LessOrEqual(m.bounds.max.y,2.003f);
                Assert.GreaterOrEqual(m.bounds.min.y,-2f);
                float low=fly.Motion.StopOffset(0), high=fly.Motion.StopOffset(1);
                Assert.That(high-low,Is.EqualTo(7f).Within(.001f));
                var motion=fly.Box;
                Assert.That(motion.size.x,Is.EqualTo(3.6f).Within(.001f));
                Assert.That(motion.size.y,Is.EqualTo(4f).Within(.001f));
                Assert.That(motion.size.z,Is.EqualTo(.2f).Within(.001f));
                Assert.IsTrue(fly.transform.GetComponentsInChildren<MeshRenderer>().Where(k=>
                    k.name.Contains("_Star_")||k.name.Contains("_Rim")||k.name.Contains("_Hill_")).All(k=>!k.enabled));
                Vector3 bottom=Vector3.zero;
                foreach(int stop in new[]{0,1,0})
                {
                    fly.Snap(stop);
                    yield return null;
                    Assert.IsTrue(r.enabled && motion.enabled);
                    r.GetPropertyBlock(block);
                    var world=r.bounds;
                    float clear=id.EndsWith("L")?-stage.InverseTransformPoint(world.max).x:
                        stage.InverseTransformPoint(world.min).x;
                    Assert.Greater(clear,2.199f,"The 113 passage stays clear through the full lowering.");
                    if(stop==0)
                    {
                        Assert.That(block.GetColor(tint).r,Is.EqualTo(1f).Within(.001f));
                        bottom=world.center;
                    }
                    else
                    {
                        Assert.Less(block.GetColor(tint).r,.30f,"Park the new mesh in loft darkness, not the main key.");
                        Assert.That(world.center.y-bottom.y,Is.EqualTo(high-low).Within(.002f));
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator OperaP20_FlyBorderClearsTheCurtainAndTheMoonRay()
        {
            yield return LoadAndSettle();
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE").transform;
            var shell = stage.Find("Geometry/OperaShell/Shell");
            Assert.IsNotNull(shell, "Stage needs the current baked room, not a greybox fallback.");
            var renderer = shell.GetComponent<MeshRenderer>();
            var mesh = shell.GetComponent<MeshFilter>().sharedMesh;
            int slot = System.Array.FindIndex(renderer.sharedMaterials, m => m &&
                m.name.EndsWith("_M_C7R_m3stageFlyVelour"));
            Assert.That(slot, Is.InRange(0, mesh.subMeshCount - 1));
            var bounds = mesh.GetSubMesh(slot).bounds;
            var lo = stage.InverseTransformPoint(shell.TransformPoint(bounds.min));
            var hi = stage.InverseTransformPoint(shell.TransformPoint(bounds.max));
            var curtain = stage.GetComponentsInChildren<MovingPlatform>(true).Single(p => p.Id == "GrandCurtain");
            var box = curtain.Box;
            float near = stage.InverseTransformPoint(box.transform.TransformPoint(box.center - Vector3.forward * box.size.z * .5f)).z;
            Assert.Less(Mathf.Max(lo.z, hi.z), near - .1f,
                "The fixed brow must stay ahead of the entire moving curtain volume.");
            var eye = new Vector3(4.30f, 1.61f, -2.54f);
            var mark = stage.GetComponentsInChildren<SensorEmblem>(true).Single(m => m.Sensor.Id == "Sensor_Moon");
            var target = stage.InverseTransformPoint(mark.Sensor.WorldCenter);
            float ray = Mathf.Lerp(eye.y, target.y, (Mathf.Max(lo.z, hi.z) - eye.z) / (target.z - eye.z));
            Assert.Less(ray + .04f, Mathf.Min(lo.y, hi.y), "The entire fixed brow must stay above the blue moon aim line from 108.");

            var cloth = curtain.transform.Find("Velvet and woven borders");
            foreach (int stop in new[] {0, 1, 0})
            {
                curtain.Snap(stop);
                yield return null;
                Assert.AreEqual(stop == 0 ? 1f : .44f, cloth.localScale.y, .001f,
                    "Raise, gather the red cloth, and restore it on reset without altering any stop.");
            }
        }

        [UnityTest]
        public IEnumerator OperaP12_RevealStaysOutside101AndTheMaskStaysOutsideCurtainTravel()
        {
            yield return LoadAndSettle();
            var foyer = Graph.Rooms.Single(r => r.RoomId == "Room_FOYER");
            var entrance = foyer.transform.Find("Geometry/101 entrance reveal");
            Assert.IsNotNull(entrance);
            Assert.IsEmpty(entrance.GetComponentsInChildren<Collider>(true));
            var wood = entrance.Find("101 deep walnut reveal").GetComponent<MeshFilter>();
            Assert.IsTrue(wood.sharedMesh.vertices.All(v => Mathf.Abs(v.x) >= 1.321f || v.y > 3.4f),
                "The new inner jamb must clear the old shell, and the arch must stay above the sign");
            var stage = Graph.Rooms.Single(r => r.RoomId == "Room_STAGE");
            var curtain = stage.GetComponentsInChildren<MovingPlatform>(true).Single(p => p.Id == "GrandCurtain");
            var batten = curtain.transform.Find("Velvet and woven borders/Grand curtain lower batten");
            Assert.IsNotNull(batten, "the batten must move and settle with the actual cloth");
            Assert.IsNull(batten.GetComponent<Collider>());
            Assert.Less(batten.localScale.x, curtain.GetComponent<BoxCollider>().size.x);
            foreach (string hand in new[] { "Left", "Right" })
            {
                var mask = stage.transform.Find("Fly Mask " + hand);
                Assert.IsNotNull(mask);
                Assert.IsNull(mask.GetComponent<Collider>());
                Assert.IsTrue(mask.GetComponent<MeshFilter>().sharedMesh.vertices.All(v =>
                    Mathf.Abs(v.x) > 3.4f && v.y > 4f && v.z < 2.7f),
                    "Masking must not intersect the moving curtain or the route below");
            }
        }

        [UnityTest]
        public IEnumerator ReconnectableFrames_OnlyLacquerPulses_AndClearsOnLookAway()
        {
            yield return LoadAndSettle();
            var connect = Object.FindAnyObjectByType<NullSpace.Rooms.ConnectController>();
            Assert.IsNotNull(connect.FrameAccent);
            Motor.Teleport(new Vector3(-9.5f, 3.23f, 11.23f), Quaternion.identity);
            Camera.SetPitch(0f);
            yield return WaitSeconds(.4f);
            Assert.AreEqual(A.MezzRed, connect.IdleHintSocket);
            var frame = Graph.FrameRenderers(A.MezzRed);
            Assert.AreEqual(3, frame.Length);
            var block = new MaterialPropertyBlock();
            foreach (Renderer part in frame)
            {
                Assert.AreEqual(connect.FrameAccent, part.sharedMaterial);
                Assert.AreEqual(3, part.sharedMaterials.Length);
                part.GetPropertyBlock(block, 0);
                Assert.IsFalse(block.isEmpty);
                part.GetPropertyBlock(block, 1);
                Assert.IsTrue(block.isEmpty);
                part.GetPropertyBlock(block, 2);
                Assert.IsTrue(block.isEmpty);
            }
            Motor.Teleport(Motor.transform.position, Quaternion.Euler(0, 90, 0));
            yield return WaitSeconds(.2f);
            foreach (Renderer part in frame)
            {
                part.GetPropertyBlock(block, 0);
                Assert.IsTrue(block.isEmpty);
            }
        }

        [UnityTest]
        public IEnumerator SolidLeavesAndFollowSpot_KeepSeparateStateAndOptics()
        {
            yield return LoadAndSettle();
            Assert.AreNotSame(Graph.MembraneOffline, Graph.MembraneSealed);
            Assert.AreEqual("NullSpace/SHD_OperaLeaf", Graph.MembraneOffline.shader.name);
            Assert.AreEqual("NullSpace/SHD_OperaLeaf", Graph.MembraneSealed.shader.name);
            Assert.AreEqual(1f, Graph.MembraneOffline.GetFloat("_Offline"));
            Assert.AreEqual(0f, Graph.MembraneSealed.GetFloat("_Offline"));
            Assert.AreEqual("NullSpace/SHD_MembraneView", Graph.MembraneOpen.shader.name);
            var spot = Object.FindObjectsByType<FollowSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(s => s.Id == A.GallerySpot);
            Assert.IsNotNull(spot.transform.Find("Crosshead"));
            Assert.AreEqual(1, spot.GetComponentsInChildren<Collider>(true).Length);
            var beams = Object.FindAnyObjectByType<LightBeamSystem>();
            Assert.AreEqual("NullSpace/SHD_OperaBeam", beams.BeamMaterial.shader.name);
            var lamp = spot.GetComponentInChildren<Light>(true);
            Assert.IsNotNull(lamp);
            foreach (int aim in new[] { 0, 1, 2, 0 })
            {
                spot.SetAim(aim);
                beams.Recompute(true);
                Assert.AreEqual(aim == 0, lamp.enabled, $"Sill light at aim {aim}");
                Assert.IsTrue(spot.TryGetBeam(out var origin, out var direction, out _));
                Assert.Less((origin - spot.transform.position - direction * .45f).magnitude, .001f);
                var trace = beams.Traces.Single(t => t.Segments.Count > 0 &&
                    Vector3.Distance(t.Segments[0].From, origin) < .001f);
                var prism = beams.transform.Find($"LightBeam_{spot.Id}_0");
                Assert.IsNotNull(prism);
                Assert.Less(Vector3.Distance(prism.TransformPoint(Vector3.back * .5f), lamp.transform.position), .001f);
                Assert.Less(Vector3.Distance(prism.TransformPoint(Vector3.forward * .5f), trace.Segments[0].To), .001f);
            }
        }

        [UnityTest]
        public IEnumerator TheatreLight_StaysOnTheFixedShellAndBalconiesClearTheSills()
        {
            yield return LoadAndSettle();
            var stalls = Graph.Rooms.Single(r => r.RoomId=="Room_STALLS");
            var front = stalls.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="BoxFronts");
            Assert.IsNull(front.GetComponent<Collider>());
            Assert.IsNotNull(front.sharedMesh);
            Assert.AreEqual(3, front.sharedMesh.subMeshCount);
            var bounds = front.GetComponent<MeshRenderer>().bounds;
            Assert.Less(bounds.max.y, stalls.transform.position.y + 4.1f);
            Assert.Greater(bounds.min.y, stalls.transform.position.y + 3.1f);
            Assert.Greater(bounds.size.x, 14f);
            Assert.Greater(bounds.size.z, 20f);
            foreach (var room in Graph.Rooms)
            {
                var shell = room.GetComponentsInChildren<MeshRenderer>(true)
                    .SingleOrDefault(r=>r.name=="Shell" && r.transform.parent.name=="OperaShell");
                int rig = room.RoomId switch
                {
                    "Room_STALLS" => 1, "Room_STAGE" => 2, "Room_PIT" => 3,
                    "Room_XCORR" => 4, "Room_STORE" => 5,
                    _ => 0
                };
                if (rig != 0) Assert.IsNotNull(shell, room.RoomId);
                if (!shell) continue;
                foreach (var material in shell.sharedMaterials)
                {
                    if (material.shader.name!="NullSpace/SHD_C7_Compiled") continue;
                    Assert.IsTrue(material.HasProperty("_TheatreOrigin"));
                    Vector4 origin = material.GetVector("_TheatreOrigin");
                    Assert.AreEqual((float)rig, origin.w, room.RoomId);
                    if (rig != 0) Assert.Less(Vector3.Distance((Vector3)origin, room.transform.position), .001f);
                }
            }
        }

        [UnityTest]
        public IEnumerator Stalls_OneBackPerSeatWithTheTreadIntact()
        {
            yield return LoadAndSettle();
            var room = Graph.Rooms.Single(r => r.RoomId == "Room_STALLS");
            var boxes = room.GetComponentsInChildren<BoxCollider>(true);
            var rows = boxes.Where(b => b.name.StartsWith("Fixture_Row")).ToArray();
            var backs = boxes.Where(b => b.name.StartsWith("SeatBack_")).ToArray();
            Assert.AreEqual(20, rows.Length);
            Assert.AreEqual(200, backs.Length);
            foreach (var row in rows)
            {
                var near = backs.Where(b => row.bounds.Contains(new Vector3(
                    b.bounds.center.x, row.bounds.center.y, b.bounds.center.z))).OrderBy(b => b.bounds.center.x).ToArray();
                Assert.AreEqual(10, near.Length, row.name);
                for (int i = 0; i < near.Length; i++)
                {
                    var back = near[i].bounds;
                    Assert.AreEqual(row.bounds.max.y, back.min.y, .002f);
                    Assert.AreEqual(.394f, back.size.y, .005f);
                    if (i > 0) Assert.Less(near[i-1].bounds.max.x, back.min.x);
                }
            }
        }

        [UnityTest]
        public IEnumerator Box13_LightsTheScoreWithoutMovingTheHitOrSwitchingOffTheGallery()
        {
            yield return LoadAndSettle();
            var spots = Object.FindObjectsByType<FollowSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var gallery = spots.Single(s => s.Id == A.GallerySpot);
            var box = spots.Single(s => s.Id == "Spot_13");
            var desk = box.GetComponentInChildren<Light>(true);
            var sill = gallery.GetComponentInChildren<Light>(true);
            var beams = Object.FindAnyObjectByType<LightBeamSystem>();
            var slot = Object.FindObjectsByType<ItemSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(s => s.name == "ItemSlot_Seat_13");
            gallery.SetAim(0);
            foreach (int aim in new[] { 0, 1, 2, 3, 0 })
            {
                box.SetAim(aim);
                beams.Recompute(true);
                Assert.IsTrue(sill.enabled);
                Assert.AreEqual(aim == 0, desk.enabled, $"Desk light at aim {aim}");
                if (aim != 0) continue;
                Assert.IsTrue(box.TryGetBeam(out var origin, out _, out _));
                var trace = beams.Traces.Single(t => t.Segments.Count > 0 &&
                    Vector3.Distance(t.Segments[0].From, origin) < .001f);
                Assert.AreEqual(slot.GetComponent<Collider>().bounds.max.y, trace.Segments[0].To.y, .001f);
                var shaft = beams.transform.Find($"LightBeam_{box.Id}_0");
                Assert.AreEqual(slot.transform.position.y, shaft.TransformPoint(Vector3.forward * .5f).y, .001f);
            }
        }

        [UnityTest]
        public IEnumerator Box02_SeesTheConnectedDoorAcrossThePartition()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(-9.62f, 3.23f, 24.95f), Quaternion.identity);
            Camera.SetPitch(0);
            var views = Object.FindAnyObjectByType<MembraneThroughView>();
            yield return WaitUntil(() => views.HasViewFor("Socket_L03_N"), 10f);
            Assert.IsTrue(views.HasViewFor("Socket_L03_N"));
            Assert.AreEqual("Room_LOGE02", Graph.PlayerRoom.RoomId);
        }

        [UnityTest]
        public IEnumerator OperaSillsAndVanity_UseTheOpeningAndPaneBounds()
        {
            yield return LoadAndSettle();
            var corridor = Graph.Rooms.Single(r => r.RoomId == "Room_LCORR1");
            foreach (var door in corridor.Doors)
            {
                var sill = door.socket.Find("OperaThreshold");
                Assert.IsNotNull(sill, door.socketId);
                Assert.IsNull(sill.GetComponent<Collider>());
                Assert.AreEqual(door.width, sill.localScale.x, .001f);
                Assert.AreEqual(corridor.WallThickness, sill.localScale.z, .001f);
            }
            var green = Graph.Rooms.Single(r => r.RoomId == "Room_GREEN");
            var mirror = green.GetComponentInChildren<PlanarMirror>(true);
            Assert.IsNotNull(mirror);
            var point = green.transform.InverseTransformPoint(mirror.PlanePoint);
            Assert.Less((point - new Vector3(-.89f, 1.485f, 2.398f)).magnitude, .005f);
            Assert.Greater(Vector3.Dot(mirror.PlaneNormal, -green.transform.forward), .999f);
            Assert.Less((mirror.Pane.bounds.size - new Vector3(.91f, 1.079f, 0)).magnitude, .005f);
            Assert.IsNull(mirror.GetComponent<Collider>());
        }

        [UnityTest]
        public IEnumerator FixedDoorTrim_SharesOneFinish_WithoutChangingStageOrReconnectableDoors()
        {
            yield return LoadAndSettle();
            var graph = Graph;
            var finish = graph.FrameRenderers(A.StallsDoor).First().sharedMaterials;
            Assert.AreEqual(3, finish.Length);
            Assert.AreNotEqual(graph.FrameRenderers(A.MezzRed).First().sharedMaterial, finish[0]);
            foreach (var door in graph.Layout.rooms.SelectMany(r => r.doors))
            {
                var frame = graph.FrameRenderers(door.socketId);
                if (!door.IsFixed)
                {
                    Assert.IsFalse(frame.Any(r => r.sharedMaterial == finish[0]), door.socketId);
                    continue;
                }
                Assert.AreEqual(door.IsHatch ? 4 : 3, frame.Length, door.socketId);
                foreach (Renderer part in frame)
                {
                    CollectionAssert.AreEqual(finish, part.sharedMaterials, part.name);
                    var bounds = part.GetComponent<MeshFilter>().sharedMesh.bounds;
                    Assert.Less(bounds.center.magnitude, .0001f, part.name);
                    Assert.Less((bounds.size - Vector3.one).magnitude, .0001f, part.name);
                    Assert.IsNull(part.GetComponent<Collider>(), part.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator MainSolution_OvertureAct1Intermission()
        {
            yield return LoadAndSettle();
            var run = (A)LevelAutoplays.Create(A.Id);
            run.Segment = "ThroughIntermission";
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 900f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Assert.AreEqual("act2", ActDirector.Active.CurrentId, "the robot ends by climbing the fly stair into act 2");
            Debug.Log($"[LevelC7OperaPlayTests] overture + act 1 + intermission robot {run.RunSeconds:0.0} s");
        }

        [UnityTest]
        public IEnumerator StageFinish_PleatsAndSpillNeverBlockTheAperture()
        {
            yield return LoadAndSettle();
            var lights = Object.FindAnyObjectByType<OperaDoorLight>();
            Assert.NotNull(lights);
            Assert.AreEqual(OperaDoorLight.Landing.Closed, lights.Destination);
            foreach (string name in new[] {"Light at 113", "Dust in the rake", "Velvet and woven borders"})
            {
                var part = lights.GetComponentsInChildren<MeshRenderer>(true).Single(r => r.name==name);
                Assert.IsNull(part.GetComponent<Collider>());
                Assert.IsNotNull(part.GetComponent<MeshFilter>().sharedMesh);
                Assert.IsFalse(part.sharedMaterial.shader.name.Contains("InternalError"));
                if (name.StartsWith("Velvet"))
                    Assert.AreEqual(2,part.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
                else Assert.IsFalse(part.enabled, "no destination hint before GO");
            }
        }

        [UnityTest]
        public IEnumerator Visibility_AllActsKeepDoorDestinationsAndBoxViews()
        {
            yield return LoadAndSettle();
            var cull = Object.FindAnyObjectByType<RoomVisibility>();
            Assert.IsNotNull(cull);
            Assert.IsTrue(cull.Enabled);
            Assert.AreEqual(Graph.Rooms.Count, cull.Entries.Count);
            yield return WaitUntil(() => cull.HiddenRoomCount > 0, 3f);
            Assert.Greater(cull.HiddenRoomCount, 0, "the foyer must save real work");
            var layout = ActDirector.Active.Layout;
            var rooms = layout.rooms.SelectMany(r => r.doors.Select(d => (d.socketId, r.roomId)))
                .ToDictionary(p => p.socketId, p => p.roomId);
            foreach (var edge in layout.connections.Concat(layout.acts.SelectMany(a => a.connections)))
            {
                string a = rooms[edge.a], b = rooms[edge.b];
                CollectionAssert.Contains(cull.SetOf(a), b, edge.a);
                CollectionAssert.Contains(cull.SetOf(b), a, edge.b);
            }
            for (int west = 1; west <= 6; west++)
                for (int east = 7; east <= 12; east++)
                {
                    CollectionAssert.Contains(cull.SetOf($"Room_LOGE{west:00}"), $"Room_LOGE{east:00}");
                    CollectionAssert.Contains(cull.SetOf($"Room_LOGE{east:00}"), $"Room_LOGE{west:00}");
                }
            CollectionAssert.Contains(cull.SetOf("Room_STAGE"), "Room_STREET", "street cue");
            CollectionAssert.Contains(cull.SetOf("Room_STREET"), "Room_STAGE", "return sightline");
            for (int i = 1; i <= 13; i++)
                CollectionAssert.Contains(cull.SetOf($"Room_LOGE{i:00}"), i == 13 ? "Room_STAGE" : "Room_STALLS");
            yield return SwitchTo(A.Act1);
            Assert.IsTrue(cull.VisibleIds.Contains(RoomName));
            yield return SwitchTo(A.Intermission);
            Assert.IsTrue(cull.VisibleIds.Contains(RoomName));
            cull.Enabled = false;
            cull.Refresh();
            Assert.AreEqual(0, cull.HiddenRoomCount);
        }

        IEnumerator SwitchTo(string act)
        {
            var director = Object.FindAnyObjectByType<PuzzleDirector>();
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == act);
            Assert.IsTrue(director.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == act && director.State == PuzzleState.Playing && director.FadeAlpha <= 0f, 10f);
        }

        /// <summary>Decision 1 (2026-12-09): the work door (110) has power only while the 「月」 page is in its holder; the
        /// holder takes the page back (no lock). The intermission's table pins the door on.</summary>
        [UnityTest]
        public IEnumerator Act1_MoonPageHolder_PowersTheWorkDoor()
        {
            yield return LoadAndSettle();
            yield return SwitchTo(A.Act1);
            var graph = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().Graph;
            CarrySystem carry = CarrySystem.Find();
            Assert.IsFalse(graph.Socket(A.WorkDoor).IsPowered, "no page: no power");
            Assert.IsTrue(carry.Take(A.Page));
            Assert.IsTrue(carry.Place(A.MoonHolder), "the page into its holder");
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(graph.Socket(A.WorkDoor).IsPowered, "the page powers the work door");
            Assert.IsTrue(carry.Take(A.Page), "the holder gives the page back");
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(graph.Socket(A.WorkDoor).IsPowered, "page taken: no power in act 1");
            yield return SwitchTo(A.Intermission);
            Assert.AreEqual(A.Page, carry.ItemIn(A.MoonHolder), "the intermission starts with the page in its holder");
            Assert.IsTrue(carry.Take(A.Page));
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(graph.Socket(A.WorkDoor).IsPowered, "pinned on in the intermission: the page can be taken on");
        }

        /// <summary>Decision 2 (2026-12-09): once the gallery spot has lit the pit lintel, the pit door keeps its power with
        /// the spot turned away (sensor latch without a night).</summary>
        [UnityTest]
        public IEnumerator Act1_PitDoor_LatchesOnceLit()
        {
            yield return LoadAndSettle();
            yield return SwitchTo(A.Act1);
            var manager = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>();
            FollowSpot spot = null;
            foreach (FollowSpot s in FollowSpot.All) if (s != null && s.Id == A.GallerySpot) spot = s;
            Assert.IsNotNull(spot);
            Assert.IsNotNull(manager.Latch, "the level latches");
            Assert.IsFalse(manager.Graph.Socket(A.PitDoor).IsPowered);
            spot.SetAim(A.GalleryLintel);
            yield return WaitUntil(() => manager.Graph.Socket(A.PitDoor).IsPowered, 3f);
            Assert.IsTrue(manager.Graph.Socket(A.PitDoor).IsPowered, "lit: powered");
            spot.SetAim(0);
            yield return WaitSeconds(1.0f);
            Assert.IsTrue(manager.Graph.Socket(A.PitDoor).IsPowered, "latched: still powered with the spot turned away");
        }

        /// <summary>P5: the cube's high north door (405) turns into a floor hatch after ROTATE +90° about X; dropping through
        /// it lands in the under-stage with the 「街」 page.</summary>
        [UnityTest]
        public IEnumerator Intermission_P5_CubeRotatesDoorIntoHatch()
        {
            yield return LoadAndSettle();
            var run = (A)LevelAutoplays.Create(A.Id);
            run.Segment = "P5";
            yield return WaitUntil(() => run.Passed.HasValue, 240f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Assert.AreEqual("Room_UNDER", Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().PlayerRoom.RoomId);
            Assert.AreEqual(A.Street, CarrySystem.Find().Held);
            Debug.Log($"[LevelC7OperaPlayTests] intermission P5 robot {run.RunSeconds:0.0} s");
        }

        /// <summary>P6: the programme in the painting's middle holder (◐★★) opens the hidden door; the outer holders do
        /// not.</summary>
        [UnityTest]
        public IEnumerator Intermission_P6_OnlyTheMatchingRowOpensTheHiddenDoor()
        {
            yield return LoadAndSettle();
            yield return SwitchTo(A.Intermission);
            var graph = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().Graph;
            CarrySystem carry = CarrySystem.Find();
            Assert.IsTrue(carry.Take(A.Programme), "the programme from the foyer rack");
            foreach (string wrong in new[] { "Holder_1", "Holder_3" })
            {
                Assert.IsTrue(carry.Place(wrong), wrong);
                yield return WaitSeconds(0.3f);
                Assert.IsFalse(graph.Socket(A.HiddenDoor).IsPowered, $"{wrong}: the row does not match");
                Assert.IsTrue(carry.Take(A.Programme));
            }
            Assert.IsTrue(carry.Place(A.PaintingHolder));
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(graph.Socket(A.HiddenDoor).IsPowered, "the middle row matches: the hidden door has power");
        }

        /// <summary>Act 1 P3: the fire door never opens; box 03's red back door is reached by CONNECT through the boxes,
        /// its side door leads into LCORRX (box doors 13 / 14), door 13 into box 13 with the Moon page.</summary>
        [UnityTest]
        [Exhaustive] // 160+ s (2026-12-10)
        public IEnumerator Act1_FireDoorBypass_ThroughBox03IntoLcorrX()
        {
            yield return LoadAndSettle();
            var graph = Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>();
            var run = (A)LevelAutoplays.Create(A.Id);
            run.Segment = "P3";
            yield return WaitUntil(() => run.Passed.HasValue, 240f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
            Assert.IsFalse(graph.Graph.IsTraversable(A.FireDoor), "the fire door stays shut");
            Assert.AreEqual(A.Box03Back, graph.Graph.PartnerOf(A.Box02Door), "corridor door 02 leads into box 03");
            Assert.AreEqual("Room_LOGE13", graph.PlayerRoom.RoomId);
            Assert.AreEqual(A.Page, CarrySystem.Find().Held, "the Moon page in hand");
            var names = NullSpace.Rooms.DoorLabels.DisplayNames(graph.Layout);
            Assert.AreEqual("13", names["Socket_LX_13"]);
            Assert.AreEqual("\u00d7", names["Socket_LX_S"], "LCORRX's south door is the fire door's back");
            Debug.Log($"[LevelC7OperaPlayTests] act 1 P3 robot {run.RunSeconds:0.0} s");
        }

        /// <summary>Act 1 P4, lift only: the baton in the podium rest raises the pit lift, rider and all, to stage level
        /// (0.85); door 108 is then a step ahead; the rest is latched (the baton stays).</summary>
        [UnityTest]
        public IEnumerator Act1_PitLift_RisesToStageLevel()
        {
            yield return LoadAndSettle();
            var director = Object.FindAnyObjectByType<PuzzleDirector>();
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == A.Act1);
            Assert.IsTrue(director.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == A.Act1 && director.State == PuzzleState.Playing && director.FadeAlpha <= 0f, 10f);
            CarrySystem carry = CarrySystem.Find();
            PlatformSystem platforms = PlatformSystem.Find();
            Motor.Teleport(A.OnLift, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual("Room_PIT", Object.FindAnyObjectByType<NullSpace.Rooms.RoomGraphManager>().PlayerRoom.RoomId);
            Assert.AreEqual(0, platforms.Platform(A.Lift).Motion.Target, "the lift starts down");
            Assert.IsTrue(carry.Take(A.Baton), "take the baton");
            Assert.IsTrue(carry.Place(A.Podium), "baton in the podium rest");
            yield return WaitUntil(() => platforms.Platform(A.Lift).Motion.Target == 1 && !platforms.Platform(A.Lift).IsMoving, 8f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(0.85f, Motor.FeetPosition.y, 0.1f, "rode the lift to stage level");
            Assert.IsFalse(carry.Take(A.Baton), "the podium rest keeps the baton (latched)");
        }

        [UnityTest]
        public IEnumerator OperaP14_StallsCanopyKeeps104AndTheCentreAisleClear()
        {
            yield return LoadAndSettle();
            var stalls=Graph.Rooms.Single(r=>r.RoomId=="Room_STALLS");
            var hood=stalls.transform.Find("Geometry/OperaShell/Stalls entrance hood");
            Assert.IsNotNull(hood);
            Assert.IsNull(hood.GetComponent<Collider>());
            var vertices=hood.GetComponent<MeshFilter>().sharedMesh.vertices;
            Assert.IsTrue(vertices.All(v=>v.z>-13.05f && v.z<-8.72f), "Keep the hood behind the first seating bank");
            Assert.IsTrue(vertices.Where(v=>Mathf.Abs(v.x)<1.16f).All(v=>v.y>2.775f),
                "No hood geometry in the opening or at a normal player's head");
            var sideSockets=stalls.GetComponentsInChildren<NullSpace.Rooms.DoorNameplate>(true);
            Assert.IsTrue(sideSockets.Any(n=>n.transform.parent.name=="Socket_STALLS_S"));
            Assert.AreEqual("Socket_STALLS_S",G.PartnerOf(A.StallsDoor));
        }

        [UnityTest]
        public IEnumerator OperaP13_CloakCurtainStaysOverTheCounterAndLeavesTheTagReachable()
        {
            yield return LoadAndSettle();
            var room = Graph.Rooms.Single(r => r.RoomId == "Room_CLOAK");
            var curtain = room.transform.Find("Geometry/OperaShell/Cloak counter curtain");
            Assert.IsNotNull(curtain);
            foreach (var part in new[] { "Cloak counter curtain", "Cloak curtain rod", "Cloak woven hem" })
                Assert.IsNull(room.transform.Find("Geometry/OperaShell/"+part).GetComponent<Collider>(),part);
            var counter = room.transform.Find("Collision/Fixture_CloakCounter").GetComponent<BoxCollider>();
            foreach (var v in curtain.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                var world = curtain.TransformPoint(v);
                Assert.That(world.x, Is.InRange(counter.bounds.min.x, counter.bounds.max.x));
                Assert.That(world.z, Is.InRange(counter.bounds.min.z, counter.bounds.max.z));
                Assert.Greater(world.y, counter.bounds.max.y+.245f, "Keep clear of the tray, tag and hands");
            }
            Motor.Teleport(A.AtCounter, Quaternion.identity);
            yield return WaitSeconds(.3f);
            yield return AimAt(A.CounterAim);
            var interaction=Motor.GetComponent<InteractionController>();
            interaction.RefreshTarget();
            Assert.IsTrue(interaction.CurrentTarget is CarryItem item && item.Id == A.Tag ||
                interaction.CurrentTarget is ItemSlot slot && slot.Id == A.Counter,
                "The visitor can still reach tag 07 from the customer side");
        }

        [UnityTest]
        public IEnumerator LockerDoor_HidesTheTicket_UntilTag07IsOnItsHolder()
        {
            yield return LoadAndSettle();
            CarrySystem carry = CarrySystem.Find();
            PlatformSystem platforms = PlatformSystem.Find();
            Assert.IsNotNull(carry);
            Assert.IsNotNull(platforms);
            // stand in front of locker 07 and look into its niche: the closed door takes the ray
            Motor.Teleport(A.AtLocker, Quaternion.identity);   // facing north, the lockers
            yield return WaitSeconds(0.3f);
            var interaction = Motor.GetComponent<InteractionController>();
            yield return AimAt(A.NicheAim);
            yield return null;
            interaction.RefreshTarget();
            Assert.IsFalse(interaction.CurrentTarget is ItemSlot s0 && s0.Id == A.Niche, "the niche is behind the closed door");
            Assert.IsFalse(interaction.CurrentTarget is CarryItem i0 && i0.Id == A.Ticket, "the ticket is behind the closed door");

            Assert.IsTrue(carry.Take(A.Tag), "take tag 07");
            Assert.IsTrue(carry.Place(A.Locker), "tag 07 on locker 07's holder");
            yield return WaitUntil(() => platforms.Platform(A.LockerDoor).Motion.Target == 1 && !platforms.Platform(A.LockerDoor).IsMoving, 3f);
            yield return AimAt(A.NicheAim);
            yield return null;
            interaction.RefreshTarget();
            Assert.IsTrue(interaction.CurrentTarget is ItemSlot s1 && s1.Id == A.Niche || interaction.CurrentTarget is CarryItem i1 && i1.Id == A.Ticket,
                $"the door is up: the ticket is offered (got {interaction.CurrentTarget?.Verb})");

            // the holder keeps the tag (lock, 2026-12-09): the compartment stays open
            Assert.IsFalse(carry.Take(A.Tag), "tag 07 stays on its holder");
            Assert.AreEqual(1, platforms.Platform(A.LockerDoor).Motion.Target, "the door stays up");
            Camera.SetPitch(0f);
        }
    }
}
