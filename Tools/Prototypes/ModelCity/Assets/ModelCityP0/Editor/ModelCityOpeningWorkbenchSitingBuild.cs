using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ModelCityOpeningWorkbenchSitingBuild
{
    const string World="Assets/ModelCityP0/ModelCity_P0.unity";
    static T[] Find<T>(Scene s) where T:Component => s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
    static void Need(bool b,string s){if(!b)throw new InvalidOperationException(s);}
    static string C(Collider k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.isTrigger}|{k.gameObject.layer}|{k.bounds.min:F6}|{k.bounds.max:F6}|{k.transform.localToWorldMatrix}");
    static string L(Light k)=>FormattableString.Invariant($"{k.GetInstanceID()}|{k.enabled}|{k.color}|{k.range:F6}|{k.intensity:F6}|{k.cullingMask}|{k.type}|{k.shadows}|{k.transform.localToWorldMatrix}");
    static string R(MeshRenderer r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.enabled}|{r.bounds.min:F6}|{r.bounds.max:F6}|{string.Join(";",r.sharedMaterials.Select(m=>m?m.GetInstanceID():0))}");
    public static void Prepare() {
        var path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(path);
        try{
            var s=EditorSceneManager.OpenScene(World);var p=Find<ModelCityP0>(s).Single();
            var studio=p.studio;var transform=studio.GetComponentsInChildren<Transform>(true);
            Transform Exact(string k)=>transform.Single(t=>t.name==k);
            var table=Exact("P0U / supported 1:1 lamp and canopy sample");
            var lamp=Exact("Witness / tabletop lamp at original anchor");
            var square=Exact("P3H actual hand-size folding square");
            var written=Find<ModelCityOpeningWorkingTable>(s).Single();
            var pieces=new[]{table,lamp,square,written.newPage.transform};
            Need(pieces.All(t=>pieces.Where(u=>u!=t).All(u=>!t.IsChildOf(u))),"four original independently movable witness roots with no double translation");
            Collider[] moving=table.GetComponentsInChildren<Collider>(true);
            Need(moving.Length==3&&moving.All(c=>c.enabled&&!c.isTrigger),"only the three actual table colliders are allowed in the structural trial");
            Physics.SyncTransforms();var before_moved=moving.Select(c=>c.bounds.center).ToArray();
            var stable=Find<Collider>(s).Where(k=>!moving.Contains(k)).ToArray();var coll=stable.Select(C).ToArray();
            var lights=Find<Light>(s).Where(l=>!l.transform.IsChildOf(lamp)).ToArray();var ls=lights.Select(L).ToArray();
            var rs=Find<MeshRenderer>(s).Where(r=>pieces.All(t=>r.transform!=t&&!r.transform.IsChildOf(t))).ToArray();var render=rs.Select(R).ToArray();
            var small=square.GetComponent<MeshRenderer>();var close=table.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="The actual reachable edge of the solid working table");
            var from=close.bounds;
            var root=new GameObject("P4N / same workshop desk set at the inside of the actual approach");root.transform.SetParent(studio,true);
            var a=root.AddComponent<ModelCityOpeningWorkbenchSiting>();a.witnessRoots=pieces;a.earlierPositions=pieces.Select(t=>t.position).ToArray();
            a.earlierRotations=pieces.Select(t=>t.rotation).ToArray();a.pivot=close.bounds.center;
            Vector3[] route={
              new(-39.78f,0,-4.90f),new(-38.36f,0,-1.93f),new(-37.83f,0,.74f)
            };
            Vector3[] opening={
              new(-39.78f,0,-4.90f),new(-38.11787f,0,-3.11915f),new(-40.8462f,0,-3.4795f)
            };
            int Obstruct(Vector3[] seq,float radius){
                int hit=0;
                for(int idx=1;idx<seq.Length;idx++)for(int k=0;k<=60;k++){
                    var foot=Vector3.Lerp(seq[idx-1],seq[idx],k/60f);
                    if(Physics.OverlapCapsule(foot+Vector3.up*.31f,foot+Vector3.up*1.50f,radius,1<<8,QueryTriggerInteraction.Ignore)
                       .Any(moving.Contains))hit++;
                }
                return hit;
            }
            int origBack=Obstruct(route,.30f),origOpen=Obstruct(opening,.30f);
            Need(origBack==0&&origOpen==0,"guard reproduces the unobstructed baseline with margin over the old 0.27 m body");
            var trials=new[]{
              (new Vector3(-.36f,0,.08f),72f),(new Vector3(-.34f,0,-.12f),78f),
              (new Vector3(-.38f,0,.16f),-72f),(new Vector3(-.50f,0,.22f),82f),
              (new Vector3(-.80f,0,-.035f),0f),(new Vector3(-.16f,0,-.20f),0f)
            };
            using(var w=new StreamWriter(Path.Combine(path,"p4n-capsule-clearance.txt"))){
              foreach(var trial in trials){a.Place(trial.Item1,trial.Item2);w.WriteLine(FormattableString.Invariant($"{trial.Item1:F4}|{trial.Item2:F2}|{Obstruct(route,.30f)}|{Obstruct(opening,.30f)}"));}
            }
            a.offset=trials[1].Item1;a.angle=trials[1].Item2;
            a.Select(1);
            Need(coll.Length==544&&coll.SequenceEqual(stable.Select(C))&&ls.SequenceEqual(lights.Select(L))&&render.SequenceEqual(rs.Select(R))&&
                 moving.Select((c,i)=>Vector3.Distance(c.bounds.center,a.pivot+Quaternion.Euler(0,a.angle,0)*(before_moved[i]-a.pivot)+a.offset)).All(d=>d<.0002f)&&
                 Obstruct(route,.30f)==0&&Obstruct(opening,.30f)==0&&small.enabled,
                 "movement confined to one real existing furniture assembly; all older collision and light records unaltered");
            Need(EditorSceneManager.MarkSceneDirty(s)&&EditorSceneManager.SaveScene(s),"only original workshop modified");
            PlayerSettings.bundleVersion="0.90.0";AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(path,"p4n-seal.txt"),FormattableString.Invariant($"{stable.Length} immutable existing collider records, 3 original desk collider shapes moved only with actual furniture assembly (vector {a.offset:F3}, yaw {a.angle:F2} degrees). {lights.Length} original lights unchanged; the original lampshade's own pool follows it. {rs.Length} stationary renderer seals unchanged. Actual smallest square, desktop, uncompleted plan and original lamp move together; 50x echoes, camera, doorway and actual register fixed. Desk from {from.min:F3}/{from.max:F3} to {close.bounds.min:F3}/{close.bounds.max:F3}.\n"));
            EditorApplication.Exit(0);
        }catch(Exception e){File.WriteAllText(Path.Combine(path,"p4n-error.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(91);}
    }
}
