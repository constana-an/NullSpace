using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NullSpace.Core;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 6 snow-inn look (ArtBible/Chapter6_SnowInn_Direction.md, SnowInn_v1), Blender first: the Greybox style
    /// decorates the level (door frames, membranes, glass, nameplates, EXIT, the standing doors' see-through films);
    /// then every room with a fresh compiled asset (Art/CompiledSnowInn/&lt;levelId&gt;/&lt;roomId&gt;: Room.fbx + Light.exr +
    /// manifest, hash = level JSON + room + style + compiler scripts) shows the Blender-compiled shell (plaster, posts,
    /// nageshi, coffers, tatami, shoji, hearth, hanging lamp; Cycles-baked, OIDN-denoised light) instead of Greybox's
    /// walls / floor / ceiling / window frames, and the level's exterior asset (Exterior/: snow ground, yard walls,
    /// lanterns, pines, the inn, the bath, mountains) replaces the exterior room's floor and the Blocks it draws.
    /// A room without a fresh asset keeps the Greybox look and warns.
    /// Real-time only: the moon (cool, low, from the north) and ambient for gameplay objects, the dusk sky, fog, one
    /// Volume (ACES, bloom on amber), falling snow (world down) and bath steam (world up). Gameplay renderers keep their
    /// names; frames turn lacquer red / navy, membranes shoji paper, the safety band a faint wash. Never a collider.
    /// </summary>
    public sealed class SnowInnLevelStyle : ILevelStyle
    {
        public const string StyleName = "SnowInn_v1";
        public const string StyleVersion = "snowinn-compiled-1";          // = ihash.py STYLE_VERSION
        public const string CompiledFolder = "Assets/_Project/Art/CompiledSnowInn";
        public const string TexturesFolder = "Assets/_Project/Art/Textures/SnowInn";
        public const string ScriptsFolder = "Tools/Blender/ch6/inn";
        /// <summary>= ihash.py ROOM_SCRIPTS / EXTERIOR_SCRIPTS (their text is part of the hash).</summary>
        public static readonly string[] RoomScripts = { "igeom.py", "ihash.py", "ipal.py", "iparts.py", "compile_inn_room.py" };
        public static readonly string[] ExteriorScripts = { "igeom.py", "ihash.py", "ipal.py", "iparts.py", "compile_inn_exterior.py" };
        public const string ExteriorId = "Exterior";
        public const string ShellShader = "NullSpace/SHD_SnowInn_Compiled";
        public const string SkyShader = "NullSpace/SHD_SnowInn_Sky";
        public const string BandShader = "NullSpace/SHD_SnowInn_Band";
        public const string ParticleShader = "NullSpace/SHD_SnowInn_Particle";
        public const string IceShader = "NullSpace/SHD_SnowInn_Ice";
        public const string ShellName = "SnowInnShell";
        public const string ExteriorRootName = "SnowInnExterior";
        public const string SnowName = "SnowInn_Snowfall";
        public const string SteamPrefix = "SnowInn_Steam_";
        public const string MaterialPrefix = "MAT_Art_SnowInn_";   // generated (MAT_Art_* is git-ignored)
        public const float Exposure = 1.0f;
        /// <summary>The moon's travel direction (Unity): 9° above the horizon, from the north (§3) = compile_inn_*.py MOON.</summary>
        public static readonly Vector3 MoonDirection = new Vector3(0f, -Mathf.Sin(9f * Mathf.Deg2Rad), -Mathf.Cos(9f * Mathf.Deg2Rad));

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        public static readonly Color Lacquer = Hex("#C8322B"), FixedNavy = Hex("#1F2A3C"), Moon = Hex("#C9B8F2"), Amber = Hex("#FFC27A");
        public static readonly Color Wood = Hex("#3A2A24"), Indigo = Hex("#2F3566"), FogColour = Hex("#4E3A5C");

        readonly ILevelStyle m_Inner;

        public SnowInnLevelStyle(ILevelStyle inner) => m_Inner = inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        /// <summary>Greybox renderers a compiled room replaces (gameplay renderers are never in this list).</summary>
        /// <summary>A Greybox room renderer the compiled shell replaces. "Lamp" only as the room's own ceiling lamp
        /// (directly under Geometry): power indicators have a gameplay "Lamp" too.</summary>
        public static bool Replaced(Renderer r) =>
            r.name == "Lamp" ? r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.GeometryName
                             : Replaced(r.name);

        public static bool Replaced(string n)
        {
            if (n.EndsWith("_Glass", StringComparison.Ordinal)) return false;
            if (n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
                || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal)) return true;
            if (n.StartsWith("AxisDisc_", StringComparison.Ordinal)) return true;   // the shell draws the big disc + navy ring
            if (n.StartsWith("Window_", StringComparison.Ordinal) && n.Contains("_Frame")) return true;
            return n.StartsWith("Aperture_", StringComparison.Ordinal)
                   && (n.Contains("_Wall_") || n.Contains("_Floor") || n.Contains("_Ceiling"));
        }

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            var compiled = new List<string>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.IsExterior || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                if (!SnowInnCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, out SnowInnCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[SnowInnLevelStyle] {ctx.Level.levelId}/{room.roomId}: {why}; Greybox room kept.");
                    continue;
                }
                if (Apply(root, room, asset)) compiled.Add(room.roomId);
            }
            SnowInnCompiledRoom exterior = ApplyExterior(ctx);
            int restyled = RestyleGameplay(ctx);
            Atmosphere(ctx);
            int vents = Weather(ctx, exterior);
            bool steam = InstallSteam();
            Debug.Log($"[SnowInnLevelStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}], exterior {exterior != null}, " +
                      $"{restyled} gameplay renderers restyled, {vents} steam vents, door steam {(steam ? "SnowInn" : "none")}");
        }

        // ------------------------------------------------------------------------------------------ compiled shells

        static bool Apply(Transform root, RoomLayout room, SnowInnCompiledRoom asset)
        {
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            if (!Place(asset, "Shell", geometry, out GameObject go, out string error))
            {
                Debug.LogWarning($"[SnowInnLevelStyle] {room.roomId}: {error}; Greybox room kept.");
                return false;
            }
            int hidden = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (r.gameObject != go && Replaced(r)) { r.enabled = false; hidden++; }
            foreach (string id in asset.Manifest.furniture ?? Array.Empty<string>())
            {
                Transform block = geometry.Find($"Fixture_{id}");
                if (block != null && block.TryGetComponent(out Renderer br)) br.enabled = false;
            }
            // the room light hangs where the compiled lamp is drawn, and is warm (lights gameplay objects only)
            Transform lightT = root.Find("RoomLight");
            if (lightT != null && lightT.TryGetComponent(out Light l))
            {
                l.color = Color.Lerp(Amber, Color.white, 0.35f);
                l.intensity = room.IsRotatable ? 1.6f : 1.2f;
            }
            Debug.Log($"[SnowInnLevelStyle] {room.roomId}: compiled shell ({go.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3} tris), {hidden} Greybox renderers hidden");
            return true;
        }

        static SnowInnCompiledRoom ApplyExterior(LevelBuildContext ctx)
        {
            RoomLayout yard = ctx.Level.rooms.FirstOrDefault(r => r.IsExterior);
            if (!SnowInnCompiledRoom.TryLoad(ctx.Level.levelId, ExteriorId, out SnowInnCompiledRoom asset, out string why))
            {
                if (why != null) Debug.LogWarning($"[SnowInnLevelStyle] {ctx.Level.levelId}/{ExteriorId}: {why}; no exterior shown.");
                return null;
            }
            var root = new GameObject(ExteriorRootName).transform;
            if (!Place(asset, ExteriorId, root, out _, out string error))
            {
                Debug.LogWarning($"[SnowInnLevelStyle] {ctx.Level.levelId}: {error}; no exterior shown.");
                UnityEngine.Object.DestroyImmediate(root.gameObject);
                return null;
            }
            if (yard != null && ctx.Rooms.TryGetValue(yard.roomId, out Transform yardRoot))
            {
                Transform geometry = yardRoot.Find(GreyboxRoomBuilder.GeometryName);
                foreach (Renderer r in yardRoot.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Floor" || r.name.StartsWith("Gatehouse_", StringComparison.Ordinal)) r.enabled = false;
                foreach (string id in asset.Manifest.furniture ?? Array.Empty<string>())
                {
                    Transform block = geometry.Find($"Fixture_{id}");
                    if (block != null && block.TryGetComponent(out Renderer br)) br.enabled = false;
                }
            }
            return asset;
        }

        /// <summary>The model's mesh named <paramref name="part"/> under <paramref name="parent"/>, axis-fixed by the two
        /// markers, with the asset's baked-light material.</summary>
        static bool Place(SnowInnCompiledRoom asset, string part, Transform parent, out GameObject go, out string error)
        {
            go = null;
            MeshFilter[] parts = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter body = parts.FirstOrDefault(p => p.name == part);
            if (body == null) { error = $"{asset.Folder} has no '{part}' mesh"; return false; }
            Matrix4x4 fix = AxisFix(parts, out float err);
            if (err > 0.05f) { error = $"axis markers off by {err:F3} m"; return false; }
            go = new GameObject(part == ExteriorId ? ExteriorId : ShellName);
            go.transform.SetParent(parent, false);
            SetLocal(go.transform, fix * LocalOf(body));
            go.AddComponent<MeshFilter>().sharedMesh = body.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = asset.CreateMaterial();
            r.shadowCastingMode = ShadowCastingMode.On;   // keeps the moon out of rooms (gameplay objects inside)
            r.receiveShadows = false;                     // the static light is baked
            error = null;
            return true;
        }

        /// <summary>FBX axis fix-up: the rotation (+ mirror) that puts Axis_X at (1, 0.5, 0) and Axis_Z at (0, 0.5, 1).</summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, out float bestErr)
        {
            var refs = new List<(MeshFilter, Vector3)>();
            foreach (var (n, p) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter m = parts.FirstOrDefault(x => x.name == n);
                if (m != null) refs.Add((m, p));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = refs.Count < 2 ? float.MaxValue : float.MaxValue;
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
            if (m.determinant < 0f)
            {
                Matrix4x4 u = m * Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
                t.localRotation = u.rotation;
                Vector3 sc = u.lossyScale;
                t.localScale = new Vector3(-sc.x, sc.y, sc.z);
            }
            else
            {
                t.localRotation = m.rotation;
                t.localScale = m.lossyScale;
            }
        }

        // ------------------------------------------------------------------------------------------ gameplay look

        static Material Lit(string name, Color colour, float smoothness)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Frames lacquer red / navy, the safety band a faint indigo wash with dark-wood edge lines, the axis
        /// disc lacquer, membranes shoji paper (sealed grey; open amber unless the standing doors' see-through films
        /// already own the open look).</summary>
        static int RestyleGameplay(LevelBuildContext ctx)
        {
            Material lacquer = Lit("Lacquer", Lacquer, 0.62f);
            Material navy = Lit("FixedNavy", FixedNavy, 0.35f);
            // round 2 (user): the band reads a little more (indigo wash + indigo edge lines), still not a stripe of paint
            Material bandLine = Lit("BandLine", Hex("#3A4486"), 0.25f);
            Material band = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Band", BandShader);
            band.SetColor("_BaseColor", new Color(Indigo.r, Indigo.g, Indigo.b, 0.2f));
            EditorUtility.SetDirty(band);
            Material ice = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Ice", IceShader);
            ice.SetFloat("_Floor", 0f);
            Material iceFloor = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "IceFloor", IceShader);
            iceFloor.SetFloat("_Floor", 1f);
            EditorUtility.SetDirty(ice);
            EditorUtility.SetDirty(iceFloor);
            Material woodLight = Lit("WoodLight", Hex("#8B6A4E"), 0.25f);
            Material plate = Lit("PlateStone", Hex("#8E8A98"), 0.15f);
            Material crate = Lit("Crate", Color.white, 0.2f);
            crate.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Crate.png"));
            int n = 0;
            foreach (Transform root in ctx.Rooms.Values)
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                string mn = m != null ? m.name : "";
                bool inBand = r.transform.parent != null && r.transform.parent.name == GreyboxRoomBuilder.SafetyBandName;
                if (inBand && r.name.Contains("BandLine_")) { r.sharedMaterial = bandLine; n++; }
                else if (inBand && r.name.Contains("Band_")) { r.sharedMaterial = band; r.shadowCastingMode = ShadowCastingMode.Off; n++; }
                else if (mn == "MAT_Greybox_SignalRed") { r.sharedMaterial = lacquer; n++; }
                else if (mn == "MAT_Greybox_Navy") { r.sharedMaterial = navy; n++; }
                else if (mn == "MAT_Greybox_Ch6_Ice") { r.sharedMaterial = ice; n++; }
                else if (mn == "MAT_Greybox_Ch6_IceFloor") { r.sharedMaterial = iceFloor; r.shadowCastingMode = ShadowCastingMode.Off; n++; }
                else if (r.enabled && r.name.StartsWith("Plate_", StringComparison.Ordinal) && r.name.EndsWith("_Surface", StringComparison.Ordinal))
                { r.sharedMaterial = plate; n++; }
                else if (r.enabled && (mn == "MAT_Greybox_Ivory" || mn == "MAT_Greybox_Salmon" || mn == "MAT_Greybox_Peach")
                         && r.name.StartsWith("Fixture_", StringComparison.Ordinal)) { r.sharedMaterial = woodLight; n++; }
            }
            // movable boxes: wooden crates
            foreach (var (layout, go) in ctx.Objects)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("MAT_Greybox_", StringComparison.Ordinal))
                    { r.sharedMaterial = crate; n++; }
            Texture2D shoji = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Shoji.png");
            Material sealedPaper = Lit("ShojiSealed", Hex("#9A9AAE"), 0.05f);
            sealedPaper.SetTexture("_BaseMap", shoji);
            ctx.Graph.MembraneSealed = sealedPaper;
            if (!ctx.Level.HasStandingDoors)
            {
                Material open = GreyboxLevelStyle.GetOrCreateUnlitMaterial(MaterialPrefix + "ShojiOpen", Amber * 1.35f);
                open.SetTexture("_BaseMap", shoji);
                EditorUtility.SetDirty(open);
                ctx.Graph.MembraneOpen = open;
            }
            return n;
        }

        // ------------------------------------------------------------------------------------------ sky, light, post

        static void Atmosphere(LevelBuildContext ctx)
        {
            Material sky = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Sky", SkyShader);
            sky.SetFloat("_Exposure", 1f);
            // = igeom.py SKY_STOPS (set here: an existing material keeps old property values)
            sky.SetColor("_Horizon", Hex("#EE9080"));
            sky.SetColor("_Low", Hex("#DE7E92"));
            sky.SetColor("_Mid", Hex("#A8649A"));
            sky.SetColor("_Zenith", Hex("#563C7C"));
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            ctx.PlayerCamera.clearFlags = CameraClearFlags.Skybox;
            ctx.PlayerCamera.farClipPlane = Mathf.Max(ctx.PlayerCamera.farClipPlane, 700f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColour;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 420f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#6E4478") * 0.9f;
            RenderSettings.ambientEquatorColor = Hex("#9A5A74") * 0.7f;
            RenderSettings.ambientGroundColor = Hex("#2C2546");

            GameObject sun = GameObject.Find("Directional Light");
            if (sun != null && sun.TryGetComponent(out Light moon))
            {
                sun.name = "Moon";
                sun.transform.rotation = Quaternion.LookRotation(MoonDirection, Vector3.up);
                moon.color = Moon;
                moon.intensity = 0.7f;
                moon.shadows = LightShadows.Soft;
            }

            var cameraData = ctx.PlayerCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            var volume = new GameObject("SnowInnVolume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = VolumeProfileAsset();
        }

        static T Override<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet(out T c)) c = p.Add<T>(true);
            return c;
        }

        static VolumeProfile VolumeProfileAsset()
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}Volume.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var bloom = Override<Bloom>(profile);
            bloom.intensity.Override(0.55f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(Hex("#FFD7B0"));
            bloom.highQualityFiltering.Override(true);
            var colour = Override<ColorAdjustments>(profile);
            colour.postExposure.Override(0.35f);
            colour.contrast.Override(8f);
            colour.saturation.Override(6f);
            Override<Vignette>(profile).intensity.Override(0.22f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ------------------------------------------------------------------------------------------ snow and steam

        /// <summary>Levels with steam doors (a SteamSystem): the SnowInn presenter (billows along the sill, never a
        /// light shaft) instead of the greybox one; it registers itself through ISteamPresenter at runtime.</summary>
        static bool InstallSteam()
        {
            var system = UnityEngine.Object.FindAnyObjectByType<NullSpace.Puzzles.SteamSystem>(FindObjectsInactive.Include);
            if (system == null) return false;
            Material puff = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "SteamPuff", ParticleShader);
            puff.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Steam.png"));
            puff.SetColor("_Tint", Color.white);
            EditorUtility.SetDirty(puff);
            var presenter = system.gameObject.AddComponent<NullSpace.Rendering.SnowInnSteamPresenter>();
            presenter.PuffMaterial = puff;
            return true;
        }

        static int Weather(LevelBuildContext ctx, SnowInnCompiledRoom exterior)
        {
            RoomLayout yard = ctx.Level.rooms.FirstOrDefault(r => r.IsExterior);
            if (yard == null) return 0;
            Texture2D flake = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Flake.png");
            Texture2D puff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/TEX_SnowInn_Steam.png");
            Material snowMat = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Snow", ParticleShader);
            snowMat.SetTexture("_MainTex", flake);
            snowMat.SetColor("_Tint", new Color(0.92f, 0.9f, 1.05f, 0.9f));
            EditorUtility.SetDirty(snowMat);

            // snow over the open ground in front of the buildings (never inside a room: the box stops at the rooms)
            Vector3 c = yard.position;
            float zMax = c.z + yard.size.z * 0.5f + 0.2f;
            foreach (RoomLayout r in ctx.Level.rooms)
                if (!r.IsExterior && r.position.y > -1f && r.position.y < 6f)
                    zMax = Mathf.Min(zMax, r.position.z - r.size.z * 0.5f - r.wallThickness - 0.2f);
            float zMin = c.z - yard.size.z * 0.5f - 10f;
            var snow = new GameObject(SnowName);
            snow.transform.position = new Vector3(c.x + 4f, 14f, (zMin + zMax) * 0.5f);
            var ps = snow.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = 18f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;   // §1.5: snow falls world-down, never with a shell
            main.maxParticles = 7000;
            main.startColor = new Color(1f, 1f, 1f, 1f);
            var emission = ps.emission;
            emission.rateOverTime = 300f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(yard.size.x + 26f, 0.5f, zMax - zMin);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.95f, -0.7f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.2f;
            var pr = snow.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = snowMat;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.maxParticleSize = 0.012f;

            if (exterior?.Manifest.steam == null) return 0;
            Material steamMat = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "Steam", ParticleShader);
            steamMat.SetTexture("_MainTex", puff);
            steamMat.SetColor("_Tint", new Color(1f, 0.96f, 1f, 0.22f));
            EditorUtility.SetDirty(steamMat);
            float[] s = exterior.Manifest.steam;
            int vents = 0;
            for (int i = 0; i + 3 < s.Length; i += 4, vents++)
            {
                var go = new GameObject($"{SteamPrefix}{vents}");
                go.transform.position = new Vector3(s[i], s[i + 1], s[i + 2]);
                go.transform.rotation = Quaternion.LookRotation(Vector3.up);
                var st = go.AddComponent<ParticleSystem>();
                st.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = st.main;
                m.loop = true;
                m.prewarm = true;
                m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                m.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                m.maxParticles = 60;
                var e = st.emission;
                e.rateOverTime = 7f;
                var sh = st.shape;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = s[i + 3];
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var v = st.velocityOverLifetime;
                v.enabled = true;
                v.space = ParticleSystemSimulationSpace.World;
                v.x = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
                v.y = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);   // steam rises world-up (−CellGravity)
                v.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                var sz = st.sizeOverLifetime;
                sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                var col = st.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var rot = st.rotationOverLifetime;
                rot.enabled = true;
                rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = steamMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sortingFudge = 1f;
            }
            return vents;
        }
    }

    /// <summary>One compiled snow-inn room / exterior on disk: manifest + model + light atlas, checked against the inputs.</summary>
    public sealed class SnowInnCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public ManifestData Manifest;

        public static string FolderOf(string levelId, string roomId) => $"{SnowInnLevelStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with why == null when there simply is no compiled asset.</summary>
        public static bool TryLoad(string levelId, string roomId, out SnowInnCompiledRoom room, out string why)
        {
            room = null;
            why = null;
            string folder = FolderOf(levelId, roomId);
            string manifestPath = $"{folder}/manifest.json";
            if (!File.Exists(manifestPath)) return false;
            var manifest = JsonUtility.FromJson<ManifestData>(File.ReadAllText(manifestPath));
            string expected = HashOf($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json", roomId);
            if (manifest.hash != expected)
            {
                why = $"stale compiled asset (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run Tools/Blender/ch6/inn/compile_level.sh {levelId}";
                return false;
            }
            string fbx = roomId == SnowInnLevelStyle.ExteriorId ? "Exterior.fbx" : "Room.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{fbx}");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = $"manifest without {fbx} / Light.exr"; return false; }
            room = new SnowInnCompiledRoom { Folder = folder, Model = model, Light = light, Manifest = manifest };
            return true;
        }

        public Material CreateMaterial()
        {
            string level = Path.GetFileName(Path.GetDirectoryName(Folder));
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(
                $"{SnowInnLevelStyle.MaterialPrefix}Compiled_{level}_{Path.GetFileName(Folder)}", SnowInnLevelStyle.ShellShader);
            mat.SetTexture("_Light", Light);
            mat.SetFloat("_Exposure", SnowInnLevelStyle.Exposure);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        static byte[] Lf(string path) => Encoding.UTF8.GetBytes(File.ReadAllText(path).Replace("\r\n", "\n"));

        /// <summary>= ihash.py input_hash: sha256(level JSON (LF) \n roomId \n style \n script version).</summary>
        public static string HashOf(string levelJsonPath, string roomId)
        {
            string[] scripts = roomId == SnowInnLevelStyle.ExteriorId ? SnowInnLevelStyle.ExteriorScripts : SnowInnLevelStyle.RoomScripts;
            using var sha = SHA256.Create();
            var data = new List<byte>(Lf(levelJsonPath));
            data.AddRange(Encoding.UTF8.GetBytes($"\n{roomId}\n{SnowInnLevelStyle.StyleVersion}\n{ScriptVersion(scripts)}"));
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        public static string ScriptVersion(string[] scripts)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>();
            foreach (string rel in scripts)
            {
                data.AddRange(Encoding.UTF8.GetBytes(Path.GetFileName(rel) + "\n"));
                data.AddRange(Lf($"{SnowInnLevelStyle.ScriptsFolder}/{rel}"));
                data.Add((byte)'\n');
            }
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
            public string[] furniture;
            /// <summary>Exterior only: steam vents, flat (Unity x, y, z, radius) per vent.</summary>
            public float[] steam;
            public int lightmap;
            public float texelsPerMetre;
        }
    }

    /// <summary>Import settings for the compiled snow-inn assets (as the Boullée compiled import).</summary>
    public sealed class SnowInnCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(SnowInnLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);
        bool Texture => assetPath.StartsWith(SnowInnLevelStyle.TexturesFolder + "/", StringComparison.Ordinal);

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!Compiled) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.addCollider = false;
            mi.isReadable = false;
            mi.weldVertices = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.generateSecondaryUV = false;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.optimizeMeshVertices = false;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;
        }

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (Compiled)
            {
                ti.sRGBTexture = false;
                ti.mipmapEnabled = false;   // islands sit a few texels apart: mips would bleed neighbours together
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 4096;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("Standalone");
                ps.overridden = true;
                ps.maxTextureSize = 4096;
                ps.format = TextureImporterFormat.BC6H;
                ps.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SetPlatformTextureSettings(ps);
            }
            else if (Texture)
            {
                bool shoji = assetPath.Contains("Shoji");
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = !shoji;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = shoji ? 4 : 1;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
