using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Chapter 5 Boullée look (ArtBible/Chapter5_Boullee_Direction.md, Boullee_v1), Blender first (Ch5 contract §7.1):
    /// the Greybox style decorates the level (door frames, membranes, nameplates, EXIT, every gameplay renderer); then
    /// every room with a fresh compiled asset (Art/CompiledBoullee/&lt;levelId&gt;/&lt;roomId&gt;, manifest hash = level JSON +
    /// room + style version + the compiler scripts + the room's own entry in Data/Styles/BoulleeRooms.json) shows the Blender-compiled shell
    /// (architecture, UVs, Blender-made stone textures, Cycles-baked light: SHD_Boullee_Compiled) instead of Greybox's
    /// walls, floor, ceiling and the fixture blocks the manifest says the shell draws (a dome hall's plinth collision
    /// blocks). A room without a fresh asset keeps the Greybox look and warns.
    /// Real-time only: the sun shaft (SHD_Boullee_Shaft, analytic volume against the scene depth), bloom on the star
    /// holes and ACES (one Volume), a shadowless sun + warm bounce for the gameplay objects. Never a collider.
    /// </summary>
    public sealed class BoulleeLevelStyle : ILevelStyle
    {
        public const string StyleName = "Boullee_v1";
        public const string StyleVersion = "boullee-compiled-1";          // = bhash.py STYLE_VERSION
        public const string CompiledFolder = "Assets/_Project/Art/CompiledBoullee";
        public const string TexturesFolder = "Assets/_Project/Art/Textures/Boullee";
        public const string ScriptsFolder = "Tools/Blender/ch5/boullee";
        /// <summary>= bhash.py ROOM_SCRIPTS.</summary>
        public static readonly string[] RoomScripts = { "bgeom.py", "bhash.py", "blook2.py", "bpal.py", "bshapes.py", "compile_boullee_room.py" };
        /// <summary>C5M (2026-11-27): = bdynhash.py DYN_SCRIPTS, hashed only into rooms with a run-time ("rt…") form.</summary>
        public static readonly string[] DynamicScripts = { "bdynamic.py", "bdynhash.py", "compile_dynamic_room.py" };
        /// <summary>= bhash.py ROOMS_DATA.</summary>
        public const string RoomsData = "Assets/_Project/Data/Styles/BoulleeRooms.json";
        /// <summary>= bpal.TEXTURES order (shader _Tex0.._Tex4). Alpha = roughness (A4, gen_textures.py ROUGHNESS).</summary>
        public static readonly string[] TextureNames = { "Ashlar", "Smooth", "HallFloor", "Slab", "Dark", "Brick", "Books" };
        /// <summary>A5: textures with a trim map TEX_Boullee_&lt;name&gt;_N (normal + micro AO), shader _Nrm&lt;id&gt;.</summary>
        public static readonly int[] TrimIds = { 0, 1, 2, 3, 5, 6 };
        /// <summary>= gen_textures.py TARGET_MEAN.</summary>
        public const float TextureMean = 0.62f;
        public const string ShellShader = "NullSpace/SHD_Boullee_Compiled";
        public const string ShaftShader = "NullSpace/SHD_Boullee_Shaft";
        public const string ShellName = "BoulleeShell";
        public const string ShaftName = "BoulleeSunShaft";
        public const string MarkerPrefix = "Opening_";
        public const string MaterialPrefix = "MAT_Art_Boullee_";   // generated (MAT_Art_* is git-ignored)
        public const float Exposure = 1.45f;   // A4: albedos moved to the look-dev value ranges (mid walls ~0.4 linear)
        public const float StarGlow = 40f;
        public const float SkyLight = 2.2f;
        /// <summary>A6 night rooms: the oculus sky (the only unlit, mode-2 surface) sits at the night sky value, so the
        /// opening reads as a faint outline with a moonlit rim instead of a uniform blue disc. Stars are a separate material.</summary>
        public const float NightSkyLight = 0.15f;   // A6: tuned from shots (0.35 still read as a faint blue disc; 0.15 = sky value + moonlit crescent on the lip)
        /// <summary>The day sun on the main light (Relight); BuildSceneGuard checks the day menu backdrop against it.</summary>
        public static readonly Color SunColour = new Color(1f, 0.93f, 0.82f);
        /// <summary>The day sun's intensity on the main light (Relight); BuildSceneGuard checks the day menu backdrop against it exactly.</summary>
        public const float SunIntensity = 0.25f;

        readonly ILevelStyle m_Inner;

        public BoulleeLevelStyle(ILevelStyle inner) => m_Inner = inner;

        public string Name => StyleName;
        public IRoomPartRenderer PartRenderer => m_Inner.PartRenderer;

        /// <summary>Base-style renderers a compiled room replaces (gameplay renderers are never in this list).</summary>
        public static bool Replaced(string n) =>
            n.StartsWith("Wall_", StringComparison.Ordinal) || n == "Floor" || n.StartsWith("Floor_", StringComparison.Ordinal)
            || n == "Ceiling" || n.StartsWith("Ceiling_", StringComparison.Ordinal)
            || (n.StartsWith("Aperture_", StringComparison.Ordinal) && ReplacedAperturePiece(n));

        /// <summary>C5M: GreyboxRoomSolver cuts the wall / ceiling round an aperture into "Aperture_&lt;id&gt;_&lt;part&gt;_&lt;i&gt;"
        /// pieces; they are replaced when the part they were cut from is (the compiled shell has the hole).</summary>
        static bool ReplacedAperturePiece(string n)
        {
            // the aperture id and the part name may both contain '_': try every split between them
            int b = n.LastIndexOf('_');
            for (int a = n.IndexOf('_', "Aperture_".Length); a > 0 && a < b; a = n.IndexOf('_', a + 1))
                if (Replaced(n.Substring(a + 1, b - a - 1))) return true;
            return false;
        }

        public const string GlassMaterial = MaterialPrefix + "WindowGlass";

        /// <summary>
        /// C5M E-zone courtyard (2026-12-05): a compiled room's window panes get a far fainter glass than the greybox
        /// one. The greybox tint (8 % ivory, 45 % rim) is unlit, so under the night look's exposure it laid a milky grey
        /// veil over the moonlit court and the stars (Screenshots c5_court/night, with and without the panes). Only the
        /// look changes: the pane's collider (WindowGlass) and the gaze rays through it are untouched.
        /// </summary>
        static void StyleWindowGlass(Transform root)
        {
            Material mat = null;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith("Window_", StringComparison.Ordinal) || !r.name.EndsWith("_Glass", StringComparison.Ordinal)) continue;
                if (mat == null)
                {
                    mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(GlassMaterial, GreyboxLevelStyle.GlassShader);
                    mat.SetColor("_BaseColor", new Color(0.96f, 0.94f, 0.91f, 0.012f));
                    mat.SetColor("_RimColor", new Color(0.96f, 0.94f, 0.91f, 0.10f));
                    mat.SetColor("_StreakColor", new Color(0.96f, 0.94f, 0.91f, 0f));
                    EditorUtility.SetDirty(mat);
                }
                r.sharedMaterial = mat;
            }
        }

        public void Decorate(LevelBuildContext ctx)
        {
            m_Inner.Decorate(ctx);
            var compiled = new List<string>();
            var compiledRooms = new Dictionary<string, BoulleeCompiledRoom>();
            BoulleeCompiledRoom sunRoom = null;
            Transform sunRoot = null;
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                if (!BoulleeCompiledRoom.TryLoad(ctx.Level.levelId, room.roomId, out BoulleeCompiledRoom asset, out string why))
                {
                    if (why != null) Debug.LogWarning($"[BoulleeLevelStyle] {ctx.Level.levelId}/{room.roomId}: {why}; base room kept.");
                    continue;
                }
                if (!Apply(root, room, asset)) continue;
                StyleWindowGlass(root);
                compiled.Add(room.roomId);
                compiledRooms[room.roomId] = asset;
                // C5M: a night look of the same room (H1: entered from the crypt), switched by the entry door
                if (BoulleeCompiledRoom.TryLoad(ctx.Level.levelId, $"{room.roomId}{VariantSeparator}{NightVariant}",
                        out BoulleeCompiledRoom night, out string whyNight))
                {
                    Renderer[] nightParts = ApplyVariant(root, room, night, NightVariant, out VariantSwaps swaps, out Renderer nightSky);
                    if (nightParts != null)
                    {
                        m_NightLooks[root] = (night, nightSky);
                        nightParts = AddMoonShaft(ctx, root, room, night, nightParts);
                        m_PendingVariants.Add((root, room, night, nightParts, swaps));
                    }
                }
                else if (whyNight != null)
                    Debug.LogWarning($"[BoulleeLevelStyle] {ctx.Level.levelId}/{room.roomId}{VariantSeparator}{NightVariant}: {whyNight}; day look only.");
                if (asset.Manifest.sunTravel != null && asset.Manifest.sunTravel.sqrMagnitude > 1e-6f && asset.Manifest.report.oculus.r > 0f)
                {
                    sunRoom = asset;
                    sunRoot = root;
                }
            }
            Relight(ctx, sunRoom, sunRoot);
            foreach (var pending in m_PendingDomes) DomeReveal(ctx, pending.root, pending.asset, pending.rings);
            m_PendingDomes.Clear();
            NightRig(ctx, compiledRooms);
            TimeRig(ctx, compiledRooms);
            BeamLook(ctx);                                         // C5M P2: after the time rig (it adds BoulleeBeamTime)
            BoulleeShadowHallStyle.Decorate(ctx, compiledRooms);
            StyleGoalPads(ctx, compiledRooms);                     // C5M P6: N6's exit pad as a basalt plinth
            StyleScalableDoorMarkers(ctx, compiledRooms);          // C5M I5: brass sill strips under scalable red doors
            BoulleeThroughViewSetup.Install(ctx, compiledRooms);   // A9: after the night rig, shadow hall and doors
            BoulleeHallLook.PrepareRings(ctx, compiledRooms);      // c5-look3: H1's day coffers (the variants remember this material)
            HallVariants(ctx);                                     // C5M: after the through-view rig and its probes
            WireDomes();                                           // C5M: the reveals learn the hall's looks and shafts
            BoulleeHallLook.Install(ctx, compiledRooms);           // c5-look3: H1's seat, star anchors, west pilasters, NW landing
            PaintLooks(ctx);                                       // C5M P7: the night bridge fragments' thin, dim paint
            StyleObjects(ctx);                                     // C5M I4: boxes in light stone
            StyleD1ReturnLift(ctx);                                // C5M I6: flush basalt plinth + unlit status inlay
            BoulleeLookPass.Decorate(ctx, compiledRooms);          // C5M look pass (2026-11-29), its own class
            BoulleeLook2Style.Decorate(ctx, compiledRooms);        // c5-look2: lit lintels / dial, D1 lift walls, tomb marks, W2 inlay
            Debug.Log($"[BoulleeLevelStyle] {ctx.Level.levelId}: compiled rooms [{string.Join(", ", compiled)}] ({compiled.Count}/{ctx.Level.rooms.Count})");
        }

        readonly List<(Transform root, RoomLayout room, BoulleeCompiledRoom night, Renderer[] parts, VariantSwaps swaps)> m_PendingVariants =
            new List<(Transform, RoomLayout, BoulleeCompiledRoom, Renderer[], VariantSwaps)>();

        /// <summary>C5M: the night look's baked meshes for renderers both looks share (Stone_ blocks, Conceal_ infills).</summary>
        sealed class VariantSwaps
        {
            public readonly List<MeshFilter> Filters = new List<MeshFilter>();
            public readonly List<Mesh> Meshes = new List<Mesh>();
            public readonly List<Material> Materials = new List<Material>();
        }

        /// <summary>C5M night shaft / beam tints and the moon the mirror reflects in a hall's night look.</summary>
        public static readonly Color VariantNightShaft = new Color(0.62f, 0.72f, 0.95f) * 0.45f;
        public static readonly Color VariantNightBeam = new Color(0.62f, 0.72f, 1f, 0.05f);
        public static readonly Color VariantMoonColour = new Color(0.62f, 0.72f, 1f);
        public const float VariantMoonIntensity = 0.6f;

        /// <summary>
        /// C5M (user decision 2026-11-25): halls compiled with a night look get a <see cref="BoulleeHallVariant"/>: the
        /// manifest's <c>variantDoors</c> lead into the night look, every other door into the day look. The day look's
        /// grade is the room's existing one (the dusk volume of a night level); the night look gets the night hall grade.
        /// </summary>
        void HallVariants(LevelBuildContext ctx)
        {
            var made = new List<BoulleeHallVariant>();
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            BoulleeNightLight nightLight = InScene<BoulleeNightLight>(scene).FirstOrDefault();
            BoulleeProbeCapture probes = InScene<BoulleeProbeCapture>(scene).FirstOrDefault();
            BoulleeMirrorLight[] mirrorLights = InScene<BoulleeMirrorLight>(scene);
            foreach (var (root, room, night, nightParts, swaps) in m_PendingVariants)
            {
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                // the day look: the shell, plus its roof when it has one (N5: the star holes are in it; hidden at night)
                var day = new List<Renderer>();
                foreach (string n in new[] { ShellName, RoofName })
                {
                    Renderer dr = geometry.Find(n)?.GetComponent<Renderer>();
                    if (dr != null) day.Add(dr);
                }
                var b = new Bounds(root.TransformPoint(new Vector3(0f, room.size.y * 0.5f, 0f)), room.size + Vector3.one * 0.4f);
                GameObject dayVolume = UnityEngine.Object.FindObjectsByType<BoulleeRoomGrade>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                    .Where(g => g.Room.Contains(b.center)).Select(g => g.gameObject).FirstOrDefault();
                var nv = new GameObject($"BoulleeVolume_Night_{room.roomId}");
                var volume = nv.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 11f;
                volume.weight = 0f;
                volume.sharedProfile = NightProfileAsset(true);
                var nightRoomGrade = nv.AddComponent<BoulleeRoomGrade>();
                nightRoomGrade.Configure(b, 0.25f);
                // C5M: a room that scales / turns: the grade's box follows the shell
                if (night.Manifest.dynamic) nightRoomGrade.Follow(root.GetComponent<RoomShell>());
                nv.SetActive(false);
                var nightGrade = new Vector4(NightHallExposure, 1f + NightSaturation / 100f, 1f + 10f / 100f, 0.3f);

                var nightDoors = new HashSet<string>(night.Manifest.variantDoors ?? Array.Empty<string>());
                var centres = new List<Vector3>();
                var isNight = new List<bool>();
                foreach (DoorLayout d in room.doors)
                {
                    Transform s = sockets != null ? sockets.Find(d.socketId) : null;
                    if (s == null) continue;
                    centres.Add(s.position + s.up * (d.height * 0.5f));
                    isNight.Add(nightDoors.Contains(d.socketId));
                }
                // a level with a time of day switches every look by its time (variantDoors only pick the capture look)
                if (!isNight.Contains(true) && !(ctx.Level.sun != null && ctx.Level.sun.HasNight))
                    Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: night look has no variantDoors; it is never shown.");

                var go = new GameObject(BoulleeHallVariant.ObjectName);
                go.transform.SetParent(root, false);
                var variant = go.AddComponent<BoulleeHallVariant>();
                variant.Configure(root.GetComponent<RoomShell>(), b, day.ToArray(),
                    nightParts, dayVolume, nv, nightGrade, centres.ToArray(), isNight.ToArray());
                variant.ConfigureSwaps(swaps.Filters.ToArray(), swaps.Meshes.ToArray(), swaps.Materials.ToArray());

                var tinted = new List<Renderer>();
                var props = new List<string>();
                var dayTint = new List<Color>();
                var nightTint = new List<Color>();
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == null) continue;
                    if (r.name.StartsWith("BoulleeSunShaft_", StringComparison.Ordinal) || r.name == ShaftName)
                    {
                        tinted.Add(r); props.Add("_Color"); dayTint.Add(r.sharedMaterial.GetColor("_Color")); nightTint.Add(VariantNightShaft);
                    }
                    else if (r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == BandShader)
                    {
                        // C5M W3: the safety band inlay's stand-in for the room's lamps, per look
                        tinted.Add(r); props.Add("_RoomLight"); dayTint.Add(BandDayLight); nightTint.Add(BandNightLight);
                    }
                    else if (r.name.EndsWith("_ReflectedShaft", StringComparison.Ordinal) && r.sharedMaterial.HasProperty("_BaseColor"))
                    {
                        tinted.Add(r); props.Add("_BaseColor"); dayTint.Add(r.sharedMaterial.GetColor("_BaseColor")); nightTint.Add(VariantNightBeam);
                    }
                }
                // C5M: a night look lit from another direction (H1: the moon's coffer) has no shaft through the day's
                // aperture: the day shaft and its reflection are hidden in it (the moon beam waits for the gameplay
                // line's moon, Ch5_Night_Amendment §2)
                Vector3 nightTravel = night.Manifest.sunTravel;
                Vector3 levelTravel = ctx.Level.sun != null ? ctx.Level.sun.direction : Vector3.down;
                if (nightTravel.sqrMagnitude > 1e-6f && Vector3.Angle(nightTravel, levelTravel) > 1f)
                    for (int i = 0; i < nightTint.Count; i++) nightTint[i] = Color.clear;
                variant.ConfigureTints(tinted.ToArray(), props.ToArray(), dayTint.ToArray(), nightTint.ToArray());
                BoulleeMirrorLight mirrorLight = mirrorLights.FirstOrDefault(m => m.Hall.Contains(b.center));
                variant.ConfigureLights(mirrorLight, VariantMoonColour, VariantMoonIntensity, nightLight, probes);
                // C5M: only a hall whose main light belongs to its mirror keeps the moon off the main light at night;
                // #64: a static night look without a mirror light (S1, W1, W2, E1, D3) takes the moon like any night room
                variant.ConfigureAmbientOnly(!night.Manifest.dynamic && mirrorLight != null);
                made.Add(variant);
                Debug.Log($"[BoulleeLevelStyle] {room.roomId}: day / night looks ({isNight.Count(n => n)} night door(s) of {isNight.Count}, " +
                          $"{tinted.Count} tinted, {swaps.Filters.Count} swapped, mirror light {(mirrorLight != null ? "yes" : "no")}, day grade {(dayVolume != null ? dayVolume.name : "none")})");
            }
            m_PendingVariants.Clear();
            if (made.Count > 0)
                UnityEngine.Object.FindAnyObjectByType<BoulleeThroughViewRig>(FindObjectsInactive.Include)?.ConfigureVariants(made.ToArray());
        }

        readonly List<(Transform root, BoulleeCompiledRoom asset, Transform[] rings)> m_PendingDomes =
            new List<(Transform, BoulleeCompiledRoom, Transform[])>();
        /// <summary>C5M: the night look of a hall and its open-sky stars (null when it has none).</summary>
        readonly Dictionary<Transform, (BoulleeCompiledRoom asset, Renderer sky)> m_NightLooks =
            new Dictionary<Transform, (BoulleeCompiledRoom, Renderer)>();
        /// <summary>A8 / C5M: the reveals made by <see cref="DomeReveal"/>, their open-sky renderers and hall bounds.</summary>
        readonly List<(Transform root, BoulleeCompiledRoom asset, BoulleeDomeReveal reveal, Renderer[] nightSky, Renderer[] daySky, Bounds hall)> m_Reveals =
            new List<(Transform, BoulleeCompiledRoom, BoulleeDomeReveal, Renderer[], Renderer[], Bounds)>();

        /// <summary>
        /// C5M (2026-11-27): after the hall variants exist, each dome reveal gets its hall's looks: the variant (the
        /// active look; it swaps the rings' meshes / materials, the reveal only scales them), the night look's moon,
        /// the open-sky renderers per look (never in the variant's lists, so the two never fight over a renderer) and
        /// the light shafts in the hall, which fade while the dome is open.
        /// </summary>
        void WireDomes()
        {
            foreach (var (root, asset, reveal, nightSky, daySky, hall) in m_Reveals)
            {
                BoulleeHallVariant variant = root.GetComponentInChildren<BoulleeHallVariant>(true);
                var sky = new List<Renderer>(nightSky);
                Vector3 nightMoon = Vector3.zero;
                if (m_NightLooks.TryGetValue(root, out var nl))
                {
                    if (nl.sky != null) sky.Add(nl.sky);
                    if (nl.asset.Manifest.sunTravel.sqrMagnitude > 1e-6f) nightMoon = -nl.asset.Manifest.sunTravel.normalized;
                }
                var shafts = new List<Renderer>();
                var full = new List<float>();
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.name.StartsWith("BoulleeSunShaft_", StringComparison.Ordinal) && !r.name.StartsWith("BoulleeMoonShaft_", StringComparison.Ordinal)) continue;
                    if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_Intensity")) continue;
                    shafts.Add(r);
                    full.Add(r.sharedMaterial.GetFloat("_Intensity"));
                }
                foreach (Renderer r in sky) r.enabled = false;      // the reveal shows them (open dome, camera in the hall)
                foreach (Renderer r in daySky) r.enabled = false;
                reveal.ConfigureLooks(asset.Manifest.night, variant, nightMoon, hall, sky.ToArray(), daySky, shafts.ToArray(), full.ToArray());
                ConfigureThroats(reveal, variant, asset, nightMoon);
                Debug.Log($"[BoulleeLevelStyle] {root.name}: dome reveal looks ({(variant != null ? "day / night" : asset.Manifest.night ? "night" : "day")}, " +
                          $"{sky.Count} night sky, {daySky.Length} day sky, {shafts.Count} shafts)");
            }
            m_Reveals.Clear();
            m_NightLooks.Clear();
        }

        /// <summary>
        /// C5M #58: each ring's sun / moon coffer throat, measured from the look's ring mesh (the base asset's mesh on the
        /// ring now, the variant's swapped-in mesh for its other look): the vertices beyond the coffers' backs
        /// (dome radius + <see cref="ThroatFarMargin"/>) are the throat; its footprint across the light's direction is
        /// their bounding rectangle (the throat's walls run along the light). The reveal clips it while the dome is open.
        /// </summary>
        static void ConfigureThroats(BoulleeDomeReveal reveal, BoulleeHallVariant variant, BoulleeCompiledRoom asset, Vector3 variantLight)
        {
            int n = reveal.RingCount;
            float radius = reveal.DomeRadius;
            Vector3 baseLight = asset.Manifest.sunTravel.sqrMagnitude > 1e-6f ? -asset.Manifest.sunTravel.normalized : Vector3.up;
            var baseLook = new BoulleeDomeReveal.Throat[n];
            var variantLook = new BoulleeDomeReveal.Throat[n];
            var swaps = new Dictionary<MeshFilter, Mesh>();
            if (variant != null)
            {
                var so = new SerializedObject(variant);
                SerializedProperty filters = so.FindProperty("swapFilters"), nights = so.FindProperty("swapNightMesh");
                for (int i = 0; i < filters.arraySize && i < nights.arraySize; i++)
                    if (filters.GetArrayElementAtIndex(i).objectReferenceValue is MeshFilter f)
                        swaps[f] = nights.GetArrayElementAtIndex(i).objectReferenceValue as Mesh;
            }
            int found = 0, foundVariant = 0;
            for (int i = 0; i < n; i++)
            {
                Transform ring = reveal.RingAt(i);
                if (ring == null || !ring.TryGetComponent(out MeshFilter mf)) continue;
                baseLook[i] = MeasureThroat(mf.sharedMesh, ring, baseLight, radius);
                if (baseLook[i].Valid) found++;
                if (variant != null && swaps.TryGetValue(mf, out Mesh other) && other != null && variantLight.sqrMagnitude > 1e-6f)
                {
                    variantLook[i] = MeasureThroat(other, ring, variantLight.normalized, radius);
                    if (variantLook[i].Valid) foundVariant++;
                }
                else variantLook[i] = baseLook[i];
            }
            reveal.ConfigureThroats(baseLook, variantLook);
            Debug.Log($"[BoulleeLevelStyle] {reveal.transform.parent.name}: dome throats {found} (base look), {foundVariant} (variant look)");
        }

        /// <summary>C5M #58: beyond the coffers' backs (coffer depth 0.6 m, measured backs at R + 0.59).</summary>
        public const float ThroatFarMargin = 0.62f;

        static BoulleeDomeReveal.Throat MeasureThroat(Mesh mesh, Transform ring, Vector3 lightWorld, float radius)
        {
            var none = new BoulleeDomeReveal.Throat();
            if (mesh == null) return none;
            Vector3 lossy = ring.lossyScale;
            float k = Mathf.Max(1e-4f, Mathf.Max(Mathf.Abs(lossy.x), Mathf.Max(Mathf.Abs(lossy.y), Mathf.Abs(lossy.z))));
            float rObj = radius / k, farObj = (radius + ThroatFarMargin) / k;
            Vector3 up = ring.InverseTransformDirection(lightWorld).normalized;
            var far = new List<Vector3>();
            foreach (Vector3 v in mesh.vertices)
                if (v.sqrMagnitude > farObj * farObj && Vector3.Dot(v, up) > 0f) far.Add(v);
            if (far.Count < 4) return none;
            Vector3 c = Vector3.zero;
            foreach (Vector3 v in far) c += v;
            c /= far.Count;
            Vector3 ea = Vector3.Cross(up, c);
            if (ea.sqrMagnitude < 1e-8f) ea = Vector3.Cross(up, Vector3.right);
            ea.Normalize();
            Vector3 eb = Vector3.Cross(ea, up).normalized;
            float aMin = float.MaxValue, aMax = float.MinValue, bMin = float.MaxValue, bMax = float.MinValue;
            foreach (Vector3 v in far)
            {
                float a = Vector3.Dot(v - c, ea), b = Vector3.Dot(v - c, eb);
                aMin = Mathf.Min(aMin, a); aMax = Mathf.Max(aMax, a);
                bMin = Mathf.Min(bMin, b); bMax = Mathf.Max(bMax, b);
            }
            const float pad = 0.03f;   // the walls lie on the footprint's edge
            Vector3 o = c + ea * ((aMin + aMax) * 0.5f) + eb * ((bMin + bMax) * 0.5f);
            float ha = (aMax - aMin) * 0.5f + pad / k, hb = (bMax - bMin) * 0.5f + pad / k;
            Debug.Log($"[BoulleeLevelStyle] {ring.name} ({mesh.name}): throat {far.Count} far vertices, footprint {2f * ha * k:F2} x {2f * hb * k:F2} m");
            return new BoulleeDomeReveal.Throat
            {
                o = new Vector4(o.x, o.y, o.z, rObj),
                a = (Vector4)(ea / ha),
                b = (Vector4)(eb / hb),
                u = (Vector4)up,
            };
        }

        /// <summary>The shell's transform under the room's Geometry: the compiled opening markers fitted to the
        /// gameplay sockets (false, with a warning, when the model has no shell or the openings do not match).</summary>
        static bool Align(Transform root, RoomLayout room, BoulleeCompiledRoom asset, out Transform geometry,
            out MeshFilter[] parts, out MeshFilter shell, out Matrix4x4 best, out float err, out int openings)
        {
            geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
            parts = asset.Model.GetComponentsInChildren<MeshFilter>(true);
            shell = parts.FirstOrDefault(p => p.name == "Shell");
            best = Matrix4x4.identity;
            err = 0f;
            openings = 0;
            if (geometry == null || shell == null)
            {
                Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: Room.fbx has no Shell; base room kept.");
                return false;
            }
            var references = new List<(MeshFilter marker, Vector3 reference)>();
            foreach (MeshFilter m in parts.Where(p => p.name.StartsWith(MarkerPrefix, StringComparison.Ordinal)))
            {
                string id = m.name.Substring(MarkerPrefix.Length);
                Transform s = sockets != null ? sockets.Find(id) : null;
                DoorLayout door = room.doors.Find(d => d.socketId == id);
                if (s == null || door == null) continue;
                Vector3 world = s.position + s.up * (door.height * 0.5f) - s.forward * (room.wallThickness * 0.5f + 0.01f);
                references.Add((m, geometry.InverseTransformPoint(world)));
            }
            openings = references.Count;
            best = AxisFix(parts, references, out err);
            if ((openings == 0 && room.doors.Count > 0) || err > 0.05f)
            {
                Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: openings do not match the sockets (worst {err:F3} m over {openings}); base room kept.");
                return false;
            }
            return true;
        }

        public const string VariantSeparator = "@";
        /// <summary>C5M: the night look of a hall (<c>&lt;roomId&gt;@Night</c> in BoulleeRooms.json, its own bake).</summary>
        public const string NightVariant = "Night";

        /// <summary>C5M: a second compiled look of the room, added hidden next to the base shell (same material setup,
        /// its own light map) and its star field if it has one (C5M W2 night: the skylights' stars, depth-tested);
        /// <see cref="BoulleeHallVariant"/> switches between them. The look's renderers (all disabled), or null when it
        /// cannot be placed.</summary>
        static Renderer[] ApplyVariant(Transform root, RoomLayout room, BoulleeCompiledRoom asset, string variant, out VariantSwaps swaps,
            out Renderer skyStars)
        {
            swaps = new VariantSwaps();
            skyStars = null;
            if (!Align(root, room, asset, out Transform geometry, out MeshFilter[] parts, out MeshFilter shell, out Matrix4x4 best,
                    out float err, out int openings)) return null;
            var go = new GameObject($"{ShellName}{VariantSeparator}{variant}");
            go.transform.SetParent(geometry, false);
            SetLocal(go.transform, best * LocalOf(shell));
            go.AddComponent<MeshFilter>().sharedMesh = shell.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            SetupShellRenderer(renderer, root, asset);
            ConfigureRealtimeLamps(renderer.sharedMaterial, asset, go.transform, geometry, room);
            renderer.enabled = false;
            var looks = new List<Renderer> { renderer };
            // C5M night (N5): the night look's own overhead part (the moon window, no star holes)
            Renderer roof = AddRoof(geometry, room, parts, best, renderer.sharedMaterial, $"{RoofName}{VariantSeparator}{variant}");
            if (roof != null) { roof.enabled = false; looks.Add(roof); }
            MeshFilter stars = parts.FirstOrDefault(p => p.name == StarsName);
            if (stars != null)
            {
                Transform st = AddStars(geometry, best * LocalOf(stars), stars.sharedMesh, StarsName, SkylightStarsMaterial,
                    CompareFunction.LessEqual);
                st.name = $"BoulleeStars{VariantSeparator}{variant}";
                Renderer sr = st.GetComponent<Renderer>();
                sr.enabled = false;
                looks.Add(sr);
            }
            // the fixture blocks / concealed infills the day look already drew on their own renderers: same objects, the
            // night bake's mesh and material (else they keep the day's light, sun patches and all, in the night hall)
            foreach (MeshFilter part in parts)
            {
                string target;
                if (part.name.StartsWith(ConcealInfillPrefix, StringComparison.Ordinal))
                    target = GreyboxRoomSolver.ConcealPanelPrefix + part.name.Substring(ConcealInfillPrefix.Length);
                else if (part.name.StartsWith(FixtureStonePrefix, StringComparison.Ordinal))
                    target = "Fixture_" + part.name.Substring(FixtureStonePrefix.Length);
                else continue;
                Transform panel = geometry.Find(target);
                if (panel == null || !panel.TryGetComponent(out MeshFilter filter) || !panel.TryGetComponent(out MeshRenderer _))
                {
                    Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: {variant} Room.fbx has {part.name} but the room has no {target} renderer; day look only.");
                    continue;
                }
                Matrix4x4 local = best * LocalOf(part);
                Vector3 pos = local.GetColumn(3);
                if ((panel.localPosition - pos).sqrMagnitude > 1e-6f)
                    Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: {variant} {part.name} sits {Vector3.Distance(panel.localPosition, pos):F4} m from the day one; drawn at the day pose.");
                swaps.Filters.Add(filter);
                swaps.Meshes.Add(part.sharedMesh);
                swaps.Materials.Add(renderer.sharedMaterial);
            }
            // C5M (2026-11-27): the dome's rings are the same objects in both looks (the reveal scales them): the night
            // bake's ring meshes and material are swapped in like the blocks above; the night sky over the open dome
            // goes to the reveal (never to the variant: the reveal alone switches it)
            BoulleeCompiledRoom.ReportData.Dome dome = asset.Manifest.report.dome;
            int ringSwaps = 0;
            if (dome != null && dome.rings != null && dome.rings.Length > 0)
            {
                for (int i = 0; i < dome.rings.Length; i++)
                {
                    MeshFilter part = parts.FirstOrDefault(p => p.name == dome.rings[i].name);
                    Transform day = geometry.Find($"{DomeRingPrefix}{i:00}");
                    if (part == null || day == null || !day.TryGetComponent(out MeshFilter dayFilter))
                    {
                        Debug.LogWarning($"[BoulleeLevelStyle] {asset.LevelId}/{room.roomId}: {variant} dome ring {dome.rings[i].name} " +
                                         $"{(part == null ? "missing in its Room.fbx" : "has no day ring")}; the {variant} look keeps the day's rings.");
                        continue;
                    }
                    Matrix4x4 local = best * LocalOf(part);
                    Vector3 pos = local.GetColumn(3);
                    if ((day.localPosition - pos).sqrMagnitude > 1e-6f)
                        Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: {variant} {part.name} pivot is {Vector3.Distance(day.localPosition, pos):F4} m from the day ring's; drawn at the day pose.");
                    swaps.Filters.Add(dayFilter);
                    swaps.Meshes.Add(part.sharedMesh);
                    swaps.Materials.Add(renderer.sharedMaterial);
                    ringSwaps++;
                }
                MeshFilter sky = parts.FirstOrDefault(p => p.name == SkyStarsName);
                if (sky != null)
                {
                    Transform skyT = AddStars(geometry, best * LocalOf(sky), sky.sharedMesh, SkyStarsName,
                        $"{SkyStarsName}_{asset.LevelId}_{room.roomId}");
                    skyT.name = $"BoulleeSkyStars{VariantSeparator}{variant}";
                    skyStars = skyT.GetComponent<Renderer>();
                    skyStars.sharedMaterial.SetVector("_DomeCentre", geometry.TransformPoint(new Vector3(0f, dome.centre, 0f)));
                    // drawn only on the open-sky shell (the shell's depth would hide them; the stencil keeps them off the rings)
                    OnOpenSky(skyStars.sharedMaterial, "_StarZTest");
                    skyStars.sharedMaterial.SetFloat("_CentreOcclusion", 0f);
                    EditorUtility.SetDirty(skyStars.sharedMaterial);
                    skyStars.enabled = false;
                }
            }
            Debug.Log($"[BoulleeLevelStyle] {room.roomId}: {variant} shell ({shell.sharedMesh.triangles.Length / 3} tris, atlas {asset.Light.width}), " +
                      $"worst opening error {err:F3} m over {openings}{(stars != null ? ", stars" : "")}" +
                      $"{(ringSwaps > 0 ? $", {ringSwaps} dome rings" : "")}{(skyStars != null ? ", sky stars" : "")}");
            return looks.ToArray();
        }

        public const string BandShader = "NullSpace/SHD_Boullee_Band";
        /// <summary>C5M W3: the band inlay's dark stone and the bronze of its fillet / edge lines (linear).</summary>
        public static readonly Color BandInlayColour = new Color(0.13f, 0.12f, 0.11f);
        public static readonly Color BandBronzeColour = new Color(0.40f, 0.28f, 0.15f);
        /// <summary>C5M W3: the band's light per look (SHD_Boullee_Band _RoomLight, linear).</summary>
        public static readonly Color BandDayLight = new Color(0.95f, 0.88f, 0.78f), BandNightLight = new Color(0.55f, 0.42f, 0.28f);

        /// <summary>
        /// C5M W3 (rotatable cube): the greybox safety band stays (same boxes, names and positions under
        /// Geometry/SafetyBand, never a collider: RoomRotationController finds them there and flashes _BaseColor red on a
        /// refused turn); in Boullee_v1 it is drawn as an inlay of darker stone with a fine bronze fillet (band paint)
        /// and bronze strips (its edge lines), SHD_Boullee_Band, instead of flat ivory / navy paint.
        /// </summary>
        static void StyleSafetyBand(Transform geometry, RoomLayout room, Material shellMaterial)
        {
            Transform band = geometry.Find(GreyboxRoomBuilder.SafetyBandName);
            if (band == null) return;
            if (Shader.Find(BandShader) == null) { Debug.LogWarning($"[BoulleeLevelStyle] {BandShader} missing; greybox band kept."); return; }
            Texture grain = shellMaterial != null && shellMaterial.HasProperty("_Tex4") ? shellMaterial.GetTexture("_Tex4") : null;
            Material inlay = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}BandInlay", BandShader);
            inlay.SetTexture("_Tex", grain);
            inlay.SetColor("_BaseColor", BandInlayColour);
            inlay.SetFloat("_Metal", 0f);
            inlay.SetVector("_Fillet", new Vector4(0.05f, 0.022f, 0f, 0f));
            inlay.SetColor("_FilletColour", BandBronzeColour);
            inlay.SetColor("_RoomLight", BandDayLight);
            inlay.SetFloat("_Exposure", Exposure);
            // C5M I4 (Playtest_Ch5_ExpertReview_v1 §2): W3 is the library; its band (the only rotatable room in Boullee
            // levels) reads as book shelves instead of near-black panels. A refused turn still floods it red.
            inlay.SetFloat("_Books", 1f);
            inlay.SetColor("_BooksRef", BandInlayColour);
            EditorUtility.SetDirty(inlay);
            Material bronze = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}BandBronze", BandShader);
            bronze.SetTexture("_Tex", grain);
            bronze.SetColor("_BaseColor", BandBronzeColour);
            bronze.SetFloat("_Metal", 1f);
            bronze.SetVector("_Fillet", Vector4.zero);
            bronze.SetColor("_RoomLight", BandDayLight);
            bronze.SetFloat("_Exposure", Exposure);
            EditorUtility.SetDirty(bronze);
            int fills = 0, lines = 0;
            foreach (Renderer r in band.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<Collider>() != null)
                    throw new InvalidOperationException($"{room.roomId}: safety band renderer {r.name} has a collider.");
                // band paint split round an opening is named Aperture_<id>_Band_* / Aperture_<id>_BandLine_*
                if (r.name.Contains("BandLine_")) { r.sharedMaterial = bronze; lines++; }
                else if (r.name.Contains("Band_")) { r.sharedMaterial = inlay; fills++; }
                else continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            // C5M I4 (review: "a less saturated red disc"): the axis discs keep the rotation red's meaning in a muted
            // oxblood bronze that sits in the stone instead of a flat signal-red sticker
            Material disc = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}AxisDisc", BandShader);
            disc.SetTexture("_Tex", grain);
            disc.SetColor("_BaseColor", AxisDiscColour);
            disc.SetFloat("_Metal", 1f);
            disc.SetFloat("_Books", 0f);
            disc.SetVector("_Fillet", Vector4.zero);
            disc.SetColor("_RoomLight", BandDayLight);
            disc.SetFloat("_Exposure", Exposure);
            EditorUtility.SetDirty(disc);
            int discs = 0;
            foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true))
                if (r.name == "AxisDisc_Pos" || r.name == "AxisDisc_Neg") { r.sharedMaterial = disc; discs++; }
            Debug.Log($"[BoulleeLevelStyle] {room.roomId}: safety band as stone inlay ({fills} fills, {lines} bronze lines, book shelves), {discs} bronze axis discs");
        }

        /// <summary>C5M I4: the axis disc's muted oxblood bronze (the greybox disc is Signal Red).</summary>
        public static readonly Color AxisDiscColour = new Color(0.32f, 0.18f, 0.13f);

        /// <summary>C5M P6: replace the bright pink greybox ExitPad / Navy EXIT label inside compiled Boullée rooms
        /// (Room_N6) with a recessed dark-basalt plinth and gilt-bronze fillet matching the Monument vocabulary.</summary>
        static void StyleGoalPads(LevelBuildContext ctx, Dictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (Shader.Find(BandShader) == null) return;
            foreach (var (goal, room, zone) in ctx.Goals)
            {
                if (goal.ending || zone == null || !compiled.ContainsKey(room.roomId)) continue;
                Transform pad = zone.transform.Find("ExitPad");
                if (pad != null && pad.TryGetComponent(out Renderer pr))
                {
                    Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}ExitPad", BandShader);
                    mat.SetColor("_BaseColor", new Color(0.085f, 0.080f, 0.075f, 1f));
                    mat.SetFloat("_Metal", 0f);
                    mat.SetVector("_Fillet", new Vector4(0.09f, 0.03f, 0f, 0f));
                    mat.SetColor("_FilletColour", BandBronzeColour);
                    mat.SetColor("_RoomLight", new Color(0.75f, 0.68f, 0.58f, 1f));
                    mat.SetFloat("_Exposure", Exposure);
                    EditorUtility.SetDirty(mat);
                    pr.sharedMaterial = mat;
                    pad.localPosition = Vector3.up * 0.003f;
                    pad.localScale = new Vector3(goal.size.x, 0.005f, goal.size.z);
                }
                Transform label = zone.transform.Find("ExitLabel");
                if (label != null && label.TryGetComponent(out TextMesh tm))
                {
                    tm.color = new Color(0.72f, 0.56f, 0.30f, 0.92f);
                    label.localPosition = Vector3.up * 0.009f;
                    label.localScale = Vector3.one * 0.72f;
                }
                Transform skylight = zone.transform.Find("Skylight");
                if (skylight != null && skylight.TryGetComponent(out Light sl))
                {
                    sl.color = new Color(1f, 0.88f, 0.70f);
                    sl.intensity = 3.2f;
                    sl.spotAngle = 55f;
                }
            }
        }

        /// <summary>C5M I5: slim inlaid brass sill markers under reconfigurable doors in scalable rooms so
        /// players can visually judge each door's scaled width at a glance.</summary>
        static void StyleScalableDoorMarkers(LevelBuildContext ctx, Dictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (Shader.Find(BandShader) == null) return;
            Material brass = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}ScaleDoorBrass", BandShader);
            brass.SetColor("_BaseColor", BandBronzeColour * 1.45f);
            brass.SetFloat("_Metal", 1f);
            brass.SetVector("_Fillet", Vector4.zero);
            brass.SetColor("_RoomLight", BandDayLight);
            brass.SetFloat("_Exposure", Exposure);
            EditorUtility.SetDirty(brass);
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!room.IsScalable || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                if (sockets == null) continue;
                foreach (DoorLayout door in room.doors)
                {
                    if (!door.IsReconfigurable || door.IsHatch) continue;
                    Transform socket = sockets.Find(door.socketId);
                    if (socket == null || socket.Find($"BoulleeScaleMarker_{door.socketId}") != null) continue;
                    var marker = new GameObject($"BoulleeScaleMarker_{door.socketId}");
                    marker.transform.SetParent(socket, false);
                    marker.transform.localPosition = new Vector3(0f, 0.012f, -0.32f);
                    marker.transform.localScale = new Vector3(door.width * 0.88f, 0.022f, 0.08f);
                    marker.AddComponent<MeshFilter>().sharedMesh = cube;
                    var mr = marker.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = brass;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        /// <summary>SHD_Boullee_Compiled's real-time lamp slots (_RtLampP/C/D 0..5).</summary>
        public const int MaxRtLamps = 6;

        /// <summary>
        /// C5M (2026-11-27): a room that scales / rotates at run time (manifest <c>dynamic</c>, compile_dynamic_room.py)
        /// has ambient occlusion in its light map; the shell material gets the room's real-time lamps in the SHELL's
        /// object space (position, range and softness in object units, intensity x units²), so the light scales and
        /// turns with the room exactly as the stone does (no Unity light: nothing leaks into the next room, nothing
        /// depends on the light's range not following the transform). Every other room: _RtRoom 0 (baked light).
        /// The Conceal_ / Stone_ parts share the shell's object space (same origin, same import transform).
        /// </summary>
        static void ConfigureRealtimeLamps(Material mat, BoulleeCompiledRoom asset, Transform shell, Transform geometry, RoomLayout room)
        {
            BoulleeCompiledRoom.ManifestData m = asset.Manifest;
            mat.SetFloat("_RtRoom", m.dynamic ? 1f : 0f);
            int n = m.dynamic && m.rtLamps != null ? Mathf.Min(MaxRtLamps, m.rtLamps.Length) : 0;
            if (m.dynamic && m.rtLamps != null && m.rtLamps.Length > MaxRtLamps)
                Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: {m.rtLamps.Length} real-time lamps, the shader takes {MaxRtLamps}.");
            static Vector4 Rgb(float[] a) => a != null && a.Length >= 3 ? new Vector4(a[0], a[1], a[2], 0f) : Vector4.zero;
            mat.SetVector("_RtAmbient", m.dynamic ? Rgb(m.rtAmbient) : Vector4.zero);
            mat.SetVector("_RtBounce", m.dynamic ? Rgb(m.rtBounce) : Vector4.zero);
            mat.SetFloat("_RtLampCount", n);
            // C5M look pass: the outside faces (finish EXTERIOR) of a pavilion seen from E1's windows
            float[] ex = m.dynamic ? m.rtExterior : null;
            if (ex != null && ex.Length >= 9)
            {
                Vector3 sd = geometry.TransformDirection(new Vector3(ex[0], ex[1], ex[2])).normalized;
                mat.SetVector("_RtExtSun", new Vector4(sd.x, sd.y, sd.z, 0f));
                mat.SetVector("_RtExtSunC", new Vector4(ex[3], ex[4], ex[5], 0f));
                mat.SetVector("_RtExtSky", new Vector4(ex[6], ex[7], ex[8], 0f));
            }
            else
            {
                mat.SetVector("_RtExtSun", new Vector4(0f, 1f, 0f, 0f));
                mat.SetVector("_RtExtSunC", Vector4.zero);
                mat.SetVector("_RtExtSky", Vector4.zero);
            }
            // object units per room-local metre (the shell's import scale; the room is at scale 1 while it is built)
            float k = shell.InverseTransformVector(geometry.TransformVector(Vector3.right)).magnitude;
            for (int i = 0; i < MaxRtLamps; i++)
            {
                Vector4 pos = Vector4.zero, col = Vector4.zero, dir = new Vector4(0f, -1f, 0f, 0f);
                if (i < n)
                {
                    BoulleeCompiledRoom.RtLamp l = m.rtLamps[i];
                    Vector3 p = shell.InverseTransformPoint(geometry.TransformPoint(new Vector3(l.x, l.y, l.z)));
                    Vector3 d = shell.InverseTransformVector(geometry.TransformVector(new Vector3(l.dx, l.dy, l.dz))).normalized;
                    pos = new Vector4(p.x, p.y, p.z, Mathf.Max(0.01f, l.range * k));
                    float e = l.intensity * k * k;
                    col = new Vector4(l.r * e, l.g * e, l.b * e, l.soft * k * l.soft * k);
                    dir = new Vector4(d.x, d.y, d.z, Mathf.Clamp01(l.spot));
                }
                mat.SetVector($"_RtLampP{i}", pos);
                mat.SetVector($"_RtLampC{i}", col);
                mat.SetVector($"_RtLampD{i}", dir);
            }
            EditorUtility.SetDirty(mat);
        }

        static void SetupShellRenderer(MeshRenderer renderer, Transform root, BoulleeCompiledRoom asset)
        {
            renderer.sharedMaterial = asset.CreateMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (asset.Manifest.report.pit.compiled)   // A4: the mirror's light fades out a few metres down the pit
                renderer.sharedMaterial.SetVector("_PitFade", new Vector4(root.position.y + asset.Manifest.report.pit.surface, PitLightFade,
                    root.position.y + asset.Manifest.size.y, 1f));   // A13: and none above the ceiling (the vault)
            if (asset.Manifest.report.pit.compiled)
            {
                // A14 (Ch5_A14_Plan P0.1): the floor far below keeps more of its faint baked light and the depths fade
                // into a dim cool haze, so the pit reads "very deep, and it has a bottom" instead of a black rectangle;
                // P0.2: the mirror's light on walls / pilasters is held down so their stripes do not out-shout the bridge
                float pitDepth = asset.Manifest.report.pit.surface - asset.Manifest.report.pit.bottom;
                renderer.sharedMaterial.SetVector("_PitFloor", new Vector4(PitFloorGain, PitHazeAmount, PitHazeFrom, pitDepth));
                renderer.sharedMaterial.SetVector("_PitHaze", PitHaze);
                if (asset.Manifest.realtimeSun) renderer.sharedMaterial.SetVector("_WallSun", new Vector4(WallRealtimeSun, 0f, 0f, 0f));
            }
        }

        bool Apply(Transform root, RoomLayout room, BoulleeCompiledRoom asset)
        {
            if (!Align(root, room, asset, out Transform geometry, out MeshFilter[] parts, out MeshFilter shell, out Matrix4x4 best,
                    out float err, out int openings)) return false;
            var hiddenFixtures = new HashSet<string>((asset.Manifest.hiddenFixtures ?? Array.Empty<string>()).Select(id => $"Fixture_{id}"));
            // C5M: base-style parts the shell draws itself (window frames, skylight frames); never colliders
            hiddenFixtures.UnionWith(asset.Manifest.hiddenParts ?? Array.Empty<string>());
            int hidden = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (Replaced(r.name) || hiddenFixtures.Contains(r.name)) { r.enabled = false; hidden++; }

            var go = new GameObject(ShellName);
            go.transform.SetParent(geometry, false);
            SetLocal(go.transform, best * LocalOf(shell));
            go.AddComponent<MeshFilter>().sharedMesh = shell.sharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            SetupShellRenderer(renderer, root, asset);
            ConfigureRealtimeLamps(renderer.sharedMaterial, asset, go.transform, geometry, room);
            ApplyConcealInfills(geometry, room, parts, best, renderer.sharedMaterial);
            AddRoof(geometry, room, parts, best, renderer.sharedMaterial);
            AddRoomProbe(geometry, room, !asset.Manifest.dynamic);
            if (room.IsRotatable) StyleSafetyBand(geometry, room, renderer.sharedMaterial);
            MeshFilter stars = parts.FirstOrDefault(p => p.name == StarsName);
            if (stars != null) AddStars(geometry, best * LocalOf(stars), stars.sharedMesh);
            // A8 (Ch5_A8_Plan P0): the dome that closes over the hall: ring renderers (same material as the shell, pivot on
            // the dome centre) and the real sky over the open hall; the moment itself is wired after Relight (the shaft)
            BoulleeCompiledRoom.ReportData.Dome dome = asset.Manifest.report.dome;
            if (dome != null && dome.radius > 0f && (dome.rings == null || dome.rings.Length == 0))
                Debug.LogWarning($"[BoulleeLevelStyle] {asset.LevelId}/{room.roomId}: the room has a dome but its compiled asset " +
                                 "has no rings (no DomeRing_* in the manifest); no dome reveal.");
            if (dome != null && dome.rings != null && dome.rings.Length > 0)
            {
                var ringTransforms = new Transform[dome.rings.Length];
                for (int i = 0; i < dome.rings.Length; i++)
                {
                    MeshFilter part = parts.FirstOrDefault(p => p.name == dome.rings[i].name);
                    if (part == null)
                    {
                        Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: Room.fbx has no {dome.rings[i].name}; dome reveal off.");
                        ringTransforms = null;
                        break;
                    }
                    var rg = new GameObject($"{DomeRingPrefix}{i:00}");
                    rg.transform.SetParent(geometry, false);
                    SetLocal(rg.transform, best * LocalOf(part));
                    rg.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                    var rr = rg.AddComponent<MeshRenderer>();
                    rr.sharedMaterial = renderer.sharedMaterial;
                    rr.shadowCastingMode = ShadowCastingMode.Off;
                    rr.receiveShadows = false;
                    ringTransforms[i] = rg.transform;
                }
                MeshFilter sky = parts.FirstOrDefault(p => p.name == SkyStarsName);
                if (sky != null)
                {
                    Transform skyT = AddStars(geometry, best * LocalOf(sky), sky.sharedMesh, SkyStarsName);
                    skyT.GetComponent<Renderer>().sharedMaterial.SetVector("_DomeCentre",
                        geometry.TransformPoint(new Vector3(0f, dome.centre, 0f)));
                }
                if (ringTransforms != null) m_PendingDomes.Add((root, asset, ringTransforms));
            }
            Debug.Log($"[BoulleeLevelStyle] {room.roomId}: compiled shell ({shell.sharedMesh.triangles.Length / 3} tris, atlas {asset.Light.width}), " +
                      $"worst opening error {err:F3} m over {openings}, {hidden} base renderers hidden");
            return true;
        }

        /// <summary>C5M (N5): Room.fbx part with everything overhead (the cenotaph sphere's upper half, its soffits, the
        /// oculus and the star holes).</summary>
        public const string RoofPartName = "Roof";
        public const string RoofName = "BoulleeRoof";
        /// <summary>The roof's render queue: still the opaque pass (URP draws queues up to 2500 as opaque), but at the
        /// queue the anamorph paint baker and its stand-spot check skip (<c>renderQueue &gt;= 2450</c>): a vault seen
        /// from below is never a floor the figure's eye could stand on, nor a surface its paint should land on.</summary>
        public const int RoofRenderQueue = 2450;

        /// <summary>C5M (N5): the overhead part drawn by its own renderer, a copy of the shell's material (same atlas)
        /// at <see cref="RoofRenderQueue"/>. Never a collider.</summary>
        static Renderer AddRoof(Transform geometry, RoomLayout room, MeshFilter[] parts, Matrix4x4 best, Material shellMaterial,
            string name = RoofName)
        {
            MeshFilter part = parts.FirstOrDefault(p => p.name == RoofPartName);
            if (part == null) return null;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{shellMaterial.name}_Roof", ShellShader);
            mat.CopyPropertiesFromMaterial(shellMaterial);
            mat.renderQueue = RoofRenderQueue;
            EditorUtility.SetDirty(mat);
            var go = new GameObject(name);
            go.transform.SetParent(geometry, false);
            SetLocal(go.transform, best * LocalOf(part));
            go.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Debug.Log($"[BoulleeLevelStyle] {room.roomId}: {name} ({part.sharedMesh.triangles.Length / 3} tris, queue {RoofRenderQueue})");
            return r;
        }

        /// <summary>C5M (S1): Room.fbx part with a concealed door's stone infill (flush with the wall, the shell's atlas).</summary>
        public const string ConcealInfillPrefix = "Conceal_";
        /// <summary>C5M (S1): Room.fbx part with a Block fixture's dressed stone, drawn on the block's own renderer.</summary>
        public const string FixtureStonePrefix = "Stone_";

        /// <summary>
        /// C5M (S1, Ch5 §2.3): the compiled shell cuts a concealed door as a real opening and exports the stone that fills
        /// it as <c>Conceal_&lt;socketId&gt;</c>. It is drawn on the door's own <c>ConcealPanel_&lt;socketId&gt;</c> object
        /// (mesh + the shell's material; same object, so the reveal still hides it by name and the figure's infill paint
        /// still lands on it). The panel's collider is in Collision and is not touched.
        /// </summary>
        static void ApplyConcealInfills(Transform geometry, RoomLayout room, MeshFilter[] parts, Matrix4x4 best, Material material)
        {
            foreach (MeshFilter part in parts)
            {
                // Conceal_<socket> -> ConcealPanel_<socket>; Stone_<fixture> -> Fixture_<fixture> (a block kept as its own
                // object: the anamorph paint baker splits paint at object edges)
                string target;
                if (part.name.StartsWith(ConcealInfillPrefix, StringComparison.Ordinal))
                    target = GreyboxRoomSolver.ConcealPanelPrefix + part.name.Substring(ConcealInfillPrefix.Length);
                else if (part.name.StartsWith(FixtureStonePrefix, StringComparison.Ordinal))
                    target = "Fixture_" + part.name.Substring(FixtureStonePrefix.Length);
                else continue;
                Transform panel = geometry.Find(target);
                if (panel == null || !panel.TryGetComponent(out MeshFilter filter) || !panel.TryGetComponent(out MeshRenderer pr))
                {
                    Debug.LogWarning($"[BoulleeLevelStyle] {room.roomId}: Room.fbx has {part.name} but the room has no {target} renderer; not drawn.");
                    continue;
                }
                if (panel.GetComponent<Collider>() != null)
                    throw new InvalidOperationException($"{room.roomId}: {panel.name} carries a collider (presentation contract)");
                SetLocal(panel, best * LocalOf(part));
                filter.sharedMesh = part.sharedMesh;
                pr.sharedMaterial = material;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
        }

        public const string StarsName = "Stars";
        public const string StarsShader = "NullSpace/SHD_Boullee_Stars";

        /// <summary>A6: the Blender star catalog (Room.fbx "Stars": one tiny quad per star) drawn by SHD_Boullee_Stars,
        /// which keeps every star 1-3 px wide on screen. Same transform as the shell. Never a collider.</summary>
        internal static Transform AddStars(Transform geometry, Matrix4x4 local, Mesh mesh, string kind = StarsName,
            string materialName = null, CompareFunction zTest = CompareFunction.Always)
        {
            bool sky = kind == SkyStarsName;
            var go = new GameObject(sky ? "BoulleeSkyStars" : "BoulleeStars");
            go.transform.SetParent(geometry, false);
            SetLocal(go.transform, local);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}{materialName ?? (sky ? SkyStarsName : StarsName)}", StarsShader);
            mat.SetFloat("_SkyMode", sky ? 1f : 0f);       // A8: the open sky at infinity
            mat.SetFloat("_SkyDistance", 120f);
            mat.SetFloat("_RevealFade", 0.3f);
            mat.SetFloat("_Gain", StarGain);
            mat.SetFloat("_Gamma", StarGamma);
            mat.SetFloat("_Floor", 0.012f);
            mat.SetFloat("_CoreSigma", 0.55f);
            // A11 (Ch5_A11_Plan P3.7): the bright stars carry a visible small halo (A6-A10: 1.25 px x 0.18 was lost)
            mat.SetFloat("_HaloSigma", 1.9f);
            mat.SetFloat("_Halo", 0.42f);
            // A14 (P1.4): halos no longer cut to half discs by the coffer ribs
            mat.SetFloat("_CentreOcclusion", 1f);
            mat.SetFloat("_StarZTest", (float)zTest);
            // A14 (P1.4): the closed dome's Milky Way (A11's extra faint band stars) a little brighter; much more turns
            // the coffers' star clusters into stickers
            mat.SetColor("_BandTint", sky ? new Color(0.92f, 0.94f, 1f, 1f) : new Color(1.3f, 1.34f, 1.42f, 1f));
            mat.SetFloat("_Twinkle", 0.08f);
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go.transform;
        }

        public const string SkyStarsName = "SkyStars";
        /// <summary>C5M W2 night: the skylights' stars (behind the vault from most eyes: depth-tested, unlike the dome's).</summary>
        public const string SkylightStarsMaterial = "SkylightStars";
        public const string DomeRingPrefix = "BoulleeDomeRing_";
        public const string DomeRevealName = "BoulleeDomeReveal";

        /// <summary>A8: the moment of the dome closing over the hall (Rendering/BoulleeDomeReveal), runtime only.</summary>
        void DomeReveal(LevelBuildContext ctx, Transform root, BoulleeCompiledRoom asset, Transform[] rings)
        {
            BoulleeCompiledRoom.ReportData.Dome dome = asset.Manifest.report.dome;
            Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
            Transform shaftT = geometry != null ? geometry.Find(ShaftName) : null;
            Vector3 travel = asset.Manifest.sunTravel.sqrMagnitude > 1e-6f ? asset.Manifest.sunTravel.normalized : Vector3.down;
            var go = new GameObject(DomeRevealName);
            go.transform.SetParent(root, false);
            var reveal = go.AddComponent<BoulleeDomeReveal>();
            reveal.Configure(ctx.Level.levelId, rings, dome.rings.Select(r => r.phiHi).ToArray(),
                geometry.TransformPoint(new Vector3(0f, dome.centre, 0f)), dome.radius, root.position,
                Mathf.Max(2f, dome.floorRadius - DomeTriggerInset), dome.centre + dome.radius + 5f, -travel,
                shaftT != null ? shaftT.GetComponent<Renderer>() : null, NightShaftIntensity);
            reveal.ConfigureGaze(MilkyWayPole);   // A12: the look-up pans along the band
            Debug.Log($"[BoulleeLevelStyle] {ctx.Level.levelId}: dome reveal over {root.name} ({rings.Length} rings)");
            // C5M: a hall with a day look (H1) has the open-sky shells: the sky over the open dome hides the rest of the
            // level; the night sky's moon, Milky Way and stars are drawn only on the night shell (stencil)
            bool shelled = !asset.Manifest.night || m_NightLooks.ContainsKey(root);
            string skyKey = shelled ? $"_{ctx.Level.levelId}_{root.name}" : null;
            var nightSky = new List<Renderer>(AddMoon(go.transform, skyKey));
            Renderer baseSky = geometry != null ? geometry.Find("BoulleeSkyStars")?.GetComponent<Renderer>() : null;
            if (baseSky != null && asset.Manifest.night) nightSky.Add(baseSky);
            var daySky = new List<Renderer>();
            if (shelled)
            {
                Vector3 centre = geometry.TransformPoint(new Vector3(0f, dome.centre, 0f));
                daySky.Add(AddOpenSky(go.transform, centre, dome.radius + OpenSkyMargin, false, skyKey));
                nightSky.Add(AddOpenSky(go.transform, centre, dome.radius + OpenSkyMargin, true, skyKey));
            }
            RoomLayout room = ctx.Level.rooms.First(r => ctx.Rooms.TryGetValue(r.roomId, out Transform t) && t == root);
            AddStarCrown(ctx, root, room, dome);
            var hall = new Bounds(root.TransformPoint(new Vector3(0f, room.size.y * 0.5f, 0f)), room.size + Vector3.one * 0.4f);
            hall.Encapsulate(root.TransformPoint(new Vector3(0f, dome.centre + dome.radius + 5f, 0f)));
            m_Reveals.Add((root, asset, reveal, nightSky.Where(r => r != null).ToArray(), daySky.Where(r => r != null).ToArray(), hall));
        }

        /// <summary>C5M I8: 5 star studs around the dome cornice (1 per night star, in the azimuth of its zone's door out
        /// of the hall; the hall's own star, which has no wing, north-west) so looking up inside H1 immediately shows
        /// which night stars are lit vs unlit.</summary>
        static void AddStarCrown(LevelBuildContext ctx, Transform root, RoomLayout room, BoulleeCompiledRoom.ReportData.Dome dome)
        {
            if (ctx.Level.nightStars == null || ctx.Level.nightStars.Count == 0 || room.roomId != "Room_H1") return;
            var crown = new GameObject("BoulleeStarCrown");
            crown.transform.SetParent(root, false);
            Material mat = GreyboxLevelStyle.GetOrCreateUnlitMaterial($"{MaterialPrefix}StarCrownBeacon", Color.white);
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            float ringR = Mathf.Max(4f, dome.radius - 1.1f);
            float ringY = dome.centre + 0.35f;
            Dictionary<string, DoorOpening> zoneDoors = NullSpace.Puzzles.NightStarMap.ZoneDoors(ctx.Level, root.GetComponent<RoomShell>());
            var ids = new List<string>();
            var renderers = new List<Renderer>();
            foreach (NightStarLayout star in ctx.Level.nightStars)
            {
                if (star == null || string.IsNullOrEmpty(star.id)) continue;
                var dir = new Vector3(-0.707f, 0f, 0.707f);
                if (zoneDoors.TryGetValue(star.zone ?? "", out DoorOpening door))
                {
                    Vector3 at = root.InverseTransformPoint(door.socket.position);
                    dir = new Vector3(at.x, 0f, at.z).normalized;
                }
                var stud = new GameObject($"StarStud_{star.id}");
                stud.transform.SetParent(crown.transform, false);
                stud.transform.localPosition = dir * ringR + Vector3.up * ringY;
                stud.transform.localRotation = Quaternion.LookRotation(-dir, Vector3.up) * Quaternion.Euler(45f, 45f, 0f);
                stud.transform.localScale = Vector3.one * 0.42f;
                stud.AddComponent<MeshFilter>().sharedMesh = cube;
                var mr = stud.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                ids.Add(star.id);
                renderers.Add(mr);
            }
            crown.AddComponent<BoulleeNightStarCrown>().Configure(ids.ToArray(), renderers.ToArray());
        }

        public const string OpenSkyName = "BoulleeOpenSky";
        public const string OpenSkyShader = "NullSpace/SHD_Boullee_OpenSky";
        /// <summary>C5M: the open-sky shell's radius beyond the dome (coffer depth 0.6 m + clearance).</summary>
        public const float OpenSkyMargin = 1.2f;
        /// <summary>C5M: stencil bit the open-sky shell writes; the night sky draws only there.</summary>
        public const int OpenSkyStencil = 64;

        /// <summary>
        /// C5M: the sky over the open dome (SHD_Boullee_OpenSky): an opaque hemisphere on the springing just outside the
        /// dome, so the opening shows a sky and never the rest of the level. One per look (day: gradient + sun; night:
        /// the ground of the stars); the reveal switches them. Presentation only, never a collider.
        /// </summary>
        static Renderer AddOpenSky(Transform parent, Vector3 centre, float radius, bool night, string key)
        {
            if (Shader.Find(OpenSkyShader) == null) { Debug.LogWarning($"[BoulleeLevelStyle] {OpenSkyShader} missing; no open sky."); return null; }
            var go = new GameObject($"{OpenSkyName}_{(night ? "Night" : "Day")}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, Quaternion.identity);
            go.AddComponent<MeshFilter>().sharedMesh = HemisphereMesh(radius);
            var r = go.AddComponent<MeshRenderer>();
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}OpenSky{(night ? "Night" : "Day")}{key}", OpenSkyShader);
            mat.SetFloat("_SunPeak", BoulleeDomeReveal.DaySunPeak);
            mat.SetFloat("_Night", night ? 1f : 0f);
            if (night)
            {
                mat.SetColor("_Horizon", new Color(0.012f, 0.016f, 0.030f));
                mat.SetColor("_Zenith", new Color(0.004f, 0.006f, 0.014f));
            }
            else
            {
                // Ch5 review (sun disc): a warmer sky and a large solar disc whose aureole starts at the limb.
                mat.SetColor("_Horizon", new Color(0.68f, 0.64f, 0.56f));
                mat.SetColor("_Zenith", new Color(0.20f, 0.36f, 0.64f));
                mat.SetColor("_Sun", new Color(28f, 22f, 11f, 1f));
                mat.SetColor("_Aureole", new Color(1.75f, 1.15f, 0.48f, 1f));
                mat.SetFloat("_SunDeg", 6.5f);
                mat.SetFloat("_AureoleDeg", 34f);
            }
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        /// <summary>An upper hemisphere (local origin = its centre on the base plane), faces toward the centre.</summary>
        static Mesh HemisphereMesh(float radius, int segments = 96, int rings = 24)
        {
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int j = 0; j <= rings; j++)
            {
                float e = 0.5f * Mathf.PI * j / rings;
                for (int i = 0; i <= segments; i++)
                {
                    float a = 2f * Mathf.PI * i / segments;
                    v.Add(new Vector3(Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a)) * radius);
                }
            }
            int w = segments + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < segments; i++)
                {
                    int a0 = j * w + i, a1 = a0 + 1, b0 = a0 + w, b1 = b0 + 1;
                    tris.AddRange(new[] { a0, b0, a1, a1, b0, b1 });
                }
            var m = new Mesh { name = "BoulleeOpenSkyShell" };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>C5M: a sky renderer drawn only on the open-sky shell (stencil, no depth test against it).</summary>
        static void OnOpenSky(Material mat, string zTestProperty)
        {
            mat.SetFloat("_StencilRef", OpenSkyStencil);
            mat.SetFloat("_StencilComp", (float)CompareFunction.Equal);
            mat.SetFloat(zTestProperty, (float)CompareFunction.Always);
        }

        public const string MoonName = "BoulleeMoon";
        public const string MoonShader = "NullSpace/SHD_Boullee_Moon";
        public const string MilkyWayName = "BoulleeMilkyWay";
        public const string MilkyWayShader = "NullSpace/SHD_Boullee_MilkyWay";
        /// <summary>= BoulleeRooms.json milkyWayPole of the night hall (Blender axes x, y, z) in Unity axes (x, z, y).</summary>
        public static readonly Vector4 MilkyWayPole = new Vector4(0.62f, 0.26f, -0.74f, 0f);

        /// <summary>A11 (Ch5_A11_Plan P3.7): the moon in the open sky over the hall (SHD_Boullee_Moon draws it at infinity
        /// along the reveal's moon direction while the dome is open; the closed dome hides it by depth). The quad's
        /// vertices are ignored by the shader; the transform is scaled up so the renderer is never culled.</summary>
        static Renderer[] AddMoon(Transform parent, string key = null)
        {
            if (Shader.Find(MoonShader) == null) { Debug.LogWarning($"[BoulleeLevelStyle] {MoonShader} missing; no moon."); return Array.Empty<Renderer>(); }
            var go = new GameObject(MoonName);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * 600f;
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = go.AddComponent<MeshRenderer>();
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}Moon{key}", MoonShader);
            mat.SetFloat("_MoonPeak", BoulleeDomeReveal.MoonPeak);
            if (key != null) OnOpenSky(mat, "_SkyZTest");
            if (key != null && !BoulleeHallLook.Off)
            {
                // c5-look3: the disc clipped to flat white and its glow hid the edge; see SHD_Boullee_Moon
                mat.SetColor("_Disc", new Color(0.92f, 0.95f, 1.0f, 1f));
                mat.SetFloat("_Mare", 1f);
                mat.SetFloat("_Aureole", 0.7f);
            }
            else if (key != null)
            {
                Vector4 disc = mat.shader.GetPropertyDefaultVectorValue(mat.shader.FindPropertyIndex("_Disc"));
                mat.SetColor("_Disc", new Color(disc.x, disc.y, disc.z, disc.w));
                mat.SetFloat("_Mare", 0f);
                mat.SetFloat("_Aureole", 1f);
            }
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // the Milky Way's diffuse glow in the same sky (SHD_Boullee_MilkyWay, a sphere re-placed at infinity)
            if (Shader.Find(MilkyWayShader) == null) return new Renderer[] { r };
            var band = new GameObject(MilkyWayName);
            band.transform.SetParent(parent, false);
            band.transform.localScale = Vector3.one * 600f;
            band.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var br = band.AddComponent<MeshRenderer>();
            Material bm = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}MilkyWay{key}", MilkyWayShader);
            bm.SetFloat("_MoonPeak", BoulleeDomeReveal.MoonPeak);
            if (key != null) OnOpenSky(bm, "_SkyZTest");
            bm.SetVector("_Pole", MilkyWayPole);
            EditorUtility.SetDirty(bm);
            br.sharedMaterial = bm;
            br.shadowCastingMode = ShadowCastingMode.Off;
            br.receiveShadows = false;
            br.lightProbeUsage = LightProbeUsage.Off;
            br.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return new Renderer[] { r, br };
        }

        /// <summary>A8: the moment starts this far inside the floor disc's edge (a few metres into the hall).</summary>
        public const float DomeTriggerInset = 2.5f;

        public const float StarGain = 12f;
        public const float StarGamma = 0.68f;

        /// <summary>Metres below the shadow surface over which the mirror's real-time light fades out in a compiled pit.</summary>
        /// <summary>A14: gain on the pit floor's baked light (it replaces the bottom band's 5 % for up-facing stone).</summary>
        public const float PitFloorGain = 16f;
        /// <summary>A14: how far the pit's depths fade into <see cref="PitHaze"/> at the bottom, from <see cref="PitHazeFrom"/> m down.</summary>
        public const float PitHazeAmount = 0.75f;
        public const float PitHazeFrom = 1f;
        /// <summary>A14: the dim cool colour the pit's depths fade into (linear, before exposure).</summary>
        public static readonly Vector4 PitHaze = new Vector4(0.058f, 0.066f, 0.086f, 1f);
        /// <summary>A14: share of the mirror's real-time light that vertical stone takes in a shadow hall (floors 1).</summary>
        public const float WallRealtimeSun = 0.3f;
        public const float PitLightFade = 2.5f;   // A11 (P0.1): 7 -> 2.5: the reflected sun lit the top courses of the pit wall under the far bank, which read as a pale floor strip seen from above
        public const string RoomProbeName = "BoulleeRoomProbe";

        /// <summary>A4: one box-projected reflection probe per compiled room (rendered once at load) so polished dark
        /// stone, honed floors and the bronze / brass props reflect their own room (look-dev rules §1).</summary>
        static void AddRoomProbe(Transform geometry, RoomLayout room, bool boxProjection = true)
        {
            var go = new GameObject(RoomProbeName);
            go.transform.SetParent(geometry, false);
            go.transform.localPosition = Vector3.up * (room.size.y * 0.5f);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 128;
            probe.hdr = true;
            probe.size = room.size + Vector3.one * 0.5f;
            probe.boxProjection = boxProjection;   // C5M: a room that scales / turns has no fixed box (the probe moves with it)
            probe.blendDistance = 0.5f;
            probe.importance = 2;
        }

        /// <summary>
        /// The main light of the scene being generated: its only root directional light (the base style's). Never a
        /// search over the open scenes: scenes are generated next to an open one (in batch mode Level_01_Entry, with its
        /// own "Sun"), an unsorted search took either, and a reference into another scene is saved as null.
        /// Throws unless there is exactly one.
        /// </summary>
        /// <summary>#64: components of type <typeparamref name="T"/> in <paramref name="scene"/> only (inactive included),
        /// in hierarchy order. Never a search over every open scene (see <see cref="MainLight"/>).</summary>
        public static T[] InScene<T>(UnityEngine.SceneManagement.Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

        public static Light MainLight(UnityEngine.SceneManagement.Scene scene)
        {
            Light[] found = scene.GetRootGameObjects().SelectMany(g => g.GetComponents<Light>())
                .Where(l => l.type == LightType.Directional).ToArray();
            if (found.Length != 1)
                throw new InvalidOperationException($"[BoulleeLevelStyle] Scene '{scene.name}' must have exactly one root directional " +
                                                    $"light, found {found.Length}: {string.Join(", ", found.Select(l => l.name))}.");
            return found[0];
        }

        /// <summary>Real-time light for the gameplay objects, the sun shaft, post-processing, camera.</summary>
        static void Relight(LevelBuildContext ctx, BoulleeCompiledRoom sunRoom, Transform sunRoot)
        {
            Vector3 travel = sunRoom != null ? sunRoom.Manifest.sunTravel.normalized : new Vector3(-0.05f, -1f, 0.18f).normalized;
            Light main = MainLight(ctx.Graph.gameObject.scene);
            main.transform.rotation = Quaternion.LookRotation(travel, Vector3.forward);
            main.shadows = LightShadows.None;    // the rooms are baked; nothing real-time in the halls casts a visible shadow yet
            main.color = SunColour;
            main.intensity = SunIntensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.34f, 0.31f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.37f, 0.33f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.27f, 0.24f);
            ctx.PlayerCamera.clearFlags = CameraClearFlags.SolidColor;
            ctx.PlayerCamera.backgroundColor = new Color(0.02f, 0.02f, 0.025f);
            ctx.PlayerCamera.farClipPlane = Mathf.Max(ctx.PlayerCamera.farClipPlane, 160f);
            var cameraData = ctx.PlayerCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.SetRenderer(HallRenderer());

            var volumeGo = new GameObject("BoulleeVolume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = VolumeProfileAsset();

            if (sunRoom == null) return;
            bool night = sunRoom.Manifest.night;
            // A5 (review ②): the dome hall's own hard grade, faded in only while the camera is in the hall
            // (A6 night: its own night grade)
            var hallGo = new GameObject("BoulleeVolume_Hall");
            var hallVolume = hallGo.AddComponent<Volume>();
            hallVolume.isGlobal = true;
            hallVolume.priority = 11f;
            hallVolume.weight = 0f;
            hallVolume.sharedProfile = night ? NightProfileAsset(true) : HallProfileAsset();
            Vector3 hallSize = ctx.Level.rooms.First(r => ctx.Rooms.TryGetValue(r.roomId, out Transform t) && t == sunRoot).size;
            hallGo.AddComponent<BoulleeRoomGrade>().Configure(
                new Bounds(sunRoot.TransformPoint(new Vector3(0f, hallSize.y * 0.5f, 0f)), hallSize + Vector3.one * 0.4f), 0.5f);
            BoulleeCompiledRoom.ReportData.Oculus oc = sunRoom.Manifest.report.oculus;
            // the shaft starts in the oculus throat and ends on the floor (room-local y = 0)
            Vector3 top = sunRoot.TransformPoint(new Vector3(0f, oc.z + 0.5f, 0f));
            float length = (top.y - sunRoot.position.y) / Mathf.Max(0.05f, -travel.y);
            Vector3 floorHit = top + travel * length;
            var shaft = new GameObject(ShaftName);
            shaft.transform.SetParent(sunRoot.Find(GreyboxRoomBuilder.GeometryName), true);
            shaft.transform.SetPositionAndRotation((top + floorHit) * 0.5f, Quaternion.FromToRotation(Vector3.up, -travel));
            float radius = oc.r;
            shaft.AddComponent<MeshFilter>().sharedMesh = ShaftMesh(radius * 1.15f, length + 1f);
            var r = shaft.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}Shaft_{ctx.Level.levelId}", ShaftShader);
            mat.SetVector("_Top", top);
            mat.SetVector("_Axis", travel);
            mat.SetFloat("_Length", length);
            mat.SetFloat("_Radius", radius);
            // A6 night: a faint cool moon glow through the oculus that must not outshine the sky (the stars stay brighter)
            mat.SetColor("_Color", night ? NightShaftColour : new Color(1f, 0.92f, 0.78f));
            mat.SetFloat("_Intensity", night ? NightShaftIntensity : 1f);
            mat.SetFloat("_Density", night ? 0.05f : 0.12f);
            mat.SetFloat("_Edge", night ? 0.5f : 0.35f);
            mat.SetFloat("_Dust", night ? 0.5f : 0.6f);
            mat.SetFloat("_Streaks", night ? 0.2f : 0.35f);
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;

            // warm bounce off the sunlit floor patch, for the real-time door frames and membranes in the bay
            // (A6 night: a weak cool bounce off the moon patch)
            var bounce = new GameObject("BoulleeBounce").AddComponent<Light>();
            bounce.transform.SetParent(shaft.transform.parent, true);
            bounce.transform.position = floorHit + Vector3.up * 1.2f;
            bounce.type = LightType.Point;
            bounce.range = night ? 6f : 9f;
            bounce.intensity = night ? 0.25f : 2.2f;
            bounce.color = night ? new Color(0.72f, 0.80f, 1f) : new Color(1f, 0.88f, 0.74f);
            bounce.shadows = LightShadows.None;
        }

        public static readonly Color NightShaftColour = new Color(0.62f, 0.72f, 0.95f);
        /// <summary>A7 (Ch5_A7_Plan P1.2): 0.045 -> 0.4: the moon shaft is visible from the oculus to the floor (cool,
        /// with dust); still below the brightest stars' peak.</summary>
        public const float NightShaftIntensity = 0.4f;

        /// <summary>A6: night rooms (manifest.night): the real-time objects take a night ambient and a faint moon while
        /// the camera is in one (BoulleeNightLight); each night room other than the dome hall gets the night grade.</summary>
        static void NightRig(LevelBuildContext ctx, Dictionary<string, BoulleeCompiledRoom> compiled)
        {
            var bounds = new List<Bounds>();
            bool anyNight = compiled.Values.Any(c => c.Manifest.night);
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!anyNight || !compiled.TryGetValue(room.roomId, out BoulleeCompiledRoom asset)) continue;
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                var b = new Bounds(root.TransformPoint(new Vector3(0f, room.size.y * 0.5f, 0f)), room.size + Vector3.one * 0.4f);
                if (!asset.Manifest.night)
                {
                    // the sunlit shadow hall of a night level: a little lower than A5 so the walk from the dark rooms
                    // does not open into a glare (ratios / Weber of the state language are exposure-independent)
                    if (!asset.Manifest.realtimeSun) continue;
                    var dg = new GameObject($"BoulleeVolume_Dusk_{room.roomId}");
                    var dv = dg.AddComponent<Volume>();
                    dv.isGlobal = true;
                    dv.priority = 11f;
                    dv.weight = 0f;
                    dv.sharedProfile = DuskProfileAsset();
                    dg.AddComponent<BoulleeRoomGrade>().Configure(b, 0.25f);
                    continue;
                }
                bounds.Add(b);
                if (asset.Manifest.sunTravel != null && asset.Manifest.sunTravel.sqrMagnitude > 1e-6f) continue;   // the hall has its own
                var go = new GameObject($"BoulleeVolume_Night_{room.roomId}");
                var v = go.AddComponent<Volume>();
                v.isGlobal = true;
                v.priority = 11f;
                v.weight = 0f;
                v.sharedProfile = NightProfileAsset(false);
                go.AddComponent<BoulleeRoomGrade>().Configure(b, 0.25f);
            }
            if (bounds.Count == 0) return;
            Light main = MainLight(ctx.Graph.gameObject.scene);
            new GameObject("BoulleeNightLight").AddComponent<BoulleeNightLight>().Configure(main, bounds.ToArray());
        }

        public const string GameplayBeamShader = "NullSpace/SHD_Boullee_GameplayBeam";
        /// <summary>C5M P2: the gameplay beam by day (a thin warm-white ray, a = strength in SHD_Boullee_GameplayBeam)
        /// and its strength at night (moon white).</summary>
        public static readonly Color BeamDayColour = new Color(1f, 0.94f, 0.84f, 0.9f);
        public const float BeamNightStrength = 0.75f;

        /// <summary>
        /// C5M P2 (Playtest_Ch5_ExpertReview_v1 §2: "the translucent pink prism reads as a UI marker, not sunlight"): the
        /// gameplay beams (LightBeamSystem) draw as a thin ray with a soft core (SHD_Boullee_GameplayBeam), warm white by
        /// day and moon white at night; BoulleeBeamTime swaps the material per renderer. Path, mesh and size unchanged.
        /// </summary>
        void BeamLook(LevelBuildContext ctx)
        {
            if (Shader.Find(GameplayBeamShader) == null) { Debug.LogWarning($"[BoulleeLevelStyle] {GameplayBeamShader} missing; greybox beams kept."); return; }
            Material shaft = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}GameplayBeam", GameplayBeamShader);
            shaft.SetFloat("_Spot", 0f);
            shaft.SetColor("_BaseColor", BeamDayColour);
            EditorUtility.SetDirty(shaft);
            Material spot = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}GameplayBeamSpot", GameplayBeamShader);
            spot.SetFloat("_Spot", 1f);
            spot.SetColor("_BaseColor", BeamDayColour);
            EditorUtility.SetDirty(spot);
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            int n = 0;
            foreach (NullSpace.Puzzles.LightBeamSystem beams in UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.LightBeamSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (beams.gameObject.scene != scene) continue;
                BoulleeBeamTime time = beams.GetComponent<BoulleeBeamTime>() ?? beams.gameObject.AddComponent<BoulleeBeamTime>();
                time.Configure(new Color(VariantMoonColour.r, VariantMoonColour.g, VariantMoonColour.b, BeamNightStrength));
                time.ConfigureLook(BeamDayColour, shaft, spot);
                n++;
            }
            if (n > 0) Debug.Log($"[BoulleeLevelStyle] {ctx.Level.levelId}: {n} gameplay beam system(s) as thin warm / moon rays");
        }

        public const string AnamorphPaintShader = "NullSpace/SHD_Boullee_AnamorphPaint";
        /// <summary>C5M P7: the night bridge figures whose paint is drawn thin and dim away from the eye (N5).</summary>
        public static readonly string[] SoftPaintFigures = { "F_N_N" };
        /// <summary>C5M P7: the line core (fraction of the 0.22 m bar), the rest of the bar's strength, and the strength
        /// beyond 12 m of the eye (the far fragments project the bars several times wider, so the core stays slim).</summary>
        public const float PaintCore = 0.25f, PaintFill = 0.1f, PaintFarDim = 0.22f;

        /// <summary>
        /// C5M P7 (Playtest_Ch5_ExpertReview_v1 §2: N5's big bright cyan fragments steal the room): the paint of the
        /// figures in <see cref="SoftPaintFigures"/> is drawn with SHD_Boullee_AnamorphPaint while the figure is not real:
        /// thin cores along each rail and plank (mapped back through the eye onto the bridge plane), a faint fill, dimmer
        /// away from the eye, full again at the correct spot. Same meshes, same eye, same alignment tests.
        /// </summary>
        void PaintLooks(LevelBuildContext ctx)
        {
            if (ctx.Level.figures == null || ctx.Level.figures.Count == 0) return;
            Shader shader = Shader.Find(AnamorphPaintShader);
            if (shader == null) { Debug.LogWarning($"[BoulleeLevelStyle] {AnamorphPaintShader} missing; flat paint kept."); return; }
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            var figures = UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => f.gameObject.scene == scene).ToDictionary(f => f.Id);
            foreach (NullSpace.Rooms.FigureLayout f in ctx.Level.figures)
            {
                if (!SoftPaintFigures.Contains(f.id) || !f.IsBridge || !figures.TryGetValue(f.id, out NullSpace.Puzzles.AnamorphFigure fig)) continue;
                Vector3 along = f.to - f.from;
                Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
                float planks = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / AnamorphGameplayBuilder.PlankStep));
                Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}AnamorphPaint_{f.id}", AnamorphPaintShader);
                mat.SetVector("_Eye", f.eye);
                mat.SetVector("_From", f.from);
                mat.SetVector("_Along", along);
                mat.SetVector("_Side", side);
                mat.SetVector("_Bridge", new Vector4(f.width, AnamorphGameplayBuilder.BridgeBar, planks, 0f));
                mat.SetFloat("_Core", PaintCore);
                mat.SetFloat("_Fill", PaintFill);
                mat.SetFloat("_FarDim", PaintFarDim);
                EditorUtility.SetDirty(mat);
                BoulleePaintLook look = fig.GetComponent<BoulleePaintLook>() ?? fig.gameObject.AddComponent<BoulleePaintLook>();
                look.Configure(mat);
                Debug.Log($"[BoulleeLevelStyle] {ctx.Level.levelId}/{f.id}: night paint thin and dim away from the eye (the paint is baked later; BoulleePaintLook takes it at run time)");
            }
        }

        /// <summary>C5M I4 (review: "the boxes are navy plastic in a stone world"): movable boxes in a light dressed stone
        /// (URP Lit; MovableBodyVisuals still tints _BaseColor for its flashes). Colliders untouched.</summary>
        public static readonly Color BoxStoneColour = new Color(0.72f, 0.70f, 0.65f);

        static void StyleObjects(LevelBuildContext ctx)
        {
            if (ctx.Objects.Count == 0) return;
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}BoxStone.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", BoxStoneColour);
            mat.SetFloat("_Smoothness", 0.12f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            foreach (var (_, go) in ctx.Objects)
                if (go.TryGetComponent(out Renderer r)) r.sharedMaterial = mat;
        }

        static void StyleD1ReturnLift(LevelBuildContext ctx)
        {
            if (!ctx.Rooms.TryGetValue("Room_D1", out Transform d1Root)) return;
            Transform lift = d1Root.Find("D1_ReturnLift");
            if (lift == null) return;
            Transform visual = lift.Find("D1_ReturnLift_Visual");
            if (visual != null && visual.TryGetComponent(out Renderer vr) && Shader.Find(BandShader) != null)
            {
                Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{MaterialPrefix}D1ReturnLift", BandShader);
                mat.SetColor("_BaseColor", new Color(0.11f, 0.105f, 0.10f, 1f));
                mat.SetFloat("_Metal", 0f);
                mat.SetVector("_Fillet", new Vector4(0.11f, 0.03f, 0f, 0f));
                mat.SetColor("_FilletColour", BandBronzeColour);
                mat.SetColor("_RoomLight", new Color(0.70f, 0.65f, 0.58f, 1f));
                mat.SetFloat("_Exposure", Exposure);
                EditorUtility.SetDirty(mat);
                vr.sharedMaterial = mat;
            }
            Transform beacon = lift.Find("D1_ReturnLift_Beacon");
            if (beacon != null && beacon.TryGetComponent(out Renderer br))
                br.sharedMaterial = GreyboxLevelStyle.GetOrCreateUnlitMaterial($"{MaterialPrefix}StarCrownBeacon", Color.white);
        }

        /// <summary>C5M: the main light's moon in a level-time night (a quarter of the day sun's 0.25 would not show
        /// through W3's sky slit; the baked shells do not take it).</summary>
        public const float TimeMoonIntensity = 0.15f;

        /// <summary>
        /// C5M (Ch5_Night_Amendment §1.7): a level with a time of day (sun.night) or a hall with a night look is night
        /// everywhere while <see cref="NullSpace.Core.LevelTime"/> says so. The rooms without a compiled shell (the
        /// scalable / rotatable real-time rooms) keep their real-time lamp: at night it turns into a warm lantern (no
        /// night grade: on the plain real-time walls it only muddied the lamp); the moon lights through their
        /// apertures (sun.night direction).
        /// </summary>
        void TimeRig(LevelBuildContext ctx, Dictionary<string, BoulleeCompiledRoom> compiled)
        {
            bool hasNight = ctx.Level.sun != null && ctx.Level.sun.HasNight;
            if (!hasNight && m_PendingVariants.Count == 0) return;
            var lamps = new List<Light>();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                // C5M: a run-time (scaling / rotatable) compiled room keeps its real-time lamp for the gameplay objects
                if ((compiled.TryGetValue(room.roomId, out BoulleeCompiledRoom ca) && !ca.Manifest.dynamic)
                    || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform lamp = root.Find("RoomLight");
                if (lamp == null || !lamp.TryGetComponent(out Light l)) continue;
                lamps.Add(l);
            }
            BoulleeNightLight night = ctx.Graph.gameObject.scene.GetRootGameObjects()
                .Select(g => g.GetComponent<BoulleeNightLight>()).FirstOrDefault(n => n != null); // NightRig's, of this scene
            if (night == null)
            {
                Light main = MainLight(ctx.Graph.gameObject.scene);
                night = new GameObject("BoulleeNightLight").AddComponent<BoulleeNightLight>();
                night.Configure(main, Array.Empty<Bounds>());
            }
            night.ConfigureLevelTime(hasNight ? ctx.Level.sun.night.direction.normalized : Vector3.zero, TimeMoonIntensity,
                lamps.ToArray());
            // the gameplay beams (D3's skylight onto its sensor) take the moon's colour at night, not the day's peach
            if (hasNight)
            {
                UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
                foreach (NullSpace.Puzzles.LightBeamSystem beams in UnityEngine.Object.FindObjectsByType<NullSpace.Puzzles.LightBeamSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (beams.gameObject.scene == scene && beams.GetComponent<BoulleeBeamTime>() == null)
                        beams.gameObject.AddComponent<BoulleeBeamTime>()
                            .Configure(new Color(VariantMoonColour.r, VariantMoonColour.g, VariantMoonColour.b, NightBeamAlpha));
            }
        }

        /// <summary>The gameplay beam's opacity at night (additive; the day material's peach is 0.22).</summary>
        public const float NightBeamAlpha = 0.2f;

        /// <summary>The moon shaft's look (SHD_Boullee_Shaft): fainter than the day's sun shaft (1.2, density 0.12).</summary>
        public const float MoonShaftIntensity = 0.35f, MoonShaftDensity = 0.06f;

        /// <summary>
        /// C5M night (N5): a night look compiled with a moon window (<c>report.moonShaft</c>) gets the moonlight's volume
        /// from the window down to the room's mirror (or the floor), part of the night look only.
        /// </summary>
        static Renderer[] AddMoonShaft(LevelBuildContext ctx, Transform root, RoomLayout room, BoulleeCompiledRoom night, Renderer[] parts)
        {
            BoulleeCompiledRoom.ReportData.Shaft ms = night.Manifest.report.moonShaft;
            Vector3 travel = night.Manifest.sunTravel;
            if (ms == null || ms.half <= 0f || travel.sqrMagnitude < 1e-6f) return parts;
            travel.Normalize();
            Vector3 top = root.TransformPoint(new Vector3(ms.x, ms.y, ms.z));
            MirrorLayout mirror = ctx.Level.mirrors?.FirstOrDefault(m => m.roomId == room.roomId);
            float length = mirror != null ? Vector3.Dot(mirror.position - top, travel)
                                          : (top.y - root.position.y) / Mathf.Max(0.05f, -travel.y);
            if (length <= 1f) return parts;
            MeshRenderer r = AddShaft(root.Find(GreyboxRoomBuilder.GeometryName), $"BoulleeMoonShaft_{room.roomId}",
                $"{MaterialPrefix}MoonShaft_{ctx.Level.levelId}_{room.roomId}", top, travel, length, ms.half * 0.95f,
                MoonShaftIntensity, MoonShaftDensity);
            r.sharedMaterial.SetColor("_Color", VariantMoonColour);
            EditorUtility.SetDirty(r.sharedMaterial);
            r.enabled = false;
            Debug.Log($"[BoulleeLevelStyle] {room.roomId}: moon shaft {length:F1} m (night look)");
            return parts.Append(r).ToArray();
        }

        /// <summary>A6 night grade (on top of the level profile): darker, a little desaturated (night vision), more
        /// contrast so the warm guide light and the stars carry the frame. hall = the dome hall's version.</summary>
        /// <summary>
        /// A15.2: the renderer the Boullée cameras use: PC_Renderer without URP's SSAO (the one the comic style made).
        /// No Boullée shader samples screen-space AO (the light is baked), but SSAO at full resolution plus the
        /// depth-normals prepass it needs (every shell drawn twice) was the hall's largest GPU cost at native resolution.
        /// </summary>
        internal static int HallRenderer() => ComicLevelStyle.EnsureComicRenderer();

        static VolumeProfile NightProfileAsset(bool hall)
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}Volume_{(hall ? "HallNight" : "Night")}.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var color = Override<ColorAdjustments>(profile);
            color.postExposure.Override(hall ? NightHallExposure : NightRoomExposure);
            color.contrast.Override(hall ? 10f : 14f);
            color.saturation.Override(NightSaturation);
            Override<Vignette>(profile).intensity.Override(0.3f);
            BloomThreshold(profile, hall ? NightHallExposure : NightRoomExposure);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>A6: the shadow hall of a night level, -0.35 EV and a touch more contrast.</summary>
        static VolumeProfile DuskProfileAsset()
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}Volume_Dusk.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var color = Override<ColorAdjustments>(profile);
            color.postExposure.Override(DuskExposure);
            color.contrast.Override(14f);
            BloomThreshold(profile, DuskExposure);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>The level profile's bloom threshold (A5), for a room graded at 0 EV.</summary>
        public const float BloomThresholdAt0EV = 0.6f;

        /// <summary>
        /// A11 (Ch5_A11_Plan P3.8): URP bloom runs on the HDR image before post exposure, so with per-room exposures
        /// the same light bloomed differently in each room; a membrane shows its partner room pre-scaled by the
        /// exposure difference, so at a seamless night -> day crossing (+0.9 -> -0.35 EV) the sunlit hall bloomed
        /// harder from the first frame after the swap (the residual +6/255 step of A10). Each room's threshold is set
        /// so bloom starts at the same displayed value in every room: linear threshold = linear(0.6) x 2^-EV.
        /// </summary>
        static void BloomThreshold(VolumeProfile profile, float exposure)
        {
            // Add<T>(true) marks every parameter overridden: the room's bloom must keep the level's intensity / scatter
            // (left at their defaults, the room volumes turned bloom off)
            Bloom bloom = Override<Bloom>(profile);
            bloom.intensity.Override(BloomIntensity);
            bloom.scatter.Override(BloomScatter);
            bloom.highQualityFiltering.Override(true);
            bloom.threshold.Override(BloomThresholdFor(exposure));
        }
        public const float BloomIntensity = 0.35f, BloomScatter = 0.5f;

        // URP converts the threshold from gamma to linear (Bloom: GammaToLinearSpace): scale the linear value by 2^-EV
        // (a plain 2^-EV on the gamma value over-corrected: the night -> day step went from +6 to -5.7 / 255)
        public static float BloomThresholdFor(float exposure) =>
            Mathf.LinearToGammaSpace(Mathf.GammaToLinearSpace(BloomThresholdAt0EV) * Mathf.Pow(2f, -exposure));

        public const float DuskExposure = -0.35f;
        /// <summary>A6: the night grades' saturation (%).</summary>
        public const float NightSaturation = -14f;
        /// <summary>A5: the day level's dome hall grade.</summary>
        public const float DayHallExposure = 0.4f;
        // A7 (Ch5_A7_Plan §4): +0.9 EV and contrast 10 in the hall: with the new light pools, cove wash and shaft the
        // eye-level frames 03 / 05 still had > 90 % of pixels below 0.15 at 0 EV / 18 (the plan's acceptance line)
        public const float NightHallExposure = 0.9f;
        public const float NightRoomExposure = 0f;

        /// <summary>The analytic sun shaft (SHD_Boullee_Shaft) from <paramref name="top"/> along <paramref name="travel"/>.</summary>
        internal static MeshRenderer AddShaft(Transform parent, string name, string materialName, Vector3 top, Vector3 travel,
            float length, float radius, float intensity, float density)
        {
            var shaft = new GameObject(name);
            shaft.transform.SetParent(parent, true);
            shaft.transform.SetPositionAndRotation(top + travel * (length * 0.5f), Quaternion.FromToRotation(Vector3.up, -travel));
            shaft.AddComponent<MeshFilter>().sharedMesh = ShaftMesh(radius * 1.15f, length + 1f);
            var r = shaft.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(materialName, ShaftShader);
            mat.SetVector("_Top", top);
            mat.SetVector("_Axis", travel);
            mat.SetFloat("_Length", length);
            mat.SetFloat("_Radius", radius);
            mat.SetColor("_Color", new Color(1f, 0.90f, 0.74f));
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_Density", density);
            mat.SetFloat("_Edge", 0.35f);
            mat.SetFloat("_Dust", 0.6f);
            mat.SetFloat("_Streaks", 0.35f);
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
            return r;
        }

        /// <summary>A capped cylinder along local Y (centred), the shaft's proxy volume.</summary>
        static Mesh ShaftMesh(float radius, float length)
        {
            const int n = 32;
            var v = new List<Vector3>();
            var t = new List<int>();
            float h = length * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float a = 2f * Mathf.PI * i / n;
                v.Add(new Vector3(Mathf.Cos(a) * radius, -h, Mathf.Sin(a) * radius));
                v.Add(new Vector3(Mathf.Cos(a) * radius, h, Mathf.Sin(a) * radius));
            }
            int bottom = v.Count; v.Add(new Vector3(0, -h, 0));
            int topC = v.Count; v.Add(new Vector3(0, h, 0));
            for (int i = 0; i < n; i++)
            {
                int a0 = 2 * i, a1 = 2 * i + 1, b0 = 2 * ((i + 1) % n), b1 = b0 + 1;
                t.AddRange(new[] { a0, a1, b1, a0, b1, b0 });
                t.AddRange(new[] { bottom, a0, b0 });
                t.AddRange(new[] { topC, b1, a1 });
            }
            var mesh = new Mesh { name = "Boullee_SunShaft" };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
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
            var bloom = Override<Bloom>(profile);
            // A5 (review ①): the open membranes (centre about 0.62 after exposure) get a gentle bloom that marks them walkable
            bloom.intensity.Override(BloomIntensity);
            bloom.threshold.Override(BloomThresholdAt0EV);
            bloom.scatter.Override(BloomScatter);
            bloom.highQualityFiltering.Override(true);
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var color = Override<ColorAdjustments>(profile);
            color.postExposure.Override(0f);
            color.contrast.Override(8f);
            Override<Vignette>(profile).intensity.Override(0.2f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        /// <summary>A5: the dome hall's grade (on top of the level profile): +0.4 EV, contrast 32. Measured on shots 03 / 06:
        /// greyscale &lt; 0.15 ≈ 9 %, &gt; 0.85 ≈ 3 %, median ≈ 0.38–0.39 (review ② targets 8 % / 2–6 % / 0.35–0.5).</summary>
        static VolumeProfile HallProfileAsset()
        {
            string path = $"{GreyboxLevelStyle.MaterialsFolder}/{MaterialPrefix}Volume_Hall.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            var color = Override<ColorAdjustments>(profile);
            color.postExposure.Override(DayHallExposure);
            color.contrast.Override(32f);
            BloomThreshold(profile, DayHallExposure);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        /// <summary>FBX axis fix-up (as SchoolLevelStyle): the rotation (+ mirror) that puts every reference marker
        /// where it belongs, including Axis_X at (1, 0.5, 0) and Axis_Z at (0, 0.5, 1). err = worst miss (m).</summary>
        static Matrix4x4 AxisFix(MeshFilter[] parts, List<(MeshFilter marker, Vector3 reference)> references, out float bestErr)
        {
            foreach (var (axisName, expected) in new[] { ("Axis_X", new Vector3(1f, 0.5f, 0f)), ("Axis_Z", new Vector3(0f, 0.5f, 1f)) })
            {
                MeshFilter axis = parts.FirstOrDefault(p => p.name == axisName);
                if (axis != null) references.Add((axis, expected));
            }
            Matrix4x4 best = Matrix4x4.identity;
            bestErr = float.MaxValue;
            foreach (float mirror in new[] { 1f, -1f })
            foreach (int tilt in new[] { 0, -90, 90 })
            foreach (int turn in new[] { 0, 90, 180, 270 })
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, turn, 0f) * Quaternion.Euler(tilt, 0f, 0f), new Vector3(mirror, 1f, 1f));
                float e = 0f;
                foreach (var (marker, reference) in references)
                    e = Mathf.Max(e, (m.MultiplyPoint3x4(LocalOf(marker).MultiplyPoint3x4(marker.sharedMesh.bounds.center)) - reference).magnitude);
                if (e < bestErr - 1e-4f) { bestErr = e; best = m; }
            }
            if (references.Count == 0) bestErr = float.MaxValue;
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
    }

    /// <summary>One compiled Boullée room on disk: manifest + model + light map, validated against the current inputs.</summary>
    public sealed class BoulleeCompiledRoom
    {
        public string Folder;
        public GameObject Model;
        public Texture2D Light;
        public ManifestData Manifest;
        /// <summary>The level the room was compiled for (its folder's parent).</summary>
        public string LevelId => Path.GetFileName(Path.GetDirectoryName(Folder));

        public static string FolderOf(string levelId, string roomId) => $"{BoulleeLevelStyle.CompiledFolder}/{levelId}/{roomId}";

        /// <summary>False with why == null when the room simply has no compiled asset.</summary>
        public static bool TryLoad(string levelId, string roomId, out BoulleeCompiledRoom room, out string why)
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
                why = $"STALE compiled room (manifest {Short(manifest.hash)}, inputs {Short(expected)}): re-run Tools/Blender/ch5/boullee/compile_level.sh {levelId} {roomId}";
                return false;
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/Room.fbx");
            var light = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/Light.exr");
            if (model == null || light == null) { why = "manifest without Room.fbx / Light.exr"; return false; }
            room = new BoulleeCompiledRoom { Folder = folder, Model = model, Light = light, Manifest = manifest };
            return true;
        }

        public Material CreateMaterial()
        {
            string level = Path.GetFileName(Path.GetDirectoryName(Folder));
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(
                $"{BoulleeLevelStyle.MaterialPrefix}Compiled_{level}_{Path.GetFileName(Folder)}", BoulleeLevelStyle.ShellShader);
            mat.SetTexture("_Light", Light);
            mat.SetFloat("_TexMean", BoulleeLevelStyle.TextureMean);
            mat.SetFloat("_Exposure", BoulleeLevelStyle.Exposure);
            mat.SetFloat("_Emissive", BoulleeLevelStyle.StarGlow);
            mat.SetFloat("_UnlitLight", Manifest.night ? BoulleeLevelStyle.NightSkyLight : BoulleeLevelStyle.SkyLight);
            mat.SetFloat("_RealtimeSun", !Manifest.realtimeSun ? 0f : Manifest.shellSun >= 0f ? Manifest.shellSun : BoulleeShadowHallStyle.ShellRealtimeSun);   // C5M N5: shellSun
            mat.SetFloat("_SkyYieldsToMoon", Manifest.form == "domeHall" ? 1f : 0f);   // A11: the moon / Milky Way through the open oculus
            // A5: written every time so a material asset never keeps a value from an earlier run
            mat.SetVector("_PitFade", new Vector4(-10000f, 1f, 0f, 0f));
            mat.SetVector("_PitDark", new Vector4(0.45f, 7f, 0f, 0f));
            // A14: the pit bands were never written here, so each local material asset kept whatever an earlier run left
            // (the shader default differs); written explicitly now, with A11's values as last rendered
            mat.SetVector("_PitBands", new Vector4(0.35f, 2.5f, 10f, 0.05f));
            mat.SetVector("_PitFloor", Vector4.zero);
            mat.SetVector("_PitHaze", Vector4.zero);
            mat.SetVector("_WallSun", new Vector4(1f, 0f, 0f, 0f));
            mat.SetFloat("_BevelLight", 0.55f);
            mat.SetFloat("_EnvFloor", Manifest.envFloor >= 0f ? Manifest.envFloor : Manifest.night ? 0.04f : 0.25f);   // A6, C5M N5
            mat.SetFloat("_RtRoom", 0f);   // C5M: BoulleeLevelStyle.ConfigureRealtimeLamps turns it on for run-time rooms
            for (int i = 0; i < BoulleeLevelStyle.TextureNames.Length; i++)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_{BoulleeLevelStyle.TextureNames[i]}.png");
                if (tex == null) Debug.LogWarning($"[BoulleeLevelStyle] texture TEX_Boullee_{BoulleeLevelStyle.TextureNames[i]} missing: flat tint");
                mat.SetTexture($"_Tex{i}", tex != null ? tex : Texture2D.grayTexture);
            }
            foreach (int i in BoulleeLevelStyle.TrimIds)
            {
                var trim = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_{BoulleeLevelStyle.TextureNames[i]}_N.png");
                if (trim == null) Debug.LogWarning($"[BoulleeLevelStyle] trim map TEX_Boullee_{BoulleeLevelStyle.TextureNames[i]}_N missing: flat");
                mat.SetTexture($"_Nrm{i}", trim != null ? trim : Texture2D.normalTexture);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(10, h.Length));

        static byte[] Lf(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            var o = new List<byte>(b.Length);
            for (int i = 0; i < b.Length; i++)
                if (!(b[i] == (byte)'\r' && i + 1 < b.Length && b[i + 1] == (byte)'\n')) o.Add(b[i]);
            return o.ToArray();
        }

        /// <summary>= bdynhash.py input_hash: bhash.py input_hash, and for a room with a run-time form (C5M scaling /
        /// rotatable rooms, compile_dynamic_room.py) sha256 of that + "\n" + <see cref="DynamicVersion"/>.</summary>
        public static string HashOf(string levelJsonPath, string roomId)
        {
            using var sha = SHA256.Create();
            var data = new List<byte>(Lf(levelJsonPath));
            string levelId = Path.GetFileNameWithoutExtension(levelJsonPath);
            data.AddRange(Encoding.UTF8.GetBytes($"\n{roomId}\n{BoulleeLevelStyle.StyleVersion}\n{ScriptVersion()}\n{DataVersion(levelId, roomId)}"));
            string h = Hex(sha.ComputeHash(data.ToArray()));
            if (DynamicForm(levelId, roomId) == null) return h;
            return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes($"{h}\n{DynamicVersion()}")));
        }

        static readonly System.Text.RegularExpressions.Regex DynamicFormRx = new("\"form\"\\s*:\\s*\"(rt[A-Za-z0-9]*)\"");

        /// <summary>= bdynhash.py dynamic_form: the room entry's run-time form ("rtScaleRoom", "rtTurnCube"), or null.</summary>
        public static string DynamicForm(string levelId, string roomId)
        {
            var m = DynamicFormRx.Match(EntryText(levelId, roomId));
            return m.Success ? m.Groups[1].Value : null;
        }

        /// <summary>= bdynhash.py dyn_version.</summary>
        public static string DynamicVersion()
        {
            using var sha = SHA256.Create();
            var data = new List<byte>();
            foreach (string rel in BoulleeLevelStyle.DynamicScripts)
            {
                data.AddRange(Encoding.UTF8.GetBytes(rel + "\n"));
                data.AddRange(Lf($"{BoulleeLevelStyle.ScriptsFolder}/{rel}"));
                data.Add((byte)'\n');
            }
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        public static string ScriptVersion()
        {
            using var sha = SHA256.Create();
            var data = new List<byte>();
            foreach (string rel in BoulleeLevelStyle.RoomScripts)
            {
                data.AddRange(Encoding.UTF8.GetBytes(rel + "\n"));
                data.AddRange(Lf($"{BoulleeLevelStyle.ScriptsFolder}/{rel}"));
                data.Add((byte)'\n');
            }
            return Hex(sha.ComputeHash(data.ToArray()));
        }

        /// <summary>= bhash.py data_version: sha256 of this room's own entry text in BoulleeRooms.json ("" when none), so
        /// editing one room's entry leaves the other rooms fresh.</summary>
        public static string DataVersion(string levelId, string roomId)
        {
            using var sha = SHA256.Create();
            return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(EntryText(levelId, roomId))));
        }

        static readonly System.Text.RegularExpressions.Regex LevelIdRx = new("\"levelId\"\\s*:\\s*\"([^\"]*)\"");
        static readonly System.Text.RegularExpressions.Regex RoomIdRx = new("\"roomId\"\\s*:\\s*\"([^\"]*)\"");

        /// <summary>= bhash.py entry_text: the first "rooms" object whose first levelId / roomId strings match.</summary>
        public static string EntryText(string levelId, string roomId)
        {
            string path = BoulleeLevelStyle.RoomsData;
            if (!File.Exists(path)) return "";
            foreach (string obj in EntryObjects(Encoding.UTF8.GetString(Lf(path))))
            {
                var lv = LevelIdRx.Match(obj);
                var rm = RoomIdRx.Match(obj);
                if (lv.Success && rm.Success && lv.Groups[1].Value == levelId && rm.Groups[1].Value == roomId) return obj;
            }
            return "";
        }

        /// <summary>= bhash.py entry_objects: each object at depth 2 (root > "rooms" > entry), string-aware.</summary>
        public static List<string> EntryObjects(string text)
        {
            var output = new List<string>();
            int depth = 0, start = -1;
            bool inStr = false, esc = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (inStr)
                {
                    if (esc) esc = false;
                    else if (ch == '\\') esc = true;
                    else if (ch == '"') inStr = false;
                    continue;
                }
                if (ch == '"') inStr = true;
                else if (ch == '{' || ch == '[')
                {
                    if (ch == '{' && depth == 2) start = i;
                    depth++;
                }
                else if (ch == '}' || ch == ']')
                {
                    depth--;
                    if (ch == '}' && depth == 2 && start >= 0)
                    {
                        output.Add(text.Substring(start, i - start + 1));
                        start = -1;
                    }
                }
            }
            return output;
        }

        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

        [Serializable]
        public sealed class ManifestData
        {
            public string hash;
            public string form;
            public int lightmap;
            public float texelsPerMetre;
            public string[] hiddenFixtures;
            /// <summary>C5M: base-style renderer names the shell replaces (window frames, aperture frames).</summary>
            public string[] hiddenParts;
            /// <summary>C5M: a variant look's doors (<c>&lt;roomId&gt;@Night</c>: the doors that lead into the night look).</summary>
            public string[] variantDoors;
            public Vector3 sunTravel;
            /// <summary>The room's gameplay size (Unity axes; y = the ceiling height the A13 vault springs from).</summary>
            public Vector3 size;
            public bool realtimeSun;
            /// <summary>A6: the room was compiled at night (dark bake, guide light, a star catalog in "Stars").</summary>
            public bool night;
            /// <summary>C5M N5: the room's own probe-reflection floor (<c>envFloor</c> in BoulleeRooms.json; a night variant
            /// carries its own); negative = the default (0.25 day, 0.04 night).</summary>
            public float envFloor = -1f;
            /// <summary>C5M N5: the shell's real-time sun multiplier (<c>shellSun</c>; the room keeps its shadow-hall grade,
            /// mirror light and real shadows on gameplay objects); negative = the default.</summary>
            public float shellSun = -1f;
            /// <summary>C5M (2026-11-27): a room that scales / rotates at run time (compile_dynamic_room.py): the light map
            /// holds ambient occlusion and the shell is lit by <see cref="rtLamps"/> + <see cref="rtAmbient"/> /
            /// <see cref="rtBounce"/> in its own object space (SHD_Boullee_Compiled _RtRoom).</summary>
            public bool dynamic;
            public RtLamp[] rtLamps;
            public float[] rtAmbient;
            public float[] rtBounce;
            /// <summary>C5M look pass (2026-11-29): a run-time room's outside (bdynamic.exterior): direction to its sun
            /// (room-local Unity), sun rgb, sky rgb (9 floats), or empty.</summary>
            public float[] rtExterior;
            public ReportData report = new ReportData();
        }

        /// <summary>C5M: one real-time lamp of a run-time room (room-local Unity metres, bdynamic.lamp).</summary>
        [Serializable]
        public sealed class RtLamp
        {
            public float x, y, z, r, g, b, intensity, soft, range, spot, dx, dy, dz;
        }

        [Serializable]
        public sealed class ReportData
        {
            public Oculus oculus = new Oculus();
            public Shaft shaft = new Shaft();
            /// <summary>C5M night (N5): the moon window's throat (half = 0: none).</summary>
            public Shaft moonShaft = new Shaft();
            public Pit pit = new Pit();
            public Dome dome = new Dome();
            public StarChart starChart = new StarChart();

            /// <summary>C5M look pass (N5): the brass star map's stars (room-local Unity xyz, in nightStars order) and its
            /// normal. Empty = none.</summary>
            [Serializable]
            public sealed class StarChart
            {
                public float[] points;
                public float[] normal;
            }

            /// <summary>A8: a dome that closes over the hall: its rings (Room.fbx "DomeRing_NN", pivot on the dome centre),
            /// room-local centre height, radius, oculus elevation, floor radius. JsonUtility gives a default instance
            /// when absent: rings empty = no reveal.</summary>
            [Serializable]
            public sealed class Dome
            {
                public float centre, radius, oculus, floorRadius;
                public Ring[] rings;

                [Serializable]
                public sealed class Ring
                {
                    public string name;
                    public float phiLo, phiHi;
                }
            }

            /// <summary>A4: the deep pit compiled into a shadow hall (room-local y of its floor and of the surface).</summary>
            [Serializable]
            public sealed class Pit
            {
                public bool compiled;
                public float bottom, surface;
            }

            /// <summary>A shadow hall's oculus (room-local Unity axes): where its sun shaft starts, and half its size.</summary>
            [Serializable]
            public sealed class Shaft
            {
                public float x, y, z, half;
            }

            [Serializable]
            public sealed class Oculus
            {
                public float r;
                public float z;
            }
        }
    }

    /// <summary>Import settings for compiled Boullée rooms (no materials / colliders, file normals, every UV channel,
    /// linear HDR BC6H light maps) and the Boullée textures (sRGB value + linear roughness alpha, BC7, repeat, trilinear +
    /// anisotropic; the hall floor clamps).</summary>
    public sealed class BoulleeCompiledImport : AssetPostprocessor
    {
        bool Compiled => assetPath.StartsWith(BoulleeLevelStyle.CompiledFolder + "/", StringComparison.Ordinal);
        bool Texture => assetPath.StartsWith(BoulleeLevelStyle.TexturesFolder + "/", StringComparison.Ordinal);

        public override uint GetVersion() => 4;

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
                ti.mipmapEnabled = false;   // charts sit 3 texels apart: mips would bleed the 7x sun patch into its neighbours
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
                // A5: *_N.png = trim maps (RG normal, B AO): linear data, decoded by the shader (not a Unity normal map)
                bool trim = assetPath.EndsWith("_N.png", StringComparison.Ordinal);
                ti.sRGBTexture = !trim;
                ti.mipmapEnabled = true;
                ti.wrapMode = assetPath.EndsWith("HallFloor.png", StringComparison.Ordinal) || assetPath.EndsWith("HallFloor_N.png", StringComparison.Ordinal)
                    ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 2048;
                // A4: alpha = roughness (data, not transparency): BC7 keeps it independent of the grey value
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
