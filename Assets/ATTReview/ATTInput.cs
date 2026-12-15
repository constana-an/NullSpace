using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using System.Runtime.InteropServices;
namespace ATT {
public partial class ATTWalk {
 // Only verify the four movement buttons Unity reports as held in the focused player.
 #if UNITY_STANDALONE_OSX && !UNITY_EDITOR
 [DllImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
 [return: MarshalAs(UnmanagedType.I1)]
 static extern bool CGEventSourceKeyState(int source,ushort key);
 #endif
 bool capturing;
 Vector2 previousKeys;
 // This switch runs only on the test executable, with a virtual keyboard local to this player.
 System.Collections.IEnumerator CheckRelease(){
  Debug.Log("ATT_BAKED "+geography.GetComponentsInChildren<MeshCollider>(true).Length);
  TestManual();
  var keyboard=InputSystem.AddDevice<Keyboard>();
  int failures=0;
  for(int test=0;test<3;test++){
   Enter(0);int start=rescues;
   for(int i=0;i<10;i++)Manual(Vector2.zero,1f/60);
   var origin=motor.FeetPosition;
   InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.D));
   yield return null;
   for(int i=0;i<8;i++)Manual(Direction(keyboard),1f/60);
   var released=motor.FeetPosition;
   if(test==0)InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
   if(test==1)InputSystem.ResetDevice(keyboard);
   if(test==2)testingLost=true;
   yield return null;
   for(int i=0;i<120;i++)Manual(Direction(keyboard),1f/60);
   float shift=Flat(released-origin),drift=Flat(released-motor.FeetPosition);
   if(shift<.02f||drift>.01f||motor.HorizontalSpeed>.001f||rescues!=start)failures++;
   Debug.Log("ATT_KEY_TEST case="+test+" moved="+shift+" drift="+drift+" speed="+motor.HorizontalSpeed+" rescues="+(rescues-start));
   testingLost=false;InputSystem.ResetDevice(keyboard);
  }
  InputSystem.RemoveDevice(keyboard);
  Debug.Log("ATT_KEY_RESULT errors="+failures);
  Application.Quit(failures);
 }
 void StopDrive(){
  if(!motor)return;
  motor.ClearInput();
  // The shared motor normally brakes over several steps. This narrow walk needs an immediate stop.
  if(motor.HorizontalSpeed>.001f)
   motor.Place(motor.transform.position,motor.transform.rotation,Vector3.Project(motor.Velocity,Vector3.up));
  previousKeys=Vector2.zero;
 }
 void Flush(bool resume){
  StopDrive();
  capturing=resume;
  var kb=Keyboard.current;
  if(kb!=null&&kb.enabled){
   InputSystem.ResetDevice(kb);
   if(resume)kb.SetIMEEnabled(false);
  }
 }
 void OnApplicationFocus(bool focus){
  if(!motor||verify||recording)return;
  if(!focus){auto=false;Flush(false);}
  else Flush(Cursor.lockState==CursorLockMode.Locked);
 }
 void OnApplicationPause(bool paused){
  if(motor&&!verify&&!recording)Flush(!paused&&Application.isFocused&&Cursor.lockState==CursorLockMode.Locked);
 }
 void OnDisable(){if(motor)StopDrive();}
 bool Held(KeyControl key,ushort code){
  if(!key.isPressed)return false;
  #if UNITY_STANDALONE_OSX && !UNITY_EDITOR
  if((!Application.isBatchMode||testingLost)&&!CGEventSourceKeyState(0,code)&&!key.wasPressedThisFrame){
   stale=true;
   return false;
  }
  #endif
  return true;
 }
 bool stale,testingLost;
 Vector2 Direction(Keyboard kb){
  stale=false;
  Vector2 direction=new Vector2((Held(kb.dKey,2)?1:0)-(Held(kb.aKey,0)?1:0),(Held(kb.wKey,13)?1:0)-(Held(kb.sKey,1)?1:0));
  if(stale&&direction==Vector2.zero){
   InputSystem.ResetDevice(kb);kb.SetIMEEnabled(false);
   Debug.Log("ATT_INPUT release reconciled");
  }
  if(direction!=previousKeys){Debug.Log("ATT_KEYS "+direction+" leg="+leg+" pos="+motor.FeetPosition.ToString("F3"));previousKeys=direction;}
  return direction;
 }
}
}
