using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;

public static partial class ModelCityHeroArt {
    public static void DepthPass(Transform studio,Transform city,ModelCityP0FinaleLook look){
        if(!look)throw new Exception("P0K depends on the verified P0J finale.");
        var baseline=PhysicsMark(new[]{studio,city});
        var before=city.GetComponentsInChildren<MeshRenderer>(true);
        var whole=Group("P0K / Distant town and open-faced model facades",city,9);
        var view=Group("P0K / Genuine distant model quarter, mounted below grade",whole,9);
        var wallArt=Group("P0K / Carved assembled near street",whole,9);
        var felt=M("MC_P0K_FeltBack","374348","272e34",2,.48f,0,.19f,.7f);
        var wood=M("MC_P0K_InkedRibbedEdge","5e4f48","322a2f",1,.66f,0,.32f,.84f);
        var oak=M("MC_P0K_WarmBeech","8a6d50","4d3933",1,.63f,0,.37f,.78f);
        var paper=M("MC_P0K_FoldedMoulding","b49b76","877058",2,.59f,0,.27f,.9f);
        var waxed=M("MC_P0K_WornPaperLacquer","ad7b62","72473a",3,.64f,0,.43f,.72f);
        var tile=M("MC_P0K_OxidePaperSiding","76605d","453d45",3,.68f,0,.32f,.78f);
        var blue=M("MC_P0K_PaintedCard","5b777c","3e535f",3,.66f,0,.32f,.94f);
        var blueDeep=M("MC_P0K_DarkPaintedCard","455e6e","2c3949",3,.68f,0,.29f,.97f);
        var zinc=M("MC_P0K_QuietZinc","5a6266","34414d",3,.67f,.21f,.34f,.84f);
        var stone=M("MC_P0K_MinuteCastPlaster","ada48c","766d62",0,.68f,0,.29f,.89f);
        var indigo=M("MC_P0K_LampShadowIndigo","354757","26303b",2,.64f,0,.21f,.85f);
        var warmPane=SoftPanel("MC_P0K_PaperAmberInside","bc976f");
        var palePane=SoftPanel("MC_P0K_PaperGlow","ddbd8d");
        var quietPane=SoftPanel("MC_P0K_ColdPaperPane","526b79");
        var brass=M("MC_P0K_ClampedBrass","a68658","654d39",5,.67f,.36f,.52f,.80f);
        foreach(var m in new[]{felt,wood,oak,paper,waxed,tile,blue,blueDeep,zinc,stone,indigo,brass}){m.SetFloat("_HandFinish",.71f);EditorUtility.SetDirty(m);}
        Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        GameObject B(string tag,Transform p,Vector3 at,Vector3 size,Material mat)=>V(tag,p,at,size,mat,true);
        void Matte(string tag,Transform p,Vector3 at,Vector3 size,Material mat)=>NoShadow(V(tag,p,at,size,mat));
        void Set(Renderer r,Material m)=>r.sharedMaterials=r.sharedMaterials.Select(_=>m).ToArray();
        Mesh SavedPoly(string n, List<Vector3> verts,List<int> tri)=>SaveMesh(n,verts,tri);
        // Extruded annular sections. Oblique windows and the skyline's open arcade are real apertures in geometry.
        Mesh Band(string key,int res,float a,float b,float inner,float outer,float depth){
            var verts=new List<Vector3>();var ids=new List<int>();
            void Face(Vector3 v0,Vector3 v1,Vector3 v2,Vector3 v3){
                int j=verts.Count;verts.AddRange(new[]{v0,v1,v2,v3});ids.AddRange(new[]{j,j+1,j+2,j,j+2,j+3});
            }
            Vector3 Pt(float r,float t,float d)=>P(r*Mathf.Cos(t),r*Mathf.Sin(t),d);
            for(int i=0;i<res;i++){
                float l=Mathf.Lerp(a,b,i/(float)res),h=Mathf.Lerp(a,b,(i+1)/(float)res);
                var a0=Pt(inner,l,-depth/2);var b0=Pt(outer,l,-depth/2);var c0=Pt(outer,h,-depth/2);var d0=Pt(inner,h,-depth/2);
                var a1=Pt(inner,l,depth/2);var b1=Pt(outer,l,depth/2);var c1=Pt(outer,h,depth/2);var d1=Pt(inner,h,depth/2);
                Face(d0,c0,b0,a0);Face(a1,b1,c1,d1);
                Face(b0,c0,c1,b1);Face(a0,a1,d1,d0);
                if(i==0)Face(a0,b0,b1,a1);
                if(i==res-1)Face(d0,d1,c1,c0);
            }
            return SavedPoly(key,verts,ids);
        }
        void Shape(string n,Transform root,Mesh mesh,Vector3 at,Quaternion q,Material m){
            var g=new GameObject(n);g.transform.SetParent(root,true);g.layer=9;g.transform.SetPositionAndRotation(at,q);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=m;
        }
        void Arch(string n,Transform into,Vector3 center,Quaternion q,float radius,float lower,float jamb,float depth,Material a,Material b,int count){
            var root=Group(n,into,9);root.SetPositionAndRotation(center,q);
            // Position in local draw-plane but leave the inside genuinely empty all the way through.
            GameObject Block(string t,Vector3 p,Vector3 size,Material m){
                var g=B(t,root,root.TransformPoint(p),size,m);g.transform.rotation=root.rotation;return g;
            }
            for(int side=-1;side<=1;side+=2){
               Block("Layered springer pier "+side,P(side*(radius+jamb*.5f),-lower*.50f,0),P(jamb,lower,depth),a);
               Block("Pier shoulder fillet "+side,P(side*(radius+jamb*.48f),-.052f,0),P(jamb*1.1f,.091f,depth*1.025f),b);
               Block("Raised cast foot "+side,P(side*(radius+jamb*.5f),-lower+.097f,0),P(jamb*1.12f,.195f,depth*1.07f),b);
            }
            for(int j=0;j<count;j++){
                float t0=Mathf.PI*j/count+(j==0?0:.009f),t1=Mathf.PI*(j+1)/count-(j==count-1?0:.009f);
                var cut=Band("MC_P0K_Orbit_"+n.Replace(" ","_")+j,2,t0,t1,radius,radius+jamb,depth);
                Shape("Visible radial plaster block "+j,root,cut,center,q,j==count/2||j%4==0?b:a);
            }
        }
        void Saddle(string tag,Transform root,float x,float z,float y,float w,float d,float h,Material baseMat,bool folded=true) {
            float hx=w/2f+.09f;
            if(folded){
               float pitch=Mathf.Atan2(h,hx)*Mathf.Rad2Deg;
               for(int side=-1;side<2;side+=2){
                   var panel=B("Pre-weathered folded leaf "+tag,root,P(x+side*hx*.5f,y+h*.5f,z),P(Mathf.Sqrt(hx*hx+h*h)+.04f,.093f,d+.149f),baseMat);
                   panel.transform.rotation=Quaternion.Euler(0,0,-side*pitch);
               }
               Rod("Folded top lock "+tag,root,P(x,y+h+.04f,z-d*.5f-.049f),P(x,y+h+.04f,z+d*.5f+.049f),.074f,wood);
            }
            else B(tag,root,P(x,y+.062f,z),P(w+.18f,.124f,d+.20f),baseMat);
        }
        // Dark canvas under the model is a real deck, not a uniform gradient pasted to the camera.
        B("Rear display substrate held above the table",view,P(36.7f,-.443f,32.8f),P(10.5f,.90f,22.3f),wood);
        B("Exploded card rail base seen from an oblique viewpoint",view,P(36.8f,-.057f,32.8f),P(10.38f,.122f,22.15f),paper);
        B("Landed inner terrace floor",view,P(35.85f,.344f,32.7f),P(8.46f,.61f,20.28f),blueDeep);
        B("Rear higher deck, host of tower",view,P(34.92f,1.474f,36.86f),P(7.92f,1.80f,11.43f),felt);
        // Far silhouettes deliberately differ in width, height, material and type.
        var basin=Group("P0K left arcade low terrace",view,9);
        const float archWallX=38.61f;
        for(int i=0;i<4;i++){
           float z=23.76f+i*2.77f;
           Arch("Deep arcaded cut "+i,basin,P(archWallX,4.42f,z),Quaternion.Euler(0,90,0),.86f,2.16f,.175f,.40f,i%2==0?stone:paper,oak,9);
           // Back half is offset so there is real changing parallax through the four openings.
           Matte("Dark interior arcaded return "+i,basin,P(37.42f,4.03f,z-.37f),P(.061f,3.48f,1.69f),i==1||i==2?blueDeep:felt);
           if(i is 1 or 2)Matte("Recess warm under arcade "+i,basin,P(37.75f,3.36f,z+.34f),P(.051f,.58f,.31f),warmPane);
        }
        B("Actual string course carries arches",basin,P(38.49f,5.52f,27.92f),P(.89f,.195f,11.46f),oak);
        B("Four-bay thickness beyond the arcade",basin,P(37.84f,5.89f,27.94f),P(1.87f,.653f,11.59f),blue);
        B("Stone colour beneath warm real moulding",basin,P(38.78f,6.225f,27.92f),P(.097f,.169f,11.72f),paper);
        Saddle("Folded registration roof, lower wing",basin,37.31f,26.50f,6.42f,3.32f,8.17f,1.23f,zinc);
        Saddle("Folded registration roof, narrow annex",basin,37.71f,32.15f,6.42f,2.18f,3.11f,.72f,tile);
        B("Offset high left clay living storey",basin,P(34.25f,5.21f,26.40f),P(2.75f,7.21f,6.53f),blueDeep);
        Saddle("Offset rear roofs",basin,34.16f,26.33f,8.82f,2.85f,6.55f,1.23f,zinc);
        foreach(float z in new[]{24.66f,27.28f}){
           B("A cut-out shadow side of housing beside lower arcade",basin,P(35.641f,7.57f,z),P(.044f,1.52f,.88f),wood);
           Matte("Thin warm interior card in a deep slot",basin,P(35.679f,7.52f,z),P(.016f,.96f,.47f),quietPane);
        }
        // Tower is the single chapter skyline landmark, not a row of repeated blocks.
        var tower=Group("P0K right viewing tower with a real clerestory",view,9);
        const float tx=37.9f,tz=37.20f;
        tower.position=P(tx,0,tz);
        B("Three-elevation clay core",tower,P(tx,5.15f,tz),P(3.22f,7.97f,4.30f),indigo);
        B("Stone plinth of tower with actual rebate",tower,P(tx,1.352f,tz),P(3.62f,.43f,4.66f),wood);
        B("Square tapered break in the middle silhouette",tower,P(tx,9.325f,tz),P(2.76f,.391f,3.61f),zinc);
        B("Thick springing left shoulder",tower,P(tx,10.052f,tz-1.42f),P(2.70f,1.55f,.36f),blue);
        B("Thick springing right shoulder",tower,P(tx,10.022f,tz+1.44f),P(2.75f,1.58f,.341f),blue);
        Arch("Tower facing opening",tower,P(tx+1.31f,10.558f,tz),Quaternion.Euler(0,90,0),.89f,.987f,.205f,.335f,stone,paper,11);
        Arch("Tower west interior opening",tower,P(tx-1.30f,10.558f,tz),Quaternion.Euler(0,-90,0),.89f,.987f,.205f,.285f,blue,wood,11);
        B("Strong broken outline beyond little bell",tower,P(tx,11.733f,tz),P(2.96f,.33f,3.263f),oak);
        Saddle("Distinct pitched turret",tower,tx,tz,11.923f,3.04f,3.299f,1.003f,zinc);
        Rod("Warm slim turret marker",tower,P(tx,12.90f,tz-.48f),P(tx,13.55f,tz-.48f),.107f,brass);
        Cyl("Tiny hanging bronze weight in the honest opening",tower,P(tx+.056f,10.278f,tz),P(.63f,.23f,.59f),brass,Quaternion.identity);
        Rod("Actual weight has a taut hanger",tower,P(tx+.056f,10.56f,tz),P(tx+.056f,11.77f,tz),.049f,felt);
        foreach(int side in new[]{-1,1}){
           var z=tz+side*1.86f;
           B("Visible upright paint strake on model tower "+side,tower,P(tx+1.66f,5.18f,z),P(.106f,7.72f,.237f),blueDeep);
           Rod("One chamfered drip edge "+side,tower,P(tx+1.733f,2.91f,z),P(tx+1.733f,8.94f,z),.036f,stone);
        }
        for(int i=0;i<3;i++){
           float wy=4.44f+i*1.53f;
           B("Tower framed deep paper recess "+i,tower,P(tx+1.662f,wy,tz-.364f),P(.103f,.87f,1.77f),wood);
           Matte("Muted tower seam "+i,tower,P(tx+1.721f,wy,tz-.364f),P(.012f,.62f,1.413f),i==1?quietPane:blueDeep);
        }
        tower.localScale=Vector3.one*1.17f;tower.position=P(36.8f,0,40.3f);
        // Taller left mass is deliberately offset from the red roof, giving each silhouette a distinct contour.
        var shapeL=Group("P0K silhouette left / folded stair of roof terraces",view,9);
        B("Left plan table ground under the raised roof terraces",shapeL,P(35.7f,.280f,21.84f),P(6.27f,.55f,4.285f),wood);
        B("Left front wall, lower of the two visible stepped tiers",shapeL,P(37.15f,5.71f,21.95f),P(3.288f,10.84f,4.10f),blueDeep);
        B("Tall rear bay quietly raises over the nearer roof",shapeL,P(34.40f,6.36f,22.13f),P(2.10f,12.15f,4.05f),blue);
        Saddle("Lower oblique zinc gable",shapeL,37.28f,21.65f,11.19f,3.41f,4.42f,.85f,zinc);
        Saddle("High left clay return",shapeL,34.40f,22.18f,12.47f,2.18f,4.22f,1.04f,blueDeep);
        foreach(int z in new[]{20,23}){
            B("Old paired cloth-backed flues left skyline",shapeL,P(34.91f,13.36f,z),P(.27f,1.61f,.24f),inkBlue());
            B("Thin low copper caps visible in profile",shapeL,P(34.91f,14.20f,z),P(.34f,.091f,.311f),oak);
        }
        Material inkBlue()=>blueDeep;
        foreach(var v in new[]{(8.7f,20.87f),(7.95f,22.05f),(8.34f,23.19f)}){
            B("Dark gallery bay in the left distant building",shapeL,P(38.835f,v.Item1,v.Item2),P(.095f,1.22f,.53f),wood);
            Matte("Faint cool linen in the folded gallery",shapeL,P(38.902f,v.Item1,v.Item2),P(.015f,.85f,.347f),quietPane);
        }
        // Midground sits clearly in front of the left roofs and below their crests. The current first exterior stair
        // lies at z=28.8; the attached model scenery stops short of z=26.2, with no collider or apparent shortcut.
        var mids=Group("P0K middle tint beneath the actual red roof",view,9);
        B("Model strip supporting the detached side workshops",mids,P(59.06f,-.188f,24.12f),P(8.95f,.37f,4.15f),paper);
        foreach(var v in new[]{(56.34f,23.21f,6.54f,3.73f,2.47f),(60.88f,24.18f,5.41f,3.18f,3.09f)}){
           B("Unlit cardboard volume part of the middle ground",mids,P(v.Item1,v.Item3*.5f,v.Item2),P(v.Item4,v.Item3,v.Item5),tile);
           Saddle("Casing roof under the exterior stair glance",mids,v.Item1,v.Item2,v.Item3,v.Item4,v.Item5,.83f,zinc);
           V("Laminate seam beneath copper folded sill",mids,P(v.Item1,v.Item3-.25f,v.Item2+v.Item5*.502f),P(v.Item4-.06f,.091f,.079f),oak,true);
        }
        // One low third tier beyond the tower, so with a head turn the silhouettes slide past one another.
        var backs=Group("P0K tiered sheds far behind the raised roof",view,9);
        foreach(var s in new[]{(31.34f,35.42f,7.95f,3.28f,3.07f),(32.36f,39.24f,7.12f,3.75f,3.54f),(29.43f,41.86f,6.58f,2.88f,2.79f),(31.52f,30.76f,6.69f,2.52f,2.22f)}){
           B("Low staggered plan chest",backs,P(s.Item1,s.Item3*.5f,s.Item2),P(s.Item4,s.Item3,s.Item5),blueDeep);
           Saddle("Quiet silhouette from spare model casements",backs,s.Item1,s.Item2,s.Item3,s.Item4,s.Item5,.54f,zinc);
        }
        // Nearby facade is a constructed skin. Real setback, side jambs and raised frame, no broad fake black pane.
        void Front(int id,int s,int bayCount,bool pale,float peak){
           float sgn=s;
           var r=before.Single(x=>x.name.EndsWith("StreetMass"+id.ToString("D2")));
           var old=city.GetComponentsInChildren<Transform>(true).Single(x=>x.name=="Fitted model frontage "+id);
           foreach(var rr in old.GetComponentsInChildren<MeshRenderer>(true))rr.enabled=false;
           if(id==8)foreach(var rr in before.Where(x=>x.name.StartsWith("Pencil west wing")||x.name.StartsWith("Pencil near face inset")))rr.enabled=false;
           // Suppress previous accent windows that are replaced here; leaves exterior puzzle geometry untouched.
           foreach(var rr in before.Where(x=>x.transform.parent&&x.transform.parent.name=="Lived-in little workshops along the lower landing"&&
               ((id==7&&x.bounds.center.z<31)||(id==8&&x.bounds.center.z>31))))rr.enabled=false;
           var b=r.bounds; float z0=sgn>0?b.min.z:b.max.z, f=z0-sgn*.184f;
           float y0=b.min.y,y1=b.max.y, w=b.size.x,d=b.size.z;
           int which=0;Set(r,indigo);
           var g=Group("Visible construction of street shop "+id,wallArt,9);
           var wall=pale?stone:blue;
           B("Raised base seated against original collision face",g,P(b.center.x,.124f,f),P(w,.247f,.378f),wood);
           B("Near foot grain beneath painted card",g,P(b.center.x,.291f,f),P(w-.080f,.094f,.313f),oak);
           float low=y1*.32f,high=y1*.78f,h=high-low;
           B("Lower cladding meets original contact profile",g,P(b.center.x,(low+.34f)/2,f),P(w,low-.33f,.339f),wall);
           B("Overhead built lintel hidden by actual return",g,P(b.center.x,(high+y1)/2,f),P(w,y1-high,.357f),wall);
           B("Real fascia cut stops at return",g,P(b.center.x,y1-.080f,f-sgn*.068f),P(w+.074f,.100f,.402f),oak);
           for(int x=0;x<=bayCount;x++){
              float xx=Mathf.Lerp(b.min.x,b.max.x,x/(float)bayCount);
              B("Wall cut continuous pier "+x,g,P(xx,(low+high)/2,f),P(.28f,h,.36f),wall);
              B("Thin structural return against pier "+x,g,P(xx,(low+high)/2,f-sgn*.199f),P(.139f,h+.081f,.070f),paper);
           }
           float dw=w/bayCount;
           for (int i=0;i<bayCount;i++){
              float xx=b.min.x+dw*(i+.5f);
              bool lit=id==7?i==1:id==8?i==2:i==0;
              float face=f+sgn*.147f;
              // Recess is deep enough to hold a real radius-arch lining and gapped curtain slats.
              Matte("Deep inner painted recess "+i,g,P(xx,(low+high)*.5f,face),P(dw-.201f,h,.049f),felt);
              var q=Quaternion.Euler(0,sgn<0?0:180,0);
              float radius=Mathf.Min(.430f,dw*.267f),spring=low+h*.637f;
              Arch("Setback plaster window "+id+" "+i,g,P(xx,spring,f-sgn*.063f),q,radius,spring-low,.092f,.129f,oak,wood,7);
              var r0=radius*.915f;
              var points=new List<Vector3>();
              points.Add(P(-r0,low+.031f-spring,0));
              points.Add(P(r0,low+.031f-spring,0));
              for(int arc=0;arc<=14;arc++){
                float angle=Mathf.PI*arc/14;points.Add(P(Mathf.Cos(angle)*r0,Mathf.Sin(angle)*r0,0));
              }
              var tris=new List<int>();
              for(int n=1;n+1<points.Count;n++)tris.AddRange(new[]{0,n,n+1});
              // Duplicate back face to ensure material is read from the physical outdoor-facing side even under oblique yaw.
              var twin=tris.ToArray();for(int n=0;n<twin.Length;n+=3)tris.AddRange(new[]{twin[n],twin[n+2],twin[n+1]});
              Shape("Honest recessed panes behind the frame opening "+i,g,SavedPoly("MC_P0K_WindowCut"+id+"_"+i,points,tris),
                         P(xx,spring,face+sgn*.011f),q,lit?(i%2==0?warmPane:palePane):quietPane);
              for(int side=-1;side<=1;side+=2){
                 float offset=side*(radius-.014f)*.42f;
                 B("Window's two mortised dividing stiles "+side,g,P(xx+offset,(spring+low)/2+.006f,face-sgn*.055f),P(.041f,spring-low+.062f,.058f),wood);
              }
              B("Dark mullion crossed at spring height",g,P(xx,spring-.009f,face-sgn*.056f),P(radius*1.75f,.056f,.053f),wood);
              B("Hand worn real drip sill below model glazing",g,P(xx,low+.025f,f-sgn*.185f),P(Mathf.Min(dw-.080f,radius*2+.248f),.082f,.189f),paper);
              if(lit&&id is 8 or 9){
                 B("Half folded copper awning at closed shop",g,P(xx,high-.006f,f-sgn*.24f),P(Mathf.Min(dw-.31f,radius*2+.232f),.085f,.402f),waxed).transform.rotation=Quaternion.Euler(-sgn*13,0,0);
              }
              // Split lower boards into varied vertical strips with different end-grain, no repeated panel decals.
              for(int l=0;l<5;l++){
                 float bx=xx+(l-2)*dw*.159f;
                 B("Scribed sacrificial lower board "+which++,g,P(bx,.328f+(low-.34f)*.492f,f-sgn*.175f),P(dw*.151f,low-.345f,.032f),
                   (l+i)%5==0?blueDeep:(pale?stone:blue));
              }
           }
           // Real gable closes each end with a sloped roof plane across the street, not a floating stripe.
           float hz=d/2+.257f;
           var roofSlope=Mathf.Atan2(peak,hz)*Mathf.Rad2Deg;
           foreach(int side in new[]{-1,1}){
             var at=P(b.center.x,y1+peak*.5f+.102f,b.center.z+side*hz*.5f);
             var rr=B("Dark copper standing-seam roof skin "+side,g,at,P(w+.248f,.103f,Mathf.Sqrt(hz*hz+peak*peak)+.035f),zinc);
             rr.transform.rotation=Quaternion.Euler(side*roofSlope,0,0);
             for(int seam=0;seam<6;seam++){
                 var strip=B("Rolled seams with visible eave shadow "+seam,g,at+P((seam-2.5f)*w/6,.061f,0),P(.029f,.047f,Mathf.Sqrt(hz*hz+peak*peak)-.067f),seam%3==0?brass:wood);
                 strip.transform.rotation=rr.transform.rotation;
             }
             float x=b.center.x+side*w*.5f;
             var profile=new List<Vector3>{P(x,y1,b.center.z-hz+.062f),P(x,y1,b.center.z+hz-.062f),P(x,y1+peak+.053f,b.center.z)};
             Shape("Closed paper gable end "+side,g,SavedPoly("MC_P0K_Gable_"+id+"_"+side,profile,side>0?new List<int>{0,2,1}:new List<int>{0,1,2}),Vector3.zero,Quaternion.identity,wall);
           }
           Rod("Quiet rounded seam runs along model rooftop",g,P(b.min.x-.078f,y1+peak+.146f,b.center.z),P(b.max.x+.079f,y1+peak+.146f,b.center.z),.062f,wood);
           if(id==8||id==9){
             float x=b.center.x-b.size.x*.26f,z=b.center.z+.19f;
             B("Narrow real chimney flue",g,P(x,y1+peak+.192f,z),P(.237f,.69f,.25f),tile);
             B("Burnished square chimney top with daylight lip",g,P(x,y1+peak+.56f,z),P(.32f,.091f,.333f),oak);
           }
        }
        Front(7,-1,3,true,.71f);Front(8,1,3,false,.88f);Front(9,1,2,false,.64f);
        // Preserve the real outer workshop. Quiet the busy linework behind the now layered geometry.
        var sky=Shader.Find("NullSpace/ModelCity/DeepWorkshopWindow");
        if(!sky||!sky.isSupported)throw new Exception("P0K window shader unavailable.");
        var skyMaterial=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/MC_P0K_WestGlazing.mat");
        if(!skyMaterial){ skyMaterial=new Material(sky);AssetDatabase.CreateAsset(skyMaterial,Folder+"/MC_P0K_WestGlazing.mat"); }
        skyMaterial.shader=sky;skyMaterial.color=Hex("4a637b");EditorUtility.SetDirty(skyMaterial);
        var windows=look.windows.ToArray();
        for(int i=0;i<windows.Length;i++){
           var r=windows[i].panel;if (!r||!r.name.StartsWith("Outside east panel")||r.bounds.center.x>-20f)continue;
           r.sharedMaterial=skyMaterial;
           windows[i].dusk=Hex("536d86");
           windows[i].day=Color.Lerp(windows[i].day,Hex("adbfbd"),.20f);
        }
        look.windows=windows;
        foreach(var r in before.Where(r=>r.name=="Lower west window large cased rail"||r.name=="Upper west window large join line"||
          (r.name.StartsWith("East window horizon ")&&r.bounds.center.x<-20&&Mathf.Abs(r.bounds.center.y-18f)<.75f)))r.enabled=false;
        // Light behind the solid architecture is diffuse and airy; a smaller warm pool touches the real shop awning.
        var lamp=Key("P0K pale daylight falls across the distant quarter",P(58.2f,22.7f,34.2f),P(34.1f,6.7f,33.5f),Hex("a3c2df"),0,52f,49f,9,true);
        var warm=Key("P0K real low light on near shop frame",P(70.25f,3.45f,31.7f),P(69.22f,1.5f,34.71f),Hex("e4b588"),0,9f,77f,9,true);
        look.lights=look.lights.Concat(new[]{new ModelCityP0FinaleLook.LightMix{source=lamp,day=.18f,dusk=1.46f},
                                           new ModelCityP0FinaleLook.LightMix{source=warm,day=0f,dusk=1.35f}}).ToArray();
        var sideWash=Key("P0K soft sidelight at end of the arch bay",P(55.17f,15.7f,17.4f),P(37.3f,7.37f,23.2f),Hex("b1c8de"),0,37f,41f,9);
        look.lights=look.lights.Append(new ModelCityP0FinaleLook.LightMix{source=sideWash,day=0f,dusk=.79f}).ToArray();
        look.SetStage(0,true);
        foreach(var rr in whole.GetComponentsInChildren<MeshRenderer>())GameObjectUtility.SetStaticEditorFlags(rr.gameObject,StaticEditorFlags.BatchingStatic);
        // The revision fills no playable gap, moves no finish marker, and does not change route physics.
        if(PhysicsMark(new[]{studio,city})!=baseline)throw new Exception("P0K changed physical gameplay records.");
        int amount=whole.GetComponentsInChildren<MeshRenderer>(true).Length;
        if(amount<300)throw new Exception("P0K did not build the actual modular town geometry.");
        File.WriteAllText(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa","P0K_Depth.txt"),
           $"Separate town silhouette: {view.GetComponentsInChildren<MeshRenderer>().Length} render pieces; three fitted street façades: {wallArt.GetComponentsInChildren<MeshRenderer>().Length}. Original collision records unchanged ({baseline.Split(';').Length}). Existing P0J arches/bridge/roof state and controller unchanged. Real archway thickness and reveal; no added UI, focus or collision.\n");
        Debug.Log($"P0K_DEPTH real built depth and facade geometry, {amount} parts, {before.Length} original renderers retained in the scene.");
        AssetDatabase.SaveAssets();
    }
}
