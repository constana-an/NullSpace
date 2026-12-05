using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>Fits a Blender face to the exact existing board extent, preserving the live text stack and its parent.</summary>
    static class ChapterBoardSurface
    {
        public static bool Fit(Transform board,string model,Func<Material,int,Material> remap)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath("WayfindingAndArtV2/"+model));
            var sf=asset!=null?asset.GetComponentInChildren<MeshFilter>(true):null;
            var sr=sf!=null?sf.GetComponent<MeshRenderer>():null;
            var mf=board.GetComponent<MeshFilter>();var mr=board.GetComponent<MeshRenderer>();
            if(sf==null || sf.sharedMesh==null || sr==null || mf==null || mr==null) return false;
            Bounds b=sf.sharedMesh.bounds;
            if(b.size.x<.05f || b.size.y<.05f || b.size.z<.001f) return false;
            Vector3 q=board.localScale;
            if(q.x<=0f || q.y<=0f || q.z<=0f) return false;
            Vector3 sc=new Vector3(q.x/b.size.x,q.y/b.size.y,q.z/b.size.z);
            board.localScale=sc;
            board.localPosition-=Vector3.Scale(b.center,sc);
            mf.sharedMesh=sf.sharedMesh;
            mr.sharedMaterials=sr.sharedMaterials.Select(remap).ToArray();
            mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return true;
        }
    }
}
