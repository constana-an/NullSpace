using System;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    // First look through 113, and the same view on foot in the foyer. All pieces are presentation only.
    static class OperaFoyerFirstLook
    {
        const string Art = "Assets/_Project/Art/Chapter7/OperaReference/Materials/M_C7R_";
        static Material Finish(string name) => AssetDatabase.LoadAssetAtPath<Material>(Art + name + ".mat")
            ?? throw new InvalidOperationException("Missing foyer finish " + name);

        public static void Build(LevelBuildContext ctx)
        {
            var foyer = ctx.Rooms[C7GreyboxDressing.FoyerRoomId];
            var geo = foyer.Find(GreyboxRoomBuilder.GeometryName);
            var original = geo.Find("C7_FoyerDressing");
            if (OperaLevelStyle.IsCompiled(foyer))
            {
                // The compiled foyer (Opera_v1, M2) carries its own floor, runner, sconces, stairs and validator
                // cabinet: the greybox dressing's duplicates go; the chandelier, slots and named nodes stay.
                foreach (Transform part in original)
                    if (part.name.StartsWith("C7_Foyer_Tiles") || part.name == "C7_Foyer_Runner" || part.name.StartsWith("C7_Foyer_Sconce"))
                        part.GetComponent<MeshRenderer>().enabled = false;
                // M2b: the compiled chandelier hangs at ChandelierLocal; the greybox one keeps its node and light only
                Transform chandelier = original.Find(C7GreyboxDressing.ChandelierName);
                if (chandelier != null)
                    foreach (Renderer r in chandelier.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foyer.Find("InteractionPoints/ItemSlot_Gate_Foyer/ItemSlot_Gate_Foyer_Base")
                    .GetComponent<MeshRenderer>().sharedMaterial = Finish("Brass");
                ReturnPortal(geo);
                return;
            }
            var look = Mount(geo, "Opera foyer first look", Vector3.zero);
            var walnut = Finish("TicketCabinetWalnut");
            var dark = Finish("WorkOak");
            var brass = Finish("Brass");
            var stone = Finish("LandingLimestone");
            var plaster = Finish("LandingPlaster");
            var dustyRose = Finish("Marble");
            var darkRed = Finish("Crimson");
            var sconceLight = Finish("LandingLamp");
            var chalk = Finish("Ivory");

            // The middle block is the working ticket validator. Replace the mesh, not its footprint or slot.
            var originalGate = geo.Find("Fixture_TicketGate");
            originalGate.GetComponent<MeshRenderer>().enabled = false;
            var desk = Mount(look, "Ticket validator cabinet", originalGate.localPosition - .475f * Vector3.up);
            Box(desk,"Marble shoe", 0,.042f,0,.89f,.082f,.59f,dustyRose);
            Box(desk,"Walnut cabinet", 0,.476f,0,.79f,.80f,.51f,walnut);
            Box(desk,"Moulded base", 0,.103f,0,.86f,.057f,.57f,dark);
            Box(desk,"Marble cap", 0,.909f,0,.90f,.081f,.598f,dustyRose);
            Box(desk,"Patinated apron", 0,.845f,0,.855f,.031f,.558f,brass);
            foreach (int side in new[] {-1,1})
            {
                Box(desk,"Field",0,.465f,side*.259f,.587f,.58f,.023f,dark);
                Box(desk,"Inset walnut",0,.465f,side*.273f,.510f,.49f,.018f,walnut);
                Box(desk,"Velvet lining",0,.465f,side*.284f,.260f,.28f,.016f,darkRed);
                Box(desk,"Patinated cartouche",0,.465f,side*.296f,.205f,.058f,.012f,brass);
                Box(desk,"Brass stile",side*.325f,.467f,-.277f,.024f,.64f,.019f,brass);
            }
            // The movable ticket and its holder remain the only interactable and remain above the top.
            foyer.Find("InteractionPoints/ItemSlot_Gate_Foyer/ItemSlot_Gate_Foyer_Base")
                .GetComponent<MeshRenderer>().sharedMaterial = brass;

            // Tone and depth on the wall planes already behind the stairs and the stalls door.
            foreach (Transform p in geo)
            {
                var n = p.name;
                if (n.StartsWith("Wall_North")) p.GetComponent<MeshRenderer>().sharedMaterial = plaster;
                if (n.StartsWith("DoorFrame_Socket_FOY_N_") || n.StartsWith("DoorFrame_Socket_FOY_S") && !n.Contains("Main"))
                    p.GetComponent<MeshRenderer>().sharedMaterial = dustyRose;
                if (n.StartsWith("Window_North_") && !n.EndsWith("_Glass"))
                    p.GetComponent<MeshRenderer>().sharedMaterial = walnut;
                if (!n.StartsWith("Fixture_Stair")) continue;
                p.GetComponent<MeshRenderer>().sharedMaterial = stone;
                var c = p.localPosition;
                var sz = p.localScale;
                float y = c.y + sz.y*.5f;
                Box(look,"Stone tread edge",c.x,y-.025f,c.z-sz.z*.5f+.014f,sz.x-.008f,.053f,.035f,dustyRose);
                Box(look,"Stone stringer edge",c.x-Mathf.Sign(c.x)*(sz.x*.5f-.012f),y-.038f,c.z,.025f,.060f,sz.z-.003f,chalk);
            }

            foreach (int side in new[] {-1,1})
            {
                // Inlaid faces on the stair mass, not a rail you could walk through.
                float cheek = side*4.99f;
                Box(look,"Stair cheek skirting",cheek,.071f,1.98f,.037f,.138f,6.0f,dustyRose);
                for (int bay=0; bay<4; bay++)
                {
                    float z = .52f+bay*1.24f, h = .39f+bay*.58f;
                    Box(look,"Stair cheek surround",cheek,.145f+h*.5f,z,.033f,h,1.085f,chalk);
                    Box(look,"Stair cheek inset",cheek-side*.019f,.145f+h*.5f,z,.018f,h-.105f,.975f,stone);
                }
                float x = side*3.3f;
                Box(look,"Breccia dado",x,.53f,5.005f,3.38f,1.06f,.103f,dustyRose);
                Box(look,"Limestone chair rail",x,1.04f,4.939f,3.42f,.145f,.154f,stone);
                Box(look,"Plaster field",x,2.47f,5.018f,2.8f,2.54f,.070f,plaster);
                Box(look,"Window shelf",x,4.065f,4.943f,3.07f,.105f,.154f,stone);
                Box(look,"Brass edge of window shelf",x,4.08f,4.858f,3.0f,.025f,.021f,brass);
                Box(look,"Mezzanine mullion",x,5.29f,5.105f,.05f,2.19f,.046f,walnut);
                Box(look,"Mezzanine transom",x,5.88f,5.103f,2.79f,.051f,.05f,walnut);

                // The jamb has a 0.55 m wide solid pier. Keep mouldings outside the 2.2 m passage.
                x = side*1.535f;
                Box(look,"Pilaster shaft",x,1.94f,4.97f,.35f,3.33f,.169f,stone);
                Box(look,"Breccia pilaster foot",x,.165f,4.97f,.45f,.33f,.201f,dustyRose);
                Box(look,"Pilaster capital",x,3.56f,4.946f,.47f,.185f,.215f,stone);
                for (int i=-1;i<=1;i++)
                    Box(look,"Pilaster flute",x+i*.072f,1.925f,4.881f,.018f,2.61f,.014f,dustyRose);
                string loc = side < 0 ? "W" : "E";
                original.Find("C7_Foyer_SconcePlate_"+loc).GetComponent<MeshRenderer>().enabled = false;
                original.Find("C7_Foyer_SconceBulb_"+loc).GetComponent<MeshRenderer>().enabled = false;
                Lamp(look,side*2.65f,brass,dark,sconceLight);

                // Existing red runner stays full length; two inlaid welts, less than 2 cm above the checker.
                Box(look,"Runner welt",side*.83f,.012f,0,.028f,.003f,9.97f,brass);
            }
            Box(look,"House doorway entablature",0,3.685f,4.966f,3.55f,.21f,.201f,stone);
            Box(look,"Breccia course",0,3.805f,4.947f,3.70f,.064f,.203f,dustyRose);
            Box(look,"Antique bead",0,3.595f,4.84f,3.47f,.028f,.021f,brass);
        }

        static void Lamp(Transform root, float x, Material brass, Material timber, Material glass)
        {
            var lamp = Mount(root,"Foyer opal lantern",new Vector3(x,2.25f,5.0f));
            Box(lamp,"Oval backing",0,0,-.045f,.27f,.49f,.095f,timber);
            Box(lamp,"Mounting strip",0,0,-.098f,.13f,.42f,.035f,brass);
            Box(lamp,"Wall arm",0,-.19f,-.2f,.07f,.07f,.303f,brass);
            Form(lamp,"Opal capsule",0,.02f,-.29f,.19f,.36f,.19f,glass,PrimitiveType.Sphere);
            foreach(float y in new[] {-.153f,.183f})
                Form(lamp,"Cap",0,y,-.29f,.21f,.031f,.21f,brass,PrimitiveType.Cylinder);
            foreach(int side in new[] {-1,1})
                Box(lamp,"Lantern guard",side*.088f,.015f,-.305f,.020f,.327f,.024f,brass);
            Form(lamp,"Finial",0,.236f,-.29f,.061f,.077f,.061f,brass,PrimitiveType.Sphere);
            var glow = Mount(lamp,"Warm practical", new Vector3(0,.01f,-.437f)).gameObject.AddComponent<Light>();
            glow.color = new Color(1f,.78f,.51f);
            glow.range = 3.1f;
            glow.intensity = 1.35f;
            glow.shadows = LightShadows.None;
        }

        static Transform Mount(Transform parent,string name,Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition = position;
            return t;
        }

        // The 101 crest and working door stay on the back plane. Build the arch
        // around them in three depths, rather than painting another outline.
        static void ReturnPortal(Transform geo)
        {
            var root = Mount(geo, "101 entrance reveal", new Vector3(0,0,-5.021f));
            var oak = Finish("WorkOak");
            var stone = new Material(Finish("LandingLimestone")) { name = "101 smoke grey limestone" };
            stone.SetColor("_BaseColor", new Color(.52f,.48f,.43f));
            stone.SetFloat("_Smoothness",.46f);
            stone=OperaStageFinish.Asset("Entrance101Limestone",stone);
            var brass = Finish("PatinatedTrim");
            const int sections = 64;
            void Casing(string name,float inner,float outer,float y,float rise,float back,float face,Material m)
            {
                // Outside, front and inner surfaces share the same section angle.
                var v = new Vector3[(sections+3)*4];
                var uv = new Vector2[v.Length];
                var tri = new int[(sections+2)*18];
                for (int k=0;k<=sections+2;k++)
                {
                    int step=Mathf.Clamp(k-1,0,sections);
                    float t=step*Mathf.PI/sections, x=Mathf.Cos(t), h=Mathf.Sin(t);
                    float a=k==0 || k==sections+2 ? .052f : y+rise*h;
                    float b=k==0 || k==sections+2 ? .052f : a+(outer-inner)*h;
                    float u=.036f*k;
                    int n=k*4;
                    v[n]=new Vector3(x*inner,a,back);
                    v[n+1]=new Vector3(x*inner,a,face);
                    v[n+2]=new Vector3(x*outer,b,face);
                    v[n+3]=new Vector3(x*outer,b,back);
                    for(int j=0;j<4;j++)uv[n+j]=new Vector2(u + (k==0 || k==sections+2 ? a*.4f : .6f),j*.15f);
                    if (k==0) continue;
                    for(int j=0;j<3;j++)
                    {
                        int z=((k-1)*3+j)*6, c=n+j;
                        tri[z]=c-4;tri[z+1]=c-3;tri[z+2]=c;
                        tri[z+3]=c;tri[z+4]=c-3;tri[z+5]=c+1;
                    }
                }
                var mesh=new Mesh {name=name,vertices=v,uv=uv,triangles=tri};
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                var band=Mount(root,name,Vector3.zero);
                band.gameObject.AddComponent<MeshFilter>().sharedMesh=OperaStageFinish.Asset(name.Replace(" ",""),mesh);
                var render=band.gameObject.AddComponent<MeshRenderer>();
                render.sharedMaterial=m;
                render.shadowCastingMode=ShadowCastingMode.Off;
            }
            Casing("101 deep walnut reveal",1.324f,1.63f,4.62f,1.26f,.003f,.27f,oak);
            Casing("101 carved stone surround",1.63f,1.88f,4.62f,1.60f,.007f,.174f,stone);
            Casing("101 inset bronze",1.535f,1.556f,4.62f,1.506f,.268f,.280f,brass);
            Casing("101 outer arris",1.84f,1.879f,4.62f,1.81f,.175f,.195f,stone);
            foreach (int s in new[] {-1,1})
            {
                Box(root,"Entrance stone foot",s*1.553f,.104f,.091f,.629f,.19f,.217f,stone);
                Box(root,"Entrance walnut foot",s*1.433f,.213f,.160f,.391f,.201f,.303f,oak);
                Box(root,"Entrance foot bead",s*1.434f,.306f,.224f,.376f,.030f,.206f,brass);
            }
        }

        static void Box(Transform t,string name,float x,float y,float z,float w,float h,float d,Material m)
            => Form(t,name,x,y,z,w,h,d,m,PrimitiveType.Cube);

        static void Form(Transform parent,string name,float x,float y,float z,float w,float h,float d,
            Material m,PrimitiveType shape)
        {
            var go = GameObject.CreatePrimitive(shape);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition = new Vector3(x,y,z);
            go.transform.localScale = new Vector3(w,h,d);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
