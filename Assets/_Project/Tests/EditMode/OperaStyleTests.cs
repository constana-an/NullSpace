using System.Collections.Generic;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Chapter 7 Opera_v1 (Architecture/C7_Opera_Compiled_Contract.md): registration and the quiet Greybox
    /// fallback. The compiled rooms themselves are checked by the generated scene (collision fingerprint, verify).</summary>
    public class OperaStyleTests
    {
        [Test]
        public void OperaStreetDressing_TwoPaintedMeshesOutsideTheWalkingRoute()
        {
            var source = Resources.Load<GameObject>("OperaBoxOffice");
            var shader = Resources.Load<Shader>("SHD_OperaBoxOffice");
            Assert.IsNotNull(source);
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var placed = Object.Instantiate(source);
            try
            {
                Assert.IsEmpty(placed.GetComponentsInChildren<Collider>(true));
                Assert.IsEmpty(placed.GetComponentsInChildren<Light>(true));
                Assert.IsEmpty(placed.GetComponentsInChildren<Camera>(true));
                var parts = placed.GetComponentsInChildren<MeshRenderer>(true);
                Assert.AreEqual(2, parts.Length, "Street and basin must cull separately");
                long triangles = 0;
                foreach (var part in parts)
                {
                    var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, mesh.subMeshCount);
                    Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color));
                    triangles += mesh.GetIndexCount(0) / 3;
                }
                Assert.LessOrEqual(triangles, 5000);
                var window = parts.Single(p => p.name == "Lyre").bounds;
                Assert.That(window.max.x, Is.LessThan(0f));
                Assert.That(window.min.z, Is.GreaterThan(16f));
                Assert.That(window.max.z, Is.LessThan(21f));
                var lamps = parts.Single(p => p.name == "Spillway lamps").bounds;
                Assert.Greater(lamps.min.y, 3.8f);
                Assert.That(lamps.max.z, Is.InRange(-10f, -9f));
            }
            finally { Object.DestroyImmediate(placed); }
        }

        [TestCase("M_PS_LimestonePale")]
        [TestCase("M_PS_StreetBrickA")]
        [TestCase("CourtHoned_M_PS_WetPaving")]
        public void CampaignStone_KeepsPackedMapsAndDepthPasses(string finish)
        {
            const string folder = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/Materials/";
            var source = AssetDatabase.LoadAssetAtPath<Material>(folder + finish + ".mat");
            var shader = Resources.Load<Shader>("SHD_OperaMasonry");
            Assert.IsNotNull(source);
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
            var copy = new Material(source) { shader = shader };
            try
            {
                foreach (string map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                {
                    Assert.IsNotNull(source.GetTexture(map), map);
                    Assert.AreEqual(source.GetTexture(map), copy.GetTexture(map), map);
                }
                // A batch EditMode run may not have rendered a camera yet. Check the
                // imported first subshader directly, before any runtime fallback choice.
                var stone = ShaderUtil.GetShaderData(shader).GetSerializedSubshader(0);
                Assert.IsNotNull(stone);
                var names = Enumerable.Range(0, stone.PassCount).Select(i => stone.GetPass(i).Name).ToArray();
                CollectionAssert.IsSubsetOf(new[] { "CourtForward", "ShadowCaster", "DepthOnly", "DepthNormals" }, names);
                Assert.AreEqual("Universal Render Pipeline/Lit", source.shader.name);
            }
            finally { Object.DestroyImmediate(copy); }
        }

        [Test]
        public void ChandelierPool_DefaultsToOffOutsideFoyer()
        {
            var shader = Shader.Find(OperaLevelStyle.ShellShader);
            Assert.IsNotNull(shader);
            var material = new Material(shader);
            try
            {
                Assert.IsTrue(material.HasProperty("_FoyerOrigin"));
                Assert.AreEqual(0f, material.GetVector("_FoyerOrigin").w);
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void OperaMasks_KeepMetalAndOcclusionExceptionsAndRouteSmoothnessToBc4()
        {
            const string root = "Assets/_Project/Art/Chapter7/OperaKit";
            int packed = 0, exceptions = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("_Mask.png", System.StringComparison.Ordinal)) continue;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var desktop = importer.GetPlatformTextureSettings("Standalone");
                string file = System.IO.Path.GetFileName(path);
                if (file == "T_C7_m2b_FollowSpot_Mask.png" || file == "T_m2aud_Limestone_Mask.png")
                {
                    Assert.AreEqual(TextureImporterSwizzle.R, importer.swizzleR, path);
                    Assert.IsFalse(desktop.overridden && desktop.format == TextureImporterFormat.BC4, path);
                    ++exceptions;
                    continue;
                }

                Assert.AreEqual(TextureImporterSwizzle.A, importer.swizzleR, path);
                Assert.IsTrue(desktop.overridden, path);
                Assert.AreEqual(TextureImporterFormat.BC4, desktop.format, path);
                Assert.AreEqual(2048, desktop.maxTextureSize, path);
                Assert.IsTrue(importer.mipmapEnabled, path);
                Assert.IsFalse(importer.sRGBTexture, path);
                ++packed;
            }
            Assert.AreEqual(22, packed);
            Assert.AreEqual(2, exceptions);
        }

        [Test]
        public void WetStreet_CapsOnlyTheReflectedImageAndTracksWindowSize()
        {
            var pane = new GameObject("Wet street");
            try
            {
                var mirror = pane.AddComponent<PlanarMirror>();
                mirror.ResolutionScale = .45f;
                Assert.AreEqual(new Vector2Int(1296, 839), mirror.TextureSize(2880, 1864));
                mirror.MaxTextureHeight = 486;
                Assert.AreEqual(new Vector2Int(864, 486), mirror.TextureSize(1920, 1080));
                Assert.AreEqual(new Vector2Int(751, 486), mirror.TextureSize(2880, 1864));
                Assert.AreEqual(new Vector2Int(576, 324), mirror.TextureSize(1280, 720));
            }
            finally { Object.DestroyImmediate(pane); }
        }

        [Test]
        public void Sanctuary_KeepsBothOcclusionResolutionsInTheExpectedSlots()
        {
            const string path = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/SanctuaryPipeline.asset";
            var pipeline = AssetDatabase.LoadMainAssetAtPath(path);
            var renderers = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            for (int i = 0; i < 2; ++i)
            {
                var data = renderers.GetArrayElementAtIndex(i).objectReferenceValue;
                var features = new SerializedObject(data).FindProperty("m_RendererFeatures");
                var ao = new SerializedObject(features.GetArrayElementAtIndex(0).objectReferenceValue);
                Assert.AreEqual("ScreenSpaceAmbientOcclusion", ao.targetObject.name);
                Assert.IsTrue(ao.FindProperty("m_Active").boolValue);
                var settings = ao.FindProperty("m_Settings");
                Assert.AreEqual(i == 1, settings.FindPropertyRelative("Downsample").boolValue);
            }
        }

        [Test]
        public void ChapterSevenUsesOperaStyle()
        {
            Assert.That(LevelStyleResolver.StyleNames, Does.Contain(OperaLevelStyle.StyleName));
            Assert.That(LevelStyleResolver.StyleNameFor("Level_C7_Opera"), Is.EqualTo(OperaLevelStyle.StyleName));
        }

        [Test]
        public void NeverCompiledRoomIsQuietGreybox()
        {
            bool ok = OperaCompiledRoom.TryLoad("Level_C7_Opera", "Room_DOES_NOT_EXIST", new Dictionary<string, string>(), null,
                out OperaCompiledRoom room, out string why);
            Assert.That(ok, Is.False);
            Assert.That(room, Is.Null);
            Assert.That(why, Is.Null, "a room that was never compiled stays Greybox without a warning");
        }

        [Test]
        public void ReplacesShellButNotGameplayRenderers()
        {
            var root = new GameObject("RoomRoot");
            try
            {
                Renderer Make(string name, Transform parent)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(go.GetComponent<Collider>());
                    go.name = name;
                    go.transform.SetParent(parent, false);
                    return go.GetComponent<Renderer>();
                }
                var geometry = new GameObject("Geometry").transform;
                geometry.SetParent(root.transform, false);
                Assert.That(OperaLevelStyle.Replaced(Make("Wall_North", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Floor", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Ceiling", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Lamp", geometry)), Is.True);
                Assert.That(OperaLevelStyle.Replaced(Make("Window_East_0_Frame", geometry)), Is.False, "window frames are restyled, not hidden");
                Assert.That(OperaLevelStyle.Replaced(Make("Window_East_0_Glass", geometry)), Is.False);
                Assert.That(OperaLevelStyle.Replaced(Make("Membrane_Socket_A_01", geometry)), Is.False);
                Assert.That(OperaLevelStyle.Replaced(Make("SensorEmblem_X", geometry)), Is.False);
                var indicator = new GameObject("Power").transform;
                indicator.SetParent(root.transform, false);
                Assert.That(OperaLevelStyle.Replaced(Make("Lamp", indicator)), Is.False, "a gameplay power lamp is not the room lamp");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
