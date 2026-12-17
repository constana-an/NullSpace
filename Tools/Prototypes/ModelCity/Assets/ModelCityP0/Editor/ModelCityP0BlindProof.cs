using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class ModelCityP0BlindProof{
 static void Need(bool ok,string label){if(!ok)throw new Exception("P0I blind: "+label);}
 public static void Review(string root) {
    string dir=Path.Combine(root,"qa","blind");Directory.CreateDirectory(dir);
    var seen=new List<ModelCityBlindObservation.Mark>();
    var done=new List<string>();
    Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    var west=V(85.75f,.032f,31.0f);
    var through=V(88.12f,.077f,30.95f);
    var behindWall=V(88.12f,.077f,33.01f);
    var down=V(-1,.04f,.0f).normalized;
    var forward=V(1,0,0);
    ModelCityBlindObservation New(){seen.Clear();var ob=new ModelCityBlindObservation(m=>seen.Add(m));ob.Start();return ob;}
    void Step(ModelCityBlindObservation ob,int n,Vector3 feet,Vector3 direction,int stage=11,int zone=1,bool focus=true,int millis=20){
       for(int i=0;i<n;i++)ob.Sample(millis/1000f,focus,zone,stage,feet,feet+Vector3.up*1.65f,direction);
    }
    void Case(string test){done.Add("PASS: "+test);}
    var ob=New();
    Step(ob,150,through,down,10);
    Need(!ob.Gate&&!ob.Held&&!ob.Glance&&seen.Count==1,"classified a turn before the old finish E");
    ob.Use("finish",11,west,1);
    Step(ob,120,west,down);
    Need(!ob.Gate&&!ob.Held&&!ob.Glance,"counted a west-facing player still outside the gate");
    Case("no classification before E or while west of the door");
    Step(ob,100,through,forward);
    Need(ob.Gate&&!ob.Glance&&!ob.Held,"walking straight past the frame was mistaken for a look");
    Step(ob,90,behindWall,down);
    Need(!ob.Glance&&!ob.Held,"west-facing through a wall counted as looking through a door");
    Step(ob,90,through,down,zone:0);
    Need(!ob.Glance&&!ob.Held,"the 1:1 studio counted as the city frame");
    Case("crossing alone, wrong side and wrong zone are not a lookback");
    Step(ob,25,through,down);
    Need(ob.Glance&&!ob.Held,"a half-second look should only be a glance");
    Step(ob,4,through,forward);
    Step(ob,55,through,down);
    Need(!ob.Held,"hold wrongly accumulated across distinct glances");
    Step(ob,35,through,down,focus:false);
    Need(!ob.Held,"background inactivity counted as active window time");
    Step(ob,40,through,down);
    Need(!ob.Held,"focus loss didn't break dwell continuity");
    Step(ob,39,through,down);
    Need(ob.Held&&seen.Count(e=>e.name=="lookback_glance")==1&&seen.Count(e=>e.name=="lookback_hold")==1,"one continuous real hold should count only once");
    Case("glance and continuous hold separate; view and focus leave reset continuous dwell");
    ob=New();ob.Use("finish",11,through,1);
    Need(ob.Gate&&seen.Any(x=>x.name=="already_beyond_frame_at_completion"),"completion beyond frame mislabelled");
    Step(ob,2280,through,forward);
    Need(ob.Closed&&!ob.Held&&seen.Last().detail=="observation_window_elapsed","clock window must close unfinished gaze");
    int count=seen.Count;
    Step(ob,300,through,down);
    Need(seen.Count==count&&!ob.Held,"observations after time limit are accepted");
    Case("separate already-past-frame state; active observation ends at 45 s");
    string nofolder=Path.Combine(dir,"no-consent");
    try{new ModelCityBlindLocalRecord(nofolder,false,"declined");throw new Exception("decline erroneously accepted");}
    catch(InvalidOperationException){}
    Need(!Directory.Exists(nofolder),"declining created a file/directory");
    Case("declining never creates a playtest log");
    var store=new ModelCityBlindLocalRecord(Path.Combine(dir,"simulated"),true);
    store.Progress.Use("finish",11,west,1);Step(store.Progress,80,through,down);store.Progress.End("internal_test");
    var rows=File.ReadAllLines(store.LogPath);
    Need(!store.Broken&&rows.Length==7&&rows.All(l=>!l.Contains("(")&&!l.Contains("forward")), "telemetry should contain only anonymized events, no coordinates/input");
    var status=File.ReadAllText(store.SummaryPath);
    Need(status.Contains("Held that head direction (1.5 s): Yes")&&status.Contains("internal_test"),"summary not written / wrong recorded result");
    Case("opted-in local event file and plain summary emitted; schema closed");
    File.WriteAllLines(Path.Combine(dir,"QA.txt"),done);
    Debug.Log("P0I_BLIND_PROOF PASS: recording consent, no early or false-looking classification, independent continuous dwell, focus and observation window, event content.");
 }
}
