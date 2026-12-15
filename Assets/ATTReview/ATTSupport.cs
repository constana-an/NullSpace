using UnityEngine;
using System;
namespace ATT {
public partial class ATTWalk {
 Vector3 lastFloor,lastStable;
 float unsupported,groundTime;
 int rescues;
 bool moving;
 void BuildSupport(){
  // Match the five-metre stair slot. The upper landing extends behind the starting position.
  void Pad(string id,Vector3 a,Vector3 b,float w,bool visible=false){
   Slab(walk,id,a,b,w,.16f,visible?deck:null,true);
  }
  Pad("Start terrace",P(-212,35,156),P(-212,35,164),5.2f,true);
  Pad("Piazza",P(-203,3.3f,34.6f),P(-203,3.3f,79.9f),51);
  Pad("Quay",P(-215,3.3f,-2.5f),P(-215,3.3f,36),10);
  Pad("Yard",P(-200,3.3f,10.4f),P(-200,3.3f,31.5f),20);
  Pad("West porch",P(-208,3.3f,.5f),P(-208,3.3f,36),4,true);
  Pad("Cafe interior",P(-202,3.3f,.4f),P(-202,3.3f,10.25f),8);
  Pad("Salt yard",P(-179,3.3f,40),P(-141,3.3f,40),3.5f);
  Pad("Lock pier",P(-137.5f,3.3f,41),P(-137.5f,3.3f,55),11);
  Pad("Warehouse",P(-118.5f,3.3f,41),P(-118.5f,3.3f,55),11);
  Pad("Dock landing",P(62,-6,64),P(62,-6,66.5f),38);
  Pad("Dock landing",P(62,-6,83),P(62,-6,86),42);
  Pad("Mirror lookout",P(122,6.05f,95),P(122,6.05f,103),6.85f);
  Pad("Mirror shore",P(122,6,85),P(122,6,95),54);
  Pad("Street apron",A(380,-30),A(388,-30),10);
  Physics.SyncTransforms();
 }
 // Bake during scene generation so the standalone player never needs CPU access to FBX vertices.
 public void BakeScenery(){
  // Most of the landscape is static. Keep water, animated props and underground proxies out.
  foreach(string id in new[]{"Houses","Cafe","OldTown","Bell","Mirror","Dock","Basins","Loop","Courses","Towers","Grove","DoorA","DoorB","Wall"}){
   var item=Part(id).GetComponentInChildren<MeshFilter>(true);
   if(!item.TryGetComponent<MeshCollider>(out var collider))collider=item.gameObject.AddComponent<MeshCollider>();
   collider.sharedMesh=item.sharedMesh;
  }
  Physics.SyncTransforms();
 }
 void Guard(float dt){
  var feet=motor.FeetPosition;
  if(motor.IsGrounded&&feet.y>=lastFloor.y-.65f){
   unsupported=0;lastFloor=feet;groundTime+=dt;
   if(groundTime>.36f){lastStable=feet;groundTime=0;}
   return;
  }
  unsupported+=dt;
  if(feet.y>lastFloor.y-.55f&&unsupported<.42f)return;
  Vector3 back=lastStable;
  var d=lastStable-feet;d.y=0;
  if(d.sqrMagnitude>.001f)back+=d.normalized*.18f;
  if(!Physics.Raycast(back+Vector3.up*.2f,Vector3.down,.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))back=lastStable;
  motor.Teleport(back+Vector3.up*.035f,Quaternion.Euler(0,yaw,0));unsupported=0;lastFloor=back;rescues++;
  Debug.Log("ATT_RECOVER "+leg+" "+back.ToString("F2"));
 }
 void Manual(Vector2 input,float dt){
  if(!moving&&input.sqrMagnitude>0){moving=true;Debug.Log("ATT_INPUT "+leg+" "+motor.FeetPosition);}
  if(input.sqrMagnitude<.001f && (motor.MoveInput.sqrMagnitude>0||motor.HorizontalSpeed>.01f))StopDrive();
  Move(input,dt);Guard(dt);LevelEvent();
 }
 void TestManual(){
  foreach(int hz in new[]{30,60,120}){
   Enter(0);int start=rescues;float dt=1f/hz;
   for(int i=0;i<hz*3;i++)Manual(Vector2.zero,dt);
   if(!motor.IsGrounded||!Near(legs[0].A,.3f))throw new Exception("ATT_IDLE "+motor.FeetPosition);
   for(int i=0;i<Mathf.CeilToInt(hz*.13f);i++)Manual(Vector2.right,dt);
   var released=motor.FeetPosition;
   for(int i=0;i<hz*2;i++)Manual(Vector2.zero,dt);
   float drift=Flat(released-motor.FeetPosition);
   Debug.Log("ATT_TAP_D "+hz+" Hz drift="+drift+" speed="+motor.HorizontalSpeed);
   if(drift>.02f||motor.HorizontalSpeed>.01f||rescues!=start)throw new Exception("Input release drift");
   for(int i=0;i<hz;i++)Manual(Vector2.down,dt);
   for(int i=0;i<hz/2;i++)Manual(Vector2.right,dt);
   for(int i=0;i<hz/2;i++)Manual(Vector2.left,dt);
   for(int i=0;i<hz*5;i++)Manual(Vector2.up,dt);
   Debug.Log("ATT_HAND "+hz+" Hz progress="+(156-motor.FeetPosition.z)+" rescues="+(rescues-start)+" pos="+motor.FeetPosition);
   if(rescues!=start||motor.FeetPosition.z>145)throw new Exception("Manual start failed");
  }
 }
}
}
