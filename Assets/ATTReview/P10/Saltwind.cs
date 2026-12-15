using System;
using System.IO;
using UnityEngine;
using static ATT.Route4;
namespace ATT {
public partial class ATTP4 {
    public Saltwind salt;
    bool Import10(string source){
        if(!Empty9)return false;
        try{
            string raw=File.ReadAllText(Path.Combine(source,"tideglass.json"));
            var p=JsonUtility.FromJson<Profile9>(raw);
            if(p==null||p.version!=1||JsonUtility.ToJson(p)!=raw)return false;
            Store9(p.main,p.replay,true);
        }catch(Exception e){Debug.LogWarning("ATT_P10_IMPORT "+e.GetType().Name);return false;}
        return Load9(false);
    }
    internal bool TestAction10(int n)=>Action4((Press)n);
}
public sealed class Saltwind:MonoBehaviour {
    public Transform gauges,harbor,town,flight;
    public Transform[] needles,lines,drops,deck=new Transform[2];
    public Transform needle,plumb,release;
    public Renderer[] replaced;
    public Transform[] blocks;
    public Vector3[] former,revised;
    public bool Active {get;private set;}=true;
    public void Show(bool visible){
        Active=visible;
        for(int i=0;i<blocks.Length;i++)blocks[i].localScale=visible?revised[i]:former[i];
        foreach(var r in replaced)r.enabled=!visible;
        foreach(Transform t in transform)t.gameObject.SetActive(visible);
    }
    static void Enable(Transform t,bool on){if(t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);}
    static void Rope(Transform t,Vector3 a,Vector3 b){
        var v=b-a;
        t.SetPositionAndRotation(a,Quaternion.LookRotation(v));
        t.localScale=P(1,1,v.magnitude);
    }
    public void Dress(ATTP4 c,float time,float sea){
        if(!Active)return;
        var w=c.Story;var s=c.space;
        Enable(town,sea<-.5f&&!w.completed);
        Enable(flight,!w.states[4].dry&&!w.completed);
        // The ticks read the actual lift surfaces. Rewinds and aborted transfers use the same code.
        float a=s.a.transform.localPosition.y+.12f,b=s.b.transform.localPosition.y+.12f;
        deck[0].position=Pool+P(0,a,3);deck[1].position=Pool+P(0,b,9);
        needles[0].localPosition=P(-.236f,.42f+a*.55f,0);
        needles[1].localPosition=P(.236f,.42f+b*.55f,0);
        needle.localRotation=Quaternion.Euler(0,0,(a-b)*18);
        var port=w.states[1];
        var rot=s.drum.localRotation;
        plumb.localRotation=rot;
        var tender=s.launch.transform;
        for(int i=0;i<2;i++){
            float sign=i*2-1;
            Vector3 anchor=Port+P(sign*2.16f,7.76f,.28f);
            var eye=tender.position+tender.rotation*P(sign*.7f,.16f,-.48f);
            Rope(lines[i],anchor,eye);
            Enable(lines[i],!port.launched&&tender.localPosition.z<.45f);
        }
        release.localRotation=Quaternion.Euler(0,0,port.port?0:90);
        Enable(release,!port.launched);
        for(int i=0;i<drops.Length;i++){
            float t=Mathf.Repeat(time*.72f+i/(float)drops.Length,1);
            drops[i].localPosition=P(0,-.34f-t*t*.95f,0);
            drops[i].localScale=Vector3.one*(.57f+.43f*Mathf.Sin(t*Mathf.PI));
        }
    }
}
}
