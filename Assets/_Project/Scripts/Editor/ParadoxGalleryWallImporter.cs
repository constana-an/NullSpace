using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    // Sort only the nineteen surveyed visible stones into finish slots. The baked source,
    // positions, normals, UV2, original triangle winding and all collision meshes stay intact.
    [ScriptedImporter(2, "gallerywall")]
    public sealed class ParadoxGalleryWallImporter : ScriptedImporter
    {
        const string ObjectName = "SM_PS_V2_Tower_Machinery_Gallery_And_Soffits";
        const string Lookdev = ParadoxWalkLookdev.Folder;
        const string SourceModel = Lookdev + "/ParadoxV103_Lookdev.fbx";
        const string Baked = Lookdev + "/InteriorLighting/" + ObjectName + "_Lightmap.asset";
        const string Variant = Lookdev + "/TowerGallery.gallerywall";
        static readonly string[] StoneNames =
        {
            "M_PS_BlueBasaltDoorway", "M_PS_LimestoneCool", "M_PS_LimestoneGrey"
        };
        const string FinishName = "TowerGallery_Quiet";

        [Serializable]
        class Survey
        {
            public Vector3 min, max;
            public int[] slots, triangles;
            public bool reuseGrey;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnArtifact(SourceModel);
            ctx.DependsOnArtifact(Baked);
            var survey = JsonUtility.FromJson<Survey>(File.ReadAllText(ctx.assetPath));
            if (survey.slots.Length != 3 || !survey.triangles.SequenceEqual(new[]{484,176,176}))
                throw new InvalidDataException("Unexpected tower gallery survey.");
            var author = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel).transform.Find(ObjectName);
            var baked = AssetDatabase.LoadAssetAtPath<Mesh>(Baked);
            if (!baked || baked.uv2.Length != baked.vertexCount || !author)
                throw new InvalidDataException("The tower gallery needs its original lightmapped source.");
            var world = baked.vertices.Select(author.TransformPoint).ToArray();
            bool InBay(int i)
            {
                Vector3 v = world[i];
                return v.x >= survey.min.x && v.y >= survey.min.y && v.z >= survey.min.z &&
                       v.x <= survey.max.x && v.y <= survey.max.y && v.z <= survey.max.z;
            }
            var render = Object.Instantiate(baked);
            render.name = "Tower Gallery Wall Finish";
            int slots = baked.subMeshCount;
            var groups = Enumerable.Range(0,slots).Select(i => baked.GetIndices(i).ToList()).ToList();
            var wall = new List<int>(survey.triangles.Sum()*3);
            for (int j = 0; j < survey.slots.Length; j++)
            {
                int slot = survey.slots[j];
                var indices = groups[slot];
                var main = new List<int>(indices.Count);
                int previous = wall.Count;
                for (int i = 0; i < indices.Count; i += 3)
                {
                    int a = indices[i], b = indices[i+1], c = indices[i+2];
                    var group = InBay(a) && InBay(b) && InBay(c) ? wall : main;
                    group.Add(a); group.Add(b); group.Add(c);
                }
                if (wall.Count-previous != survey.triangles[j]*3)
                    throw new InvalidDataException($"Gallery survey mismatch in slot {slot}: {(wall.Count-previous)/3} triangles");
                groups[slot] = main;
            }
            if (survey.reuseGrey) groups[survey.slots[2]].AddRange(wall);
            else groups.Add(wall);
            render.subMeshCount = groups.Count;
            for (int i = 0; i < groups.Count; i++)
                render.SetIndices(groups[i].ToArray(), MeshTopology.Triangles, i, false);
            ctx.AddObjectToAsset("wall", render);
            ctx.SetMainObject(render);
        }

        internal static void Apply(Transform sanctuary)
        {
            var node = sanctuary.Find("ParadoxV103/" + ObjectName);
            var filter = node.GetComponent<MeshFilter>();
            var renderer = node.GetComponent<MeshRenderer>();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Variant);
            var baked = AssetDatabase.LoadAssetAtPath<Mesh>(Baked);
            if (!mesh || !baked || (filter.sharedMesh != baked && filter.sharedMesh != mesh))
                throw new InvalidDataException("The gallery finish expected the baked tower wall.");
            var survey = JsonUtility.FromJson<Survey>(File.ReadAllText(Variant));
            int slots = baked.subMeshCount;
            var old = renderer.sharedMaterials.Take(slots).ToArray();
            if (!survey.slots.Select(i => old[i].name).SequenceEqual(StoneNames))
                throw new InvalidDataException("Gallery stone order differs from the surveyed renderer.");

            // Prefer the existing stone draw when composition allows it. The local muted
            // limestone variant is also a single slot, never three independent tile draws.
            if (survey.reuseGrey) renderer.sharedMaterials = old;
            else
            {
                var stone = old[survey.slots[1]];
                var path = $"{Lookdev}/Materials/{FinishName}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material = new Material(stone) { name = FinishName };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.CopyPropertiesFromMaterial(stone);
                Color color = stone.GetColor("_BaseColor") * new Color(.84f,.85f,.89f);
                material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color")) material.SetColor("_Color", color);
                material.SetFloat("_Smoothness", .24f);
                material.SetFloat("_BumpScale", .32f);
                EditorUtility.SetDirty(material);
                renderer.sharedMaterials = old.Concat(new[]{material}).ToArray();
            }
            filter.sharedMesh = mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
    }
}
