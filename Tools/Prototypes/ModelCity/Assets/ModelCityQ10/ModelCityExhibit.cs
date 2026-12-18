using System;
using UnityEngine;

public sealed class ModelCityExhibit : MonoBehaviour
{
    [Serializable] public sealed class Record {
        public bool visited, paired, exited;
        public int owned, installed, hand;
    }
    public ModelCityQ056 link;
    public Transform cargoDoor, returnCargo, exitFoot, stairGuard, bridgeGuard, redLeaf;
    public Transform[] hallDoors, remoteDoors, itemFeet, cases, sockets, item, assembly;
    public Transform[] remoteMarks;
    public Record State{get;private set;}=new Record();
    public string Notice{get;private set;}="";
    public int Falls{get;private set;}
    public int LastFault{get;private set;}
    float grav;
    public const int EntryAnchor=14, UpperAnchor=15, EndAnchor=16, ExitAnchor=17;
    public const float Deck=6.35f, Upper=8.15f, Lane=61.55f;
    public static Vector3 Entry=>new Vector3(170.20f,Deck,Lane);
    public static Vector3 UpperFeet=>new Vector3(181.08f,Upper,Lane);
    public static Vector3 FarFeet=>new Vector3(189.21f,Upper,Lane);
    public static Vector3 ExitFeet=>new Vector3(193.36f,Upper,Lane);
    public static readonly int[] RemoteAnchor={11,4,6};
    static readonly Vector3[] RemoteFeet={new Vector3(140.68f,6.35f,57.22f),new Vector3(107.42f,4.2f,67.21f),new Vector3(124.08f,8.4f,79.08f)};
    static readonly string[] Names={"STAIR","BRIDGE","FRAME"};
    public Vector3[] Origin{get;private set;}
    public bool InHall{
      get {var p=link.Body.position;return p.x>=166.99f&&p.x<196.85f&&p.z>=57.06f&&p.z<=65.99f;}
    }
    public bool FootingGuard{
       get {var p=link.Body.position;return InHall&&p.y>6.45f&&
              ((p.x>=175.43f&&p.x<=180.72f)||(p.x>=181.58f&&p.x<=187.97f));}
    }
    bool Has(int i)=>(State.installed&(1<<i))!=0;
    public int CurrentAnchor{
       get {var p=link.Body.position;
           if(!InHall||p.y<6.03f)return -1;
           if(p.x>=192.84f&&State.exited&&p.y>7.99f)return ExitAnchor;
           if(p.x>=187.92f&&Has(1)&&Has(0)&&p.y>=7.98f)return EndAnchor;
           if(p.x>=180.18f&&p.x<=181.75f&&Has(0)&&p.y>=7.99f)return UpperAnchor;
           if(p.x<=175.60f&&p.y<6.57f)return EntryAnchor;
           return -1;}
    }
    public long Mask=>State.owned+(State.installed<<3)+(State.hand<<6)+(State.visited?1<<8:0)+(State.paired?1<<9:0)+(State.exited?1<<10:0);
    public static bool Valid(Record v,int anchor,bool cargoComplete)
    {
       if(v==null||v.owned<0||v.owned>7||v.installed<0||v.installed>7||v.hand<0||v.hand>3)return false;
       if((v.installed&v.owned)!=v.installed)return false;
       if(v.hand>0&&((v.owned&(1<<(v.hand-1)))==0||(v.installed&(1<<(v.hand-1)))!=0))return false;
       if((v.visited||anchor>=EntryAnchor)&&!cargoComplete)return false;
       if(!v.visited&&(v.owned!=0||v.paired||anchor>=EntryAnchor))return false;
       if(v.paired&&v.installed!=7||v.exited&&!v.paired)return false;
       if(anchor==UpperAnchor&&(v.installed&1)==0)return false;
       if(anchor==EndAnchor&&(v.installed&3)!=3)return false;
       return anchor!=ExitAnchor||v.exited;
    }
    public void Restore(Record v)
    {
       if(Origin==null||Origin.Length!=3)Origin=Array.ConvertAll(item,x=>x.position);
       State=v??new Record();grav=0;Falls=0;LastFault=0;Notice="";Paint();
    }
    bool Near(Transform t,float radius=1.03f)=>(t.position-link.Body.position).sqrMagnitude<radius*radius;
    Vector3 Shelf(Transform t)=>t.position+Vector3.up*.98f-Vector3.forward*.52f;
    void Paint()
    {
       for(int i=0;i<3;i++)assembly[i].gameObject.SetActive(Has(i));
       stairGuard.gameObject.SetActive(!Has(0));
       bridgeGuard.gameObject.SetActive(!Has(1));
       redLeaf.gameObject.SetActive(!State.paired);
       foreach(var t in remoteMarks)t.gameObject.SetActive(State.visited);
       UpdatePieces();
       Physics.SyncTransforms();
    }
    public void UpdatePieces()
    {
       if(Origin==null)return;
       for(int i=0;i<3;i++){
          var p=item[i];
          if(Has(i))p.position=Shelf(sockets[i]);
          else if(State.hand==i+1){
             p.position=link.Eyes.transform.position+link.Eyes.transform.forward*.90f+
                     link.Eyes.transform.right*.34f-link.Eyes.transform.up*.38f;
          }
          else p.position=(State.owned&(1<<i))!=0?Shelf(cases[i]):Origin[i];
       }
    }
    public bool AtKnownPoint
    {
       get {
          if(!link.cargo.State.passed)return false;
          if(InHall||Near(cargoDoor))return true;
          if(!State.visited)return false;
          for(int k=0;k<3;k++)if(Near(itemFeet[k])||Near(remoteDoors[k]))return true;
          return false;}
    }
    public string Prompt()
    {
       if(!AtKnownPoint)return "";
       if(Near(cargoDoor))return "[ E ] Go to the assembly exhibition";
       if(!InHall){
          for(int i=0;i<3;i++){
             if(Near(remoteDoors[i]))return "[ E ] Return to the exhibition";
             if(Near(itemFeet[i])&&(State.owned&(1<<i))==0)return "[ E ] Take the "+Names[i]+" template";
          }
          return "";
       }
       if(Near(returnCargo))return "[ E ] Return to R09";
       if(Near(exitFoot))return State.paired?"G1E paired / walk through":State.installed==7?"[ E ] CONNECT":"The three recesses must be seated";
       for(int i=0;i<3;i++){
          if(Near(hallDoors[i]))return "[ E ] Short route to L"+i;
          if(Near(cases[i]))return "[ E ] Lift / [ F ] stow "+Names[i];
          if(Near(sockets[i]))return "[ E ] Seat "+Names[i]+" / [ F ] withdraw";
       }
       if(State.exited&&link.Body.position.x>=192.8f)return link.beyond?"":"EXHIBITION COMPLETE / workshop return reserved";
       return "";
    }
    bool Lift(int i)
    {
       if(Has(i)||State.hand==i+1)return false;
       State.owned|=1<<i;State.hand=i+1;Paint();return true;
    }
    public bool Try(bool backwards,out bool accepted)
    {
       accepted=false;LastFault=0;
       if(!AtKnownPoint)return false;
       if(Near(cargoDoor)){
          if(!backwards){State.visited=true;Paint();link.CargoWarp(EntryAnchor,Entry);Notice="Three exhibits, three routes. The pieces are independent.";accepted=true;}
          return true;
       }
       if(!InHall){
          for(int i=0;i<3;i++){
             if(Near(remoteDoors[i])){
                if(!backwards){link.CargoWarp(EntryAnchor,Entry);accepted=true;}
                return true;
             }
             if(Near(itemFeet[i])){
                if(!backwards&&(State.owned&(1<<i))==0){accepted=Lift(i);Notice=Names[i]+" secured. The short return stays open.";}
                return true;
             }
          }
          return false;
       }
       for(int i=0;i<3;i++)if(Near(hallDoors[i])){
          if(!backwards){link.CargoWarp(RemoteAnchor[i],RemoteFeet[i]);accepted=true;}
          return true;
       }
       if(Near(returnCargo)){
          if(!backwards){link.CargoWarp(ModelCityCargo.OutAnchor,ModelCityCargo.Q09Out);accepted=true;}
          return true;
       }
       if(Near(exitFoot)){
          if(!backwards&&!State.paired&&State.installed==7){
             State.paired=true;Paint();Notice="Paired. Walk through the door.";accepted=true;
          }else if(!State.paired)Notice="Three independent seats hold this frame.";
          return true;
       }
       for(int i=0;i<3;i++){
          if(Near(cases[i])){
             if(backwards&&State.hand!=0){State.hand=0;Paint();Notice="Template returned to its own tray.";accepted=true;}
             else if(!backwards&&(State.owned&(1<<i))!=0)accepted=Lift(i);
             return true;
          }
          if(!Near(sockets[i]))continue;
          if(backwards){
             if(Has(i)&&!State.paired&&!FootingGuard){
                State.installed&=~(1<<i);
                if(State.hand==0)State.hand=i+1;
                Paint();Notice="Template removed safely.";accepted=true;
             }
             return true;
          }
          if(State.hand==i+1){
             State.installed|=1<<i;State.hand=0;Paint();Notice="The matching geometry now holds.";accepted=true;
          }else if(State.hand!=0){
             State.hand=0;LastFault+=1;Paint();Notice="The key is wrong. The piece went back to its own tray.";
          }
          return true;
       }
       return true;
    }
    public void Step(Vector3 world,float dt)
    {
       if(link.glass.player.isGrounded)grav=-1.5f;
       grav=Mathf.Max(-12,grav-18*dt);
       link.glass.player.Move((Vector3.ClampMagnitude(new Vector3(world.x,0,world.z),1f)*3.2f+Vector3.up*grav)*dt);
       var p=link.Body.position;
       if(p.y<5.83f||(p.x>182.05f&&p.x<187.72f&&p.y<7.23f)){
          Falls++;link.Recover();return;
       }
       if(State.paired&&!State.exited&&p.x>=192.90f&&p.y>7.98f&&Mathf.Abs(p.z-Lane)<1f){
          State.exited=true;Notice="The far threshold has been crossed.";
       }
    }
}
