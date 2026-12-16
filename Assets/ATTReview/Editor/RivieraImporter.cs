using System.IO;
using System.IO.Compression;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
namespace ATT {
    // Tools/C9Riviera outputs world metre geometry and a linear shore distance / height map.
    [ScriptedImporter(1,"headland")]
    public sealed class RivieraImporter:ScriptedImporter {
        public override void OnImportAsset(AssetImportContext context){
            using var file=File.OpenRead(context.assetPath);
            using var packed=new GZipStream(file,CompressionMode.Decompress);
            using var r=new BinaryReader(packed);
            int count=r.ReadInt32();
            if(count<1||count>500000)throw new InvalidDataException("Headland quad count");
            var pos=new Vector3[4*count];
            var normals=new Vector3[4*count];
            var colors=new Color32[4*count];
            var light=new Vector2[4*count];
            var indices=new int[6*count];
            Vector3 ReadV()=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            for(int i=0;i<count;i++){
                int q=i*4;
                for(int k=0;k<4;k++)pos[q+k]=ReadV();
                var normal=ReadV();
                int v=r.ReadInt32();
                var color=new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,(byte)(v>>24));
                for(int k=0;k<4;k++){
                    normals[q+k]=normal;
                    colors[q+k]=color;
                    light[q+k]=new Vector2(r.ReadByte()/255f,r.ReadByte()/255f);
                }
                int j=i*6;
                indices[j]=q;indices[j+1]=q+1;indices[j+2]=q+2;
                indices[j+3]=q;indices[j+4]=q+2;indices[j+5]=q+3;
            }
            var mesh=new Mesh{name="Western shore",indexFormat=IndexFormat.UInt32,vertices=pos,normals=normals,colors32=colors,uv=light,triangles=indices};
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            const int side=1024;
            var map=new Texture2D(side,side,TextureFormat.RG16,false,true){
                name="Intertidal shelf",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            var bytes=r.ReadBytes(side*side*2);
            if(bytes.Length!=side*side*2||packed.ReadByte()!=-1)throw new InvalidDataException("Shore map size");
            map.LoadRawTextureData(bytes);
            map.Apply(false,true);
            context.AddObjectToAsset("land",mesh);
            context.AddObjectToAsset("shelf",map);
            context.SetMainObject(mesh);
        }
    }
}
