using System;
using System.IO;
using UnityEngine;

public sealed partial class ModelCityP0
{
    bool P2DCanyonNativePhotoEnabled => Array.IndexOf(Environment.GetCommandLineArgs(),"-city-p2-canyon-movie")>=0;
    void P2DCanyonSupport(bool installed)
    {
        bool hit=Physics.Raycast(new Vector3(78f,1.05f,31.0f),Vector3.down,out var on,1.26f,1<<9);
        if(hit!=installed||(hit&&!on.collider.name.Contains("Q04_Pencil_",StringComparison.Ordinal)))
           throw new InvalidOperationException("Only the real placed pencil can support crossing above the deep cut.");
    }
    void P2DCanyonNativeFilm(string qa)
    {
       if(!P2DCanyonNativePhotoEnabled)return;
       P2DCanyonSupport(true);
       if(State.stage!=10||Zone!=1)throw new InvalidOperationException("native canyon recording needs the actual placed pencil reached along the live route");
       string dir=Path.Combine(qa,"movie-canyon");Directory.CreateDirectory(dir);
       var r=new RenderTexture(768,432,24,RenderTextureFormat.ARGB32){antiAliasing=4};r.Create();
       var img=new Texture2D(768,432,TextureFormat.RGB24,false);
       var cam=playerCamera;int k=0;float maxDrop=0;
       void Shoot(float yaw,float pitch)
       {
          Body.rotation=Quaternion.Euler(0,yaw,0);cam.transform.localRotation=Quaternion.Euler(pitch,0,0);
          cam.targetTexture=r;cam.Render();RenderTexture.active=r;
          img.ReadPixels(new Rect(0,0,768,432),0,0,false);img.Apply();
          File.WriteAllBytes(Path.Combine(dir,$"{k++:D04}.jpg"),img.EncodeToJPG(94));
          cam.targetTexture=null;RenderTexture.active=null;
       }
       void Move(float x,float z,float heading,float pitch)
       {
          var dest=new Vector3(x,0,z);int i;
          for(i=0;i<550;i++){
             var d=dest-Body.position;d.y=0;if(d.magnitude<.048f)break;
             var from=Body.position;SimMove(d.normalized*Mathf.Min(1,d.magnitude*9),1f/24f);
             Physics.SyncTransforms();
             maxDrop=Mathf.Min(maxDrop,Body.position.y);
             if(Vector3.Distance(from,Body.position)>.23f||Mathf.Abs(Body.position.y)>.14f)
                throw new InvalidOperationException("The replay must use the real collision route and no fall or teleport.");
             Shoot(heading,pitch);
          }
          if(i>=550)throw new InvalidOperationException("The real pencil did not support the offset review path.");
       }
       for(int i=0;i<15;i++)Shoot(90,7);
       Move(76.73f,31.14f,90,7);
       for(int i=0;i<34;i++){float t=Mathf.SmoothStep(0,1,(i+1)/34f);Shoot(Mathf.Lerp(90,148,t),Mathf.Lerp(7,40,t));}
       Move(78.18f,31.14f,148,40);
       for(int i=0;i<22;i++)Shoot(157,45);
       for(int i=0;i<33;i++){float t=Mathf.SmoothStep(0,1,(i+1)/33f);Shoot(Mathf.Lerp(157,90,t),Mathf.Lerp(45,5,t));}
       Move(81.95f,30.83f,90,5);
       Move(84.90f,31.0f,90,2);
       for(int i=0;i<18;i++)Shoot(90,2);
       r.Release();Destroy(r);Destroy(img);
       File.WriteAllText(Path.Combine(qa,"canyon-native-movie.txt"),FormattableString.Invariant($"PASS: {k} actual first-person native frames at 24 fps after solving Q04; used the real CharacterController across both lateral offsets, max drop {maxDrop:F4}m. Same installed pencil supported the entire walk. Real gap had no support before the install (fresh regression asserts it). FOV {cam.fieldOfView:F1}° and no movement reset.\n"));
    }
}
