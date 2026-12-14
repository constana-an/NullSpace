using System;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    public sealed partial class C8P0aBuilder
    {
        // One local mesh per rigid group. Share the same local space between the
        // original, the enlarged scenery and its reflection, never their visibility.
        Mesh Craft(string name,Action<GardenJoinery> draw)
        {
            var parts=new GardenJoinery(this);
            draw(parts);
            return parts.Bake(name);
        }

        Transform Install(Transform root,Mesh mesh,Vector3 offset=default,float scale=1,
            bool backdrop=false,bool reflected=false)
        {
            var t=Group(mesh.name,root);
            t.localPosition=offset;
            t.localScale=Vector3.one*scale;
            if (backdrop) t.gameObject.layer=1;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial=art.Surface("GardenCraft");
            if (reflected) r.shadowCastingMode=ShadowCastingMode.Off;
            return t;
        }

        sealed partial class GardenJoinery
        {
            static readonly Color32 Jade=new(66,121,113,0), Moss=new(76,116,60,215),
                Gold=new(226,183,96,85), Ash=new(145,153,147,170), Ink=new(50,53,61,170),
                Paper=new(255,201,106,255), Pearl=new(203,203,182,170);

            void Beam(Vector3 a,Vector3 b,float width,float depth,Color32 tone)
            {
                var v=b-a;
                Block((a+b)*.5f,new(v.magnitude,width,depth),tone,Quaternion.FromToRotation(Vector3.right,v));
            }

            void Rod(Vector3 a,Vector3 b,float r,Color32 tone,float taper=1)
            {
                var d=b-a;
                Turn(a,d.normalized,tone,1,new(0,r),new(d.magnitude,r*taper));
            }

            void Band(Vector3 origin,Vector3 axis,float radius,float height,Color32 finish)
            {
                Turn(origin,axis,finish,1,new(-height*.5f,radius*.94f),new(-height*.3f,radius),
                    new(height*.31f,radius),new(height*.5f,radius*.94f));
            }

            // Ring in the local XY plane. A flat back makes the tenons meet the wall.
            void Hoop(Vector3 center,float radius,float width,float depth,Color32 finish,int sides=32)
            {
                float half=PI/sides;
                for(int j=0;j<sides;j++)
                {
                    float a=(2*j+1)*half;
                    var dir=new Vector3(Cos(a),Sin(a),0);
                    Block(center+dir*radius,new(width,2*Tan(half)*radius,depth),finish,
                        Quaternion.Euler(0,0,a*Rad2Deg));
                }
            }

            void Rosette(Vector3 center,Vector3 normal,float radius,int count)
            {
                var right=Vector3.Cross(normal,Abs(normal.y)>.9f?Vector3.forward:Vector3.up).normalized;
                for(int j=0;j<count;j++)
                {
                    var axis=Quaternion.AngleAxis(j*360f/count,normal)*right;
                    Turn(center,axis,Brass,.71f,new(.13f*radius,.077f*radius),new(.52f*radius,.172f*radius),
                        new(.74f*radius,.14f*radius),new(radius,.009f*radius));
                }
                Band(center+normal*(radius*.076f),normal,.22f*radius,.255f*radius,Gold);
            }
        }
    }
}
