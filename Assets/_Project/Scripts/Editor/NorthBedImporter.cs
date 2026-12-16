using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace NullSpace.EditorTools
{
    [ScriptedImporter(2, "arcadebed")]
    public sealed class NorthBedImporter : ScriptedImporter
    {
        internal const string Bridge = "SM_PS_North_High_Arcade";
        internal const string Tower = "SM_PS_Tower_Landings_And_Stairs";
        internal const string TowerSource = ParadoxWalkLookdev.Folder + "/InteriorLighting/" + Tower + "_Lightmap.asset";

        [System.Serializable]
        class Survey
        {
            public CourtBedImporter.Stone[] bridge, tower;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            const string source = ParadoxWalkLookdev.Folder + "/ParadoxV103_Lookdev.fbx";
            ctx.DependsOnArtifact(source);
            ctx.DependsOnArtifact(TowerSource);
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(source).transform;
            var survey = JsonUtility.FromJson<Survey>(File.ReadAllText(ctx.assetPath));
            if (survey.bridge.Length != 235 || survey.tower.Length != 205)
                throw new InvalidDataException("Unexpected north arcade survey");
            var bridge = CourtBedImporter.Cut(root.Find(Bridge), survey.bridge, 0);
            bridge.name = "North bed";
            // Keep UV2, vertex order and the lightmap binding on all untouched tower surfaces.
            var mapped = AssetDatabase.LoadAssetAtPath<Mesh>(TowerSource);
            if (!mapped || mapped.uv2.Length != mapped.vertexCount) throw new InvalidDataException(TowerSource);
            var tower = CourtBedImporter.Cut(root.Find(Tower), survey.tower, 0, mapped);
            tower.name = "Tower bed";
            ctx.AddObjectToAsset("bridge", bridge);
            ctx.AddObjectToAsset("tower", tower);
            ctx.SetMainObject(bridge);
        }
    }
}
