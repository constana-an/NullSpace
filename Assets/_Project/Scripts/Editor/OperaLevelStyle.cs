using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 7 formal art (Opera_v1, Documentation/Architecture/C7_Opera_Compiled_Contract.md): Greybox first (so every
    /// ch7 gameplay look - C7GreyboxDressing's emblems and foyer, the stage-cue / finale / backstage passes run by the
    /// generator - is unchanged), then every room with a fresh compiled asset (Art/CompiledOpera/&lt;levelId&gt;/&lt;roomId&gt;:
    /// Room.fbx + Light.exr + manifest.json, made by Tools/Blender/ch7/opera/compile_level.sh) gets the Blender-compiled
    /// shell and the Greybox shell renderers it replaces are hidden. Freshness = the manifest hash equals what
    /// Tools/Blender/ch7/opera/ohash.py says now (the one implementation of the hash, contract §4). A room without a fresh
    /// asset keeps the Greybox look and warns. Renderers and lights only: no colliders (Decorate checks).
    /// </summary>
    public sealed class OperaLevelStyle : ILevelStyle
    {
        public const string StyleName = "Opera_v1";
        public const string CompiledFolder = "Assets/_Project/Art/CompiledOpera";
        public const string ScriptsFolder = "Tools/Blender/ch7/opera";
        public const string HashScript = ScriptsFolder + "/ohash.py";
        public const string ShellShader = "NullSpace/SHD_C7_Compiled";
        public const string MaterialPrefix = "MAT_Art_C7Opera_";   // generated (MAT_Art_* is git-ignored)
        public const string ShellName = "OperaShell";
        public static readonly string[] Parts = { "Shell", "Glass", "Emissive", "Vista" };

        readonly ILevelStyle m_Inner;

        public OperaLevelStyle(ILevelStyle inner) => m_Inner = inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            Dictionary<string, string> hashes = CurrentHashes(ctx.Level.levelId, out string hashError);
            var compiled = new List<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                if (!OperaCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, hashes, hashError, out OperaCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[OperaLevelStyle] {ctx.Level.levelId}/{room.roomId}: {why}; Greybox room kept.");
                    continue;
                }
                if (Apply(root, room, asset)) compiled.Add(room.roomId);
            }
            int vistas = HideCoveredVistas(ctx, compiled);
            int spots = DressFollowSpots(ctx);
            int restyled = RestyleRuntime(ctx, compiled);
            Debug.Log($"[OperaLevelStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}], {restyled} runtime parts restyled, {vistas} stand-in vistas hidden, {spots} follow spots dressed");
        }

        /// <summary>True once <see cref="Apply"/> has put a compiled shell into this room.</summary>
        public static bool IsCompiled(Transform roomRoot) =>
            roomRoot != null && roomRoot.Find($"{GreyboxRoomBuilder.GeometryName}/{ShellName}") != null;

        /// <summary>A room's Vista is a stand-in for the space seen through its windows (the boxes' rough stalls). Once
        /// the room it stands in for is compiled itself, the stand-in would sit inside the real room, so it goes: the
        /// Vista's bounds centre lies inside another compiled room's shell bounds. A neighbour falling back to greybox
        /// keeps the stand-in.</summary>
        static int HideCoveredVistas(LevelBuildContext ctx, List<string> compiled)
        {
            var shells = new List<(string id, Bounds bounds)>();
            foreach (string id in compiled)
                if (ctx.Rooms.TryGetValue(id, out Transform root) &&
                    root.Find($"{GreyboxRoomBuilder.GeometryName}/{ShellName}/Shell") is Transform s &&
                    s.TryGetComponent(out Renderer r))
                    shells.Add((id, r.bounds));
            int n = 0;
            foreach (string id in compiled)
            {
                if (!ctx.Rooms.TryGetValue(id, out Transform root)) continue;
                Transform vista = root.Find($"{GreyboxRoomBuilder.GeometryName}/{ShellName}/Vista");
                if (vista == null || !vista.TryGetComponent(out Renderer vr)) continue;
                foreach ((string other, Bounds b) in shells)
                {
                    if (other == id || !b.Contains(vr.bounds.center)) continue;
                    vr.enabled = false;
                    Debug.Log($"[OperaLevelStyle] {id}: Vista hidden, {other} is compiled");
                    n++;
                    break;
                }
            }
            return n;
        }

        public const string FollowSpotModel = "Assets/_Project/Art/Chapter7/OperaKit/m2b/SM_C7_FollowSpot.fbx";
        const string FollowSpotTextures = "Assets/_Project/Art/Chapter7/OperaKit/m2b/T_C7_m2b_FollowSpot_";

        /// <summary>M2b: the follow spots (LevelGameplayBuilder.Ch7Spot: <c>_Base</c>, <c>_Head/_Lamp</c>, <c>_Head/_Lens</c>)
        /// take the theatre lamp's meshes. The model's three parts all pivot on the head's turning centre, so each
        /// renderer goes to the origin of its parent at scale 1; names, the head pivot, the lens material, the hanger,
        /// the port rims and the collider stay as built.</summary>
        static int DressFollowSpots(LevelBuildContext ctx)
        {
            var spots = new List<Transform>();
            foreach (Transform room in ctx.Rooms.Values)
                foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("FollowSpot_", StringComparison.Ordinal) && t.GetComponent<BoxCollider>() != null) spots.Add(t);
            if (spots.Count == 0) return 0;
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(FollowSpotModel);
            if (model == null) { Debug.LogWarning($"[OperaLevelStyle] {FollowSpotModel} missing; greybox follow spots kept."); return 0; }
            Mesh Part(string n) => model.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == n)?.sharedMesh;
            Mesh baseMesh = Part("Base"), lampMesh = Part("Lamp"), lensMesh = Part("Lens");
            if (baseMesh == null || lampMesh == null || lensMesh == null) { Debug.LogWarning("[OperaLevelStyle] follow spot model lacks Base / Lamp / Lens"); return 0; }
            // The physics trace and colour still belong to LightBeamSystem.
            var beam = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "FollowSpotBeam", "NullSpace/SHD_OperaBeam");
            var system = UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.LightBeamSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(s => s.gameObject.scene == ctx.Graph.gameObject.scene);
            if (system) system.BeamMaterial = beam;
            Material bronze = Lit("Yoke", Hex("#473931"), .43f, .48f);
            Material cuff = Lit("Ferrule", Hex("#B38C52"), .51f, .50f);
            Material body = Lit("FollowSpot", Color.white, 0.5f);
            body.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FollowSpotTextures + "Base.png"));
            body.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FollowSpotTextures + "N.png"));
            body.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(FollowSpotTextures + "Mask.png"));
            body.EnableKeyword("_NORMALMAP");
            body.EnableKeyword("_METALLICSPECGLOSSMAP");
            body.SetFloat("_Metallic", 1f);
            body.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(body);
            int n = 0;
            foreach (Transform spot in spots)
            {
                string id = spot.name;
                bool stageBox = id == "FollowSpot_Spot_13";
                if (stageBox || id == "FollowSpot_Spot_Gallery")
                {
                    OperaFittings.Mount(spot, bronze, cuff);
                    if (stageBox)
                    {
                        OperaFittings.GelTrays(spot.parent, bronze, cuff);
                        foreach (var part in spot.GetComponentsInChildren<Renderer>(true))
                        {
                            if (part.name.StartsWith(id+"_PortArm", StringComparison.Ordinal)) part.sharedMaterial = bronze;
                            // Seat the upright inside the rim, leaving its underside continuous.
                            if (part.name == id+"_PortArm")
                            {
                                part.transform.localPosition += Vector3.up*.005f;
                                part.transform.localScale -= Vector3.up*.01f;
                            }
                            if (part.name.StartsWith(id+"_PortRim", StringComparison.Ordinal)) part.sharedMaterial = cuff;
                        }
                    }
                    var receiver = stageBox
                        ? ctx.Rooms["Room_LOGE13"].Find($"{GreyboxRoomBuilder.InteractionPointsName}/ItemSlot_Seat_13")
                        : ctx.Rooms["Room_GALLERY"].Find($"{GreyboxRoomBuilder.CollisionName}/Window_North_-4_FrameBottom");
                    if (receiver && system)
                    {
                        var lens = spot.Find($"{id}_Head");
                        var lamp = new GameObject(stageBox ? "Prompt light" : "Sill light").AddComponent<Light>();
                        lamp.transform.SetParent(lens, false);
                        lamp.transform.localPosition = Vector3.forward * lensMesh.bounds.max.z;
                        lamp.type = LightType.Spot;
                        lamp.range = stageBox ? 2.2f : 1.75f;
                        lamp.intensity = stageBox ? 32 : 18;
                        lamp.spotAngle = 18;
                        lamp.innerSpotAngle = 9;
                        lamp.shadows = LightShadows.None;
                        lamp.enabled = false;
                        system.ConfigureNearLight(spot.GetComponent<NullSpace.Puzzles.FollowSpot>(),
                            receiver.GetComponent<Collider>(), lamp, stageBox);
                    }
                }
                n += Swap(spot.Find(id + "_Base"), baseMesh, body);
                n += Swap(spot.Find($"{id}_Head/{id}_Lamp"), lampMesh, body);
                n += Swap(spot.Find($"{id}_Head/{id}_Lens"), lensMesh, null);
            }
            return n > 0 ? spots.Count : 0;
        }

        static int Swap(Transform part, Mesh mesh, Material material)
        {
            if (part == null || !part.TryGetComponent(out MeshFilter filter)) return 0;
            filter.sharedMesh = mesh;
            part.localPosition = Vector3.zero;
            part.localRotation = Quaternion.identity;
            part.localScale = Vector3.one;
            if (material != null) part.GetComponent<Renderer>().sharedMaterial = material;
            return 1;
        }

        // ------------------------------------------------------------------------------------------ runtime parts

        public const string PlaqueName = NameplateDecor.StylePlateName;
        static readonly Color Lacquer = Hex("#B3201B"), FixedLacquer = Hex("#1C2233"), Walnut = Hex("#3A2518"), Brass = Hex("#B08A4A");
        /// <summary>Warm ivory letters on the walnut plaque (DoorLabelsTests checks it).</summary>
        public static readonly Color PlaqueText = Hex("#EADBB8");

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        // Painted relief behind the two moving flats. Their backing braces stop at
        // z=4.783. Keep this layer behind 4.90 and below the crescent sight line.
        // Bow-front balconies follow the actual apertures. Keep clear of the low
        // sight line to the gallery and of every sill, including the closed box.
        static void Balconies(Transform parent, RoomLayout room)
        {
            var vertices = new List<Vector3>();
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            foreach (var w in room.windows)
            {
                if (w.elevation < 4 || (w.wall != "West" && w.wall != "East")) continue;
                int side = w.wall == "West" ? -1 : 1;
                float span = w.width * .5f + .28f;
                Vector3 Point(float t, float height, float depth)
                {
                    float bow = .48f * (1 - t*t);
                    // Sweep both ends into the wall. The underside starts flush at the back.
                    depth = depth < 0 ? -.008f-bow : depth*Mathf.Clamp01(9*(1-Mathf.Abs(t)));
                    return new Vector3(side*(room.size.x*.5f - depth - bow), w.elevation + height, w.offset + t*span);
                }
                void Strip(int slot, float y0, float d0, float y1, float d1, float a=-1, float b=1, int count=32)
                {
                    var indices = faces[slot];
                    for (int i=0; i<=count; ++i)
                    {
                        float t = Mathf.Lerp(a,b,(float)i/count);
                        int k = vertices.Count;
                        vertices.Add(Point(t,y0,d0));
                        vertices.Add(Point(t,y1,d1));
                        if (i==0) continue;
                        if (side>0) indices.AddRange(new[]{k-2,k,k+1,k-2,k+1,k-1});
                        else indices.AddRange(new[]{k-2,k+1,k,k-2,k-1,k+1});
                    }
                }
                // Turned timber undercut, fluted enamel face, two rolled brass lips.
                Strip(0,-.88f,-.01f,-.74f,.17f);
                Strip(1,-.74f,.17f,-.70f,.23f);
                Strip(0,-.70f,.23f,-.62f,.18f);
                Strip(2,-.62f,.18f,-.24f,.18f);
                Strip(1,-.24f,.18f,-.21f,.25f);
                Strip(0,-.21f,.25f,-.12f,.25f);
                Strip(1,-.12f,.25f,-.10f,.209f);
                Strip(0,-.10f,.209f,-.09f,-.50f);
                for (int j=-12;j<=12;j++)
                {
                    float t=j/13f;
                    float rise=.13f+.20f*Mathf.Pow(Mathf.Cos(t*2*Mathf.PI),2);
                    Strip(1,-.61f,.184f,-.61f+rise,.20f,t-.009f,t+.009f,1);
                }
            }
            if (vertices.Count==0) return;
            var mesh = new Mesh { name="Opera bow fronts", subMeshCount=3 };
            mesh.SetVertices(vertices);
            for(int i=0;i<3;++i) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();
            var trim = new GameObject("BoxFronts");
            trim.transform.SetParent(parent,false);
            trim.AddComponent<MeshFilter>().sharedMesh=OperaStageFinish.Asset("BoxFronts",mesh);
            trim.AddComponent<MeshRenderer>().sharedMaterials=new[]{
                Lit("GalleryRosewood",Hex("#653731"),.38f),
                Lit("GalleryOrmolu",Hex("#FFD087"),.55f,.32f),
                Lit("GalleryEnamel",Hex("#17504C"),.35f)
            };
        }

        // Tie the transverse I-beams to the piers. All knees end above
        // the lintels. One combined mesh per room, no per-frame scripts.
        static void ServiceBrackets(Transform parent, RoomLayout room)
        {
            bool store = room.roomId == "Room_STORE";
            float[] stations = store ? new[]{-1.76f,.168f,1.563f}
                : new[]{-13.55f,-9.12f,-4.39f,2.60f,10.70f,14.06f};
            var beam = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            var bolt = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            var steel = new List<CombineInstance>();
            var pins = new List<CombineInstance>();
            foreach (float station in stations)
            foreach (int side in new[]{-1,1})
            {
                Vector3 post = store ? new Vector3(side*(room.size.x*.5f-.025f),3.11f,station)
                                     : new Vector3(station,3.14f,side*(room.size.z*.5f-.11f));
                Vector3 inward = -side*(store ? Vector3.right : Vector3.forward);
                Vector3 axis = Vector3.Cross(inward,Vector3.up);
                void Beam(Vector3 a, Vector3 b, float width, float depth)
                {
                    steel.Add(new CombineInstance {mesh=beam,transform=Matrix4x4.TRS(
                        (a+b)*.5f,Quaternion.LookRotation(b-a,axis),new Vector3(width,depth,(b-a).magnitude))});
                }
                float length = store ? .36f : .54f;
                Beam(post-length*Vector3.up,post+length*inward,.072f,.12f);
                // The corridor already has continuous metal piers. Only the store
                // needs a separate wall shoe beneath each beam.
                if (store) Beam(post-(length+.07f)*Vector3.up,post,.074f,.17f);
                Beam(post,post+(length+.08f)*inward,.064f,.18f);
                for (int i=0;i<=4;++i)
                {
                    var point=post+length*Vector3.Lerp(Vector3.down,inward,i*.25f);
                    pins.Add(new CombineInstance {mesh=bolt,transform=Matrix4x4.TRS(point,
                        Quaternion.FromToRotation(Vector3.up,axis),new Vector3(.038f,.069f,.038f))});
                }
            }
            void Fit(string name,List<CombineInstance> pieces, Material finish)
            {
                var mesh = new Mesh { name=name };
                mesh.CombineMeshes(pieces.ToArray());
                var go = new GameObject(name);
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=OperaStageFinish.Asset(room.roomId+name,mesh);
                go.AddComponent<MeshRenderer>().sharedMaterial=finish;
            }
            Fit("GirderKnees",steel,Lit("OiledIron",Hex("#39484C"),.38f,.29f));
            Fit("KneePins",pins,Lit("BrushedPins",Hex("#856F53"),.46f,.41f));
        }

        static Material Lit(string name, Color colour, float smoothness, float metallic = 0f)
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = shader;
            mat.SetColor("_BaseColor", colour);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The runtime-built door frames, window frames, glass and nameplates of the compiled rooms take the
        /// theatre's materials: the reconfigurable red stays the most saturated thing on screen (a glossy lacquer), the
        /// fixed frames use a midnight blue lacquer with round brass studs, window frames walnut, glass clear; nameplates get a walnut plaque
        /// with a brass edge and warm ivory letters (NameplateDecor then skips its greybox board). Red frames retain their original renderers:
        /// runtime look-ups by name and colour flashes (Renderer.material) keep working.</summary>
        static int RestyleRuntime(LevelBuildContext ctx, List<string> compiled)
        {
            if (compiled.Count == 0) return 0;
            Material red = Lit("ReconfigurableLacquer", Lacquer, 0.62f);
            Material navy = Lit("FixedLacquer", FixedLacquer, 0.5f);
            Material walnut = Lit("WindowWalnut", Hex("#E2CEC0"), .48f);
            Material brass = Lit("PlaqueBrass", Hex("#E8BD73"), .51f, .38f);
            const string textures = "Assets/_Project/Art/Chapter7/OperaReference/Textures/T_Opera_";
            Material carmine = Lit("Carmine", Hex("#CD2A3F"), .51f);
            carmine.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + "Wood.png"));
            Material gold = Lit("FrameGold", Hex("#E9BB71"), .48f, .53f);
            gold.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + "Gold.png"));
            var timber = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Chapter7/OperaKit/M1b/T_Opera_M1b_Walnut.png");
            var casements = new OperaFittings.Casements();
            walnut.SetTexture("_BaseMap", timber);
            Material board = Lit("PlateWalnut", Hex("#D4C2B1"), .33f);
            board.SetTexture("_BaseMap", timber);
            var plaque = OperaFittings.Plaque();
            var pageBoard = OperaFittings.ClipMesh(false);
            var pageSpring = OperaFittings.ClipMesh(true);
            var trim = new OperaDoorTrim(carmine, walnut, gold);
            Material midnight = Lit("MidnightBlue", Hex("#314E73"), .46f);
            midnight.SetTexture("_BaseMap", carmine.GetTexture("_BaseMap"));
            var sill = OperaFittings.Threshold();
            var fixedTrim = new OperaDoorTrim(midnight, walnut, gold, fixedDoor: true);
            foreach (var connect in UnityEngine.Object.FindObjectsByType<ConnectController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (connect.Graph == ctx.Graph) connect.FrameAccent = carmine;
            Material glass = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Glass", GreyboxLevelStyle.GlassShader);
            // a box window has a pane on each side (the box's and the stalls'): keep each nearly clear (M2 review: haze)
            glass.SetColor("_BaseColor", new Color(.52f, .68f, .82f, .019f));
            glass.SetColor("_RimColor", new Color(.84f, .9f, 1f, .14f));
            glass.SetColor("_StreakColor", new Color(.76f, .89f, 1f, .045f));
            glass.SetVector("_StreakParams", new Vector4(.53f,.042f,.065f,-.22f));
            EditorUtility.SetDirty(glass);
            // Looking across the stalls stacks four panes along a single ray.
            var boxGlass = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "BoxGlass", GreyboxLevelStyle.GlassShader);
            boxGlass.CopyPropertiesFromMaterial(glass);
            boxGlass.SetColor("_BaseColor", new Color(.52f, .68f, .82f, .008f));
            boxGlass.SetColor("_RimColor", new Color(.84f, .9f, 1f, .085f));
            boxGlass.SetColor("_StreakColor", new Color(.76f, .89f, 1f, .023f));
            EditorUtility.SetDirty(boxGlass);
            // M2 review: door films. Connected = a dim gilt veil over the partner room (thin warm edge, clear up close)
            // instead of the greybox peach; sealed = a dark walnut leaf. Whole level (the films are graph-wide).
            Material Leaf(string key, string stain, string inlay, bool offline)
            {
                var leaf = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + key, "NullSpace/SHD_OperaLeaf");
                leaf.SetTexture("_BaseMap", timber);
                leaf.SetColor("_BaseColor", Hex(stain));
                leaf.SetColor("_Inlay", Hex(inlay));
                leaf.SetFloat("_Offline", offline ? 1 : 0);
                return leaf;
            }
            ctx.Graph.MembraneSealed = Leaf("SealedLeaf", "#43261C", "#B08558", false);
            ctx.Graph.MembraneOffline = Leaf("UnpoweredLeaf", "#1F3051", "#98A7BA", true);
            Material film = ThroughViewSetup.Material(MaterialPrefix + "MembraneView", FilmLook);
            if (UnityEngine.Object.FindObjectsByType<NullSpace.Rendering.MembraneThroughView>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Any(v => v.gameObject.scene == ctx.Graph.gameObject.scene))
                ctx.Graph.MembraneOpen = film;
            else
                ThroughViewSetup.Install(ctx, film, -1).CubeSize = StandingDoorThroughView.CubeSize;
            // the build-time films carry the greybox materials until RoomGraphManager's first refresh: same look from frame 0
            foreach (Transform room in ctx.Rooms.Values)
                foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.name.StartsWith("Membrane_", StringComparison.Ordinal) || r.sharedMaterial == null) continue;
                    string mn = r.sharedMaterial.name;
                    if (mn == "MAT_Greybox_Membrane") r.sharedMaterial = ctx.Graph.MembraneSealed;
                    else if (mn == "MAT_Greybox_MembraneOffline") r.sharedMaterial = ctx.Graph.MembraneOffline;
                    else if (mn == "MAT_Greybox_MembraneOpen" || mn == StandingDoorThroughView.MaterialName) r.sharedMaterial = film;
                }
            int n = 0;
            foreach (string id in compiled)
                if (ctx.Rooms.TryGetValue(id, out Transform banded)) n += StyleSafetyBand(banded, brass);
            foreach (string id in compiled)
            {
                if (!ctx.Rooms.TryGetValue(id, out Transform root)) continue;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.GetComponentInParent<NullSpace.Rooms.DoorNameplate>(true) != null) continue;
                    string mn = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                    bool window = r.name.StartsWith("Window_", StringComparison.Ordinal) && r.name.Contains("_Frame");
                    if (mn == "MAT_Greybox_SignalRed")
                    {
                        r.sharedMaterial = red;
                        if (r.name.StartsWith("DoorFrame_", StringComparison.Ordinal)) trim.Apply(r);
                        n++;
                    }
                    else if (r.name.StartsWith("ItemSlot_", StringComparison.Ordinal) &&
                             (r.name.EndsWith("_Clip", StringComparison.Ordinal) ||
                              r.name.EndsWith("_ClipBar", StringComparison.Ordinal)))
                    {
                        bool spring = r.name.EndsWith("_ClipBar", StringComparison.Ordinal);
                        r.GetComponent<MeshFilter>().sharedMesh = spring ? pageSpring : pageBoard;
                        r.sharedMaterials = new[] { board, brass };
                        // Shelf_U faces south. Keep the pick box and page seat in place,
                        // but put the clip behind the page as seen from the aisle.
                        if (r.transform.parent.name == "ItemSlot_Shelf_U")
                        {
                            var p = r.transform.localPosition;
                            r.transform.localPosition = new Vector3(p.x, p.y, -Mathf.Abs(p.z));
                            r.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                        }
                        n++;
                    }
                    else if (window) { casements.Finish(r, walnut); n++; }
                    else if (mn == "MAT_Greybox_Navy") { r.sharedMaterial = navy; n++; }
                    else if (mn == "MAT_Greybox_Glass")
                    {
                        r.sharedMaterial = id == "Room_STALLS" || id.StartsWith("Room_LOGE", StringComparison.Ordinal)
                            ? boxGlass : glass;
                        n++;
                    }
                }
                foreach (NullSpace.Rooms.DoorNameplate plate in root.GetComponentsInChildren<NullSpace.Rooms.DoorNameplate>(true))
                {
                    if (!Plaque(plate.transform, plaque, board, brass, id == "Room_CUBE")) continue;
                    // The 108 exit has a thicker reveal than a plain wall. Bring both
                    // inscription and plaque forward past the projecting steel leaves.
                    if (id == "Room_STAGE" && plate.transform.parent.name == "Socket_STAGE_S")
                        foreach (Transform child in plate.transform) child.localPosition += .125f * Vector3.back;
                    // The old return 104 was already cropped by the rear balcony rail.
                    // Lower the visual face, not the nameplate owner or the linked socket.
                    if (id == "Room_STALLS" && plate.transform.parent.name == "Socket_STALLS_S")
                        foreach (Transform child in plate.transform) child.localPosition += .177f * Vector3.down;
                    n++;
                }
            }
            n += MatchNeighbourFrames(ctx, compiled, red, navy);
            // Use the authored door kind. Stage landings and the painted door also start
            // navy, but have their own finish and reveal sequence.
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                var geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                foreach (DoorLayout door in room.doors)
                {
                    if ((door.IsFixed || door.IsReconfigurable) && !door.IsHatch && !door.concealed
                        && compiled.Contains(room.roomId) && room.roomId != "Room_CUBE")
                    {
                        var socket = root.Find($"{GreyboxRoomBuilder.DoorSocketsName}/{door.socketId}");
                        if (socket && Vector3.Dot(socket.up, root.up) > .999f)
                            OperaFittings.FitThreshold(socket, door.width, room.wallThickness, sill, walnut, gold);
                    }
                    if (!door.IsFixed) continue;
                    foreach (string suffix in door.IsHatch ? HatchBars : DoorBars)
                    {
                        var part = geometry.Find($"DoorFrame_{door.socketId}_{suffix}");
                        if (part && part.TryGetComponent(out MeshRenderer renderer) && renderer.sharedMaterial == navy)
                            fixedTrim.Apply(renderer, door.IsHatch);
                    }
                }
            }
            return n;
        }

        static readonly string[] DoorBars = { "JambL", "JambR", "Head" };
        static readonly string[] HatchBars = { "North", "South", "East", "West" };

        /// <summary>Z-fighting (2026-12-11): where two rooms' walls overlap at a connected pair (111 foyer / green room),
        /// both rooms' door frames stand in the same place and their jambs share planes. A Greybox neighbour's frame piece
        /// that overlaps a compiled room's takes the same lacquer, so the shared faces are one material.</summary>
        static int MatchNeighbourFrames(LevelBuildContext ctx, List<string> compiled, Material red, Material navy)
        {
            IEnumerable<Renderer> Frames(Transform room) =>
                room.Find(GreyboxRoomBuilder.GeometryName)?.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.name.StartsWith("DoorFrame_", StringComparison.Ordinal)) ?? Enumerable.Empty<Renderer>();
            var lacquered = compiled.Where(ctx.Rooms.ContainsKey).SelectMany(id => Frames(ctx.Rooms[id])).Select(r => r.bounds).ToList();
            int n = 0;
            foreach (KeyValuePair<string, Transform> room in ctx.Rooms)
            {
                if (compiled.Contains(room.Key)) continue;
                foreach (Renderer r in Frames(room.Value))
                {
                    string mn = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                    Material to = mn == "MAT_Greybox_SignalRed" ? red : mn == "MAT_Greybox_Navy" ? navy : null;
                    if (to == null || !lacquered.Any(b => Overlaps(b, r.bounds))) continue;
                    r.sharedMaterial = to;
                    n++;
                }
            }
            return n;
        }

        static bool Overlaps(Bounds a, Bounds b)
        {
            for (int i = 0; i < 3; i++)
                if (Mathf.Min(a.max[i], b.max[i]) - Mathf.Max(a.min[i], b.min[i]) < 0.001f) return false;
            return true;
        }

        /// <summary>Opera_v1 door film: a dim gilt veil, a thin warm edge, the partner room slightly darker.</summary>
        public static ThroughViewSetup.Look FilmLook => new ThroughViewSetup.Look
        {
            Film = Hex("#B8925C"), Edge = Hex("#E2C48A"), Ring = Hex("#E2C48A"),
            See = .86f, Tint = .15f, ClearNear = 1.6f, ClearFar = 6f, EdgeGlow = .42f, EdgeWidth = .062f, Sheen = .15f,
            Exposure = 0.9f, EdgeMode = 0,
        };

        /// <summary>M4 review (CUBE): the rotatable room's safety band (Geometry/SafetyBand, same boxes and names) no
        /// longer paints the compiled boards salmon. Its edge lines become brass strips (they still mark the safe zone);
        /// the fill is a clear coat (alpha 0) that RoomRotationController's refusal flash (_BaseColor = Signal Red, alpha 1
        /// via a property block) floods red, as before.</summary>
        static int StyleSafetyBand(Transform root, Material brass)
        {
            Transform band = root.Find($"{GreyboxRoomBuilder.GeometryName}/{GreyboxRoomBuilder.SafetyBandName}");
            if (band == null) return 0;
            Material clear = Lit("BandClearCoat", new Color(0.70f, 0.08f, 0.07f, 0f), 0.3f);
            clear.SetFloat("_Surface", 1f);
            clear.SetFloat("_Blend", 0f);
            clear.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            clear.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            clear.SetFloat("_ZWrite", 0f);
            clear.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            clear.SetOverrideTag("RenderType", "Transparent");
            clear.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(clear);
            int n = 0;
            // M4 (CoplanarFaceCheck): the band, the axis discs and the door frames were drawn in the planes of the
            // greybox walls, which the compiled shell's skins now occupy: draw them 0.05 % towards the pivot (≤2 mm in
            // an 8 m cube; 4 mm put the band in the hatch nameplate's board plane). Renderers only (none of them has a collider); rotation snaps the root, not these.
            if (root.GetComponent<RoomShell>() is RoomShell shell)
            {
                Vector3 pivot = shell.PivotWorld;
                const float k = 0.9995f;
                var parts = band.GetComponentsInChildren<Renderer>(true).Select(r => r.transform).ToList();
                foreach (Transform t in root.Find(GreyboxRoomBuilder.GeometryName))
                    if (t.name.StartsWith("AxisDisc_", StringComparison.Ordinal) || t.name.StartsWith("DoorFrame_", StringComparison.Ordinal))
                        parts.Add(t);
                foreach (Transform t in parts)
                {
                    if (t.GetComponent<Collider>() != null) continue;
                    t.position = pivot + (t.position - pivot) * k;
                    t.localScale *= k;
                }
            }
            foreach (Renderer r in band.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.Contains("BandLine_")) r.sharedMaterial = brass;
                else if (r.name.Contains("Band_")) r.sharedMaterial = clear;
                else continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                n++;
            }
            return n;
        }

        static bool Plaque(Transform plate, Mesh mesh, Material board, Material edge, bool rotates)
        {
            Transform name = plate.Find(GreyboxRoomBuilder.NameplateNameLine);
            Transform link = plate.Find(GreyboxRoomBuilder.NameplateLinkLine);
            if (name == null || link == null || plate.Find(PlaqueName) != null) return false;
            // the greybox board (NameplateDecor, already built by the Greybox pass) gives way to the plaque
            Transform greyBoard = plate.Find(NameplateDecor.BoardName);
            if (greyBoard != null && greyBoard.TryGetComponent(out Renderer greyRenderer)) greyRenderer.enabled = false;
            foreach (Transform line in new[] { name, link })
                if (line.TryGetComponent(out TextMesh text)) text.color = PlaqueText;
            float centre = (name.localPosition.y + link.localPosition.y) * 0.5f + 0.02f;
            if (plate.GetComponent<DoorNameplate>().HideLink)
                name.localPosition = new Vector3(name.localPosition.x, centre, name.localPosition.z);
            if (rotates)
            {
                // DoorNameplate flips the whole sign to keep the number upright.
                // A local offset on 404 would put its centre inside the lintel
                // after a half turn. Move the pivot, preserving the initial pose.
                Vector3 shift = Vector3.up * centre;
                plate.localPosition += plate.localRotation * Vector3.Scale(shift, plate.localScale);
                foreach (Transform child in plate) child.localPosition -= shift;
                centre = 0f;
            }
            var root = new GameObject(PlaqueName).transform;
            root.SetParent(plate, false);
            root.localPosition = new Vector3(0f, centre, 0.014f);
            var face = new GameObject(NameplateDecor.BoardName);
            face.transform.SetParent(root, false);
            face.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = face.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { board, edge };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return true;
        }

        // ------------------------------------------------------------------------------------------ hash (ohash.py)

        /// <summary>roomId → current input hash, from one <c>ohash.py --all</c> run; empty (with an error) when the level
        /// has no compiled folder yet (no python call then), python is missing or the script fails.</summary>
        public static Dictionary<string, string> CurrentHashes(string levelId, out string error)
        {
            var result = new Dictionary<string, string>();
            error = null;
            if (!Directory.Exists($"{CompiledFolder}/{levelId}")) return result;
            if (!File.Exists(HashScript)) { error = $"{HashScript} missing"; return result; }
            string json = $"Assets/_Project/Data/Levels/{levelId}.json";
            try
            {
                var psi = new ProcessStartInfo(PythonPath(), $"\"{HashScript}\" \"{json}\" --all")
                {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                    WorkingDirectory = Directory.GetCurrentDirectory(),
                };
                using Process p = Process.Start(psi);
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                if (!p.WaitForExit(120000)) { error = "ohash.py timed out"; return result; }
                if (p.ExitCode != 0) { error = $"ohash.py failed ({p.ExitCode}): {stderr.Trim()}"; return result; }
                foreach (string line in stdout.Split('\n'))
                {
                    string[] f = line.Trim().Split(' ');
                    if (f.Length == 2) result[f[0]] = f[1];
                }
            }
            catch (Exception e)
            {
                error = $"cannot run ohash.py: {e.Message}";
            }
            return result;
        }

        static string PythonPath()
        {
            foreach (string p in new[] { "/usr/bin/python3", "/opt/homebrew/bin/python3", "/usr/local/bin/python3", "/opt/miniconda3/bin/python3" })
                if (File.Exists(p)) return p;
            return "python3";
        }

        // ------------------------------------------------------------------------------------------ apply

        /// <summary>Greybox shell renderers a compiled room replaces (gameplay renderers - door frames, membranes, glass,
        /// emblems, slots, machinery - are never in this list).</summary>
        public static bool Replaced(Renderer r)
        {
            string n = r.name;
            if (n == "Lamp") return r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.GeometryName;
            if (n.EndsWith("_Glass", StringComparison.Ordinal)) return false;
            return n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
                || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal);
            // window frames stay: the compiled shell leaves their clearance (contract §5.2); RestyleRuntime re-materials them
        }

        static bool Apply(Transform root, RoomLayout room, OperaCompiledRoom asset)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            if (geometry == null) return false;
            MeshFilter[] meshes = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            Matrix4x4 fix = AxisFix(meshes, out float err);
            if (err > 0.05f)
            {
                Debug.LogWarning($"[OperaLevelStyle] {room.roomId}: axis markers off by {err:F3} m; Greybox room kept.");
                return false;
            }
            MeshFilter shell = meshes.FirstOrDefault(m => m.name == "Shell");
            if (shell == null)
            {
                Debug.LogWarning($"[OperaLevelStyle] {room.roomId}: {asset.Folder} has no 'Shell' mesh; Greybox room kept.");
                return false;
            }

            var holder = new GameObject(ShellName).transform;
            holder.SetParent(geometry, false);
            if (room.roomId == "Room_STALLS")
            {
                Balconies(holder, room);
                OperaTheatreFinish.StallsCanopy(holder);
                OperaTheatreFinish.StallsBoxStories(holder);
            }
            if (room.roomId == "Room_PIT") OperaTheatreFinish.PitScorePractical(holder);
            if (room.roomId == "Room_CLOAK") OperaTheatreFinish.CloakDivider(holder);
            if (room.roomId == "Room_STAGE")
            {
                OperaTheatreFinish.MoonWings(holder);
                OperaTheatreFinish.Sun(holder);
            }
            if (room.roomId == "Room_XCORR")
            {
                OperaTheatreFinish.RopeRail(holder);
                OperaTheatreFinish.CartReturn(holder);
            }
            if (room.roomId == "Room_XCORR" || room.roomId == "Room_STORE") ServiceBrackets(holder, room);
            var placed = new HashSet<GameObject>();
            int tris = 0;
            foreach (string part in Parts)
            {
                MeshFilter src = meshes.FirstOrDefault(m => m.name == part);
                if (src == null) continue;
                var go = new GameObject(part);
                go.transform.SetParent(holder, false);
                SetLocal(go.transform, fix * LocalOf(src));
                go.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                Material[] mats = asset.Materials(src, part);
                if (part == "Shell")
                {
                    int rig = room.roomId switch
                    {
                        "Room_STALLS" => 1,
                        "Room_STAGE" => 2,
                        "Room_PIT" => 3,
                        "Room_XCORR" => 4,
                        "Room_STORE" => 5,
                        _ => 0
                    };
                    Vector3 centre = root.position;
                    foreach (var mat in mats)
                    {
                        if (!mat || !mat.HasProperty("_TheatreOrigin")) continue;
                        mat.SetVector("_TheatreOrigin", new Vector4(centre.x,centre.y,centre.z,rig));
                        EditorUtility.SetDirty(mat);
                    }
                }
                if (room.roomId == C7GreyboxDressing.FoyerRoomId && part == "Shell")
                {
                    int index = Array.FindIndex(mats, m => m && m.name.EndsWith("_M2FohPavement", StringComparison.Ordinal));
                    if (index >= 0) OperaTheatreFinish.Marble(go.GetComponent<MeshFilter>(), index, mats[index], root.position.z);
                    Vector3 p = root.position;
                    foreach (var mat in mats)
                    {
                        if (!mat || !mat.HasProperty("_FoyerOrigin")) continue;
                        mat.SetVector("_FoyerOrigin", new Vector4(p.x,p.y,p.z,1));
                        EditorUtility.SetDirty(mat);
                    }
                }
                if (room.roomId == "Room_GREEN" && part == "Shell")
                {
                    int slot = Array.FindIndex(mats, m => m && m.name.EndsWith("_SideMirror", StringComparison.Ordinal));
                    if (slot >= 0)
                    {
                        var silver = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Vanity", "NullSpace/SHD_School_Mirror");
                        silver.SetColor("_FallbackColor", Hex("#625C50"));
                        silver.SetColor("_Tint", Hex("#E8E1D6"));
                        silver.SetColor("_SheenColor", new Color(.96f, .86f, .72f, .028f));
                        EditorUtility.SetDirty(silver);
                        OperaFittings.Vanity(holder, go.GetComponent<MeshFilter>(), slot, silver);
                    }
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = part == "Shell" ? ShadowCastingMode.On : ShadowCastingMode.Off;   // gameplay lights stay inside
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = part == "Vista" ? ReflectionProbeUsage.Off : ReflectionProbeUsage.BlendProbes;
                placed.Add(go);
                tris += src.sharedMesh.triangles.Length / 3;
            }

            int hidden = 0;
            var hide = new HashSet<string>(asset.Manifest.hide ?? Array.Empty<string>(), StringComparer.Ordinal);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (placed.Contains(r.gameObject)) continue;
                if (Replaced(r) || hide.Contains(r.name)) { r.enabled = false; hidden++; }
            }

            int lights = 0;
            foreach (OperaCompiledRoom.LightSpec spec in asset.Manifest.lights ?? Array.Empty<OperaCompiledRoom.LightSpec>())
            {
                if (!spec.realtime) continue;
                var go = new GameObject($"OperaLight_{spec.name}");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = V(spec.position);
                var l = go.AddComponent<Light>();
                l.type = spec.kind == "spot" ? LightType.Spot : LightType.Point;
                if (l.type == LightType.Spot)
                {
                    Vector3 dir = V(spec.target) - V(spec.position);
                    if (dir.sqrMagnitude > 1e-6f) go.transform.localRotation = Quaternion.LookRotation(dir.normalized);
                    l.spotAngle = spec.angle > 0 ? spec.angle : 60f;
                }
                l.color = ColorUtility.TryParseHtmlString(spec.color, out Color c) ? c : Color.white;
                l.intensity = spec.intensity;
                l.range = spec.range > 0 ? spec.range : 5f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                lights++;
            }

            int probes = 0;
            foreach (OperaCompiledRoom.ProbeSpec spec in asset.Manifest.probes ?? Array.Empty<OperaCompiledRoom.ProbeSpec>())
            {
                var go = new GameObject($"OperaProbe_{probes}");
                go.transform.SetParent(holder, false);
                go.transform.localPosition = V(spec.center);
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                probe.boxProjection = true;
                probe.size = V(spec.size);
                probe.resolution = 128;
                probe.hdr = true;
                probe.shadowDistance = 0;
                probes++;
            }

            Debug.Log($"[OperaLevelStyle] {room.roomId}: compiled shell ({tris} tris), {hidden} Greybox renderers hidden, {lights} lights, {probes} probes");
            return true;
        }

        static Vector3 V(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;

        /// <summary>FBX axis conversion fix found from the two markers (as SnowInnLevelStyle.AxisFix).</summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, out float bestErr)
        {
            var refs = new List<(MeshFilter, Vector3)>();
            foreach (var (n, p) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter m = parts.FirstOrDefault(x => x.name == n);
                if (m != null) refs.Add((m, p));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = float.MaxValue;
            if (refs.Count < 2) return best;
            foreach (float mirror in new[] { 1f, -1f })
            foreach (int tilt in new[] { 0, -90, 90 })
            foreach (int turn in new[] { 0, 90, 180, 270 })
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(tilt, 0f, 0f), new Vector3(mirror, 1f, 1f));
                float e = 0f;
                foreach (var (marker, reference) in refs)
                    e = Mathf.Max(e, (m.MultiplyPoint3x4(LocalOf(marker).MultiplyPoint3x4(marker.sharedMesh.bounds.center)) - reference).magnitude);
                if (e < bestErr - 1e-4f) { bestErr = e; best = m; }
            }
            return best;
        }

        static Matrix4x4 LocalOf(MeshFilter f)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (Transform t = f.transform; t != null && t.parent != null; t = t.parent)
                m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            return m;
        }

        static void SetLocal(Transform t, Matrix4x4 m)
        {
            t.localPosition = m.GetColumn(3);
            t.localRotation = m.rotation;
            t.localScale = m.lossyScale;
        }
    }

    /// <summary>One compiled opera room on disk: manifest + model + light atlas, checked against ohash.py.</summary>
    public sealed class OperaCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public ManifestData Manifest;

        public static string FolderOf(string levelId, string roomId) => $"{OperaLevelStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with <paramref name="why"/> null = this room was never compiled (quietly Greybox).</summary>
        public static bool TryLoad(string levelId, string roomId, Dictionary<string, string> hashes, string hashError,
            out OperaCompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string folder = FolderOf(levelId, roomId);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            ManifestData manifest;
            try { manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath)); }
            catch (Exception e) { why = $"unreadable manifest: {e.Message}"; return false; }
            if (hashError != null) { why = hashError; return false; }
            if (!hashes.TryGetValue(roomId, out string expected)) { why = "ohash.py gave no hash for this room"; return false; }
            if (manifest.hash != expected)
            {
                why = $"stale compiled asset (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run {OperaLevelStyle.ScriptsFolder}/compile_level.sh {levelId} {roomId}";
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Room.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = "manifest without Room.fbx / Light.exr"; return false; }
            room = new OperaCompiledRoom { Folder = folder, Model = model, Light = light, Manifest = manifest };
            return true;
        }

        /// <summary>One material per sub-mesh, matched by the FBX material slot name to the manifest's entry (the
        /// importer keeps slot names on the sub-meshes through the source materials list).</summary>
        public Material[] Materials(MeshFilter src, string part)
        {
            Renderer renderer = src.GetComponent<Renderer>();
            Material[] slots = renderer != null ? renderer.sharedMaterials : Array.Empty<Material>();
            int count = src.sharedMesh.subMeshCount;
            var mats = new Material[count];
            string room = Path.GetFileName(Folder);
            for (int i = 0; i < count; i++)
            {
                string slot = i < slots.Length && slots[i] != null ? slots[i].name : $"slot{i}";
                MaterialSpec spec = (Manifest.materials ?? Array.Empty<MaterialSpec>()).FirstOrDefault(m => m.slot == slot);
                mats[i] = Create(room, part, slot, spec);
            }
            return mats;
        }

        Material Create(string room, string part, string slot, MaterialSpec spec)
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{OperaLevelStyle.MaterialPrefix}{room}_{part}_{Sanitise(slot)}", OperaLevelStyle.ShellShader);
            mat.SetTexture("_BaseMap", Tex(spec?.baseMap));
            mat.SetTexture("_NormalMap", Tex(spec?.normalMap));
            var mask = Tex(spec?.maskMap);
            mat.SetTexture("_MaskMap", mask);
            mat.SetTexture("_Light", Light);
            mat.SetColor("_BaseColor", spec != null && ColorUtility.TryParseHtmlString(spec.tint, out Color c) ? c : Color.white);
            mat.SetFloat("_Metallic", spec?.metallic ?? 0f);
            mat.SetFloat("_Smoothness", spec?.smoothness ?? 0.3f);
            // Material families only. Leave unclassified props, emissives, clues and vistas alone.
            Vector4 finish = Vector4.zero;
            if (part == "Shell")
            {
                if (slot.EndsWith("M2FohPavement", StringComparison.Ordinal)) finish.x = 2;
                else if (slot.Contains("Breccia") || slot.Contains("Limestone")) finish.x = 1;
                else if (slot.Contains("Walnut") || slot.Contains("Oak") || slot.Contains("SideDeck")) finish.y = 1;
                else if (slot.Contains("Runner")) finish.z = 2;
                else if (slot.Contains("Velvet")) finish.z = 1;
                else if (slot.Contains("Gilt") || slot.Contains("Brass")) finish.w = 1;
            }
            mat.SetVector("_Finish", finish);
            // The fire curtain also spans the masonry reveal behind its iron leaves.
            mat.SetFloat("_StageSurface", room == "Room_STAGE" && slot == "M_C7R_m3stageDeckOak" ? 1f :
                room == "Room_PIT" && slot == "M_C7R_m3stagePaper" ? 2f :
                room == "Room_STAGE" && (slot == "M_C7R_m3stageBacking" || slot == "M_C7R_m3stageMasonry") ? 3f : 0f);
            // Only use metric joinery on the four sets whose UV basis is known.
            float surface = 0;
            if (part == "Shell")
            {
                if (room == "Room_CUBE")
                {
                    if (slot.StartsWith("M_C7R_SideCubeBoard", StringComparison.Ordinal)) surface = 1;
                    else if (slot == "M_C7R_SideCubeEdge") surface = 2;
                    else if (slot == "M_C7R_SideRecessSteel") surface = 3;
                }
                else if (room == "Room_UNDER" && slot == "M_C7R_m4backUnderStone") surface = 4;
                else if ((room == "Room_STORE" || room == "Room_XCORR") && slot == "M_C7R_MachDeck") surface = 5;
                else if (room == "Room_XCORR" && slot == "M_C7R_MachLimeBrick") surface = 6;
                else if (room == "Room_XCORR" && slot == "M_C7R_MachOilBrick") surface = 7;
            }
            mat.SetFloat("_WorkshopSurface", surface);
            mat.SetFloat("_NormalStrength", finish.x > 0 || slot.Contains("Brick") ? 1.6f : finish.y > 0 ? 1.24f : 1f);
            mat.SetFloat("_HasNormal", string.IsNullOrEmpty(spec?.normalMap) ? 0f : 1f);
            // The importer swizzle runs before BC4 compression. Use the same
            // mapping on platforms which fall back to an uncompressed format.
            var importer = mask ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mask)) as TextureImporter : null;
            mat.SetFloat("_HasMask", !mask ? 0f : importer && importer.swizzleR == TextureImporterSwizzle.A ? 2f : 1f);
            float exposure = Manifest.exposure > 0 ? Manifest.exposure : 1f;
            // Keep the pile distinct from the dark facing wood under the balconies.
            if (room == "Room_STALLS" && slot == "M_C7R_m2audOxbloodVelvet")
            {
                mat.SetColor("_BaseColor", mat.GetColor("_BaseColor") * new Color(1f, .78f, .79f));
                exposure *= 1.48f;
            }
            bool seating = room == "Room_STALLS" && part == "Shell" &&
                (slot == "M_C7R_m2audOxbloodVelvet" || slot == "M_C7R_m2audWalnut" ||
                 slot == "M_C7R_BoxFasciaEnamel" || slot == "M_C7R_BoxFasciaGilt");
            mat.SetVector("_SeatBounce", seating ? new Vector4(.29f, .205f, .15f, 0) : Vector4.zero);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Mode", part == "Emissive" ? 1f : part == "Vista" ? 2f : part == "Glass" ? 3f : 0f);
            if (part == "Glass")
            {
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
            }
            else
            {
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = -1;
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D Tex(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path.StartsWith("Assets/", StringComparison.Ordinal) ? path : $"Assets/{path}";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t == null) Debug.LogWarning($"[OperaLevelStyle] texture not found: {p}");
            return t;
        }

        static string Sanitise(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
            public string room;
            public int tris;
            public float texelsPerMetre;
            public float exposure;
            public MaterialSpec[] materials;
            public string[] hide;
            public LightSpec[] lights;
            public ProbeSpec[] probes;
        }

        [Serializable]
        public sealed class MaterialSpec
        {
            public string slot, baseMap, normalMap, maskMap, tint;
            public float smoothness, metallic;
        }

        [Serializable]
        public sealed class LightSpec
        {
            public string name, kind, color;
            public float[] position, target;
            public float intensity, range, angle;
            public bool realtime;
        }

        [Serializable]
        public sealed class ProbeSpec
        {
            public float[] center, size;
        }
    }

    /// <summary>Import settings for the compiled opera rooms: keep the Blender normals, tangents for the normal maps, the
    /// second UV as written (light atlas), no material import (OperaLevelStyle makes them); Light.exr linear BC6H.</summary>
    public sealed class OperaCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(OperaLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!Compiled) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;   // slot names only; materials replaced
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.addCollider = false;
            mi.isReadable = false;
            mi.weldVertices = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.generateSecondaryUV = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = false;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;
        }

        void OnPreprocessTexture()
        {
            if (!Compiled || !assetPath.EndsWith("/Light.exr", StringComparison.Ordinal)) return;
            var ti = (TextureImporter)assetImporter;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            // uv_atlas.py packs each room into the smallest width x height (multiples of 16), not a power-of-two
            // square; rescaling to a power of two would resample the baked light.
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 8192;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
            ps.overridden = true;
            ps.maxTextureSize = 8192;
            ps.format = TextureImporterFormat.BC6H;
            ps.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(ps);
        }
    }
}
