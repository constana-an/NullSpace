using System;
using System.IO;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Playtests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static NullSpace.Core.NullSpacePalette;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public sealed class C8P0aBuilder
    {
        const string DataPath = "Assets/_Project/Data/Prototypes/C8/P0a.json";
        public const string ScenePath = "Assets/_Project/Scenes/C8_P0a.unity";

        [Serializable]
        class Layout
        {
            public string levelId;
            public LevelAbilities abilities;
            public Vector3 landing, bridgeOrigin, stairsOrigin;
            public float span, run, rise;
            public int steps;
        }

        readonly Layout data = JsonUtility.FromJson<Layout>(File.ReadAllText(DataPath));
        Material stone, ink, floor, wood, accent, water, ghost;
        Transform yard;

        [MenuItem("NULL SPACE/Levels/C8 P0a/Generate and Open")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Generate();
            EditorSceneManager.OpenScene(ScenePath);
        }

        public static void Generate()
        {
            var loaded = SceneManager.GetSceneByPath(ScenePath);
            if (loaded.isLoaded && loaded.isDirty) throw new InvalidOperationException("Save C8_P0a before regenerating.");
            var previous = SceneManager.GetActiveScene();
            // Batch mode starts with an untitled scene. Unity cannot additively open a scene there.
            bool replaceSingle = SceneManager.sceneCount == 1 && (string.IsNullOrEmpty(previous.path) || previous.path == ScenePath);
            if (replaceSingle && previous.isDirty) throw new InvalidOperationException("Save the untitled scene first.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                replaceSingle ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                new C8P0aBuilder().Build(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath, !replaceSingle)) throw new IOException(ScenePath);
                Debug.Log($"[C8 P0a] Generated {ScenePath}, roots={scene.rootCount}");
            }
            finally
            {
                if (!replaceSingle)
                {
                    SceneManager.SetActiveScene(previous);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static Material Tone(string id, Color color, bool unlit = false)
        {
            string path = "Assets/_Project/Art/Materials/MAT_Greybox_C8_" + id + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/" + (unlit ? "Unlit" : "Lit")));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            if (!unlit) material.SetFloat("_Smoothness", .08f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // Geometry and collision are siblings so an entire preview can be copied without physics.
        static Transform Part(Transform root, string group)
        {
            var t = root.Find(group);
            return t ? t : Group(group, root);
        }

        static BoxCollider Box(Transform root, string id, Vector3 center, Vector3 size, Material mat,
            bool solid = true, float slope = 0)
        {
            var rotation = Quaternion.Euler(0,0,slope);
            if (mat)
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.name = id;
                cube.transform.SetParent(Part(root, "Geometry"), false);
                cube.transform.SetLocalPositionAndRotation(center, rotation);
                cube.transform.localScale = size;
                cube.GetComponent<Renderer>().sharedMaterial = mat;
            }
            if (!solid) return null;
            var shape = Group(id, Part(root, "Collision"));
            shape.SetLocalPositionAndRotation(center, rotation);
            var collider = shape.gameObject.AddComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }

        void Build(Scene scene)
        {
            if (data.levelId != "C8_P0a" || data.abilities == null || data.steps < 2)
                throw new InvalidDataException(DataPath);
            foreach (PlayerVerb verb in Enum.GetValues(typeof(PlayerVerb)))
                if (data.abilities.Allows(verb)) throw new InvalidDataException(verb.ToString());

            stone = Tone("Stone", Membrane, true);
            ink = Tone("Ink", Navy, true);
            floor = Tone("Floor", Ivory);
            wood = Tone("Timber", Peach, true);
            accent = Tone("Seal", SignalRed, true);
            water = Tone("Water", Color.Lerp(Navy, Membrane, .45f));
            ghost = Tone("Preview", Salmon, true);

            yard = Group(data.levelId);
            var info = yard.gameObject.AddComponent<LevelInfo>();
            info.LevelId = data.levelId;
            info.Abilities = data.abilities;
            var court = yard.gameObject.AddComponent<C8Courtyard>();
            court.hud = Group("Hints", yard).gameObject.AddComponent<UIDocument>();
            court.hud.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(LevelSceneGenerator.HudPanelSettingsPath);
            if (!court.hud.panelSettings) throw new InvalidDataException("Missing PS_HUD");

            var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Player/PF_Player.prefab"), scene);
            player.transform.SetPositionAndRotation(new Vector3(-1.38f,.92f,0), Quaternion.Euler(0,180,0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
            var camera = player.GetComponentInChildren<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.Lerp(Ivory, Salmon, .25f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(Membrane,Ivory,.35f);
            var sun = Group("Sun", yard).gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48,148,0);
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.15f;

            Banks(court);
            Gallery();
            var window = court.window = FlowerWindow();
            window.input = player.GetComponent<PlayerInputController>();

            window.landing = Group("Landing_A", yard);
            window.landing.position = data.landing;
            window.stairs = MakeOption(window, "Stairs", data.stairsOrigin, data.run, Stairs);
            window.bridge = MakeOption(window, "Bridge", data.bridgeOrigin, data.span, Bridge);
            var overview = window.overview = Group("FrameView", yard).gameObject.AddComponent<Camera>();
            overview.enabled = false;
            overview.clearFlags = CameraClearFlags.SolidColor;
            overview.backgroundColor = camera.backgroundColor;
            overview.orthographic = true;
            overview.orthographicSize = 9.8f;
            overview.transform.rotation = Quaternion.Euler(26,180,0);
            overview.transform.position = new Vector3(4,1.9f,-7) - overview.transform.forward * 32;
        }

        void Banks(C8Courtyard court)
        {
            court.nearBank = Box(yard,"Near",new(-4,-1,1),new(8,2,8),floor);
            float end = data.span;
            court.farBank = Box(yard,"Far",new(end+8,-1,1),new(16,2,8),floor);
            Box(yard,"Water",new(end/2,-.55f,1),new(end,.1f,8),water,false);
            Box(yard,"West",new(-8.15f,3,1),new(.3f,10,8),stone);
            Box(yard,"East",new(end+16.15f,3,1),new(.3f,10,8),stone);
            Box(yard,"Back",new(10.5f,3,5.15f),new(38,10,.3f),null);
            Box(yard,"Parapet",new(10.5f,-.45f,5.15f),new(38,2.1f,.3f),stone,false);
            Box(yard,"Glass",new(10.5f,3,-3.1f),new(38,10,.2f),null);
            Box(yard,"Base",new(10.5f,-.2f,-3.1f),new(38,.6f,.2f),ink,false);

            Box(yard,"Garden",new(4,-.7f,-15),new(25,1.4f,5),floor);
            Box(yard,"Screen",new(4,2.6f,-18),new(25,7,.25f),Tone("Paper",Color.Lerp(Ivory,Membrane,.18f),true));
            for (int i=0; i<2; i++)
                Box(yard,"Edge",new(i==0 ? -.09f : end+.09f,.004f,0),new(.18f,.008f,2),wood,false);
        }

        C8Window FlowerWindow()
        {
            var panel = Box(yard,"Window_A",new(-1,1.4f,-1.35f),new(2.6f,2.8f,.12f),null);
            var frame = Group("Lattice_A",yard);
            frame.position = panel.transform.position;
            // Connect the panel to the outer glazing without a walkable sill or a rear interaction.
            Box(yard,"Reveal",new(-1,3,-2.2f),new(2.6f,10,1.56f),null);
            Box(yard,"UpperGlass",new(-1,5.4f,-1.35f),new(2.6f,5.2f,.12f),null);
            Box(frame,"Sill",new(0,-1.25f,0),new(2.6f,.3f,.13f),ink,false);
            Box(frame,"Crown",new(0,1.32f,0),new(2.6f,.16f,.13f),ink,false);
            foreach (int sign in new[]{-1,1})
            {
                Box(frame,"Jamb",new(sign*1.23f,0,0),new(.14f,2.8f,.14f),ink,false);
                Box(frame,"Seal",new(sign*1.23f,.25f,0),new(.16f,.24f,.16f),accent,false);
                foreach (int row in new[]{-1,1})
                {
                    Box(frame,"Key",new(sign*1.05f,row*.94f,0),new(.34f,.05f,.06f),wood,false);
                    Box(frame,"Key",new(sign*.9f,row*1.09f,0),new(.05f,.34f,.06f),wood,false);
                }
            }
            return panel.gameObject.AddComponent<C8Window>();
        }

        void Gallery()
        {
            Box(yard,"Platform",new(20.9f,1.8f,1.1f),new(2.2f,3.6f,4.2f),stone);
            Box(yard,"Gallery",new(15.2f,3.44f,2.4f),new(9.2f,.32f,1.6f),floor);
            Box(yard,"Canopy",new(15.2f,6.32f,2.4f),new(9.2f,.24f,1.84f),ink);
            Box(yard,"Exit",new(10.68f,4.9f,2.4f),new(.16f,2.6f,1.6f),wood);
            foreach (float z in new[]{1.54f,3.26f})
            {
                Box(yard,"ScreenGlass",new(15.2f,4.9f,z),new(9.2f,2.6f,.12f),null);
                for (int i=0;i<=16;i++)
                    Box(yard,"Slat",new(10.66f+i*.567f,4.9f,z),new(.085f,2.6f,.12f),stone,false);
            }
        }

        C8Window.Option MakeOption(C8Window window, string id, Vector3 origin, float length, Action<Transform> build)
        {
            var source = Group("Source_" + id, yard);
            source.position = origin;
            build(source);
            var live = Object.Instantiate(source, window.landing, false);
            live.localPosition = Vector3.zero;
            live.name = id;
            live.gameObject.SetActive(false);
            var preview = Object.Instantiate(source.Find("Geometry"), window.landing, false);
            preview.name = "Preview_" + id;
            foreach (var renderer in preview.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = renderer.sharedMaterial == ink ? wood : ghost;
            var outline = Group("Selected_" + id, yard);
            outline.position = origin + Vector3.right * (length/2);
            foreach (int sign in new[]{-1,1})
            {
                Box(outline,"Edge",new(0,.035f,sign*1.52f),new(length+.8f,.07f,.1f),accent,false);
                Box(outline,"Edge",new(sign*(length/2+.4f),.035f,0),new(.1f,.07f,3.14f),accent,false);
            }
            outline.gameObject.SetActive(false);
            preview.gameObject.SetActive(false);
            return new C8Window.Option { source=source.gameObject, solid=live.gameObject,
                preview=preview.gameObject, outline=outline.gameObject };
        }

        void Stairs(Transform root)
        {
            float dx = data.run/data.steps, dy = data.rise/data.steps;
            for (int i=0;i<data.steps;i++)
            {
                bool corner = i == data.steps-1;
                Box(root,"Tread_"+(i+1),new((i+.5f)*dx,(i+.5f)*dy,corner ? -.16f : 0),
                    new(dx,dy,corner ? 1.28f : 1.6f),i%2==0 ? floor : wood,false);
            }
            // Bring the slope tangent to the top landing. A vertical riser at the end of a
            // 37-degree incline catches the lower capsule before the motor can step up.
            Vector3 slope = new(data.run-dx,data.rise,0);
            float angle = Mathf.Atan2(slope.y,slope.x) * Mathf.Rad2Deg;
            var down = Quaternion.Euler(0,0,angle) * Vector3.down;
            Box(root,"Ramp",slope*.5f+down*.13f,new(slope.magnitude,.26f,1.6f),null,true,angle);
            var stringer = new Vector3(data.run,data.rise,0);
            Box(root,"Spine",stringer*.5f+down*.13f,new(stringer.magnitude,.26f,1.25f),stone,false,Mathf.Atan2(dy,dx)*Mathf.Rad2Deg);
            Box(root,"Head",new(data.run-dx*.5f,data.rise-dy*.5f,-.16f),new(dx,dy,1.28f),null);
            Box(root,"Chip",new(data.run-dx*1.5f,data.rise-dy*1.45f,.64f),new(dx,.21f,.32f),accent,false);
        }

        void Bridge(Transform root)
        {
            float span = data.span;
            Box(root,"Deck",new(span/2,-.15f,0),new(span,.3f,2),floor);
            Box(root,"Roof",new(span/2,3.3f,0),new(span,.2f,2.78f),ink);
            foreach (float z in new[]{-1.15f,1.15f})
            {
                Box(root,"Stringer",new(span/2,-.16f,z),new(span,.28f,.3f),ink);
                for (int i=0;i<6;i++)
                {
                    float x = .25f+i*2.5f;
                    Box(root,"Post",new(x,1.6f,z),new(.2f,3.24f,.2f),wood);
                    if (i==5) continue;
                    if (i==1 && z>0)
                    {
                        foreach (float edge in new[]{x,x+2.5f})
                            Box(root,"Notch",new(edge,1,z),new(.23f,.24f,.23f),accent,false);
                        continue;
                    }
                    Box(root,"Rail",new(x+1.25f,1,z),new(2.4f,.12f,.14f),wood,false);
                    // Full-height lattice keeps the rail from becoming a step.
                    for (int k=1;k<=4;k++)
                        Box(root,"Bar",new(x+.5f*k,1.6f,z),new(.045f,3.24f,.07f),stone);
                }
            }
            Box(root,"Eave",new(12,4.3f,2.225f),new(1.2f,1.8f,2.15f),wood);
        }
    }
}
