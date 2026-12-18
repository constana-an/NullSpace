using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

static class ModelCityCargoStencil
{
    static readonly Dictionary<char,string> Face=new Dictionary<char,string>{
        {'A',"0E111F11111111"},{'B',"1E111E1111111E"},{'C',"0E11101010110E"},
        {'D',"1E11111111111E"},{'E',"1F101E1010101F"},{'F',"1F101E10101010"},
        {'G',"0E11101711110E"},{'H',"1111111F111111"},{'I',"0E04040404040E"},
        {'J',"0702020212120C"},{'K',"11121418141211"},{'L',"1010101010101F"},
        {'M',"111B1515111111"},{'N',"11191513111111"},{'O',"0E11111111110E"},
        {'P',"1E11111E101010"},{'Q',"0E11111115120D"},{'R',"1E11111E141211"},
        {'S',"0F10100E01011E"},{'T',"1F040404040404"},{'U',"1111111111110E"},
        {'V',"11111111110A04"},{'W',"1111111515150A"},{'X',"11110A040A1111"},
        {'Y',"11110A04040404"},{'Z',"1F01020408101F"},{'0',"0E11131519110E"},
        {'1',"040C040404040E"},{'2',"0E11010204081F"},{'3',"1E01010601011E"},
        {'4',"02060A121F0202"},{'5',"1F10101E01011E"},{'6',"0E10101E11110E"},
        {'7',"1F010204040404"},{'8',"0E11110E11110E"},{'9',"0E11110F01010E"},
        {'.',"00000000000606"},{':',"00060600060600"},{'/',"01010204081010"},{'>',"10080402040810"},
        {'-',"0000001F000000"}
    };
    public static void Put(string text,Transform g,float scale,int ordinal,Material mat)
    {
        var f="Assets/ModelCityQ09/Stencil_"+ordinal+".asset";
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(f);
        if(!mesh){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,f);}
        mesh.Clear();
        var v=new List<Vector3>();var idx=new List<int>();
        float cell=scale*.39f;
        for(int i=0;i<text.Length;i++)if(Face.TryGetValue(char.ToUpperInvariant(text[i]),out var row))
          for(int y=0;y<7;y++){
            int bits=Convert.ToInt32(row.Substring(2*y,2),16);
            for(int x=0;x<5;x++)if((bits&(1<<(4-x)))!=0){
                float u=(i*6+x-text.Length*3)*cell,w=(3-y)*cell,k=cell*.975f;int a=v.Count;
                v.Add(new Vector3(u,w,0));v.Add(new Vector3(u,w+k,0));v.Add(new Vector3(u+k,w+k,0));v.Add(new Vector3(u+k,w,0));
                idx.Add(a);idx.Add(a+1);idx.Add(a+2);idx.Add(a);idx.Add(a+2);idx.Add(a+3);
            }
          }
        mesh.SetVertices(v);mesh.SetTriangles(idx,0);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        g.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        var rr=g.gameObject.AddComponent<MeshRenderer>();rr.sharedMaterial=mat;rr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
