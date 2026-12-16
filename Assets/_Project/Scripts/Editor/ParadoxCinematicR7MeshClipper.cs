using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>Render-only opening. Unaffected triangles keep original attributes and winding.
    /// At the six planes, interpolate the existing surface data. Collision meshes are never passed here.</summary>
    internal static class ParadoxCinematicR7MeshClipper
    {
        sealed class Surface
        {
            internal readonly List<Vector3> Pos, World, Normal;
            internal readonly List<Vector4> Tangent;
            internal readonly List<Color> Colors;
            internal readonly List<Vector4>[] UVs=new List<Vector4>[8];
            readonly bool normal,tangent,colored;

            internal Surface(Mesh src,Transform t)
            {
                Pos=new List<Vector3>(src.vertices);
                World=Pos.ConvertAll(t.TransformPoint);
                Normal=new List<Vector3>(src.normals);
                Tangent=new List<Vector4>(src.tangents);
                Colors=new List<Color>(src.colors);
                int n=Pos.Count;
                normal=Normal.Count==n; tangent=Tangent.Count==n; colored=Colors.Count==n;
                for(int i=0;i<8;i++)
                {
                    var uv=new List<Vector4>();
                    src.GetUVs(i,uv); if(uv.Count==n)UVs[i]=uv;
                }
            }

            internal int Interpolate(int a,int b,float ratio)
            {
                if(ratio<.000002f)return a;
                if(ratio>.999998f)return b;
                var i=Pos.Count;
                Pos.Add(Vector3.LerpUnclamped(Pos[a],Pos[b],ratio));
                World.Add(Vector3.LerpUnclamped(World[a],World[b],ratio));
                if(normal)Normal.Add(Vector3.LerpUnclamped(Normal[a],Normal[b],ratio).normalized);
                if(tangent)
                {
                    var q=Vector4.LerpUnclamped(Tangent[a],Tangent[b],ratio);
                    var v=new Vector3(q.x,q.y,q.z).normalized;
                    Tangent.Add(new Vector4(v.x,v.y,v.z,ratio<.5f?Tangent[a].w:Tangent[b].w));
                }
                if(colored)Colors.Add(Color.LerpUnclamped(Colors[a],Colors[b],ratio));
                foreach(var x in UVs)if(x!=null)x.Add(Vector4.LerpUnclamped(x[a],x[b],ratio));
                return i;
            }

            internal Mesh ToMesh(Mesh source,List<int>[] parts,string name)
            {
                var m=new Mesh{name=name,indexFormat=Pos.Count>65535?IndexFormat.UInt32:source.indexFormat};
                m.SetVertices(Pos);
                if(normal)m.SetNormals(Normal);
                if(tangent)m.SetTangents(Tangent);
                if(colored)m.SetColors(Colors);
                for(int i=0;i<8;i++)if(UVs[i]!=null)m.SetUVs(i,UVs[i]);
                m.subMeshCount=parts.Length;
                for(int i=0;i<parts.Length;i++)m.SetIndices(parts[i].ToArray(),MeshTopology.Triangles,i,false);
                m.bounds=source.bounds;
                return m;
            }
        }

        internal static Mesh Outside(MeshFilter filter,Vector3 min,Vector3 max,string label,out int clips,out int removed)
            =>Outside(filter.sharedMesh,filter.transform,min,max,label,out clips,out removed);

        internal static Mesh Outside(Mesh src,Transform frame,Vector3 min,Vector3 max,string label,out int clips,out int removed)
        {
            var s=new Surface(src,frame);
            var parts=new List<int>[src.subMeshCount];
            clips=removed=0;
            for(int part=0;part<src.subMeshCount;part++)
            {
                if(src.GetTopology(part)!=MeshTopology.Triangles)throw new InvalidOperationException(label);
                var idx=src.GetIndices(part);
                var result=new List<int>(idx.Length);
                for(int j=0;j<idx.Length;j+=3)
                {
                    var a=idx[j];var b=idx[j+1];var c=idx[j+2];
                    var A=s.World[a];var B=s.World[b];var C=s.World[c];
                    var lo=Vector3.Min(A,Vector3.Min(B,C));var hi=Vector3.Max(A,Vector3.Max(B,C));
                    if(lo.x>max.x||lo.y>max.y||lo.z>max.z||hi.x<min.x||hi.y<min.y||hi.z<min.z)
                    {result.Add(a);result.Add(b);result.Add(c);continue;}
                    if(lo.x>=min.x&&lo.y>=min.y&&lo.z>=min.z&&hi.x<=max.x&&hi.y<=max.y&&hi.z<=max.z)
                    {removed++;continue;}

                    var inner=new List<int>(8){a,b,c};
                    bool wasClipped=false;
                    for(int p=0;p<6&&inner.Count>=3;p++)
                    {
                        int axis=p/2;
                        bool isMin=(p&1)==0;
                        float limit=isMin?min[axis]:max[axis];
                        float Side(int i)=>(isMin?s.World[i][axis]-limit:limit-s.World[i][axis]);
                        var inside=new List<int>(9);
                        var outside=new List<int>(9);
                        for(int k=0;k<inner.Count;k++)
                        {
                            int e=inner[k],n=inner[(k+1)%inner.Count];
                            var d=Side(e);var nd=Side(n);
                            bool positive=d>=0,neighbour=nd>=0;
                            (positive?inside:outside).Add(e);
                            if(positive!=neighbour)
                            {
                                int mid=s.Interpolate(e,n,d/(d-nd));
                                inside.Add(mid);outside.Add(mid);wasClipped=true;
                            }
                        }
                        for(int k=1;k+1<outside.Count;k++)
                        {
                            int v=outside[0],w=outside[k],u=outside[k+1];
                            if(Vector3.Cross(s.Pos[w]-s.Pos[v],s.Pos[u]-s.Pos[v]).sqrMagnitude<1e-12f)continue;
                            result.Add(v);result.Add(w);result.Add(u);
                        }
                        inner=inside;
                    }
                    if(wasClipped)clips++;
                    else if(inner.Count>=3)removed++;
                }
                parts[part]=result;
            }
            return s.ToMesh(src,parts,label);
        }
    }
}
