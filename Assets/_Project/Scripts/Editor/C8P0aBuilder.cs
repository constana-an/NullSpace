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
    public sealed partial class C8P0aBuilder
    {
        const string DataRoot = "Assets/_Project/Data/Prototypes/C8/";
        public const string CampaignPath = "Assets/_Project/Scenes/" + C8Trial.LevelId + ".unity";
        public const string ArtTrialPath = "Assets/_Project/Scenes/" + C8Trial.ArtTrialId + ".unity";
        public const string FirstPlayScenePath = "Assets/_Project/Scenes/C8_P4.unity";
        public const string GardenScenePath = "Assets/_Project/Scenes/C8_P3.unity";
        public const string SpanScenePath = "Assets/_Project/Scenes/C8_P2Span.unity";
        public const string LakeScenePath = "Assets/_Project/Scenes/C8_P2.unity";
        public const string MountainScenePath = "Assets/_Project/Scenes/C8_P1.unity";
        public const string TrialScenePath = "Assets/_Project/Scenes/C8_P0c.unity";
        public const string DoubleScenePath = "Assets/_Project/Scenes/C8_P0b.unity";
        public const string ScenePath = "Assets/_Project/Scenes/C8_P0a.unity";

        [Serializable]
        class Layout
        {
            public string levelId;
            public LevelAbilities abilities;
            public Vector3 landing, secondLanding, bridgeOrigin, stairsOrigin;
            public float span, run, rise;
            public int steps;
        }

        [Serializable]
        class MountainLayout : Layout
        {
            public float landingWidth;
            public float[] frameWidths;
        }

        Layout data;
        bool Campaign => data.levelId == C8Trial.LevelId;
        bool FirstPlay => Campaign || data.levelId == "C8_P4";
        bool Garden => FirstPlay || data.levelId == "C8_P3";
        bool Lake => Garden || data.levelId == "C8_P2";
        bool Mountain => Lake || data.levelId == "C8_P1";
        bool Dual => Mountain || data.levelId == "C8_P0b" || data.levelId == "C8_P0c";
        Material stone, ink, floor, wood, accent, water, ghost;
        Transform yard;

        [MenuItem("NULL SPACE/Levels/C8 P0a/Generate and Open")]
        public static void Open() => OpenScene(ScenePath);

        [MenuItem("NULL SPACE/Levels/C8 P0b/Generate and Open")]
        public static void OpenDouble() => OpenScene(DoubleScenePath);

        [MenuItem("NULL SPACE/Levels/C8 P0c/Generate and Open")]
        public static void OpenTrial() => OpenScene(TrialScenePath);

        [MenuItem("NULL SPACE/Levels/C8 P1/Generate and Open")]
        public static void OpenMountain() => OpenScene(MountainScenePath);
        public static void GenerateMountain() => GenerateScene(MountainScenePath);

        [MenuItem("NULL SPACE/Levels/C8 P2/Generate and Open")]
        public static void OpenLake() => OpenScene(LakeScenePath);
        [MenuItem("NULL SPACE/Levels/C8 P2/Measure miniature span")]
        public static void OpenSpan() => OpenScene(SpanScenePath);
        public static void GenerateSpan() => GenerateScene(SpanScenePath);

        [MenuItem("NULL SPACE/Levels/C8 P3/Generate and Open")]
        public static void OpenGarden() => OpenScene(GardenScenePath);
        [MenuItem("NULL SPACE/Levels/C8 P4/Generate and Open")]
        public static void OpenFirstPlay() => OpenScene(FirstPlayScenePath);
        public static void GenerateArtTrial() => GenerateScene(ArtTrialPath);
        public static void GenerateCampaign() => GenerateScene(CampaignPath);
        public static void GenerateFirstPlay() => GenerateScene(FirstPlayScenePath);

        public static void GenerateGarden() => GenerateScene(GardenScenePath);

        public static void GenerateLake() => GenerateScene(LakeScenePath);

        public static void GenerateTrial() => GenerateScene(TrialScenePath);

        static void OpenScene(string path)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            GenerateScene(path);
            EditorSceneManager.OpenScene(path);
        }

        public static void Generate() => GenerateScene(ScenePath);
        public static void GenerateDouble() => GenerateScene(DoubleScenePath);

        static void GenerateScene(string path)
        {
            var loaded = SceneManager.GetSceneByPath(path);
            if (loaded.isLoaded && loaded.isDirty) throw new InvalidOperationException($"Save {path} before regenerating.");
            var previous = SceneManager.GetActiveScene();
            // Batch mode starts with an untitled scene. Unity cannot additively open a scene there.
            bool replaceSingle = SceneManager.sceneCount == 1 && (string.IsNullOrEmpty(previous.path) || previous.path == path);
            if (replaceSingle && previous.isDirty) throw new InvalidOperationException("Save the untitled scene first.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                replaceSingle ? NewSceneMode.Single : NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                new C8P0aBuilder().Build(scene, path);
                if (!EditorSceneManager.SaveScene(scene, path, !replaceSingle)) throw new IOException(path);
                Debug.Log($"[C8] Generated {path}, roots={scene.rootCount}");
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

        void Build(Scene scene, string path)
        {
            // Build from the same JSON, endpoints and art. Only the runtime ID is
            // different so the trial cannot enter the chapter sequence or write campaign progress.
            bool artTrial = path == ArtTrialPath;
            if (artTrial) path = CampaignPath;
            bool probe = path == SpanScenePath;
            if (probe) path = LakeScenePath;
            string file = path == CampaignPath ? $"{LevelSceneGenerator.LevelsFolder}/{C8Trial.LevelId}.json" :
                DataRoot + Path.GetFileNameWithoutExtension(path).Substring("C8_".Length) + ".json";
            string json = File.ReadAllText(file);
            data = path == CampaignPath || path == FirstPlayScenePath || path == GardenScenePath || path == LakeScenePath || path == MountainScenePath ? JsonUtility.FromJson<MountainLayout>(json) : JsonUtility.FromJson<Layout>(json);
            if (data.levelId != Path.GetFileNameWithoutExtension(path) || data.abilities == null || data.steps < 2)
                throw new InvalidDataException(file);
            foreach (PlayerVerb verb in Enum.GetValues(typeof(PlayerVerb)))
                if (data.abilities.Allows(verb) != (FirstPlay && verb==PlayerVerb.Scan)) throw new InvalidDataException(verb.ToString());

            stone = Tone("Stone", Membrane, true);
            ink = Tone("Ink", Navy, true);
            floor = Tone("Floor", Ivory);
            wood = Tone("Timber", Peach, true);
            accent = Tone("Seal", SignalRed, true);
            water = Tone("Water", Color.Lerp(Navy, Membrane, .45f));
            ghost = Tone("Preview", Salmon, true);

            yard = Group(data.levelId);
            var info = yard.gameObject.AddComponent<LevelInfo>();
            info.LevelId = artTrial ? C8Trial.ArtTrialId : data.levelId;
            info.Abilities = data.abilities;
            var court = yard.gameObject.AddComponent<C8Courtyard>();
            court.firstPlay = FirstPlay;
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

            if (probe)
            {
                SpanCheck(court,player,camera);
                return;
            }
            Banks(court);
            if (!Mountain) Gallery(court);
            var input = player.GetComponent<PlayerInputController>();
            var a = court.window = FlowerWindow("A", -1, -1.35f, data.landing, input, camera);
            a.stairs = MakeOption(a, "Stairs", data.stairsOrigin, data.run, Stairs);
            a.bridge = MakeOption(a, "Bridge", data.bridgeOrigin, data.span, Bridge);
            if (!Dual) return;

            var b = court.secondWindow = FlowerWindow("B", 13.35f, -2.92f, data.secondLanding, input, camera);
            b.stairs = CopyOption(b, a.stairs);
            b.bridge = CopyOption(b, a.bridge);
            if (path == TrialScenePath || Mountain)
            {
                court.trial = yard.gameObject.AddComponent<C8Trial>();
                court.trial.layout = (Campaign ? "C8.1-" : FirstPlay ? "P4.1-" : Garden ? "P3.1-" : Lake ? "P2.1-" : Mountain ? "P1.1-" : "P0c.1-") + Hash128.Compute(JsonUtility.ToJson(data));
                if (!Mountain) court.trial.platform = yard.Find("Collision/Platform").GetComponent<Collider>();
            }
            var bank = Group("BankPanel", yard);
            bank.position = new(14,1.3f,1.32f);
            ReturnPanel(bank, a, 0);
            if (Mountain)
            {
                BuildMountain(court,camera);
                if (Lake) BuildLake(court,camera);
                if (Garden)
                {
                    SpanCheck(court,player,camera);
                    BuildGarden(court);
                    if (Campaign)
                    {
                        var level = NullSpace.Rooms.LevelLayout.FromJson(json);
                        var spawn = level.playerSpawn;
                        var goal = level.rooms.Find(r => r.roomId == level.goal.roomId);
                        var tower = court.tower.bounds;
                        if (goal == null || goal.position != new Vector3(tower.center.x,tower.max.y,tower.center.z) ||
                            level.goal.size.x != tower.size.x || level.goal.size.z != tower.size.z ||
                            spawn.position != new Vector3(-11,0,0) || spawn.yawDegrees != 90)
                            throw new InvalidDataException("C8 campaign endpoints disagree with the garden");
                        DressCampaign(court,camera,sun);
                        Debug.Log(C8PropCollision.Build(yard));
                    }
                }
                return;
            }
            var top = Group("PlatformPanels", yard);
            top.SetPositionAndRotation(new(21.94f,4.9f,1.1f), Quaternion.Euler(0,90,0));
            ReturnPanel(top, a, -.7f);
            ReturnPanel(top, b, .7f);
            Box(top,"Backboard",new(0,.05f,.13f),new(4.2f,2.7f,.14f),ink);
        }

        static C8Window.Option CopyOption(C8Window window, C8Window.Option original)
        {
            GameObject Copy(GameObject part, Transform parent)
            {
                var clone = Object.Instantiate(part, parent, false);
                clone.name = part.name;
                return clone;
            }
            return new C8Window.Option {
                source = original.source, solid = Copy(original.solid, window.landing),
                preview = Copy(original.preview, window.landing), outline = Copy(original.outline, original.outline.transform.parent)
            };
        }

        void SetupCamera(C8Window window, Camera camera, bool second)
        {
            var overview = window.overview = Group("FrameView_" + window.Id, yard).gameObject.AddComponent<Camera>();
            overview.enabled = false;
            overview.clearFlags = CameraClearFlags.SolidColor;
            overview.backgroundColor = camera.backgroundColor;
            overview.orthographic = true;
            overview.orthographicSize = 9.8f;
            if (second)
            {
                // Look from the garden side so the gallery roof cannot hide the stair landing.
                overview.transform.rotation = Quaternion.Euler(55,0,0);
                overview.transform.position = new Vector3(10,2,-6) - overview.transform.forward * 40;
                return;
            }
            overview.transform.rotation = Quaternion.Euler(26,180,0);
            overview.transform.position = new Vector3(4,1.9f,-7) - overview.transform.forward * 32;
        }

        void Banks(C8Courtyard court)
        {
            court.nearBank = Box(yard,"Near",new(-4,-1,1),new(8,2,8),floor);
            float end = data.span;
            court.farBank = Box(yard,"Far",new(end+8,-1,1),new(16,2,8),Dual ? null : floor);
            // Keep the bearing surface at zero. Recess only its finish under the borrowed deck.
            if (Dual) Box(yard,"Paving",new(end+8,-1.012f,1),new(16,2,8),floor,false);
            Box(yard,"Water",new(end/2,-.55f,1),new(end,.1f,8),water,false);
            if (!Garden) Box(yard,"West",new(-8.15f,3,1),new(.3f,10,8),stone);
            if (!Mountain) Box(yard,"East",new(end+16.15f,3,1),new(.3f,10,8),stone);
            if (!Garden) Box(yard,"Back",new(10.5f,3,5.15f),new(38,10,.3f),null);
            if (!Garden) Box(yard,"Parapet",new(10.5f,-.45f,5.15f),new(38,2.1f,.3f),stone,false);
            if (Campaign)
            {
                // Leave the channel open. B and C already have solid window frames.
                BankRail(new(-4,0,-3.1f),8);
                BankRail(new(17.55f,0,-3.1f),4.5f);
                BankRail(new(22.42f,data.rise,-3.1f),5.24f);
            }
            else
            {
                Box(yard,"Glass",new(10.5f,3,-3.1f),new(38,10,.2f),null);
                Box(yard,"Base",new(10.5f,-.2f,-3.1f),new(38,.6f,.2f),ink,false);
            }

            Box(yard,"Garden",new(4,-.7f,-15),new(25,1.4f,Dual ? 6 : 5),floor);
            Box(yard,"Screen",new(4,2.6f,Dual ? -23 : -18),new(Dual ? 37 : 25,7,.25f),Tone("Paper",Color.Lerp(Ivory,Membrane,.18f),true));
            for (int i=0; i<2; i++)
                Box(yard,"Edge",new(i==0 ? -.09f : end+.09f,.004f,0),new(.18f,.008f,2),wood,false);
        }

        C8Window FlowerWindow(string id, float x, float z, Vector3 anchor, PlayerInputController input, Camera camera)
        {
            // B looks obliquely across the garden. Keep the stair foot clear of its jamb.
            float halfWidth = id == "B" ? 1.95f : 1.3f;
            float h = id == "G" ? 2*data.rise : id[0]>='C' ? data.rise : 0;
            var panel = Box(yard,"Window_" + id,new(x,1.4f+h,z),new(2*halfWidth,2.8f,.12f),null);
            var frame = Group("Lattice_" + id,yard);
            frame.position = panel.transform.position;
            if (!Campaign && id == "A") Box(yard,"Reveal",new(x,3,-2.2f),new(2*halfWidth,10,1.56f),null);
            Box(yard,"UpperGlass",new(x,5.4f+h,z),new(2*halfWidth,5.2f,.12f),null);
            Box(frame,"Sill",new(0,-1.25f,0),new(2*halfWidth,.3f,.13f),ink,false);
            Box(frame,"Crown",new(0,1.32f,0),new(2*halfWidth,.16f,.13f),ink,false);
            foreach (int sign in new[]{-1,1})
            {
                Box(frame,"Jamb",new(sign*(halfWidth-.07f),0,0),new(.14f,2.8f,.14f),ink,false);
                Notches(frame, id, sign*(halfWidth-.07f), .25f, 0);
                foreach (int row in new[]{-1,1})
                {
                    Box(frame,"Key",new(sign*(halfWidth-.25f),row*.94f,0),new(.34f,.05f,.06f),wood,false);
                    Box(frame,"Key",new(sign*(halfWidth-.4f),row*1.09f,0),new(.05f,.34f,.06f),wood,false);
                }
            }
            var window = panel.gameObject.AddComponent<C8Window>();
            window.Id = id;
            window.input = input;
            window.landing = Group("Landing_" + id, yard);
            window.landing.position = anchor;
            SetupCamera(window, camera, id == "B");
            return window;
        }

        void Notches(Transform frame, string id, float x, float y, float z)
        {
            int n = id[0] - 'A' + 1;
            for (int i=0; i<n; i++)
                Box(frame,"Notch",new(x,y+(i-(n-1)*.5f)*.21f,z),new(.19f,.12f,.17f),accent,false);
        }

        void ReturnPanel(Transform wall, C8Window window, float offset)
        {
            var face = Group("Return_" + window.Id, wall);
            face.localPosition = Vector3.right * offset;
            var panel = Box(face,"Panel",Vector3.zero,new(1.25f,1.4f,.12f),ink);
            var remote = panel.gameObject.AddComponent<C8ReturnPanel>();
            remote.window = window;
            remote.Station = wall.name;
            Box(face,"Base",new(0,-1,0),new(1.25f,.6f,.12f),ink);
            Box(face,"Lintel",new(0,1.35f,0),new(1.25f,1.3f,.12f),ink);
            foreach (int x in new[]{-1,1})
            foreach (int y in new[]{-1,1})
                Box(face,"Diamond",new(.25f*x,.25f*y,-.07f),new(.75f,.065f,.04f),wood,false,-45*x*y);
            Notches(face, window.Id, 0, 0, -.07f);
            if (wall.name == "PlatformPanels" && data.levelId == "C8_P0c")
            {
                // Carry the diamond up to eye level and onto the approach to the slab.
                foreach (int sign in new[]{-1,1})
                    Box(face,"Trim",new(.60f*sign,.3f,-.075f),new(.045f,2.25f,.04f),wood,false);
                Box(face,"Band",new(0,.99f,-.08f),new(1.22f,.18f,.045f),wood,false);
                Notches(face,window.Id,0,.99f,-.13f);
                for (int k=0;k<3;k++)
                    Box(face,"Inlay",new(0,-1.292f,-.45f-.48f*k),new(.65f,.012f,.12f),ink,false);
            }
        }

        void Gallery(C8Courtyard court)
        {
            if (Dual)
            {
                // The roof embeds 12 cm into the slab. The entire blind alley below stays open.
                Box(yard,"Platform",new(20.9f,3.44f,1.1f),new(2.2f,.32f,4.2f),stone);
                Box(yard,"Pier",new(20.9f,1.64f,2.4f),new(2.2f,3.28f,1.6f),stone);
            }
            else Box(yard,"Platform",new(20.9f,1.8f,1.1f),new(2.2f,3.6f,4.2f),stone);
            var gallery = Box(yard,"Gallery",new(15.2f,3.44f,2.4f),new(9.2f,.32f,1.6f),floor);
            if (Dual) court.gallery = gallery;
            Box(yard,"Canopy",new(15.2f,6.32f,2.4f),new(9.2f,.24f,1.84f),ink);
            Box(yard,"Exit",new(10.68f,4.9f,2.4f),new(.16f,2.6f,1.6f),wood);
            if (Dual)
            {
                // The same gate is visible from the near bank and from inside the gallery.
                foreach (float x in new[]{10.59f,10.77f})
                {
                    Box(yard,"ExitDoor",new(x,4.76f,2.4f),new(.016f,2.32f,1.25f),ink,false);
                    Box(yard,"ExitLight",new(x,4.76f,2.4f),new(.022f,2.32f,.14f),wood,false);
                }
            }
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
            if (!Mountain) Box(root,"Eave",new(12,4.3f,2.225f),new(1.2f,1.8f,2.15f),wood);
        }
    }
}
