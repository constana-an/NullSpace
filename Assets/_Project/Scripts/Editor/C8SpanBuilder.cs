using System;
using System.IO;
using System.Linq;
using NullSpace.Player;
using NullSpace.Playtests;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    // P2 measurement fixture. No M9 apron 0-2 or campaign triggers are loaded here.
    public sealed partial class C8P0aBuilder
    {
        [Serializable] class GardenData { public Bearing[] boxes; }
        [Serializable] class Bearing { public string name; public float[] center, size; }

        void SpanCheck(C8Courtyard court,GameObject player,Camera camera)
        {
            var records = JsonUtility.FromJson<GardenData>(
                File.ReadAllText("Assets/_Project/Art/GardenM9/GardenM9.json")).boxes;
            BoxCollider Plate(string id)
            {
                var b = records.Single(item=>item.name==id);
                Vector3 Read(float[] v) => new(v[0],v[1],v[2]);
                return Box(yard,id,Read(b.center),Read(b.size),floor);
            }
            var study = Plate("H01 Study");
            var tower = Plate("I02 apron 3");
            court.spanProbe = !Garden;
            if (Garden) { court.study = study; court.tower = tower; }
            else { court.nearBank = study; court.farBank = tower; }
            Physics.SyncTransforms();
            var edge = study.bounds;
            var anchor = new Vector3(edge.center.x,edge.max.y,edge.max.z);
            var target = tower.bounds;
            Debug.Log($"[C8 span] origin={anchor:F4} goal={target.min.z:F4} gap={target.min.z-anchor.z:F4}");
            if (!Garden) player.transform.SetPositionAndRotation(new(23.4f,8.92f,20.9f),Quaternion.Euler(0,-90,0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
            var panel=Box(yard,"Miniature",new(21.38f,9.34f,20.94f),new(.6f,2.68f,1.45f),null);
            Box(yard,"Desk",new(21.38f,8.4f,21),new(.85f,.8f,.55f),ink,false);
            Box(yard,"Tray",new(21.38f,8.84f,21.0229f),new(.85f,.08f,.41438f),water,false);
            var w = panel.gameObject.AddComponent<C8Window>();
            if (Garden) court.model = w;
            else court.window = w;
            w.input=player.GetComponent<PlayerInputController>();
            w.Id="H";
            w.landing=Group("Span",yard);
            w.landing.position=anchor;
            w.first=C8Window.Piece.Single;
            SetupCamera(w,camera,false);
            w.overview.transform.rotation=Quaternion.Euler(78,0,0);
            w.overview.transform.position=new Vector3(39,8,40)-w.overview.transform.forward*65;
            w.overview.orthographicSize=32;
            if (Garden)
            {
                // Cut away lower levels so the displaced end stands out above the clouds.
                w.overview.transform.SetPositionAndRotation(new(35.5f,73,41),Quaternion.Euler(90,0,0));
                w.overview.farClipPlane=65.48f;
                w.overview.orthographicSize=34;
                w.overview.backgroundColor=Color.Lerp(camera.backgroundColor,stone.color,.42f);
            }
            var inset=w.detail=Group("ModelView",yard).gameObject.AddComponent<Camera>();
            inset.enabled=false;
            inset.orthographic=true;
            inset.rect=new Rect(.025f,.32f,.25f,.42f);
            inset.depth=w.overview.depth+1;
            inset.backgroundColor=camera.backgroundColor;
            inset.clearFlags=CameraClearFlags.SolidColor;
            inset.transform.rotation=Quaternion.Euler(65,0,0);
            inset.nearClipPlane=15.6f;
            inset.farClipPlane=16.45f;
            var garden=Group("ModelCorridor",yard);
            garden.position=new(21.38f,8.885f,20.827f);
            var single=Group("ModelBridge",yard);
            single.position=new(21.27f,8.885f,Garden ? 21.105f : 20.975f);
            // Centre line: 100 + 60 + 192 + 60 + 100 mm. Butt seams at the bends.
            void Segment(Transform root,Vector3 mid,Vector3 extent,float clear)
            {
                Box(root,"Walk",mid-Vector3.up*.001f,extent,wood);
                Box(root,"Ceiling",mid+Vector3.up*(clear+.001f),extent,ink);
            }
            Segment(single,new(0,0,.024f),new(.004f,.002f,.048f),.0065f);
            Segment(garden,new(0,0,.046f),new(.016f,.002f,.092f),.026f);
            Segment(garden,new(.03f,0,.1f),new(.076f,.002f,.016f),.026f);
            Segment(garden,new(.06f,0,.196f),new(.016f,.002f,.176f),.026f);
            Segment(garden,new(.03f,0,.292f),new(.076f,.002f,.016f),.026f);
            Segment(garden,new(0,0,.346f),new(.016f,.002f,.092f),.026f);

            if (Garden) ModelLandmarks(garden);

            C8Window.Option Bake(Transform source,float width,float angle,float depth)
            {
                var solid=Object.Instantiate(source,w.landing,false);
                solid.SetLocalPositionAndRotation(Vector3.zero,Quaternion.Euler(0,angle,0));
                solid.localScale=Vector3.one*(10/width);
                var preview=Object.Instantiate(solid,w.landing,false);
                foreach (var shape in preview.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(shape);
                foreach (var r in preview.GetComponentsInChildren<Renderer>())
                    r.sharedMaterial=r.name=="Ceiling" ? ghost : wood;
                if (Garden)
                {
                    float k=source==single ? .25f : 1;
                    Box(preview,"Tail",new(0,.03f*k,depth-.003f*k),new Vector3(.026f,.003f,.006f)*k,accent,false);
                }
                var mark=Group("Frame",yard);
                mark.position=source.position+new Vector3(source==garden ? .03f : 0,0,depth/2);
                foreach (int sign in new[]{-1,1})
                    Box(mark,"Mark",new(sign*width*.5f,0,0),new(.001f,.003f,depth),accent,false);
                solid.gameObject.SetActive(false);
                preview.gameObject.SetActive(false);
                mark.gameObject.SetActive(false);
                return new C8Window.Option { source=source.gameObject,solid=solid.gameObject,
                    preview=preview.gameObject,outline=mark.gameObject,width=depth*.6f,focalPoint=mark.position };
            }
            w.crops=new[]{Bake(single,.025f,0,.048f),Bake(garden,.1f,90,.392f),Bake(garden,.1f,0,.392f)};
            if (!Garden) for (int i=0;i<7;i++)
                Box(yard,"Pagoda",new(23.4f,9+2*i,72),new(7-i*.65f,1.83f,7-i*.65f),i%2==0 ? ink : wood,false);
        }
    }
}
