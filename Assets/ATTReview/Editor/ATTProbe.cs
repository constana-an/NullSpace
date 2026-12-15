using UnityEngine;
using UnityEditor;
namespace ATT {
 public static class ATTProbe {
 public static void Run(){
 foreach(string name in new[]{"DoorA","DoorB","Wall","Boat","Towers","Cafe","Tide","Bell"}){
 var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ATTReview/Geo/"+name+".fbx");
 var go=Object.Instantiate(asset);var r=go.GetComponentInChildren<MeshRenderer>();
 Debug.Log("ATT_PROBE "+name+" "+go.transform.position.ToString("F4")+" center "+r.bounds.center.ToString("F4")+" size "+r.bounds.size.ToString("F4")+" mats "+string.Join(",",System.Array.ConvertAll(r.sharedMaterials,x=>x?x.name:"-")));
 Object.DestroyImmediate(go);}
 }} }
