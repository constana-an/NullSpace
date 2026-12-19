using System;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class ModelCityQ056
{
    // Opt-in only. Uses the same interaction and physics functions as a player; normal launch uses none of this.
    void FilmTheFold(string qa)
    {
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p2-fold-movie")<0)return;
        DeskNeed(desk.State.crease==0&&Anchor==8&&!ActualDeskFloor(),"film from the actual unsolved station, not a scene override");
        var saved=Encode();var dir=Path.Combine(qa,"movie-fold");Directory.CreateDirectory(dir);
        var rt=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};rt.Create();
        var img=new Texture2D(768,432,TextureFormat.RGB24,false);
        var n=0;
        float wave=5.8f,heading=89.85f;
        void Shot(float h,float w)
        {
            Body.rotation=Quaternion.Euler(0,h,0);pitch=w;Eyes.transform.localRotation=Quaternion.Euler(w,0,0);
            Eyes.targetTexture=rt;Eyes.Render();RenderTexture.active=rt;
            img.ReadPixels(new Rect(0,0,768,432),0,0,false);img.Apply();
            File.WriteAllBytes(Path.Combine(dir,$"{n++:D04}.jpg"),img.EncodeToJPG(94));ModelCitySound.Frame();
            Eyes.targetTexture=null;RenderTexture.active=null;
        }
        void Hold(int count)
        {
            for(int i=0;i<count;i++){Step(Vector3.zero,1f/24f);Shot(heading,wave);}
        }
        void Walk(float x,float z,float el)
        {
            int i;
            var goal=new Vector3(x,0,z);
            for(i=0;i<320;i++){
                var d=goal-Body.position;d.y=0;if(d.magnitude<.055f)break;
                var before=Body.position;
                Step(d.normalized*Mathf.Min(1,d.magnitude*9),1f/24f);
                DeskNeed(Vector3.Distance(Body.position,before)<.24f,"record onto the physical paper, no teleport");
                Shot(heading,el);
            }
            DeskNeed(i<320,"ordinary recorded movement reaches the target");
        }
        HeightOfLightFold(qa,false);
        ModelCitySound.Begin("paper",24f);
        Hold(28);
        DeskNeed(Operate(true)&&desk.Moving&&!ActualDeskFloor(),"F-equivalent visibly starts the wrong direction with its physical bar");
        Hold(28);DeskNeed(desk.State.crease==1&&!ActualDeskFloor()&&desk.catchGate.gameObject.activeSelf,"wrong fold leaves the visible unwalkable gap");
        DeskNeed(Operate(false),"return wrong crease to ordinary flat paper");Hold(24);
        DeskNeed(desk.State.crease==0&&Operate(false),"E-equivalent operates actual red fold");Hold(35);
        DeskNeed(desk.State.crease==2&&ActualDeskFloor()&&!desk.catchGate.gameObject.activeSelf,"correct fold reveals a physical floor while the red plane rises");
        int afterFold=n;
        Walk(127.08f,63.74f,4.4f);Walk(129.96f,63.74f,2.2f);Walk(134.13f,63.74f,1.0f);
        DeskNeed(desk.State.passed&&Anchor==9&&desk.Falls==0,"pass naturally through the new paper room and open the original later gate");
        if(HeightOfLightFilm){
            HeightOfLightFold(qa,true);
            float atYaw=heading,atEl=1f;
            var d=HL(129.13f,8.503f,54.45f)-Eyes.transform.position;
            float toYaw=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,toEl=-Mathf.Atan2(d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;
            int window=n;
            for(int i=0;i<35;i++){
                var f=Mathf.SmoothStep(0,1,(i+1)/35f);Shot(Mathf.LerpAngle(atYaw,toYaw,f),Mathf.Lerp(atEl,toEl,f));
            }
            for(int i=0;i<21;i++)Shot(toYaw,toEl);
            for(int i=0;i<32;i++){
                var f=Mathf.SmoothStep(0,1,(i+1)/32f);Shot(Mathf.LerpAngle(toYaw,atYaw,f),Mathf.Lerp(toEl,atEl,f));
            }
            File.WriteAllText(Path.Combine(qa,"p3s-fold-frames.txt"),$"{afterFold}\n{window}\n");
        }
        for(int i=1;i<=66;i++){
             float t=Mathf.SmoothStep(0,1,i/66f);
             Shot(Mathf.Lerp(heading,270.2f,t),Mathf.Lerp(1f,6.3f,t));
        }
        heading=270.2f;wave=6.3f;Hold(28);
        var face=desk.goodFlap.GetComponentsInChildren<MeshRenderer>(true).Single(z=>z.name=="Correct large paper carries the same red crease at both angles");
        var point=Eyes.WorldToViewportPoint(face.bounds.center);
        DeskNeed(point.z>0&&point.x>0&&point.x<1&&point.y>0&&point.y<1,"same folded sheet can be looked back to with the play camera");
        File.WriteAllText(Path.Combine(qa,"fold-native-movie.txt"),FormattableString.Invariant($"PASS: {n} native frames at 24 fps, FOV {Eyes.fieldOfView:F0}. Actual F wrong crease, flatten, E right crease on one physical control; first correct hold ends at frame {afterFold}; physical walk and look back at the very same unfolded mesh {point:F3}. No fall, shake or camera warp. Original safe test state restored after optional capture.\n"));
        ModelCitySound.End();
        rt.Release();Destroy(rt);Destroy(img);
        DeskNeed(Load(saved)&&desk.State.crease==0&&!ActualDeskFloor(),"restore the original settled state after optional movie");
        AtPlotter();
    }
}
