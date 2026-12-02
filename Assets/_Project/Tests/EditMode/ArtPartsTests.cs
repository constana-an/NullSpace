using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Data/Styles/ArtParts.json: every hand-made part points at a real level, room and model, and the model
    /// brings no collider (presentation contract). Placement itself is checked in the generated scenes.</summary>
    public class ArtPartsTests
    {
        [Test]
        public void Manifest_EntriesResolve()
        {
            ArtParts.Manifest manifest = ArtParts.Load();
            Assert.That(manifest.parts, Is.Not.Empty);
            foreach (ArtParts.Entry e in manifest.parts)
            {
                string json = $"{LevelSceneGenerator.LevelsFolder}/{e.levelId}.json";
                Assert.That(File.Exists(json), $"{e.model}: no level {e.levelId}");
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(json));
                Assert.That(level.rooms.Any(r => r.roomId == e.roomId), $"{e.levelId}: no room {e.roomId} for {e.model}");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(e.model));
                Assert.That(model, Is.Not.Null, $"missing {ArtParts.ModelPath(e.model)}");
                Assert.That(model.GetComponentsInChildren<Collider>(true), Is.Empty, $"{e.model} has a collider");
                Assert.That(model.GetComponentsInChildren<MeshRenderer>(true), Is.Not.Empty, $"{e.model} has no mesh");
            }
        }

        [Test]
        public void Swaps_ModelsResolve()
        {
            foreach (ArtParts.Swap sw in ArtParts.Load().swaps)
            {
                Assert.That(sw.style, Is.Not.Empty);
                Assert.That(sw.replace, Is.Not.Empty, $"{sw.model}: swap needs a renderer prefix");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(sw.model));
                Assert.That(model, Is.Not.Null, $"missing {ArtParts.ModelPath(sw.model)}");
                Assert.That(model.GetComponentsInChildren<Collider>(true), Is.Empty, $"{sw.model} has a collider");
            }
        }

        [Test]
        public void Models_KeepNamedSubMeshes()
        {
            // runtime presentation finds these by name (plate light strip, shaft light bar, 304 cue rim)
            (string model, string child)[] expected =
            {
                ("SM_Cargo_SorterPressureTray_080", "PlateLightStrip"),
                ("SM_School_ShaftLightBox_3F", "LightBarDiffuser"),
                ("SM_School_304HighWindow_Frame", "HighWindowCueRim"),
            };
            foreach (var (model, child) in expected)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(model));
                Assert.That(go, Is.Not.Null, model);
                Assert.That(go.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == child), $"{model} lost sub-mesh {child}");
            }
        }
    }
}
