using System.Collections.Generic;
using NullSpace.Playtests;
using UnityEngine;
using static UnityEngine.Mathf;

namespace NullSpace.EditorTools
{
    // Bake a low-frequency sky and single-bounce field for the player camera.
    // The 80 cm cells describe broad occlusion under eaves. The depth pass
    // supplies short contacts, including all the moving pieces, at runtime.
    internal sealed class C8GardenBounce
    {
        const int X=176, Y=32, Z=128, Slice=X*Y, Count=Slice*Z;
        const float Cell=.8f;
        static readonly Vector3 Origin=new(-18,-4,-19);
        readonly byte[] matter=new byte[Count];
        readonly Vector3[] flux=new Vector3[Count];
        static readonly Vector3[] Albedo={
            Vector3.zero, new(.26f,.14f,.08f), new(.39f,.39f,.35f),
            new(.18f,.21f,.23f), new(.74f,.68f,.55f), new(.42f,.13f,.052f)
        };

        public Material Bake(Transform yard,Light sun,Material template,IEnumerable<C8ArtLibrary.Mass> passage)
        {
            var moving=new HashSet<Transform> { yard.Find("NightReflection") };
            foreach(var window in yard.GetComponentsInChildren<C8Window>(true))
            {
                if(window.ring) moving.Add(window.ring);
                foreach(var option in window.HasOptions ? window.crops : new[]{window.bridge,window.stairs})
                {
                    if(option==null) continue;
                    foreach(var part in new[]{option.solid,option.source,option.preview,option.outline})
                        if(part) moving.Add(part.transform);
                }
            }
            bool Fixed(Transform t)
            {
                for(;t && t!=yard;t=t.parent)
                    if(moving.Contains(t)) return false;
                return true;
            }
            int contributors=0;
            void Fill(Bounds b,string tone)
            {
                byte kind=tone switch {
                    "timber"=>1, "masonry" or "stone" or "paver"=>2,
                    "tile"=>3, "Limewash" or "wall"=>4, "lacquer"=>5, _=>0 };
                if(kind==0) return;
                var lo=(b.min-Origin)/Cell;
                var hi=(b.max-Origin)/Cell;
                for(int z=Max(0,FloorToInt(lo.z));z<Min(Z,CeilToInt(hi.z));z++)
                for(int y=Max(0,FloorToInt(lo.y));y<Min(Y,CeilToInt(hi.y));y++)
                for(int x=Max(0,FloorToInt(lo.x));x<Min(X,CeilToInt(hi.x));x++)
                    matter[x+y*X+z*Slice]=kind;
                contributors++;
            }
            foreach(var r in yard.GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.enabled || !r.sharedMaterial || !Fixed(r.transform)) continue;
                var b=r.bounds;
                var size=b.size;
                // Bound only opaque slabs, beams and columns. Hollow groups
                // (whole halls, fretwork, roofs with trim) cannot be solid boxes.
                if(size.sqrMagnitude<.64f || Min(size.x,Min(size.y,size.z))>1.6f ||
                    (r.name.StartsWith("SM_") && !r.name.EndsWith("_Roof_tile_0"))) continue;
                Fill(b,r.sharedMaterial.name);
            }
            // FBX batches span both sides of the corridor. Use the individual
            // solids from Blender so the open windows still receive daylight.
            foreach(var solid in passage)
                Fill(new Bounds(solid.center,solid.size),solid.tone);
            Illuminate(-sun.transform.forward,sun.color.linear*sun.intensity);
            var pixels=new Color32[Count];
            var light=new Vector3[Count];
            // Gather in six directions. Air transports the closest surface's
            // reflected light, tending to open sky over several metres.
            void Line(int index,int step,int count,float weight)
            {
                Vector3 value=Vector3.one;
                for(int i=0;i<count;i++,index+=step)
                {
                    light[index]+=value*weight;
                    value=matter[index]!=0 ? flux[index] : Vector3.Lerp(value,Vector3.one,.142f);
                }
            }
            for(int z=0;z<Z;z++)
            {
                for(int y=0;y<Y;y++)
                {
                    int at=z*Slice+y*X;
                    Line(at,1,X,.14f);
                    Line(at+X-1,-1,X,.14f);
                }
                for(int x=0;x<X;x++)
                {
                    int at=z*Slice+x;
                    Line(at,X,Y,.10f);
                    Line(at+(Y-1)*X,-X,Y,.34f);
                }
            }
            for(int i=0;i<Slice;i++)
            {
                Line(i,Slice,Z,.14f);
                Line(i+(Z-1)*Slice,-Slice,Z,.14f);
            }
            // Separable tent filter with a one-cell radius. Keep the boundary
            // open so the contribution tends to neutral at the edge of the map.
            var temp=new Vector3[Count];
            foreach(int d in new[]{1,X,Slice})
            {
                for(int z=0;z<Z;z++)
                for(int y=0;y<Y;y++)
                for(int x=0;x<X;x++)
                {
                    int i=x+y*X+z*Slice;
                    temp[i]=x==0||x==X-1||y==0||y==Y-1||z==0||z==Z-1
                        ? Vector3.one : (light[i-d]+2*light[i]+light[i+d])*.25f;
                }
                (light,temp)=(temp,light);
            }
            int sheltered=0;
            for(int i=0;i<Count;i++)
            {
                var v=light[i];
                if(v.y<.85f) sheltered++;
                pixels[i]=new Color(.5f*v.x,.5f*v.y,.5f*v.z,1);
            }
            var field=new Texture3D(X,Y,Z,TextureFormat.RGBA32,false) {
                name="Garden indirect light", filterMode=FilterMode.Bilinear, wrapMode=TextureWrapMode.Clamp };
            field.SetPixels32(pixels);
            field.Apply(false,true);
            var material=new Material(template) { name=template.name };
            material.SetTexture("_Bounce",field);
            material.SetVector("_Origin",Origin);
            material.SetVector("_InvSize",new Vector4(1/(X*Cell),1/(Y*Cell),1/(Z*Cell),0));
            Debug.Log($"[C8 light] {contributors} fixed elements, {sheltered} sheltered cells of {Count}");
            return material;
        }

        void Illuminate(Vector3 sun,Color tint)
        {
            var key=new Vector3(tint.r,tint.g,tint.b);
            for(int z=0;z<Z;z++)
            for(int y=0;y<Y;y++)
            for(int x=0;x<X;x++)
            {
                int i=x+y*X+z*Slice;
                if(matter[i]==0) continue;
                float energy=1;
                for(int k=2;k<=24;k++)
                {
                    int u=x+RoundToInt(sun.x*k), v=y+RoundToInt(sun.y*k), w=z+RoundToInt(sun.z*k);
                    if(u<0 || u>=X || v<0 || v>=Y || w<0 || w>=Z) break;
                    if(matter[u+X*v+Slice*w]==0) continue;
                    energy=.12f;
                    break;
                }
                flux[i]=new Vector3(.27f,.30f,.35f)+
                    Vector3.Scale(Albedo[matter[i]],Vector3.one*.45f+key*(.74f*energy));
            }
        }
    }
}
