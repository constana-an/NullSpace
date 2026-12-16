using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    public static class ParadoxWalkFinish
    {
        const string Lookdev = ParadoxWalkLookdev.Folder;
        const string Model = Lookdev + "/WalkDetails.fbx";
        const string Materials = Lookdev + "/Materials/";

        static Material Existing(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(Materials + name + ".mat") ??
                AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/ParadoxSanctuary/V10_3/Materials/" + name + ".mat") ??
                throw new FileNotFoundException(name);
        }

        static Material Finish(string name, string shader)
        {
            var path = Materials + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var program = Shader.Find(shader) ?? throw new InvalidDataException(shader);
            if (!mat)
            {
                mat = new Material(program) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.shader != program)
                mat.shader = program;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Glazing(string name, Color color)
        {
            var mat = Finish(name, "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", color);
            return mat;
        }

        static Material RearMasonry()
        {
            var original = Existing("M_PS_StreetBrickB");
            var mat = Finish("OperaStreet_RearMasonry", original.shader.name);
            mat.CopyPropertiesFromMaterial(original);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/_Project/Art/Textures/Boullee/TEX_Boullee_Brick.png"));
            mat.SetTextureScale("_BaseMap", new Vector2(.84f, 1.36f));
            mat.SetColor("_BaseColor", new Color(.54f,.38f,.32f));
            mat.SetFloat("_Smoothness", .26f);
            return mat;
        }

        static Material DistantAshlar()
        {
            var original = Existing("M_PS_LimestoneCool");
            var mat = Finish("Tower_DistantAshlar", original.shader.name);
            mat.CopyPropertiesFromMaterial(original);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(
                Lookdev + "/TowerDistantAshlar.png"));
            mat.SetTextureScale("_BaseMap", new Vector2(.34f,.79f));
            var tint = original.GetColor("_BaseColor") * new Color(.88f,.86f,.81f);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_BumpScale", .19f);
            mat.SetFloat("_Smoothness", .11f);
            return mat;
        }

        static Material OverflowRill()
        {
            var material = Finish("Inspection_OverflowRill", "NullSpace/Paradox Walk/Water");
            material.SetFloat("_Mode", 5);
            return material;
        }

        /// <summary>Street-level details the player can walk up to: exact mesh colliders, so nothing is walked through
        /// (the opera front's water tables, plinths, piers and arch were missing: walk clip audit 2026-12-14).</summary>
        static readonly string[] Solid =
        {
            "Gate footing mortar bed", "Inspection cast feed bend",
            "Nave stair handrail", "Nave stair lower rail",
            "Service stair well invert", "Service stair trench grate",
            "Opera street foundation", "Opera foyer masonry", "Opera StreetVestibuleClosedDoors_GalleryWalnut",
            "Opera east water table", "Opera west water table", "Opera east plinth", "Opera west plinth",
            "Opera StreetArch_Ivory", "Opera StreetArchTrim_Brass", "Opera StreetArchTrim_Gold",
        };

        /// <summary>Adds the colliders; returns how many were new. Idempotent.</summary>
        internal static int SolidDetails(Transform details, bool record)
        {
            int added = 0;
            var parts = Solid.Select(details.Find).ToList();
            if (parts.Any(p => !p)) throw new InvalidDataException("Missing walk detail(s): " +
                string.Join(", ", Solid.Where(n => !details.Find(n))));
            parts.AddRange(details.Cast<Transform>().Where(t => t.name.StartsWith("Opera pier ", StringComparison.Ordinal)));
            foreach (var part in parts)
            {
                if (!part.TryGetComponent<MeshCollider>(out var collider))
                {
                    collider = part.gameObject.AddComponent<MeshCollider>();
                    added++;
                }
                collider.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
                if (record) PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            }
            return added;
        }

        /// <summary>The street's window sills and wall lamps stand proud of the structural collision mesh.</summary>
        internal static int SolidArt(Transform art, bool record)
        {
            var part = art.Find("SM_PS_Street_Bronze_Lamps_And_Windows")
                ?? throw new InvalidDataException("Missing SM_PS_Street_Bronze_Lamps_And_Windows");
            int added = 0;
            if (!part.TryGetComponent<MeshCollider>(out var collider))
            {
                collider = part.gameObject.AddComponent<MeshCollider>();
                added++;
            }
            collider.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            if (record) PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            return added;
        }

        static void MountDetails(Transform root)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model) ?? throw new FileNotFoundException(Model);
            var instance = root.Find("Walk details");
            if (!instance)
            {
                instance = ((GameObject)PrefabUtility.InstantiatePrefab(source, root)).transform;
                instance.name = "Walk details";
            }
            // Give accessible metalwork the same physical outline as the visible mesh.
            SolidDetails(instance, record: true);
            var slots = new Dictionary<string, Material> {
                ["ChannelStone"] = Existing("M_PS_LimestoneCool"),
                ["ChannelCoping"] = Existing("M_PS_LimestonePale"),
                ["Patina"] = Existing("M_PS_Verdigris"),
                ["HardwareBronze"] = Existing("M_PS_Bronze"),
                ["GaugeInlay"] = Existing("M_PS_V8_Warm_Route_Bronze"),
                ["ReturnGlass"] = Glazing("RoofReturn_HoneyGlass", new Color(.86f,.65f,.37f)),
                ["RearBrick"] = RearMasonry(),
                ["RearTrim"] = Existing("M_PS_LimestoneGrey"),
                ["ServiceGlass"] = Existing("M_PS_BlackenedIron"),
                ["RoofSlate"] = Existing("M_PS_V10_3_Quiet_Worn_Slate"),
                ["Foundation"] = Existing("M_PS_V10_1_Canyon_Split_Slate"),
                ["JointShadow"] = Existing("M_PS_MortarShadow"),
                ["RetainingStone"] = Existing("M_PS_LimestoneGrey"),
                ["FeedIron"] = Existing("M_PS_BlackenedIron"),
                ["OverflowRill"] = OverflowRill(),
                ["DistantAshlar"] = DistantAshlar(),
                ["LitGlass"] = Glazing("OperaWindow_Amber", new Color(.94f,.63f,.29f)),
                ["ShadedGlass"] = Glazing("OperaWindow_Shaded", new Color(.69f,.45f,.23f)),
                ["TideDeposit"] = Finish("Cistern_OldHighWater", "NullSpace/Paradox Walk/Tide Deposit")
            };
            Material Resolve(string name)
            {
                if (slots.TryGetValue(name, out var assigned)) return assigned;
                const string prefix = "Opera M_C7R_";
                if (!name.StartsWith(prefix, StringComparison.Ordinal))
                    throw new InvalidDataException("Missing scenic material binding: " + name);
                string originalName = name.Substring("Opera ".Length);
                var path = "Assets/_Project/Art/Chapter7/OperaReference/Materials/" + originalName + ".mat";
                return slots[name] = AssetDatabase.LoadAssetAtPath<Material>(path) ?? throw new FileNotFoundException(path);
            }
            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>())
            {
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
                var original = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                renderer.sharedMaterials = original.sharedMaterials.Select(m => Resolve(m.name)).ToArray();
                if (original.sharedMaterial.name == "DistantAshlar")
                {
                    // The physical tower is always present. The simplified east face only covers
                    // subpixel edges in distant views, while the openings and cornices remain geometric.
                    var go = renderer.gameObject;
                    GameObjectUtility.SetStaticEditorFlags(go, 0);
                    if (!go.TryGetComponent<LODGroup>(out var group))
                        group = go.AddComponent<LODGroup>();
                    group.fadeMode = LODFadeMode.CrossFade;
                    group.SetLODs(new[] {
                        new LOD(.89f, Array.Empty<Renderer>()) { fadeTransitionWidth = .14f },
                        new LOD(.001f, new Renderer[] {renderer})
                    });
                    group.RecalculateBounds();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                if (original.sharedMaterial.name is "TideDeposit" or "OverflowRill")
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        static void MountCisternReturnPlaque(Transform root, Transform art, Matrix4x4 basis)
        {
            // Reuse the lower cistern's lettering and bronze bracket at the head of its stair.
            // Turning the plate in its own plane points the cast arrow down to the cistern.
            var mount = root.Find("Cistern stair plaque");
            if (!mount)
            {
                mount = new GameObject("Cistern stair plaque").transform;
                mount.SetParent(root, false);
            }
            mount.localScale = Vector3.one;
            mount.SetPositionAndRotation(basis.MultiplyPoint3x4(new Vector3(30.69f,-6.873f,-2.33f)),
                Quaternion.identity);
            var normal = basis.MultiplyVector(Vector3.up).normalized;
            foreach (var name in new[] { "SM_PS_V9_B_Cistern_Plaque", "FT_PS_V9_B_Cistern_Mesh" })
            {
                var source = art.Find(name);
                var part = mount.Find(name);
                if (!part)
                {
                    part = UnityEngine.Object.Instantiate(source, mount, true);
                    part.name = name;
                }
                part.SetPositionAndRotation(source.position, source.rotation);
                // Keep the letters upright when the plate turns, and let probes light the copy.
                if (name.StartsWith("FT_", StringComparison.Ordinal))
                {
                    part.RotateAround(part.GetComponent<MeshRenderer>().bounds.center, normal, 180f);
                    part.position -= basis.MultiplyVector(new Vector3(.031f,0,0));
                }
                GameObjectUtility.SetStaticEditorFlags(part.gameObject, StaticEditorFlags.BatchingStatic);
            }
            mount.SetPositionAndRotation(basis.MultiplyPoint3x4(new Vector3(56.38f,.082f,9.14f)),
                Quaternion.AngleAxis(180f,normal));
            mount.localScale = Vector3.one * 1.20f;
        }

        static void DressCourtPaving(Transform art)
        {
            var floor = art.Find("SM_PS_Court_Terraces_And_Basin").GetComponent<MeshRenderer>();
            var slots = floor.sharedMaterials;
            for (int i = 0; i < slots.Length; ++i)
            {
                const string prefix = "CourtHoned_";
                var name = slots[i].name;
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                    name = name.Substring(prefix.Length);
                if (!name.StartsWith("M_PS_WetPaving", StringComparison.Ordinal))
                    continue;
                var original = Existing(name);
                var honed = Finish(prefix + name, original.shader.name);
                honed.CopyPropertiesFromMaterial(original);
                var tint = original.GetColor("_BaseColor") * .79f;
                tint.a = 1f;
                honed.SetColor("_BaseColor", tint);
                honed.SetFloat("_Smoothness", .48f);
                honed.SetFloat("_BumpScale", .82f);
                slots[i] = honed;
            }
            floor.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(floor);
        }

        static void DressNaveFloor(Transform art)
        {
            var floor = art.Find("SM_PS_V7_Nave_Old_Floor_Flagstones").GetComponent<MeshRenderer>();
            var slots = floor.sharedMaterials;
            var baseStone = Existing("M_PS_V7_Original_Floor_Neutral");
            const string prefix = "NaveHoned_";
            for (int i = 0; i < slots.Length; ++i)
            {
                var stone = slots[i].name;
                if (stone.StartsWith(prefix, StringComparison.Ordinal))
                    stone = stone.Substring(prefix.Length);
                var tint = stone switch {
                    "M_PS_V7_Original_Floor_Dark" => new Color(.69f,.71f,.72f),
                    "M_PS_V7_Original_Floor_Neutral" => new Color(.87f,.86f,.83f),
                    "M_PS_V7_Original_Floor_Pale" => new Color(1f,.98f,.91f),
                    _ => Color.clear
                };
                if (tint.a == 0f) continue;
                var honed = Finish(prefix + stone, baseStone.shader.name);
                honed.CopyPropertiesFromMaterial(baseStone);
                honed.SetColor("_BaseColor", tint);
                honed.SetFloat("_Smoothness", .29f);
                slots[i] = honed;
            }
            floor.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(floor);
        }

        static void SetTowerFinish(Transform art)
        {
            var tower = art.Find("SM_PS_Tower_Shaft_Masonry_And_Stone_Cornice").GetComponent<MeshRenderer>();
            var slots = tower.sharedMaterials;
            for (int i = 0; i < slots.Length; ++i)
            {
                const string prefix = "TowerMatt_";
                string stone = slots[i].name;
                if (stone.StartsWith(prefix, StringComparison.Ordinal))
                    stone = stone.Substring(prefix.Length);
                if (!stone.StartsWith("M_PS_Limestone", StringComparison.Ordinal))
                    continue;
                var original = Existing(stone);
                var matte = Finish(prefix + stone, original.shader.name);
                matte.CopyPropertiesFromMaterial(original);
                matte.SetFloat("_Smoothness", .16f);
                matte.SetFloat("_BumpScale", .36f);
                matte.SetFloat("_SpecularHighlights", 0f);
                matte.SetFloat("_EnvironmentReflections", 0f);
                matte.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                matte.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                slots[i] = matte;
            }
            tower.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(tower);
        }

        internal static void Apply(Transform root, Matrix4x4 basis)
        {
            var art = root.Find("ParadoxV103");
            var group = root.Find("Sanctuary lights");
            Light Lamp(string name) => group.Find(name).GetComponent<Light>();
            Light FinishLamp(string name, LightType type)
            {
                var mount = group.Find(name);
                if (!mount)
                {
                    mount = new GameObject(name).transform;
                    mount.SetParent(group, false);
                }
                if (!mount.TryGetComponent<Light>(out var light))
                    light = mount.gameObject.AddComponent<Light>();
                light.type = type;
                light.shadows = LightShadows.None;
                return light;
            }
            Vector3 Point(float x, float y, float z) => basis.MultiplyPoint3x4(new Vector3(x,y,z));
            void Aim(Light lamp, Vector3 pos, Vector3 target, float radius, float cone, float intensity)
            {
                lamp.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target-pos));
                lamp.range = radius;
                lamp.spotAngle = cone;
                lamp.innerSpotAngle = cone * .68f;
                lamp.intensity = intensity;
            }

            var stair = Lamp("V10_1_Inverted_Treads_Cold");
            Aim(stair, Point(74.53f,18.99f,15.10f), Point(72.86f,20.47f,15.72f), 5.6f, 49f, 19.0f);
            stair.color = new Color(.79f,.87f,.95f);
            // Let the cool reveal reach the sill within a level player's field of view.
            var reveal = Lamp("V10_1_Inverted_Arch_Stone_Graze");
            Aim(reveal, Point(72.72f,17.20f,14.68f), Point(73.59f,18.87f,12.06f), 6.3f, 64f, 9.4f);
            reveal.color = new Color(.67f,.83f,.88f);

            // Keep the stair exit lanterns on the jambs and give the stone lip a raking edge.
            Lamp("V4_Service_Canal_56.32").intensity = 1.12f;
            Lamp("V4_Service_Canal_59.18").intensity = 1.12f;
            var edge = Lamp("V10_Aqueduct_Threshold");
            Aim(edge, Point(60.35f,8.12f,9.75f), Point(57.88f,10.16f,7.47f), 7.2f, 70f, 5.5f);
            edge.color = new Color(.70f,.84f,.85f);
            ParadoxWalkLookdev.FinishAqueduct(art);
            Lamp("Aqueduct_EastGate").intensity = .52f;
            Lamp("Nave_Entry").intensity = .70f;
            // Offsets are relative to the imported model so repeated finish passes keep both
            // the lettering and its mount on the surveyed wall or parapet.
            void ShiftPlaque(string plateName, string textName, Vector3 surveyOffset)
            {
                var offset = basis.MultiplyVector(surveyOffset);
                foreach (var name in new[] { plateName, textName })
                {
                    var part = art.Find(name);
                    if (!part) throw new InvalidDataException("Missing route plaque part: " + name);
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(part);
                    part.localPosition = source.localPosition + part.parent.InverseTransformVector(offset);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                }
            }
            ShiftPlaque("SM_PS_V8_Aqueduct_Crossing_Plaque", "FT_PS_V8_Aqueduct_Crossing_Mesh",
                new Vector3(-2.84f,-4.83f,0));
            ShiftPlaque("SM_PS_V8_Service_First_Turn_Plaque", "FT_PS_V8_Service_First_Turn_Mesh",
                new Vector3(-.59f,0,0));

            // Warm light at the turn falls across the nosings of the return flight.
            var returnFlight = FinishLamp("Service landing reflected light", LightType.Spot);
            Aim(returnFlight, Point(56.98f,-9.92f,4.95f), Point(55.84f,-6.10f,1.54f), 8.8f, 66f, 6.8f);
            returnFlight.color = new Color(.93f,.83f,.67f);
            // Daylight entering from the high arcade catches the inner jamb and first treads.
            var towerDoor = FinishLamp("Tower arcade threshold bounce", LightType.Spot);
            Aim(towerDoor, Point(15.70f,32.95f,13.30f), Point(10.12f,34.76f,10.95f), 9.5f, 58f, 11.5f);
            towerDoor.color = new Color(.76f,.85f,.94f);

            var firstFlight = FinishLamp("Tower first flight side light", LightType.Spot);
            Aim(firstFlight, Point(12.55f,32.78f,12.98f), Point(10.52f,34.47f,10.94f), 9.4f, 70f, 70f);
            firstFlight.color = new Color(1f,.76f,.46f);

            // Reveal the rise of the stairs beyond the entrance and the last few treads from below.
            var landingBounce = FinishLamp("V2_Tower_Landing_Bounce", LightType.Spot);
            Aim(landingBounce, Point(10.96f,40.05f,15.17f), Point(9.45f,38.25f,12.36f), 7.1f, 75f, 5.2f);
            landingBounce.color = new Color(.74f,.82f,.88f);
            var westStep = FinishLamp("V8_Tower_West_Step_Warm", LightType.Spot);
            Aim(westStep, Point(-3.78f,34.33f,17.80f), Point(-2.23f,35.31f,15.57f), 6.5f, 76f, 4.6f);
            westStep.color = new Color(.95f,.79f,.57f);

            // The low lamp follows the inner handrail around the roof viewing bay.
            var returnLight = FinishLamp("Roof return lantern", LightType.Point);
            returnLight.transform.position = Point(7.81f,32.94f,17.56f);
            returnLight.color = new Color(1f,.79f,.49f);
            returnLight.range = 4.15f;
            returnLight.intensity = 1.32f;

            // The presentation vault has the pocket cut for the first two steps. Both FBXs
            // use the same pivot here, so its static collider can share the seated stone mesh.
            const string vault = "SM_PS_Sideways_Nave_Vault_Stone_Rings";
            root.Find("ParadoxV103_Collision/" + vault).GetComponent<MeshCollider>().sharedMesh =
                art.Find(vault).GetComponent<MeshFilter>().sharedMesh;
            DressNaveFloor(art);
            var treadFill = FinishLamp("Nave stair slit bounce", LightType.Spot);
            Aim(treadFill, Point(84.45f,26.20f,13.65f), Point(80.25f,30.4f,8.93f), 11.8f, 61f, 6.2f);
            treadFill.color = new Color(.70f,.82f,.89f);
            var spoutFill = FinishLamp("Nave pipe reflected slit", LightType.Spot);
            Aim(spoutFill, Point(85.65f,22.8f,16.10f), Point(90.75f,25.19f,12.88f), 10.8f, 58f, 4.4f);
            spoutFill.color = new Color(.77f,.84f,.89f);

            var operaPorch = FinishLamp("Foyer light on the street doors", LightType.Spot);
            Aim(operaPorch, Point(-4.75f,-27.95f,3.45f), Point(-3.44f,-30.85f,1.62f), 6.1f, 82f, 5.0f);
            operaPorch.color = new Color(.99f,.81f,.61f);

            ParadoxWalkLookdev.FinishCisternWater(art, Point(45f,-1.55f,-5.09f));
            MountCisternReturnPlaque(root, art, basis);
            DressCourtPaving(art);
            CourtSteps.Apply(root);
            ParadoxArcadeLamp.Dress(root.gameObject.scene);
            Lamp("V4_Court_Gate_-7.63").intensity = 1.05f;
            Lamp("V4_Court_Gate_0.95").intensity = 1.05f;
            var lip = Lamp("V6_Fall_Volume_Key");
            Aim(lip, Point(2.95f,7.16f,9.04f), Point(3.9f,10.08f,7.35f), 6.8f, 62f, 7.2f);

            var sky = RenderSettings.skybox;
            sky.SetFloat("_HaloStrength", .035f);
            sky.SetFloat("_HaloSize", .99925f);
            EditorUtility.SetDirty(sky);
            const string depositPath = Lookdev + "/OverflowDeposit.fbx";
            var deposit = root.Find("Overflow mineral deposit");
            if (!deposit)
            {
                var decal = AssetDatabase.LoadAssetAtPath<GameObject>(depositPath) ?? throw new FileNotFoundException(depositPath);
                deposit = ((GameObject)PrefabUtility.InstantiatePrefab(decal, root)).transform;
                deposit.name = "Overflow mineral deposit";
            }
            var skin = deposit.GetComponentInChildren<MeshRenderer>();
            skin.sharedMaterial = Finish("Overflow_MineralDeposit", "NullSpace/Paradox Walk/Overflow Deposit");
            skin.shadowCastingMode = ShadowCastingMode.Off;
            PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
            MountDetails(root);
            SolidArt(art, record: true);
            SetTowerFinish(art);
        }

        public static void ApplyAndVerify()
        {
            var scene = EditorSceneManager.OpenScene(ParadoxWalkTestBuilder.ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().Single(go => go.name == "Paradox Sanctuary V10.3").transform;
            var art = root.Find("ParadoxV103");
            Apply(root, ParadoxWalkTestBuilder.ReadBasis(art.gameObject));
            ParadoxInteriorLighting.CheckLightmaps(art);
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Could not save the sanctuary walk finish.");
            ParadoxWalkTestBuilder.VerifyBatch();
        }
    }
}
