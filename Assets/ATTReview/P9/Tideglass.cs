using UnityEngine;
using UnityEngine.UIElements;
using static ATT.Route4;

namespace ATT {
// B12 is opt-in. Older scenes have no Tideglass reference.
public sealed class Tideglass : MonoBehaviour {
    public Transform plate, target, needle, reveal, bell, lens, passage;
    public Transform[] panes, wheels, petals;
    public Renderer[] stripes, markers;
    public Renderer window;
    Camera port;
    RenderTexture view;
    void BalconyView(ATTP4 c){
        if(view||!c.ship.InWarehouse)return;
        port=new GameObject("Balcony | sight glass").AddComponent<Camera>();
        port.transform.SetParent(transform);
        port.CopyFrom(c.space.eye);port.enabled=false;
        port.fieldOfView=37;port.aspect=1.8f;
        port.cullingMask=~((1<<17)|(1<<ATTLock.Interior)|(1<<ATTLock.Portal));
        port.transform.SetPositionAndRotation(Balcony+P(0,2.42f,8.1f),Quaternion.Euler(-4,0,0));
        view=new RenderTexture(576,320,24,RenderTextureFormat.ARGB32);
        view.Create();port.targetTexture=view;port.Render();
        var block=new MaterialPropertyBlock();block.SetTexture("_BaseMap",view);window.SetPropertyBlock(block);
    }
    void OnDestroy(){
        if(view){if(port)port.targetTexture=null;view.Release();Destroy(view);}
    }
    public Material brass, lit, dark, aqua;
    public static Vector3 ShoreDoor=>Coast(17,25.4f);
    public static Vector3 SeaWheel=>Coast(372,-5.4f);
    public static Vector3 SeaStart=>Coast(383,-3);
    public static Vector3 Mark=>Bay+P(0,-1.45f,12.4f);
    public const float Span=1.25f;
    public static float Shade(float u)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.4f,Mathf.Min(u,1-u)));
    public static float Roll(float u,bool low){
        if(low)return 0;
        float v=Mathf.SmoothStep(0,1,u);
        // The coordinate handoff happens only behind opaque water.
        return v*180-180*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.44f,.56f,u));
    }
    public static bool Sight(Vector3 origin,Vector3 forward,Vector3 center){
        var line=Mark-origin;
        if(line.z<=0||origin.z>center.z-.5f)return false;
        var hit=origin+line*((center.z-origin.z)/line.z);
        return (hit-center).sqrMagnitude<.28f*.28f&&Vector3.Dot(line.normalized,forward)>.994f;
    }
    VisualElement veil;
    public void ShadeUI(Meridian ui,float amount){
        if(veil==null){
            var root=ui.GetComponent<UIDocument>().rootVisualElement;
            veil=new VisualElement {pickingMode=PickingMode.Ignore};
            var s=veil.style;s.position=Position.Absolute;s.top=0;s.bottom=0;s.left=0;s.right=0;
            s.backgroundColor=new Color(.024f,.187f,.211f);root.Add(veil);
        }
        veil.style.opacity=amount;
        veil.style.display=amount>0?DisplayStyle.Flex:DisplayStyle.None;
    }
    public void Paint(ATTP4 c){
        var w=c.Story;
        int zone=c.District;
        if(zone==2){
            BalconyView(c);
            float y=c.Dial9*.338f;
            needle.localPosition=P(0,y,0);
            reveal.localPosition=P(0,y,0);
            target.localRotation=Quaternion.Euler(0,w.alley?0:180,0);
        }
        if(zone==5){
            var sea=w.states[2];
            for(int i=0;i<2;i++){
                float gap=(i==0?sea.left:sea.right)?0:.85f;
                panes[i].position=Mark+P(i==0?-gap:gap,(sea.tide-1)*.9f,0);
                wheels[i].localRotation=Quaternion.Euler(0,0,(i==0?sea.left:sea.right)?0:58);
            }
            foreach(var pane in panes)pane.gameObject.SetActive(!sea.bridge);
            bell.gameObject.SetActive(!sea.bridge);
            float f=c.space.Focus9;
            for(int i=0;i<stripes.Length;i++)stripes[i].sharedMaterial=f*stripes.Length>i?lit:dark;
        }
        if(zone==6){
            // A new petal enters the rising stream every four seconds.
            float t=c.space.Time9;
            for(int i=0;i<petals.Length;i++)petals[i].position=ATTP3.Trace9(t+i*4);
        }
        bool open=!w.states[4].dry&&!w.completed;
        if(passage.gameObject.activeSelf!=open)passage.gameObject.SetActive(open);
        var b=w.states[4];
        lens.localRotation=Quaternion.Euler(0,(b.aimB-1)*22,0);
        for(int i=0;i<6;i++)markers[i].sharedMaterial=(i<3?b.aimA:b.aimB)==i%3?(i<3?lit:aqua):dark;
    }
}
public partial class ATTP3 {
    internal Tideglass passage9;
    internal float Focus9=>Mathf.Clamp01(focus9/.6f);
    internal bool Folding9=>fold>0;
    internal float Time9=>clock;
    internal float Cover9=>fold>0&&passage9?Tideglass.Shade(1-fold/span9):0;
    float focus9,span9=1;
    bool crossed9,still9;
    internal void Reset9(){focus9=0;crossed9=false;}
    internal static Vector3 Trace9(float clock){
        // Begin at the low end and carry a single petal across the gap into the high channel.
        float u=Mathf.Repeat(clock,20f)/4;
        int i=(int)u;
        return Vector3.Lerp(Bend9(i),Bend9((i+1)%5),u-i);
    }
    public static Vector3 Bend9(int i){
        var c=Canal9+Corner(i);
        float x=i==0||i==1?.92f:i==4?0:-.92f;
        return c+P(x,.16f,i==1||i==2?-.92f:.92f);
    }
    static Vector3 Canal9=>Route4.Canal;
    bool Align9(float dt){
        var origin=motor.FeetPosition+Vector3.up*tuning.eyeHeight;
        var dir=Quaternion.Euler(pitch,yaw,0)*Vector3.forward;
        bool hit=Tideglass.Sight(origin,dir,ring.position+P(0,-1.18f,0));
        focus9=s.Aligned&&still<=0&&hit?Mathf.Min(.61f,focus9+dt):0;
        return focus9>=.5999f;
    }
    void Begin9(){
        still9=quiet;span9=still9?.62f:Tideglass.Span;fold=span9;crossed9=false;
    }
    void Switch9(){
        if(fold<=span9*.5f&&!crossed9){s.crossed=!s.crossed;crossed9=true;SetLight();}
    }
}
public partial class ATTP4 {
    public Tideglass nine;
    int dial9=-1;
    internal int Dial9=>w.alley?dial9:0;
    ChapterSave Fresh9()=>new ChapterSave{alley=nine!=null};
    bool AtWheel9=>Near(Tideglass.SeaWheel,1.78f);
    bool AtLanding9=>Near(Tideglass.ShoreDoor,1.88f);
    bool AtReturn9=>Near(Tideglass.SeaStart,1.85f);
    bool AtGauge9=>Vector3.Dot(eye.transform.forward,(nine.plate.position-eye.transform.position).normalized)>.91f;
    bool SwitchPort9(Press key){
        if(ship.Gate9){Tip("先关侧闸，再换接水路");return false;}
        if(!AtGauge9){Tip("看向铜框里的红边床单");return false;}
        if(key==Press.Q){
            if(!w.alley){Tip("水线已锁定。先松开接头");return false;}
            dial9=dial9==1?-1:dial9+1;
            Tip(dial9==0?"两段水痕接上了":dial9>0?"远处的水线过高":"远处的水线过低");
            return true;
        }
        if(w.alley&&dial9!=0){Tip("水线还没齐平");return false;}
        w.alley=!w.alley;ship.SetRoute(w.alley);dial9=-1;
        Tip(w.alley?"已接回后巷":"门已接到四楼阳台");
        return true;
    }
    string Hint9(){
        if(zone==2&&ship.InWarehouse){
            if(ship.Gate9)return w.alley?"E 关闭侧闸    当前通往后巷":"沿木桥登船    E 关闭侧闸";
            if(!w.alley)return "两端已齐平    E 开侧闸    F 松开接头";
            return AtGauge9?"Q 调远端水线    F 换接    E 开侧闸":"后巷没有泊位。看向铜框，找红边床单";
        }
        if(zone==5&&!State(5).bridge&&State(5).Aligned)
            return space.Focus9>0?"保持视线，等铜环亮起":"站到铜线后，透过小环看水中的灯花";
        if(zone==6&&Near(Canal+ATTP3.Corner(4),2.25f)&&!State(6).towerRoute)
            return "抬头看花瓣回到上游    E 随水返回    F 换接岸塔";
        if(zone==7&&!Tower.dry&&!During){
            if(w.seaTower){
                if(AtWheel9){
                    if(!Tower.split)return "空格 分离传动";
                    if(Tower.Intersect)return "两束光落在同一座浮标上。上楼回到红门";
                    if(Tower.aimA!=1||!Tower.gateA)return "上排是岸塔。回岸塔对准中间的浮标，锁定后开闸";
                    return "下排是海塔    E 调焦    Q 锁定    空格 开闸";
                }
                return AtReturn9?"沿水线下楼去透镜    F 返回岸塔":Tower.gateB?"上楼回到红门":"下楼到海塔透镜前";
            }
            if(AtLanding9)return Tower.Intersect?"下楼到外梯，回岸塔顶    F 再去海塔":"F 穿过红门，去海塔";
            if(Near(Turn(Count/2),4)||Near(Coast(12,24),4.5f))return Tower.Intersect?"回岸塔顶，拉下总闸":"沿铜边台阶向上走到红门";
        }
        return null;
    }
}
public partial class ATTLock {internal bool Gate9=>s.side;}
}
