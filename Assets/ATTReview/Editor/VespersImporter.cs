using System.IO;
using System.IO.Compression;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace ATT {
    // Tools/C9Vespers emits a packed quad stream and linear visibility masks.
    [ScriptedImporter(1,"vespers")]
    public sealed class VespersImporter : ScriptedImporter {
        const int Side=2048;
        public override void OnImportAsset(AssetImportContext context){
            using var source=File.OpenRead(context.assetPath);
            using var gzip=new GZipStream(source,CompressionMode.Decompress);
            using var reader=new BinaryReader(gzip);
            Vector3 ReadPoint()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            int count=reader.ReadInt32();
            if(count<1||count>250000)throw new InvalidDataException("Arcade face count");
            var vertices=new Vector3[4*count];
            var normals=new Vector3[4*count];
            var colors=new Color32[4*count];
            var charts=new Vector2[4*count];
            var indices=new int[6*count];
            for(int i=0;i<count;i++){
                int start=i*4;
                for(int j=0;j<4;j++)vertices[start+j]=ReadPoint();
                var normal=ReadPoint();
                int rgb=reader.ReadInt32(),kind=reader.ReadInt32();
                var color=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,(byte)kind);
                int x=reader.ReadInt32(),y=reader.ReadInt32(),w=reader.ReadInt32(),h=reader.ReadInt32();
                for(int j=0;j<4;j++){
                    normals[start+j]=normal;colors[start+j]=color;
                    charts[start+j]=new Vector2(x+.5f+((j==1||j==2)?w-1:0),y+.5f+(j>=2?h-1:0))/Side;
                }
                int k=i*6;
                indices[k]=start;indices[k+1]=start+1;indices[k+2]=start+2;
                indices[k+3]=start;indices[k+4]=start+2;indices[k+5]=start+3;
            }
            var mesh=new Mesh{name="Arcade",indexFormat=IndexFormat.UInt32,vertices=vertices,
                normals=normals,colors32=colors,uv=charts,triangles=indices};
            mesh.RecalculateBounds();
            var light=new Texture2D(Side,Side,TextureFormat.RGBA32,false,true){
                name="Vespers Visibility",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            var pixels=reader.ReadBytes(Side*Side*4);
            if(pixels.Length!=Side*Side*4||gzip.ReadByte()!=-1)throw new InvalidDataException("Arcade atlas size");
            light.LoadRawTextureData(pixels);
            light.Apply(false,true);
            context.AddObjectToAsset("arcade",mesh);
            context.AddObjectToAsset("visibility",light);
            context.SetMainObject(mesh);
        }
    }
}
