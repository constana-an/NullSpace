using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Boullee_v1, chapter 5 shadow halls (contract §3.4, §7.1; ArtBible/Chapter5_Boullee_Direction.md §8): swaps the
    /// greybox placeholders that <see cref="ShadowBridgeGameplayBuilder"/> builds for the Blender props
    /// (Art/Models/Ch5/Props, ArtBible/Chapter5_Props_A2.md) and gives the hall its real-time light:
    /// <list type="bullet">
    /// <item>casters → <c>SM_Ch5_Caster_&lt;W&gt;x&lt;D&gt;x&lt;H&gt;</c> (cm; missing size = greybox kept + warning);</item>
    /// <item>mirrors → <c>SM_Ch5_Mirror</c> on its dais (yaw head driven by <see cref="BoulleeMirrorArt"/>), the sun
    /// shaft from the compiled oculus (SHD_Boullee_Shaft) and a warm reflected beam;</item>
    /// <item>cranks → <c>SM_Ch5_Crank</c> facing away from the chasm (wheel turn / shake / red flash: BoulleeMirrorArt);</item>
    /// <item>chasm edges of every platform → the pit-edge kit (coping + deep pit wall), tiled 2 / 1 / 0.5 m;</item>
    /// <item>the shadow surface and its depth fog → SHD_Boullee_ShadowSurface (same CPU mask: picture = collider);</item>
    /// <item>the scene's main light follows the mirror while the camera is in the hall (<see cref="BoulleeMirrorLight"/>).</item>
    /// </list>
    /// Gameplay objects, colliders and their names are untouched; only greybox renderers are disabled. Never a collider
    /// (the props import without colliders and every added object is checked).
    /// Door surrounds, nameplates and membranes of compiled rooms: <see cref="BoulleeDoorStyle"/> (A4).
    /// </summary>
    public static class BoulleeShadowHallStyle
    {
        public const string PropsFolder = "Assets/_Project/Art/Models/Ch5/Props";
        public const string PropShader = "NullSpace/SHD_Boullee_Prop";
        public const string SurfaceShader = "NullSpace/SHD_Boullee_ShadowSurface";
        public const string BeamShader = "NullSpace/SHD_Boullee_Beam";
        /// <summary>Height of the mirror centre (trunnion axis) above the FBX root (A2 §2.1).</summary>
        public const float MirrorCentreHeight = 2.90f;
        /// <summary>The mirror model's drum foot (its octagonal dais's top), below the centre: 2.90 - 0.40.</summary>
        public const float DaisTopBelowCentre = 2.50f;
        /// <summary>Shell multiplier of the main light in a shadow hall (SHD_Boullee_Compiled _RealtimeSun).</summary>
        public const float ShellRealtimeSun = 1.0f;
        public const float ReflectedLightIntensity = 2.2f;
        /// <summary>A14 (Ch5_A14_Plan P0.3): the reflected beam's glow (A10 0.05) and the skylight shaft's density (0.09):
        /// raised so the path skylight -> mirror -> pier -> shadow reads in the mirror shots (the beam carries the casters'
        /// shadow and fades above the walkway, so it still never lies on the bridge).</summary>
        public const float ReflectedBeamStrength = 0.10f;
        public const float SunShaftDensity = 0.12f;
        static readonly Color ReflectedLightColour = new Color(1f, 0.85f, 0.66f);
        const float KitLift = 0.004f;
        static readonly (string name, float length)[] KitStraights =
            { ("SM_Ch5_PitEdge_Straight_200", 2f), ("SM_Ch5_PitEdge_Straight_100", 1f), ("SM_Ch5_PitEdge_Straight_50", 0.5f) };

        /// <summary>Sun's angular diameter (degrees) used for the bridge's penumbra: the same value as the Blender bake
        /// (BoulleeRooms.json sunAngle of the shadow hall) and the real-time soft shadows (look-dev rules §3).</summary>
        public const float SunAngleDegrees = 1.4f;
        /// <summary>= bpal.py SLAB_TILE: metres per repeat of the banks' floor texture.</summary>
        public const float SlabTile = 4f;
        /// <summary>= bpal.py tile("bank_floor"): ASHLAR_MODULE x ASHLAR_BLOCKS (A11: the banks' paving).</summary>
        public static readonly Vector2 BankTile = new Vector2(4.8f, 2.4f);
        /// <summary>A11: the shadow slab's light in shade, so it matches the banks' floor in the pier's shadow.</summary>
        public const float SlabShadeGain = 8f;

        public static void Decorate(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            BoulleeDoorStyle.Decorate(ctx, compiled);
            LevelLayout level = ctx.Level;
            int planks = StyleBridgePlanks(ctx);
            if (planks > 0) Debug.Log($"[BoulleeShadowHallStyle] {level.levelId}: {planks} figure bridge plank(s) restyled");
            if (!ShadowBridgeGameplayBuilder.Uses(level)) return;
            if (level.levelId == "Level_C5_Monument" && compiled.ContainsKey("Room_H1"))
                Meridian.Dress(ctx.Rooms["Room_H1"], level.mirrors.First(m => m.id == "M_H"));
            Material prop = PropMaterial();
            int swapped = 0;

            foreach (CasterLayout c in level.casters)
            {
                Transform go = Find(ctx, c.roomId, $"Caster_{c.id}");
                string fbx = $"SM_Ch5_Caster_{Cm(c.size.x)}x{Cm(c.size.z)}x{Cm(c.size.y)}";
                string look = BoulleeHallLook.CasterModel(level, c, fbx, out Quaternion turn);   // c5-look3: H1's obelisk
                GameObject model = Load(look);
                if (go == null || model == null)
                {
                    Debug.LogWarning($"[BoulleeShadowHallStyle] {level.levelId}: caster {c.id}: no {fbx}.fbx (Tools/Blender/ch5/props/build_all.sh with CASTERS=); greybox kept.");
                    continue;
                }
                Hide(go, $"Caster_{c.id}_Visual");
                Place(model, go, Vector3.zero, turn, prop, ShadowCastingMode.On);
                swapped++;
            }

            var surfaces = new Dictionary<string, ShadowSurfaceModel>();
            foreach (ShadowSurfaceLayout s in level.shadowSurfaces)
            {
                var model = new ShadowSurfaceModel(level, s);
                surfaces[s.id] = model;
                bool pitCompiled = compiled.TryGetValue(s.roomId, out BoulleeCompiledRoom hall) && hall.Manifest.report.pit.compiled;
                StyleSurface(ctx, s, level, pitCompiled);
                // A4: a compiled pit carries its own coping and coursed walls (Blender); the A2 kit is only the fallback
                if (compiled.ContainsKey(s.roomId) && !pitCompiled) PlaceKit(ctx, s, model, prop);
            }
            foreach (PitLayout pit in level.pits)
                if (compiled.ContainsKey(pit.roomId)) Hide(Find(ctx, pit.roomId, $"Pit_{pit.id}"), $"Pit_{pit.id}_Floor");

            foreach (MirrorLayout m in level.mirrors)
                swapped += DecorateMirror(ctx, m, surfaces, prop, compiled);

            EditorUtility.SetDirty(prop);
            Debug.Log($"[BoulleeShadowHallStyle] {level.levelId}: {swapped} prop(s) swapped for Blender models, " +
                      $"{level.shadowSurfaces.Count} surface(s) restyled");
        }

        // ------------------------------------------------------------------------------------------- mirror + cranks

        static int DecorateMirror(LevelBuildContext ctx, MirrorLayout m, Dictionary<string, ShadowSurfaceModel> surfaces,
            Material prop, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            LevelLayout level = ctx.Level;
            Transform root = Find(ctx, m.roomId, $"Mirror_{m.id}");
            GameObject mirrorModel = Load(BoulleeHallLook.MirrorModel(level, m)), crankModel = Load(BoulleeHallLook.CrankModel(level, m));
            bool lowCrank = crankModel != null;     // A4: a low horizontal hand-wheel that leaves the bridge in view
            if (!lowCrank) crankModel = Load("SM_Ch5_Crank");
            if (root == null || mirrorModel == null || crankModel == null)
            {
                Debug.LogWarning($"[BoulleeShadowHallStyle] {level.levelId}: mirror {m.id}: props missing; greybox kept.");
                return 0;
            }
            var controller = root.GetComponent<MirrorController>();
            Transform pivot = root.Find($"Mirror_{m.id}_Pivot");
            Hide(root, $"Mirror_{m.id}_Plate");
            Hide(root, $"Mirror_{m.id}_Pedestal");
            Hide(root, $"Mirror_{m.id}_SunShaft");
            Hide(root, $"Mirror_{m.id}_Oculus");
            GameObject mirror = Place(mirrorModel, root, new Vector3(0f, -MirrorCentreHeight, 0f), Quaternion.identity, prop, ShadowCastingMode.Off);
            Transform yaw = mirror.transform.Find("Mirror_Yaw");
            Transform tilt = yaw != null ? yaw.Find("Mirror_Tilt") : null;
            if (tilt != null) tilt.localRotation = Quaternion.Euler(-m.tilt, 0f, 0f);
            if (yaw != null) yaw.localRotation = Quaternion.Euler(0f, m.StartYaw, 0f);
            PlaceDais(root, m, prop);
            HidePostsInDrum(ctx, m);

            // reflection probe so the mirror face reflects the hall (real time, rendered once at load); a compiled
            // room already has one (BoulleeLevelStyle.AddRoomProbe)
            RoomLayout room = level.Room(m.roomId);
            // A7 (Ch5_A7_Plan P3.5): every mirror gets its own probe (captured at the mirror, 256 px, importance over the
            // room probe): the face reflects the skylight and the hall from where it stands, not a blurred room centre
            AddMirrorProbe(root, m, room);

            // the reflected beam (gameplay places it per step): a soft warm sheet, not the greybox peach
            Transform beam = root.Find($"Mirror_{m.id}_ReflectedShaft");
            Renderer beamRenderer = null;
            if (beam != null && beam.TryGetComponent(out beamRenderer))
            {
                // A10 (Ch5_A10_Plan P0.3): the volume carries the casters' shadow (SHD_Boullee_Beam) and fades above the
                // walkway, so it no longer lies over the shadow bridge (A7 had cut it to a third for that: 0.025);
                // the gap in the beam is the bridge seen in the air, so the beam can glow again
                Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}ReflectedBeam_{level.levelId}_{m.id}", BeamShader);
                mat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.6f, ReflectedBeamStrength));
                ShadowSurfaceLayout walk = level.shadowSurfaces.FirstOrDefault(s => s.roomId == m.roomId);
                mat.SetFloat("_SurfaceY", walk != null ? walk.y : -10000f);
                mat.SetFloat("_SurfaceFade", 0.5f);
                SetCasters(mat, level.casters.Where(c => c.roomId == m.roomId).Take(4).ToList());
                EditorUtility.SetDirty(mat);
                beamRenderer.sharedMaterial = mat;
            }

            // sun shaft from the compiled oculus down to the mirror
            if (compiled.TryGetValue(m.roomId, out BoulleeCompiledRoom asset) && asset.Manifest.report.shaft.half > 0f)
            {
                var sh = asset.Manifest.report.shaft;
                Transform roomRoot = ctx.Rooms[m.roomId];
                Vector3 travel = level.sun != null && level.sun.direction.sqrMagnitude > 0f ? level.sun.direction.normalized : Vector3.down;
                Vector3 top = roomRoot.TransformPoint(new Vector3(sh.x, sh.y, sh.z));
                float length = (top.y - m.position.y) / Mathf.Max(0.05f, -travel.y);
                BoulleeLevelStyle.AddShaft(roomRoot.Find(GreyboxRoomBuilder.GeometryName), $"BoulleeSunShaft_{m.id}",
                    $"{BoulleeLevelStyle.MaterialPrefix}Shaft_{level.levelId}_{m.id}", top, travel, length, sh.half * 0.95f, 1.2f, SunShaftDensity);
            }

            var cranks = new List<MirrorCrank>();
            var axes = new List<Vector3>();
            var wheels = new List<Transform>();
            var wheelRenderers = new List<Renderer>();
            foreach (CrankLayout k in m.cranks)
            {
                RoomLayout crankRoom = level.RoomContaining(k.position);
                Transform go = Find(ctx, crankRoom.roomId, $"Crank_{k.id}");
                if (go == null) continue;
                Hide(go, $"Crank_{k.id}_Base");
                Hide(go, $"Crank_{k.id}_Wheel");
                Quaternion facing = CrankFacing(k.position, surfaces.Values);
                GameObject crank = Place(crankModel, go, new Vector3(0f, -0.55f, 0f), facing, prop, ShadowCastingMode.Off);
                Transform wheel = crank.transform.Find("Crank_Wheel");
                cranks.Add(go.GetComponent<MirrorCrank>());
                if (wheel != null)
                {
                    wheels.Add(wheel);
                    axes.Add(lowCrank ? Vector3.up : Vector3.forward);
                    wheelRenderers.AddRange(wheel.GetComponentsInChildren<Renderer>(true));
                }
            }
            var art = root.gameObject.AddComponent<BoulleeMirrorArt>();
            art.Configure(controller, pivot, yaw, cranks.ToArray(), wheels.ToArray(), wheelRenderers.ToArray(), axes.ToArray());
            art.ConfigureBeam(beamRenderer);
            AddMirrorReflection(mirror, m);

            // the main light follows this mirror inside its hall
            Light sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(l => l.type == LightType.Directional && l.transform.parent == null && l.gameObject.scene == root.gameObject.scene);
            if (sun != null)
            {
                var lightGo = new GameObject($"BoulleeMirrorLight_{m.id}");
                // A9: + 0.4 like the other per-room rigs (grade, night light): a seamless crossing lands the camera on the
                // door's centre plane, in the wall, and the hall's light must already be on there (it showed two grey,
                // sunless frames after crossing in from the night hall)
                var bounds = new Bounds(room.position + Vector3.up * (room.size.y * 0.5f), room.size + Vector3.one * 0.4f);
                lightGo.AddComponent<BoulleeMirrorLight>().Configure(sun, controller, bounds, ReflectedLightColour, ReflectedLightIntensity);
            }
            return 1 + cranks.Count;
        }

        /// <summary>
        /// Playtest 2026-11-27: the mirror's drum stands on an octagonal limestone dais down to the floor
        /// (SM_Ch5_MirrorDais_&lt;cm&gt;, build_props.py build_dais: apothem = ShadowBridgeGameplayBuilder.DaisApothem), in
        /// place of the gameplay greybox <c>Mirror_&lt;id&gt;_Dais</c> / <c>_DaisB</c>. The floor is the greybox's bounds
        /// bottom; the octagon reaches the drum's foot (<see cref="DaisTopBelowCentre"/> below the centre), the model's
        /// round drum the collider's top. Without the greybox there is nothing to do; without the model the greybox is
        /// kept (warning).
        /// </summary>
        static void PlaceDais(Transform root, MirrorLayout m, Material prop)
        {
            Renderer[] grey = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.name == $"Mirror_{m.id}_Dais" || r.name == $"Mirror_{m.id}_DaisB").ToArray();
            if (grey.Length == 0) return;
            float floor = grey.Min(r => r.bounds.min.y);
            float height = root.position.y - DaisTopBelowCentre - floor;
            string name = $"SM_Ch5_MirrorDais_{Mathf.RoundToInt(height * 100f)}";
            GameObject model = height > 0.05f ? Load(BoulleeHallLook.DaisModel(m, name)) : null;
            if (model == null)
            {
                Debug.LogWarning($"[BoulleeShadowHallStyle] mirror {m.id}: no {name}.fbx (Tools/Blender/ch5/props/build_all.sh with " +
                                 $"DAISES={height:0.##}); greybox dais kept.");
                return;
            }
            foreach (Renderer r in grey) r.enabled = false;
            Place(model, root, root.InverseTransformPoint(new Vector3(root.position.x, floor, root.position.z)),
                Quaternion.identity, prop, ShadowCastingMode.On);
        }

        /// <summary>
        /// Playtest 2026-11-27 (user): a level-JSON post under the mirror (<c>H1/D2/N5_MirrorPost</c>, 0.6 m square, its
        /// top 0.75–1.0 m below the centre) stood out of the drum (top 1.78 m below the centre) as a white box in the
        /// fork. Every block fixture of the mirror's room whose plan lies inside the drum (radius 1.0) and whose top is
        /// above the drum but not above the centre loses its renderer: below the drum top it is inside the dais and the
        /// drum anyway, so this is the same as cutting it at the drum top. Its collider stays (hidden by the fork).
        /// </summary>
        static void HidePostsInDrum(LevelBuildContext ctx, MirrorLayout m)
        {
            RoomLayout room = ctx.Level.Room(m.roomId);
            if (room == null) return;
            const float drumRadius = 1.0f;
            float drumTop = m.position.y - (MirrorCentreHeight - 1.12f);
            foreach (FixtureLayout f in room.fixtures)
            {
                if (!f.IsBlock) continue;
                Vector3 c = room.position + f.center;
                float hx = f.size.x * 0.5f, hz = f.size.z * 0.5f, top = c.y + f.size.y * 0.5f;
                float reach = new Vector2(Mathf.Abs(c.x - m.position.x) + hx, Mathf.Abs(c.z - m.position.z) + hz).magnitude;
                if (reach > drumRadius || top <= drumTop || top > m.position.y) continue;
                // (the Collision child has the same name and no renderer)
                if (ctx.Rooms.TryGetValue(m.roomId, out Transform roomRoot)) Hide(roomRoot, $"Fixture_{f.id}");
            }
        }

        /// <summary>A11 (Ch5_A11_Plan P1.4): the mirror face (the SM_Ch5_Mirror vertices in prop mode 6) gets a planar
        /// reflection (<see cref="BoulleeMirrorReflection"/>); its plane is measured from the mesh, in the renderer's space.</summary>
        static void AddMirrorReflection(GameObject mirror, MirrorLayout m)
        {
            foreach (MeshFilter mf in mirror.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var ids = new List<Vector2>();
                mesh.GetUVs(2, ids);
                if (ids.Count != mesh.vertexCount) continue;
                Vector3[] verts = mesh.vertices, normals = mesh.normals;
                Vector3 sumP = Vector3.zero, sumN = Vector3.zero;
                int count = 0;
                for (int i = 0; i < ids.Count; i++)
                    if (ids[i].y > 5.5f && ids[i].y < 6.5f) { sumP += verts[i]; sumN += normals[i]; count++; }
                if (count == 0) continue;
                Vector3 centre = sumP / count, normal = sumN.normalized;
                float radius = 0f;
                for (int i = 0; i < ids.Count; i++)
                    if (ids[i].y > 5.5f && ids[i].y < 6.5f) radius = Mathf.Max(radius, Vector3.Distance(verts[i], centre));
                // the front face (the one whose normal agrees with the mean; a back face would cancel it out)
                float front = float.NegativeInfinity;
                for (int i = 0; i < ids.Count; i++)
                    if (ids[i].y > 5.5f && ids[i].y < 6.5f && Vector3.Dot(normals[i], normal) > 0.9f)
                        front = Mathf.Max(front, Vector3.Dot(verts[i] - centre, normal));
                if (front > float.NegativeInfinity) centre += normal * front;
                Renderer r = mf.GetComponent<Renderer>();
                var reflection = mf.gameObject.AddComponent<BoulleeMirrorReflection>();
                reflection.Configure(r, normal, centre, Mathf.Max(radius, 0.2f));
                reflection.RendererIndex = BoulleeLevelStyle.HallRenderer();
                return;
            }
            Debug.LogWarning($"[BoulleeShadowHallStyle] mirror {m.id}: no mirror face (prop mode 6) in SM_Ch5_Mirror; probe only.");
        }

        static void AddMirrorProbe(Transform root, MirrorLayout m, RoomLayout room)
        {
            var probeGo = new GameObject($"Mirror_{m.id}_Probe");
            probeGo.transform.SetParent(root, false);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = 256;
            probe.importance = 2;
            probe.size = room.size + Vector3.one;
            probe.center = room.position + Vector3.up * (room.size.y * 0.5f) - m.position;
            probe.boxProjection = true;
        }

        /// <summary>A crank's front (+Z, where the player stands) faces away from the chasm next to it.</summary>
        static Quaternion CrankFacing(Vector3 position, IEnumerable<ShadowSurfaceModel> surfaces)
        {
            var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            foreach (ShadowSurfaceModel s in surfaces)
            foreach (Vector3 d in dirs)
                if (s.IsOverChasm(new Vector3(position.x, s.Y, position.z) + d * 1.5f))
                    return Quaternion.LookRotation(-d, Vector3.up);
            return Quaternion.identity;
        }

        // ------------------------------------------------------------------------------------------- surface + kit

        /// <summary>Up to four caster boxes (_CasterMin/Max0-3, w = 1 when used), as the shadow surface and the beam read them.</summary>
        static void SetCasters(Material mat, List<CasterLayout> casters)
        {
            for (int i = 0; i < 4; i++)
            {
                if (i < casters.Count)
                {
                    CasterLayout c = casters[i];
                    Vector3 lo = c.center - c.size * 0.5f, hi = c.center + c.size * 0.5f;
                    mat.SetVector($"_CasterMin{i}", new Vector4(lo.x, lo.y, lo.z, 1f));
                    mat.SetVector($"_CasterMax{i}", new Vector4(hi.x, hi.y, hi.z, 0f));
                }
                else mat.SetVector($"_CasterMin{i}", Vector4.zero);
            }
        }

        static void StyleSurface(LevelBuildContext ctx, ShadowSurfaceLayout s, LevelLayout level, bool pitCompiled)
        {
            Transform root = Find(ctx, s.roomId, $"ShadowSurface_{s.id}");
            if (root == null) return;
            // one material per surface: it carries the casters that make its shadow, for the penumbra (look-dev rules §3:
            // width = caster-to-surface distance x tan(sun angle), the same angle as the bake and the real-time shadows)
            Material surface = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}ShadowSurface_{level.levelId}_{s.id}", SurfaceShader);
            surface.CopyPropertiesFromMaterial(new Material(surface.shader));   // the shader's defaults are the look
            surface.SetFloat("_LightSolid", s.IsLightRule ? 1f : 0f);
            surface.SetFloat("_FogLayer", 0f);
            surface.SetFloat("_SunTan", Mathf.Tan(SunAngleDegrees * Mathf.Deg2Rad));
            // A5: the slab is the banks' own floor stone, in the banks' texture space (compiled room: planar room-local
            // metres / 4, bpal SLAB_TILE), so the 2 m joints run on across the chasm
            RoomLayout hallRoom = level.Room(s.roomId);
            // A11 (Ch5_A11_Plan P0.1): the banks are paved in the walls' ashlar (bpal bank_floor), so is the bridge
            surface.SetTexture("_SlabTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_Ashlar.png"));
            surface.SetTexture("_SlabTrim", AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_Ashlar_N.png"));
            surface.SetVector("_SlabOrigin", new Vector4(hallRoom.position.x, hallRoom.position.z, BankTile.x, BankTile.y));
            // A11: written every time (the material asset keeps old values): the banks' shaded stone, its light, the edge
            surface.SetColor("_ShadowColor", new Color(0.19f, 0.18f, 0.165f, 0.985f));
            surface.SetFloat("_ShadeGain", SlabShadeGain);
            surface.SetFloat("_EdgeGain", 1.8f);
            SetCasters(surface, level.casters.Where(c => c.roomId == s.roomId).Take(4).ToList());
            Material fog = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}ShadowFog", SurfaceShader);
            fog.SetFloat("_FogLayer", 1f);
            fog.SetColor("_FogColor", new Color(0.035f, 0.03f, 0.03f, 0.26f));
            EditorUtility.SetDirty(surface);
            EditorUtility.SetDirty(fog);
            Renderer surfaceRenderer = null;
            var sheets = new List<Renderer>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == $"ShadowSurface_{s.id}_Surface") { r.sharedMaterial = surface; surfaceRenderer = r; }
                else if (r.name.StartsWith($"ShadowSurface_{s.id}_Fog_", System.StringComparison.Ordinal))
                {
                    r.sharedMaterial = fog;
                    // A4: a compiled pit falls into darkness by its own baked light, not by flat fog planes
                    if (pitCompiled) { r.enabled = false; sheets.Add(r); }
                }
            }
            // B2 (Playtest_Ch5_ExpertReview_v1): a surface that is fog at night (no light on its mirror) reads as depth,
            // not as the greybox's pale sheet; one rule and one material for every such surface (D2, H1, N5)
            if (level.sun != null && level.sun.HasNight && surfaceRenderer != null)
                root.gameObject.AddComponent<BoulleeNightFog>().Configure(surfaceRenderer, NightFogMaterial(), sheets.ToArray());
        }

        public const string NightFogShader = "NullSpace/SHD_Boullee_NightFog";
        public const string BridgeShader = "NullSpace/SHD_Boullee_Bridge";

        /// <summary>B2: the depth fog of every fogged surface (SHD_Boullee_NightFog; the shader's defaults are the look).</summary>
        static Material NightFogMaterial()
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}NightFog", NightFogShader);
            m.CopyPropertiesFromMaterial(new Material(m.shader));
            m.renderQueue = (int)RenderQueue.Transparent - 20;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// B2 / P1 (Playtest_Ch5_ExpertReview_v1): every alignment-figure bridge plank (<c>AnamorphBridge_&lt;id&gt;_Visual</c>,
        /// the gameplay builder's navy cube) takes the stone-slab look (SHD_Boullee_Bridge: joints, a lit lip, side faces and
        /// soffit for its thickness, a moon-white floor of light at night). Material only: same mesh, transform, shadow
        /// casting and collider, so neither the gameplay nor any shadow on a gameplay surface changes.
        /// </summary>
        public static int StyleBridgePlanks(LevelBuildContext ctx)
        {
            if (ctx.Level.figures == null || ctx.Level.figures.Count == 0) return 0;
            Texture2D stone = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_Ashlar.png");
            int n = 0;
            UnityEngine.SceneManagement.Scene scene = ctx.Graph.gameObject.scene;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r.gameObject.scene != scene || !r.name.StartsWith(AnamorphGameplayBuilder.BridgePrefix, System.StringComparison.Ordinal)
                    || !r.name.EndsWith("_Visual", System.StringComparison.Ordinal)) continue;
                // one material per plank: each plank's blink / reveal flash is its own _BaseColor (property block), and
                // planks sharing one material were drawn with another plank's block (a timed bridge's blink turned all
                // the library's bridges chalk-cyan)
                string id = r.name.Substring(AnamorphGameplayBuilder.BridgePrefix.Length, r.name.Length - AnamorphGameplayBuilder.BridgePrefix.Length - "_Visual".Length);
                Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}FigureBridge_{ctx.Level.levelId}_{id}", BridgeShader);
                m.CopyPropertiesFromMaterial(new Material(m.shader));
                m.SetTexture("_Tex0", stone);
                m.enableInstancing = false;
                EditorUtility.SetDirty(m);
                r.sharedMaterial = m;
                n++;
            }
            return n;
        }

        /// <summary>The A2 pit-edge kit along every platform side that borders the chasm (local X along the edge, the
        /// pit on +Z, origin on the edge at the platform top).</summary>
        static void PlaceKit(LevelBuildContext ctx, ShadowSurfaceLayout s, ShadowSurfaceModel model, Material prop)
        {
            var kits = KitStraights.Select(k => (k.name, k.length, model: Load(k.name))).ToArray();
            if (kits.Any(k => k.model == null))
            {
                Debug.LogWarning($"[BoulleeShadowHallStyle] {ctx.Level.levelId}: pit-edge kit missing; no coping.");
                return;
            }
            var parent = new GameObject($"PitEdge_{s.id}").transform;
            parent.SetParent(ctx.Rooms[s.roomId].Find(GreyboxRoomBuilder.GeometryName), true);
            parent.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            ShadowGrid grid = model.Grid;
            float step = grid.Cell, probe = grid.Cell * 0.5f;
            bool Chasm(Vector2 p) => grid.Contains(p) && grid.PlatformAt(p) == null;
            int pieces = 0;
            foreach (var (_, rect) in model.Platforms)
            {
                var sides = new[]
                {
                    (new Vector2(rect.xMin, rect.yMin), Vector2.right, Vector2.down, rect.width),
                    (new Vector2(rect.xMin, rect.yMax), Vector2.right, Vector2.up, rect.width),
                    (new Vector2(rect.xMin, rect.yMin), Vector2.up, Vector2.left, rect.height),
                    (new Vector2(rect.xMax, rect.yMin), Vector2.up, Vector2.right, rect.height),
                };
                foreach (var (start, along, outward, length) in sides)
                {
                    int n = Mathf.RoundToInt(length / step);
                    int run = -1;
                    for (int k = 0; k <= n; k++)
                    {
                        bool edge = k < n && Chasm(start + along * ((k + 0.5f) * step) + outward * probe);
                        if (edge && run < 0) run = k;
                        if (edge || run < 0) continue;
                        float a = run * step, b = Mathf.Min(k * step, length);
                        pieces += TileRun(parent, kits, start + along * a, along, outward, b - a, model.Y + KitLift, prop);
                        run = -1;
                    }
                }
            }
            Debug.Log($"[BoulleeShadowHallStyle] {ctx.Level.levelId}/{s.id}: {pieces} pit-edge piece(s)");
        }

        static int TileRun(Transform parent, (string name, float length, GameObject model)[] kits, Vector2 start, Vector2 along,
            Vector2 outward, float length, float y, Material prop)
        {
            Quaternion rot = Quaternion.LookRotation(new Vector3(outward.x, 0f, outward.y), Vector3.up);
            // the kit's local +X runs along the edge (pieces are symmetric in x, so the walking direction does not matter)
            float cursor = 0f;
            int count = 0;
            while (length - cursor > 0.01f)
            {
                float left = length - cursor;
                var pick = kits.FirstOrDefault(k => k.length <= left + 0.01f);
                float scale = 1f;
                if (pick.model == null) { pick = kits[kits.Length - 1]; scale = left / pick.length; }
                else if (left - pick.length < 0.25f && left - pick.length > 0.01f) scale = left / pick.length; // stretch the last piece (<= 50 %)
                float len = pick.length * scale;
                Vector2 mid = start + along * (cursor + len * 0.5f);
                GameObject go = Place(pick.model, parent, Vector3.zero, Quaternion.identity, prop, ShadowCastingMode.Off);
                go.transform.SetPositionAndRotation(new Vector3(mid.x, y, mid.y), rot);
                go.transform.localScale = new Vector3(scale, 1f, 1f);
                cursor += len;
                count++;
            }
            return count;
        }

        // ------------------------------------------------------------------------------------------- nameplates

        // ------------------------------------------------------------------------------------------- helpers

        /// <summary>c5-look3: tooling repeats per texture repeat of the tooled key (build_props.py "p_ashlar" block 0.8 x 0.45 m x bpal
        /// ASHLAR_BLOCKS 4 = 3.2 x 1.8 m per repeat; bake_tooling.py TOOL_REPEAT 0.6 m), strength, fade-out distance (m): close up it reads as tooled stone, from the
        /// hall's floor it falls back to the plain ashlar.</summary>
        internal static readonly Vector4 ToolTile = new Vector4(3.2f / 0.6f, 1.8f / 0.6f, 1f, 12f);

        internal static Material PropMaterial()
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Prop", PropShader);
            mat.SetTexture("_Tex0", AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_Ashlar.png"));
            mat.SetTexture("_Tex1", AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_Smooth.png"));
            // c5-look3: surface mode 3 (the H1 dais's shaft) is lit through the hand-tooling map (props/bake_tooling.py)
            var tool = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BoulleeLevelStyle.TexturesFolder}/TEX_Boullee_Tooled_N.png");
            mat.SetTexture("_Tool", tool != null ? tool : Texture2D.normalTexture);
            mat.SetVector("_ToolTile", ToolTile);
            mat.SetFloat("_TexMean", BoulleeLevelStyle.TextureMean);
            mat.SetFloat("_Exposure", BoulleeLevelStyle.Exposure);
            mat.SetFloat("_Ambient", 1.6f);
            mat.SetFloat("_Sun", 1f);
            mat.enableInstancing = true;
            return mat;
        }

        static string Cm(float metres) => Mathf.RoundToInt(metres * 100f).ToString(CultureInfo.InvariantCulture);

        internal static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsFolder}/{name}.fbx");

        static Transform Find(LevelBuildContext ctx, string roomId, string name)
        {
            if (roomId == null || !ctx.Rooms.TryGetValue(roomId, out Transform room)) return null;
            return room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        }

        static void Hide(Transform root, string name)
        {
            if (root == null) return;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name == name) r.enabled = false;
        }

        internal static GameObject Place(GameObject model, Transform parent, Vector3 localPosition, Quaternion localRotation, Material mat,
            ShadowCastingMode shadows)
        {
            GameObject go = Object.Instantiate(model, parent, false);
            go.name = model.name;
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            if (go.GetComponentsInChildren<Collider>(true).Length > 0)
                throw new System.InvalidOperationException($"[BoulleeShadowHallStyle] prop {model.name} brought a collider (presentation contract)");
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = shadows;
                r.receiveShadows = true;
            }
            return go;
        }
    }
}
