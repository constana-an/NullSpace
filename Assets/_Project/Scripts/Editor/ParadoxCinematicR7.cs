using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace NullSpace.EditorTools
{
    /// <summary>Approved bell and exposed stair court. Render-only; use the canonical campaign scene.</summary>
    public static class ParadoxCinematicR7
    {
        public const string Folder = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/CinematicR7";
        public const string GroupName = "Cinematic tower: belfry and exposed stair court";
        const string Art = "Assets/_Project/Art/ParadoxSanctuary/V10_3";
        const string GalleryMat = Art+"/Lookdev/Materials/NorthGallery.mat";
        const string OriginalBronze = Art+"/Materials/M_PS_Bronze.mat";

        static readonly (string node,string asset)[] renderPieces = {
            ("SM_PS_V3_Tower_Crown_Belfry","RetainedCrown"),
            ("TowerCrown","RetainedFittings"),
            ("SM_PS_Tower_Shaft_Masonry_And_Stone_Cornice","ShaftSkyOpen"),
            ("TowerSunset","InnerFriezeOpen"),
            ("SM_PS_Tower_Landings_And_Stairs","SkySoffitOpen"),
            ("Tower distant east ashlar","AshlarSkyOpen"),
            ("Tower recessed mortar bed","MortarSkyOpen")
        };
        static readonly string[] fixtures = {"BelfryHigh","BellVoice","BellCrossBeam","StairFacadeTerrace"};

        static T Require<T>(string path) where T:Object
        {
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            return asset?asset:throw new FileNotFoundException(path);
        }

        static Transform Root(Scene scene)=>scene.GetRootGameObjects().Single(go=>go.name=="Paradox Sanctuary V10.3").transform;
        static MeshFilter Find(Transform root,string name)=>root.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name==name);
        static string MeshAsset(string name)=>Folder+"/"+name+".asset";

        static string Identity(Object item)
        {
            if (!item) return "-";
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item,out string guid,out long local))
                throw new InvalidOperationException("Expected persistent collision mesh "+item.name);
            return $"{guid}:{local}";
        }

        static string TransformPath(Transform parent,Transform current)
        {
            var s=new Stack<string>();
            for(var t=current;t&&t!=parent;t=t.parent)
                s.Push(t.name+":"+t.GetSiblingIndex());
            return string.Join("/",s);
        }

        static string[] Collisions(Transform root)=>root.GetComponentsInChildren<Collider>(true)
            .Select(c=>$"{TransformPath(root,c.transform)}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|"+
               $"{c.transform.localToWorldMatrix.ToString("G9")}|{c.gameObject.layer}|"+
               (c is MeshCollider m?$"{Identity(m.sharedMesh)}:{m.convex}":
                c is BoxCollider b?$"{b.center.ToString("G9")}:{b.size.ToString("G9")}":c.bounds.ToString("G9")))
            .OrderBy(s=>s,StringComparer.Ordinal).ToArray();

        static void Assign(MeshFilter f,Mesh mesh)
        {
            if(f.sharedMesh==mesh)return;
            f.sharedMesh=mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(f);
        }

        internal static void Apply(Transform root)
        {
            var before=Collisions(root);
            foreach(var piece in renderPieces)Assign(Find(root,piece.node),Require<Mesh>(MeshAsset(piece.asset)));
            var oldBells=root.Find("ParadoxV103/SM_PS_V3_Tower_Belfry_Bells_And_Sconces").GetComponent<MeshRenderer>();
            if(oldBells.enabled)
            {
                oldBells.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(oldBells);
            }

            var group=root.Find(GroupName);
            if(!group)
            {
                group=new GameObject(GroupName).transform;
                group.SetParent(root,false);
            }
            var stone=Require<Material>(GalleryMat);
            var bronze=Require<Material>(Folder+"/Bell Bronze.mat");
            foreach(string name in fixtures)
            {
                var source=Require<GameObject>($"{Folder}/{name}.fbx").GetComponentInChildren<MeshFilter>();
                var node=group.Find(name);
                if(!node)
                {
                    node=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    node.SetParent(group,false);
                }
                node.localPosition=source.transform.position;
                node.localRotation=source.transform.rotation;
                node.localScale=source.transform.lossyScale;
                node.GetComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                var renderer=node.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=name=="BellVoice"?bronze:stone;
                if(name=="StairFacadeTerrace")
                {
                    Bounds b=renderer.bounds;
                    if(b.min.y<12.85f||b.max.y>19.83f||b.min.x<-14.06f||b.max.x>-11.44f||
                        b.min.z<-46.72f||b.max.z>-36.44f)
                        throw new InvalidOperationException("The approved shell would invade an existing route: "+b);
                }
            }
            if(group.GetComponentsInChildren<Collider>(true).Length!=0 || before.Length!=66 || !before.SequenceEqual(Collisions(root)))
                throw new InvalidOperationException("R7 must not move, replace or introduce collision.");
            Debug.Log($"[Paradox Cinematic R7] saved composition uses {fixtures.Length} foreground objects; {before.Length} collider identities unchanged.");
        }

        static void Save(Object obj,string path)
        {
            var old=AssetDatabase.LoadMainAssetAtPath(path);
            if(old)
            {
                EditorUtility.CopySerialized(obj,old);
                EditorUtility.SetDirty(old);
                Object.DestroyImmediate(obj);
            }
            else AssetDatabase.CreateAsset(obj,path);
        }

        static Mesh AwayFromBelfry(MeshFilter filter,Func<Vector3,bool> contains,string label,int minimum)
        {
            var src=filter.sharedMesh;
            var world=src.vertices.Select(filter.transform.TransformPoint).ToArray();
            var copy=Object.Instantiate(src);
            copy.name=label;
            int removed=0;
            for(int n=0;n<src.subMeshCount;n++)
            {
                var idx=src.GetIndices(n);
                var keep=new List<int>(idx.Length);
                for(int j=0;j<idx.Length;j+=3)
                {
                    int a=idx[j],b=idx[j+1],c=idx[j+2];
                    if(contains(world[a])&&contains(world[b])&&contains(world[c]))removed++;
                    else{keep.Add(a);keep.Add(b);keep.Add(c);}
                }
                copy.SetIndices(keep,MeshTopology.Triangles,n,false);
            }
            if(removed<minimum)throw new InvalidOperationException($"Unexpected ceiling survey {label}: {removed}.");
            Debug.Log($"[Paradox Cinematic R7] {label}: original chamber triangles removed {removed}.");
            return copy;
        }

        static Mesh Clip(MeshFilter f,Vector3 lo,Vector3 hi,string asset,int min,Mesh input=null)
        {
            var m=ParadoxCinematicR7MeshClipper.Outside(input?input:f.sharedMesh,f.transform,lo,hi,asset,out int cut,out int omitted);
            if(cut+omitted<min)throw new InvalidOperationException($"{asset}: {cut} clipped, {omitted} removed.");
            Debug.Log($"[Paradox Cinematic R7] {asset}: {cut} split, {omitted} interior.");
            return m;
        }

        static void ModelRenders(Transform root)
        {
            var pieces=new List<(string label,Mesh value)>();
            pieces.Add(("RetainedCrown",AwayFromBelfry(Find(root,"SM_PS_V3_Tower_Crown_Belfry"),p=>
                p.x>=-6.484f&&p.x<=4.250f&&p.y>=19.913f&&p.y<=25.03f&&p.z>=-31.825f&&p.z<=-27.207f,"RetainedCrown",500)));
            pieces.Add(("RetainedFittings",AwayFromBelfry(Find(root,"TowerCrown"),p=>
                p.x>=-6.60f&&p.x<=4.28f&&p.y>=20.185f&&p.y<=25.04f&&p.z>=-31.886f&&p.z<=-27.175f,"RetainedFittings",210)));

            var shaft=Find(root,"SM_PS_Tower_Shaft_Masonry_And_Stone_Cornice");
            var west=Clip(shaft,new Vector3(-13.345f,12.91f,-46.68f),new Vector3(-11.95f,19.749f,-36.49f),"ShaftOpen",390);
            pieces.Add(("ShaftSkyOpen",Clip(shaft,new Vector3(-13.351f,19.313f,-44.759f),
                new Vector3(-11.43f,20.34f,-38.812f),"ShaftSkyOpen",12,west)));
            Object.DestroyImmediate(west);
            pieces.Add(("InnerFriezeOpen",Clip(Find(root,"TowerSunset"),new Vector3(-13.35f,16.458f,-46.68f),
                new Vector3(-11.28f,19.90f,-36.49f),"InnerFriezeOpen",70)));
            pieces.Add(("SkySoffitOpen",Clip(Find(root,"SM_PS_Tower_Landings_And_Stairs"),new Vector3(-13.405f,19.375f,-44.755f),
                new Vector3(-7.20f,20.30f,-38.82f),"SkySoffitOpen",10)));
            foreach(var item in new[]{("Tower distant east ashlar","Ashlar"),("Tower recessed mortar bed","Mortar")})
            {
                var f=Find(root,item.Item1);
                var cut=Clip(f,new Vector3(-13.166f,12.909f,-46.68f),new Vector3(-12.010f,19.749f,-36.49f),item.Item2+"Open",6);
                var label=item.Item2+"SkyOpen";
                pieces.Add((label,Clip(f,new Vector3(-13.166f,19.310f,-44.759f),new Vector3(-12.010f,20.34f,-38.812f),label,2,cut)));
                Object.DestroyImmediate(cut);
            }
            foreach(var p in pieces)Save(p.value,MeshAsset(p.label));

            var bronze=new Material(Require<Material>(OriginalBronze)){name="Bell – rubbed bronze"};
            if(bronze.HasProperty("_Metallic"))bronze.SetFloat("_Metallic",.41f);
            if(bronze.HasProperty("_Smoothness"))bronze.SetFloat("_Smoothness",.365f);
            var pigment=new Color(.668f,.459f,.302f,1);
            if(bronze.HasProperty("_BaseColor"))bronze.SetColor("_BaseColor",pigment);
            if(bronze.HasProperty("_Color"))bronze.SetColor("_Color",pigment);
            Save(bronze,Folder+"/Bell Bronze.mat");
            AssetDatabase.SaveAssets();
        }

        /// <summary>Render nodes whose mesh is not the approved R7 cut (empty when the composition is intact).</summary>
        public static string[] MissingCuts(Scene scene)
        {
            var root=Root(scene);
            return renderPieces.Where(p=>AssetDatabase.GetAssetPath(Find(root,p.node).sharedMesh)!=MeshAsset(p.asset))
                .Select(p=>p.node).ToArray();
        }

        /// <summary>Runs the campaign lamp update (as UpdateCampaign and the opera review build do) without saving.</summary>
        public static void RunCampaignLampUpdate(Scene scene)=>ParadoxArcadeLamp.PlaceCampaign(scene);

        [MenuItem("NULL SPACE/Levels/Install approved R7 sanctuary art")]
        public static void Install()
        {
            var scene=SceneManager.GetSceneByPath(ParadoxCampaignScene.Path);
            if(scene.IsValid()&&scene.isDirty)throw new InvalidOperationException("Save the campaign before applying the approved composition.");
            if(!scene.IsValid())scene=EditorSceneManager.OpenScene(ParadoxCampaignScene.Path);
            var root=Root(scene);
            if(!root.Find(GroupName))ModelRenders(root);
            Apply(root);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(ParadoxCampaignScene.Path);
            AssetDatabase.SaveAssets();
        }
    }
}
