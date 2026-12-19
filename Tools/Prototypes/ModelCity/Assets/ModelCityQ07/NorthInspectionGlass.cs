using UnityEngine;

// Physical optical reflection of the existing tabletop and existing beam. No duplicate puzzle geometry,
// animation, player action, stored information or camera movement. Runs for the active player eye only.
[ExecuteAlways, RequireComponent(typeof(Renderer))]
public sealed class NorthInspectionGlass : MonoBehaviour {
   public ModelCityNorthGallery gallery;
   public Camera Source;
   public int MirrorLayer=27;
   Camera reflection;
   RenderTexture rt;
   MaterialPropertyBlock properties;
   Renderer surface;
   static bool insideReflection;
   public int RenderCount {get;private set;}
   public const int Width=768, Height=432;
   public int SmallBufferWidth, SmallBufferHeight; // default leaves the established original optic unchanged
   public static Matrix4x4 Reflect(Vector3 point,Vector3 n){
      float d=-Vector3.Dot(n,point);
      var m=Matrix4x4.identity;
      for(int x=0;x<3;x++){
         for(int y=0;y<3;y++)m[x,y]=(x==y?1f:0f)-2f*n[x]*n[y];
         m[x,3]=-2f*d*n[x];
      }
      return m;
   }
   static Vector4 Near(Camera r,Vector3 p,Vector3 n) {
      var pos=r.worldToCameraMatrix.MultiplyPoint(p);
      var normal=r.worldToCameraMatrix.MultiplyVector(n).normalized;
      return new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(pos,normal));
   }
   void Ready(){
     if(!surface)surface=GetComponent<Renderer>();
     if(properties==null)properties=new MaterialPropertyBlock();
     if(!rt){rt=new RenderTexture(SmallBufferWidth>0?SmallBufferWidth:Width,SmallBufferHeight>0?SmallBufferHeight:Height,24,RenderTextureFormat.ARGB32){name="Temporary north silvered glass buffer",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp,antiAliasing=1};rt.Create();}
     if(!reflection){
       var go=new GameObject("Secondary reflection eye only (never the player camera)") {hideFlags=HideFlags.HideAndDontSave};
       reflection=go.AddComponent<Camera>();reflection.enabled=false;
     }
   }
   public Vector3 ReflectedWorld(Vector3 p)=>Reflect(transform.position,transform.forward).MultiplyPoint(p);
   public bool ReflectsIntoPane(Vector3 eye,Vector3 objectInWorld,out Vector3 intersection){
      var n=transform.forward;var reflected=ReflectedWorld(objectInWorld);var ray=reflected-eye;
      float d=Vector3.Dot(n,ray);float t=Mathf.Abs(d)>.0001f?Vector3.Dot(n,transform.position-eye)/d:-1;
      intersection=eye+ray*t;var local=transform.InverseTransformPoint(intersection);
      return t>0&&t<1&&Mathf.Abs(local.x)<.5f&&Mathf.Abs(local.y)<.5f;
   }
   void OnWillRenderObject(){
      var c=Camera.current;
      if(insideReflection||!c||c!=Source||!gallery)return;
      var eye=c.transform.position;var n=transform.forward;
      if(eye.x<121.9f||eye.x>126.0f||eye.z<70.0f||eye.z>81.9f||eye.y<8.9f||Vector3.Dot(n,eye-transform.position)<.12f)return;
      Ready();
      var refl=Reflect(transform.position,n);
      reflection.CopyFrom(c);reflection.enabled=false;reflection.targetTexture=rt;reflection.useOcclusionCulling=false;
      reflection.cullingMask=c.cullingMask&~(1<<MirrorLayer)&~(1<<30);
      reflection.transform.SetPositionAndRotation(refl.MultiplyPoint(eye),Quaternion.LookRotation(refl.MultiplyVector(c.transform.forward),refl.MultiplyVector(c.transform.up)));
      reflection.worldToCameraMatrix=c.worldToCameraMatrix*refl;
      reflection.projectionMatrix=c.CalculateObliqueMatrix(Near(reflection,transform.position+n*.032f,n));
      bool inv=GL.invertCulling;
      try {insideReflection=true;GL.invertCulling=!inv;reflection.Render();++RenderCount;}
      finally {GL.invertCulling=inv;insideReflection=false;}
      surface.GetPropertyBlock(properties);properties.SetTexture("_MirrorTex",rt);surface.SetPropertyBlock(properties);
   }
   void OnDisable(){
      if(surface){surface.GetPropertyBlock(properties??=new MaterialPropertyBlock());properties.SetTexture("_MirrorTex",Texture2D.blackTexture);surface.SetPropertyBlock(properties);}
      if(reflection){if(Application.isPlaying)Destroy(reflection.gameObject);else DestroyImmediate(reflection.gameObject);}
      if(rt){rt.Release();if(Application.isPlaying)Destroy(rt);else DestroyImmediate(rt);}
      reflection=null;rt=null;
   }
}
