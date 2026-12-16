using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Playtests
{
    // A display-only cutaway. Both views share the same orthographic projection;
    // no preview renderer, layer, collider or material on the level is modified.
    internal sealed class C8Picture
    {
        const int DisplayLayer = 30;
        const int Jade = 0x396269, Stone = 0x8e9891, Ink = 0x203b43, Bronze = 0xca934c;
        const int Red = 0xa74429, Gold = 0xf7c371, Timber = 0x733d24;
        readonly C8Courtyard court;
        readonly Material silk, miniature;
        readonly Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        readonly Mesh sheet = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        readonly List<(Mesh mesh, Matrix4x4 matrix, MaterialPropertyBlock finish)> parts = new();
        readonly List<MeshRenderer> renderers = new();
        C8Window window;
        Piece selected;
        float aspect;
        Vector3 origin;
        readonly List<MaterialPropertyBlock> palette = new();
        int mask;
        Vector3 oldPosition;
        Quaternion oldRotation;
        float near, far, size;
        bool oldOcclusion;

        public C8Picture(C8Courtyard yard)
        {
            court = yard;
            silk = new Material(Resources.Load<Shader>("SHD_C8Silk"));
            miniature = new Material(Resources.Load<Shader>("SHD_C8Miniature"));
        }

        public void Close()
        {
            if (!window) return;
            var c = window.overview;
            c.cullingMask = mask;
            c.transform.SetPositionAndRotation(oldPosition,oldRotation);
            c.nearClipPlane = near;
            c.farClipPlane = far;
            c.orthographicSize = size;
            c.useOcclusionCulling = oldOcclusion;
            parts.Clear();
            window = null;
        }

        public void Dispose()
        {
            Close();
            Object.Destroy(silk);
            Object.Destroy(miniature);
        }

        public void Show(C8Window frame)
        {
            var c = frame.overview;
            if (frame.detail) frame.detail.enabled = false;
            if (window != frame)
            {
                Close();
                window = frame;
                mask = c.cullingMask;
                oldPosition = c.transform.position;
                oldRotation = c.transform.rotation;
                oldOcclusion = c.useOcclusionCulling;
                near = c.nearClipPlane;
                far = c.farClipPlane;
                size = c.orthographicSize;
                c.cullingMask = 1<<DisplayLayer;
                c.useOcclusionCulling = false;
                c.nearClipPlane = .1f;
                c.farClipPlane = 200;
                aspect = 0;
            }
            if (selected != frame.Selection || !Mathf.Approximately(aspect,c.aspect))
            {
                selected = frame.Selection;
                aspect = c.aspect;
                Compose(c);
            }
            var paper = new RenderParams(silk) { camera=c, layer=DisplayLayer,
                shadowCastingMode=ShadowCastingMode.Off };
            Graphics.RenderMesh(paper,sheet,0,Matrix4x4.Translate(c.transform.position+c.transform.forward*120));
            var draw = new RenderParams(miniature) { camera=c, layer=DisplayLayer,
                shadowCastingMode=ShadowCastingMode.On, receiveShadows=true };
            foreach (var part in parts)
            {
                draw.matProps = part.finish;
                for (int i=0; i<part.mesh.subMeshCount; i++)
                    Graphics.RenderMesh(draw,part.mesh,i,part.matrix);
            }
        }

        static Vector4 Tone(int color) => new(((color>>16)&255)/255f,((color>>8)&255)/255f,
            (color&255)/255f,color<0 ? -1 : 1);

        void Add(Mesh mesh, Matrix4x4 matrix, int color, float gilt=0, bool cut=false, bool lit=false, Texture needles=null)
        {
            if (parts.Count==palette.Count) palette.Add(new MaterialPropertyBlock());
            var props = palette[parts.Count];
            props.Clear();
            props.SetVector("_Ink",Tone(color));
            props.SetVector("_Finish",new Vector4(gilt,mesh==cube?1:0,cut?1:0,lit?1:0));
            props.SetVector("_Section",origin);
            if (needles)
            {
                props.SetTexture("_Sprays",needles);
                props.SetFloat("_Pine",1);
            }
            parts.Add((mesh,matrix,props));
        }

        void Block(Vector3 p, Vector3 extent, int tone, float gilt=0, bool lit=false) =>
            Add(cube,Matrix4x4.TRS(origin+p,Quaternion.identity,extent),tone,gilt,false,lit);

        static int Pigment(MeshRenderer r)
        {
            if (r.name=="H05 needle sprays") return 0x538463;
            if (r.name.Contains("Pine_timber") || r.name=="H05 root fan") return Timber;
            if (r.name.Contains("_paint_")) return 0x85623b;
            if (r.name.Contains("Lantern") || r.name.Contains("lantern")) return Gold;
            if (r.name=="Garden pond") return 0x39a3a7;
            if (r.name=="Leaf venation") return -1;
            if (r.name.Contains("Roof_tile")) return Jade;
            return r.sharedMaterial.name switch
            {
                "GardenCraft" or "BridgeBay" => -1,
                "timber" or "Pine bark" => Timber,
                "lacquer" or "signal" => Red,
                "tile" => Ink,
                "silk" => 0xffe4a1,
                "karst" or "lakelet" => Jade,
                "bronze" or "GardenInk" => Bronze,
                "paver" => 0xbaa889,
                _ => Stone
            };
        }

        // Use the actual placed meshes, including the folded steps and the
        // asymmetric leaf. Keep the near cheek open when looking into the bore.
        void ObjectMeshes(GameObject root, float gilt, bool cut=false)
        {
            // Interact hides every renderer of the existing support until Cancel.
            bool deliberatelyHidden = root==window.Active;
            root.GetComponentsInChildren(true,renderers);
            foreach (var r in renderers)
            {
                if ((!r.enabled && !deliberatelyHidden) || !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) continue;
                Add(f.sharedMesh,r.localToWorldMatrix,Pigment(r),gilt,cut,r.name=="Silk lantern",r.name=="H05 needle sprays" ? r.sharedMaterial.mainTexture : null);
            }
        }

        Bounds Project(int start, Quaternion angle)
        {
            var inv = Matrix4x4.Rotate(Quaternion.Inverse(angle));
            Bounds bounds = default;
            for (int i=start;i<parts.Count;i++)
            {
                var part = parts[i];
                var b = part.mesh.bounds;
                var m = inv*part.matrix;
                var mid = m.MultiplyPoint3x4(b.center);
                if (i==start) bounds = new Bounds(mid,Vector3.zero);
                for (int j=0;j<8;j++)
                {
                    var sign = new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1);
                    bounds.Encapsulate(mid+m.MultiplyVector(Vector3.Scale(sign,b.extents)));
                }
            }
            return bounds;
        }

        void Compose(Camera camera)
        {
            parts.Clear();
            origin = window.landing.position;
            bool garden = window==court.model;
            var piece = selected==Piece.None ? window.Current : selected;
            var option = window.Of(piece);
            var view = garden ? Quaternion.Euler(29,-57,0) :
                window==court.pavilion ? Quaternion.Euler(20,29,0) :
                window.Zoom ? Quaternion.Euler(31,-27,0) : Quaternion.Euler(22,-21,0);
            Banks();
            if (selected!=Piece.None)
                ObjectMeshes(option.solid,1,selected==Piece.Passage);

            // Frame all bearings and any overhang, without altering the gap.
            var bounds = Project(0,view);
            float height = Mathf.Max(bounds.size.y/(garden ? .695f : .615f),bounds.size.x/(aspect*.593f));
            var target = view*(bounds.center-Vector3.right*(.144f*aspect*height));
            camera.orthographicSize = height*.5f;
            camera.transform.SetPositionAndRotation(target-view*Vector3.forward*(garden ? 56 : 24),view);

            // The medallion shows the source before the landing's transform.
            // The passage interior is only dressed in the enlarged cut.
            // Show it end-on, with both cheeks and its soffit intact.
            float radius = Mathf.Min(.219f,.14f*aspect);
            float pointer = piece==Piece.GardenSide ? 0 : C8Window.Reversed(piece) ? Mathf.PI :
                window.Dial ? 0 : Mathf.PI*.5f;
            silk.SetVector("_Dial",new Vector4(aspect,radius,piece is Piece.Night or Piece.NightBack ? 1 : 0,pointer));
            silk.SetVector("_Scene",new Vector4(window.Id[0]-'A',0,0,0));
            int index = parts.Count;
            var source = piece is Piece.Passage or Piece.Leaf ? option.solid : option.source;
            ObjectMeshes(source,0);
            var sourceView = garden ? Quaternion.Euler(68,0,0) :
                piece==Piece.Stone ? Quaternion.Euler(9,180,0) :
                piece==Piece.Passage ? Quaternion.Euler(6,82,0) :
                piece==Piece.Leaf ? Quaternion.Euler(62,-19,0) : Quaternion.Euler(24,-17,0);
            var b = Project(index,sourceView);
            float scale = (radius-.029f)*1.88f*height/Mathf.Max(new Vector2(b.size.x,b.size.y).magnitude,.0001f);
            var centre = target+view*new Vector3(-.323f*aspect*height,.01f*height,0);
            var map = Matrix4x4.TRS(centre,view,Vector3.one*scale)*Matrix4x4.Translate(-b.center)*
                Matrix4x4.Rotate(Quaternion.Inverse(sourceView));
            for(int i=index;i<parts.Count;i++)
            {
                var item = parts[i];
                parts[i] = (item.mesh,map*item.matrix,item.finish);
            }
        }

        void Banks()
        {
            if (window==court.model)
            {
                var a = court.study.bounds;
                var b = court.tower.bounds;
                Plinth(0,-a.extents.z,0,a.size.x,a.size.z,1.6f);
                Plinth(0,b.center.z-origin.z,b.max.y-origin.y,b.size.x,b.size.z,2.8f);
                var peak = court.transform.Find("Peak");
                var foot = court.transform.Find("Tower plinth");
                if (peak) ObjectMeshes(peak.gameObject,.12f);
                if (foot) ObjectMeshes(foot.gameObject,.12f);
                Pine(new Vector3(6f,0,b.center.z-origin.z+1),1.42f);
                return;
            }
            bool first = window==court.window;
            bool second = window==court.secondWindow;
            bool night = window==court.moon;
            bool gate = window==court.pavilion;
            // The near edge of the receiving bank comes from the walk surface.
            var destination = first ? court.farBank : second ? court.trial.platform :
                window==court.tunnel ? court.trial.cliff : window==court.leaf ? court.gallery :
                night ? court.trial.terrace : gate ? court.trial.upper : court.trial.island;
            float gap = destination.bounds.min.x-origin.x;
            float left = second ? 2 : night ? 6 : gate ? 4.5f : 4;
            float right = second ? 3.8f : gate ? 5 : 4;
            float rise = destination.bounds.max.y-origin.y;
            Plinth(-left*.5f,0,0,left,6,1.65f);
            Plinth(gap+right*.5f,0,rise,right,gate ? 3 : 6,1.65f+rise);
            if (!second && !night)
                Pine(new Vector3(-left+.84f,0,1.62f),gate ? .94f : .84f);
            if (night || window==court.crossing)
            {
                // Both lake windows see the same obstacle on the island.
                float x = court.moon.landing.position.x-origin.x-3.4f;
                Block(new(x,2.7f,0),new(.46f,5.4f,2.7f),Timber);
                Block(new(x,5.52f,0),new(.82f,.24f,3),Ink);
                foreach (var sign in new[]{-1,1})
                {
                    Block(new(x+.231f*sign,2.7f,0),new(.013f,5.17f,2.48f),Gold);
                    Block(new(x+.24f*sign,2.7f,0),new(.018f,5.08f,2.39f),0xe1cfa6);
                    for(int i=-2;i<=2;i++)
                        Block(new(x+.26f*sign,2.7f,i*.41f),new(.07f,5.21f,.045f),Timber);
                }
            }
            if (window==court.leaf)
            {
                var gateFrame = court.transform.Find("Outer scenery/Vermilion gate");
                if (gateFrame) ObjectMeshes(gateFrame.gameObject,0);
                foreach (Transform root in court.transform)
                    if (root.name=="Roof" && Mathf.Abs(root.position.x-62.2f)<.01f)
                        ObjectMeshes(root.gameObject,0);
                for (int i=-1;i<=1;i+=2)
                    Block(new(20.2f,1.7f,i*1.24f),new(.46f,3.4f,.46f),Red);
            }
            if (second && court.window.Active)
            {
                Plinth(-16.6f,0,0,3.2f,6,1.65f);
                ObjectMeshes(court.window.Active,.04f);
            }
            if (first && court.secondWindow.Active)
            {
                Plinth(21.7f,0,3.6f,3.8f,6,5.25f);
                ObjectMeshes(court.secondWindow.Active,.04f);
            }
        }

        void Pine(Vector3 at,float scale)
        {
            var pine = court.model.Of(Piece.Garden).solid.transform.Find("Study");
            if (!pine) return;
            var matrix = Matrix4x4.TRS(origin+at,Quaternion.Euler(0,17,0),Vector3.one*scale)*
                Matrix4x4.Translate(-pine.position);
            int start=parts.Count;
            ObjectMeshes(pine.gameObject,0);
            for(int i=start;i<parts.Count;i++)
            {
                var item=parts[i];
                parts[i]=(item.mesh,matrix*item.matrix,item.finish);
            }
        }

        void Plinth(float x,float z,float y,float width,float depth,float height)
        {
            var top = new Vector3(x,y,z);
            void Course(float dy,float h,float over,int tone) =>
                Block(top-Vector3.up*dy,new(width+over,h,depth+over),tone);
            Course(height*.5f+.12f,height,-.22f,Ink);
            Course(height+.09f,.18f,-.08f,Bronze);
            Course(height+.26f,.25f,-.46f,Ink);
            int rows = Mathf.Max(1,Mathf.RoundToInt((height-.48f)/.57f));
            float dy = (height-.48f)/rows;
            for(int i=0;i<rows;i++)
            {
                int count = Mathf.RoundToInt(width/1.27f)+(i%2);
                float dx = (width-.14f)/count;
                for(int j=0;j<count;j++)
                    Block(top+new Vector3((j-(count-1)*.5f)*dx,-.53f-dy*(i+.5f),0),
                        new(dx-.019f,dy-.022f,depth-.17f),((i*3+j*7)%5)==0 ? 0x536665 : 0x485b5c);
            }
            Course(.48f,.1f,.05f,Bronze);
            Course(.33f,.24f,.12f,Jade);
            Course(.21f,.054f,.13f,Gold);
            int nx=Mathf.Max(2,Mathf.RoundToInt(width/1.3f));
            int nz=Mathf.Max(2,Mathf.RoundToInt(depth/1.3f));
            for(int i=0;i<nx;i++)
                for(int j=0;j<nz;j++)
                    Block(top+new Vector3(width*((i+.5f)/nx-.5f),-.1f,depth*((j+.5f)/nz-.5f)),
                        new(width/nx-.015f,.2f,depth/nz-.015f),Stone);
            foreach(int sign in new[]{-1,1})
            {
                if (sign<0 && x<0 && window!=court.moon && window!=court.secondWindow) continue;
                if (window==court.pavilion && x>0 && sign<0) continue;
                if (window==court.leaf && x>0 && sign>0) continue;
                var foot=top+new Vector3(sign*(width*.5f-.35f),0,depth*.5f-.42f);
                void Lamp(float h,float w,float thickness,int tone,bool lit=false) =>
                    Block(foot+Vector3.up*h,new(w,thickness,w),tone,0,lit);
                Lamp(.1f,.55f,.2f,Ink);
                Lamp(.25f,.43f,.1f,Bronze);
                Lamp(.56f,.22f,.58f,Red);
                Lamp(.9f,.54f,.11f,Ink);
                Lamp(1.15f,.39f,.41f,Gold,true);
                for(int dx=-1;dx<=1;dx+=2)
                    for(int dz=-1;dz<=1;dz+=2)
                        Block(foot+new Vector3(dx*.197f,1.15f,dz*.197f),new(.039f,.43f,.039f),Timber);
                Lamp(1.38f,.66f,.09f,Bronze);
                Lamp(1.46f,.55f,.09f,Ink);
                Lamp(1.56f,.32f,.12f,Ink);
                Lamp(1.67f,.13f,.14f,Bronze);
            }
        }
    }
}
