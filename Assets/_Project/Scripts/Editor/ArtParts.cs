using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Hand-made presentation parts (Blender, <c>Art/Models/Parts/*.fbx</c>, sources in <c>Tools/Blender/parts/</c>)
    /// placed into generated levels from <c>Data/Styles/ArtParts.json</c>: level, room, model, room-local pose, and the
    /// existing renderers the part takes over (disabled, never removed: other code finds them by name). Runs after the
    /// level style's Decorate, inside <see cref="LevelPresentationBuilder.Decorate"/>, so the collider check covers it.
    /// <list type="bullet">
    /// <item>Parts go under the room's Geometry, so they turn with the room shell.</item>
    /// <item>Every material slot of the FBX keeps its authored name; the level style supplies the real material
    /// (<see cref="MaterialFor"/>), coloured from the authored colour unless the manifest overrides it.</item>
    /// <item>Sub-meshes keep their object names (e.g. <c>PlateLightStrip</c>): runtime presentation finds them by name.</item>
    /// <item>Mechanism parts (<see cref="Entry.parent"/> + <see cref="Entry.attach"/>): the part is placed under a generated
    /// node instead of Geometry (e.g. the valve root), and moving sub-meshes are re-parented onto the generated nodes that
    /// runtime presenters move (the valve's <c>_Wheel</c>, the inlet's <c>_Lever</c>, a bucket's <c>_Body</c> / <c>_Mark</c>),
    /// keeping their world pose: a pivot offset the model already carries is applied once.</item>
    /// </list>
    /// </summary>
    public static class ArtParts
    {
        public const string ManifestPath = "Assets/_Project/Data/Styles/ArtParts.json";
        public const string PartPrefix = "ArtPart_";

        [Serializable] public sealed class Manifest
        {
            public List<Entry> parts = new List<Entry>();
            public List<Swap> swaps = new List<Swap>();
        }

        /// <summary>
        /// A style-wide replacement: in every level of <see cref="style"/>, each generated renderer whose name starts
        /// with <see cref="replace"/> (e.g. the rotatable rooms' <c>AxisDisc_*</c>) is hidden and <see cref="model"/> is
        /// placed on it: the model's local +Y faces into the room along the disc's axis, its +Z points to the room's
        /// initial up.
        /// </summary>
        [Serializable]
        public sealed class Swap
        {
            public string style;
            public string replace;
            public string model;
            public string note;
            public List<ColorOverride> colors = new List<ColorOverride>();
        }

        [Serializable]
        public sealed class Entry
        {
            public string levelId;
            public string roomId;
            public string model;
            /// <summary>Free text: why the pose / overrides are what they are.</summary>
            public string note;
            /// <summary>GameObject name; defaults to <c>ArtPart_&lt;model&gt;</c>.</summary>
            public string name;
            public Vector3 position;
            public Vector3 euler;
            /// <summary>Optional instead of <see cref="euler"/>: where the model's local +Z and +Y point (room space).</summary>
            public Vector3 forward, up;
            /// <summary>Optional; missing = 1. A part whose reveal lies exactly on the room's own opening lining is
            /// drawn a hair smaller (e.g. 0.99) so the two surfaces never z-fight.</summary>
            public Vector3 scale;
            /// <summary>Styles with a lit / unlit switch (Comic): draw flat, as the style's paper and lettering.</summary>
            public bool unlit;
            /// <summary>Renderer names under the room whose look this part replaces (disabled); a trailing <c>*</c>
            /// matches a name prefix (e.g. <c>Fixture_Shed_*</c>).</summary>
            public List<string> hide = new List<string>();
            /// <summary>Name prefixes of renderers under the room that runtime code switches on and off (e.g. the cut
            /// edge strips RoomGraphManager shows once a panel is cut): their mesh is cleared, so they stay where the
            /// runtime expects them but draw nothing.</summary>
            public List<string> blank = new List<string>();
            public List<ColorOverride> colors = new List<ColorOverride>();
            /// <summary>Sub-meshes of the model left out (a trailing <c>*</c> matches a name prefix): e.g. a pack's far vista
            /// ridge that, in a level assembled from several packs, passes through another room.</summary>
            public List<string> drop = new List<string>();
            /// <summary>Sub-mesh renames (runtime code finds a part's live piece by this name, e.g. LightBarDiffuser_3F).</summary>
            public List<Rename> rename = new List<Rename>();
            /// <summary>Sub-mesh nudges in the part's local space (e.g. a light strip moved out from under a crate).</summary>
            public List<Nudge> nudge = new List<Nudge>();
            public bool castShadows = true;
            /// <summary>Optional: the sub-mesh that lights while a pressure plate is pressed (PartPlateLight).</summary>
            public PlateLight plateLight;
            /// <summary>Optional: name of a generated transform under the room to place the part under instead of the
            /// room's Geometry (<see cref="position"/> / <see cref="euler"/> are then local to it), e.g. a mechanism root.</summary>
            public string parent;
            /// <summary>Sub-meshes moved onto generated nodes after placement (world pose kept).</summary>
            public List<Attach> attach = new List<Attach>();
            /// <summary>Optional: a textured pack's material recipes (<c>Materials.json</c> next to its FBX, copied from the
            /// Blender handoff's <c>materialRecipes</c>): slots named there get URP Lit with the tiling base map
            /// (path relative to that file) times the recipe colour, in styles without their own part materials.</summary>
            public string recipes;
            /// <summary>Optional recipe palettes for Art_v2: keep its shader and add low-contrast material detail.</summary>
            public bool artDetail;
            // Stationary panelled surfaces only. xyz = inward normal, w = dot(normal, face position).
            public Vector4 panelPlaneWS;
            /// <summary>Opaque shell pieces that must exist when ArtBake gathers receivers and occluders.</summary>
            public bool beforeBake;
            /// <summary>Opt-in baked direct sun on this entry's surface, not a deferred projected decal.</summary>
            public bool receivesBakedSun;
            /// <summary>Optional aperture bake altitude, in degrees. The room keeps the level sun's azimuth.</summary>
            public float bakedSunElevation;
            /// <summary>Optional transmittance scale for the static aperture sun; 0 keeps the level setting.</summary>
            public float bakedSunScale;
            /// <summary>Optional baked occlusion strength on non-solar surfaces in this aperture room.</summary>
            public float bakedRoomShade;
            /// <summary>Optional slot drawn as low-reflection Art_v2 glazing.</summary>
            public string clearGlassSlot;
            /// <summary>Remap FBX slots to a smaller shared Art_v2 palette, without editing the shared source model.</summary>
            public List<SlotRemap> slotRemap = new List<SlotRemap>();

            public string RecipeSlot(string importedSlot) =>
                artDetail ? slotRemap.FirstOrDefault(r => r.from == importedSlot)?.to ?? importedSlot : importedSlot;
            /// <summary>Swap the visual mesh of this generated movable, keeping its original renderer and physics.</summary>
            public string objectId;
            /// <summary>Optional room-local architectural spots; built before Art_v2 light baking.</summary>
            public List<PartLight> lights = new List<PartLight>();
        }

        /// <summary>One slot of a pack's <c>materialRecipes</c> (parsed by hand: it is a JSON object keyed by slot).</summary>
        [Serializable] sealed class Recipe { public string baseColorSRGB, baseMap; public float metallic, smoothness, emissionMultiplier; }

        /// <summary>Re-parent sub-mesh <see cref="mesh"/> onto the generated transform <see cref="to"/> (searched under the
        /// room), keeping its world pose, so it moves with what runtime code animates. <see cref="first"/>: make it the
        /// node's first child (a presenter that reads its idle colour from the first renderer under the node, e.g. a
        /// bucket's <c>_Mark</c>, then reads the part's).</summary>
        [Serializable] public sealed class Attach { public string mesh; public string to; public bool first; }

        [Serializable] public sealed class SlotRemap { public string from; public string to; }

        [Serializable] public sealed class PartLight
        {
            public Vector3 position, euler;
            public string hex;
            public float intensity, range, angle;
        }

        [Serializable] public sealed class PlateLight { public string mesh; public string plateId; }

        [Serializable] public sealed class Nudge { public string mesh; public Vector3 offset; }

        [Serializable] public sealed class Rename { public string from; public string to; }

        [Serializable] public sealed class ColorOverride
        {
            public string slot, hex;
            public bool unlit;
            /// <summary>Art_v2 only: optional nonzero shadow-band mix without changing direct sunlight.</summary>
            public float shade;
        }

        public static Manifest Load()
        {
            if (!File.Exists(ManifestPath)) return new Manifest();
            Manifest m = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)) ?? new Manifest();
            foreach (Entry e in m.parts)
                if (string.IsNullOrEmpty(e.levelId) || string.IsNullOrEmpty(e.roomId) || string.IsNullOrEmpty(e.model))
                    throw new InvalidDataException($"[ArtParts] {ManifestPath}: entry '{e.name ?? e.model}' needs levelId, roomId and model");
                else if (e.receivesBakedSun && (!e.beforeBake || !string.IsNullOrEmpty(e.objectId)))
                    throw new InvalidDataException($"[ArtParts] {ManifestPath}: solar receiver '{e.model}' must be a static pre-bake part.");
                else if ((e.bakedSunElevation != 0 || e.bakedSunScale != 0) &&
                         (!e.receivesBakedSun || e.bakedSunElevation < 0 || e.bakedSunElevation >= 90 || e.bakedSunScale < 0))
                    throw new InvalidDataException($"[ArtParts] {ManifestPath}: invalid aperture sun for '{e.model}'.");
            return m;
        }

        public static string ModelPath(string model) => $"{ModuleImportPostprocessor.PartsFolder}{model}.fbx";

        public static void ApplyLights(LevelBuildContext ctx, Manifest manifest = null)
        {
            var entries = (manifest ?? Load()).parts.Where(e => e.levelId == ctx.Level.levelId && e.lights.Count > 0);
            foreach (Entry e in entries)
            {
                if (!ctx.Rooms.TryGetValue(e.roomId, out Transform room))
                    throw new InvalidDataException($"[ArtParts] no room '{e.roomId}' for lights of {e.model}");
                for (int i = 0; i < e.lights.Count; i++)
                {
                    PartLight spec = e.lights[i];
                    if (!ColorUtility.TryParseHtmlString(spec.hex, out Color color) || spec.range <= 0 ||
                        spec.intensity <= 0 || spec.angle < 1 || spec.angle >= 179)
                        throw new InvalidDataException($"[ArtParts] invalid spot {i + 1} of {e.model}");
                    var go = new GameObject($"{e.name}_Spot_{i + 1}");
                    go.transform.SetParent(room, false);
                    go.transform.SetLocalPositionAndRotation(spec.position, Quaternion.Euler(spec.euler));
                    Light light = go.AddComponent<Light>();
                    light.type = LightType.Spot;
                    light.color = color;
                    light.intensity = spec.intensity;
                    light.range = spec.range;
                    light.spotAngle = spec.angle;
                    light.innerSpotAngle = spec.angle * .6f;
                    light.shadows = LightShadows.None;
                }
            }
        }

        /// <summary>Places this level's parts. Returns a log line, or null when the level has none.</summary>
        public static string Apply(ILevelStyle style, LevelBuildContext ctx, bool beforeBake = false,
            ICollection<MeshRenderer> solarReceivers = null, Manifest manifest = null)
        {
            manifest ??= Load();
            List<Entry> entries = manifest.parts.Where(e => e.levelId == ctx.Level.levelId && e.beforeBake == beforeBake).ToList();
            if (!beforeBake)
                foreach (Swap sw in manifest.swaps.Where(w => w.style == style.Name)) entries.AddRange(SwapEntries(sw, ctx));
            // Before/after captures (Tools/art_shots.sh --before <regex>): leave out the parts whose model matches.
            string skip = Environment.GetEnvironmentVariable("NULLSPACE_ARTPARTS_SKIP");
            if (!string.IsNullOrEmpty(skip))
            {
                var rx = new System.Text.RegularExpressions.Regex(skip);
                entries.RemoveAll(e => rx.IsMatch(e.model));
            }
            if (entries.Count == 0) return null;
            var placed = new List<string>();
            foreach (Entry e in entries)
            {
                if (!ctx.Rooms.TryGetValue(e.roomId, out Transform room))
                    throw new InvalidDataException($"[ArtParts] {e.levelId}: no room '{e.roomId}' for part {e.model}");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(e.model));
                if (model == null) throw new FileNotFoundException($"[ArtParts] {e.levelId}/{e.roomId}: model missing", ModelPath(e.model));
                if (!string.IsNullOrEmpty(e.objectId))
                {
                    SwapObjectLook(style, ctx, e, model);
                    placed.Add($"{e.roomId}/{e.objectId} (renderer retained)");
                    continue;
                }
                Transform geometry = room.Find(GreyboxRoomBuilder.GeometryName) ?? room;
                if (!string.IsNullOrEmpty(e.parent))
                    geometry = FindUnder(room, e.parent)
                               ?? throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.roomId}: no node '{e.parent}' to place {e.model} under");

                int hidden = 0;
                foreach (string n in e.hide)
                {
                    bool prefix = n.EndsWith("*", StringComparison.Ordinal);
                    string stem = prefix ? n.Substring(0, n.Length - 1) : n;
                    Renderer[] found = !prefix && n.Contains("/")
                        ? room.Find(n)?.GetComponents<Renderer>() ?? Array.Empty<Renderer>()
                        : room.GetComponentsInChildren<Renderer>(true)
                              .Where(r => prefix ? r.name.StartsWith(stem, StringComparison.Ordinal) : r.name == n).ToArray();
                    if (found.Length == 0) throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.roomId}: no renderer '{n}' to hide for {e.model}");
                    foreach (Renderer r in found) { r.enabled = false; hidden++; }
                }

                foreach (string prefix in e.blank)
                {
                    MeshFilter[] found = room.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                    if (found.Length == 0) throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.roomId}: no renderer named '{prefix}*' to blank for {e.model}");
                    foreach (MeshFilter f in found) { f.sharedMesh = null; hidden++; }
                }

                GameObject go = Object.Instantiate(model, geometry, false);
                go.name = string.IsNullOrEmpty(e.name) ? PartPrefix + e.model : e.name;
                go.transform.localPosition = e.position;
                go.transform.localRotation = e.forward != Vector3.zero && e.up != Vector3.zero
                ? Quaternion.LookRotation(e.forward, e.up)
                : Quaternion.Euler(e.euler);
                go.transform.localScale = e.scale == Vector3.zero ? Vector3.one : e.scale;
                foreach (string d in e.drop)
                {
                    bool prefix = d.EndsWith("*", StringComparison.Ordinal);
                    string stem = prefix ? d.Substring(0, d.Length - 1) : d;
                    Transform[] pieces = go.GetComponentsInChildren<Transform>(true)
                        .Where(t => t != go.transform && (prefix ? t.name.StartsWith(stem, StringComparison.Ordinal) : t.name == stem)).ToArray();
                    if (pieces.Length == 0) throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.model}: no sub-mesh '{d}' to drop");
                    foreach (Transform piece in pieces) Object.DestroyImmediate(piece.gameObject);
                }
                foreach (Nudge n in e.nudge)
                {
                    Transform piece = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n.mesh);
                    if (piece == null) throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.model}: no sub-mesh '{n.mesh}' to nudge");
                    piece.localPosition += n.offset;
                }
                foreach (Rename rn in e.rename)
                {
                    Transform piece = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == rn.from);
                    if (piece == null) throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.model}: no sub-mesh '{rn.from}' to rename");
                    piece.name = rn.to;
                }
                var moved = new List<Transform>();
                foreach (Attach a in e.attach)
                {
                    Transform piece = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == a.mesh);
                    if (piece == null) throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.model}: no sub-mesh '{a.mesh}' to attach");
                    Transform node = FindUnder(room, a.to)
                                     ?? throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.roomId}: no node '{a.to}' to attach {a.mesh} to");
                    piece.SetParent(node, true);
                    if (a.first) piece.SetAsFirstSibling();
                    moved.Add(piece);
                }
                if (go.GetComponentsInChildren<Collider>(true).Length > 0 || moved.Any(m => m.GetComponentsInChildren<Collider>(true).Length > 0))
                    throw new InvalidOperationException($"[ArtParts] {e.model} brought a collider (presentation contract)");
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true).Concat(moved.SelectMany(m => m.GetComponentsInChildren<Renderer>(true))))
                {
                    r.sharedMaterials = r.sharedMaterials.Select(m => MaterialFor(style, e, m)).ToArray();
                    r.shadowCastingMode = e.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.receiveShadows = true;
                    if (e.receivesBakedSun && solarReceivers != null && r is MeshRenderer mr)
                        solarReceivers.Add(mr);
                }
                if (e.plateLight != null && !string.IsNullOrEmpty(e.plateLight.mesh))
                {
                    MeshRenderer strip = go.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == e.plateLight.mesh);
                    if (strip == null) throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.model}: no sub-mesh '{e.plateLight.mesh}' for the plate light");
                    var light = go.AddComponent<NullSpace.Rendering.PartPlateLight>();
                    light.plateId = e.plateLight.plateId;
                    light.strip = strip;
                    Material lens = strip.sharedMaterial;
                    if (lens != null && lens.HasProperty("_BaseColor")) light.onColor = lens.GetColor("_BaseColor");
                }
                placed.Add($"{e.roomId}/{go.name}" + (hidden > 0 ? $" (replaces {hidden})" : "") + (moved.Count > 0 ? $" ({moved.Count} attached)" : ""));
            }
            return $"[ArtParts] {ctx.Level.levelId}: {string.Join(", ", placed)}";
        }

        static void SwapObjectLook(ILevelStyle style, LevelBuildContext ctx, Entry e, GameObject model)
        {
            var (layout, go) = ctx.Objects.SingleOrDefault(o => o.layout.id == e.objectId && o.layout.roomId == e.roomId);
            var source = model.GetComponentsInChildren<MeshFilter>(true);
            if (go == null || source.Length != 1 || source[0].sharedMesh == null ||
                !source[0].TryGetComponent(out MeshRenderer imported) ||
                !go.TryGetComponent(out MeshFilter mesh) || !go.TryGetComponent(out MeshRenderer renderer) ||
                model.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.roomId}/{e.objectId}: expected a movable and one visual source mesh");
            Bounds b = source[0].sharedMesh.bounds;
            Vector3 extent = Vector3.one * layout.size;
            if (b.center.sqrMagnitude > .000001f || (b.size - extent).sqrMagnitude > .0003f ||
                b.size.x > extent.x + .001f || b.size.y > extent.y + .001f || b.size.z > extent.z + .001f)
                throw new InvalidDataException($"[ArtParts] {e.model}: bounds {b} do not match the {layout.size}m movable");
            mesh.sharedMesh = source[0].sharedMesh;
            renderer.sharedMaterials = imported.sharedMaterials.Select(m => MaterialFor(style, e, m)).ToArray();
        }

        static Transform FindUnder(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static IEnumerable<Entry> SwapEntries(Swap sw, LevelBuildContext ctx)
        {
            foreach (KeyValuePair<string, Transform> kv in ctx.Rooms.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                Transform room = kv.Value;
                Transform geometry = room.Find(GreyboxRoomBuilder.GeometryName) ?? room;
                Transform pivot = room.Find("RotationPivot");
                Vector3 pivotLocal = pivot != null ? geometry.InverseTransformPoint(pivot.position) : Vector3.zero;
                foreach (Renderer r in geometry.GetComponentsInChildren<Renderer>(true)
                             .Where(r => r.name.StartsWith(sw.replace, StringComparison.Ordinal)).OrderBy(r => r.name, StringComparer.Ordinal))
                {
                    Vector3 at = geometry.InverseTransformPoint(r.transform.position);
                    Vector3 axis = (Quaternion.Inverse(geometry.rotation) * r.transform.rotation) * Vector3.up;
                    Vector3 inward = Vector3.Dot(axis, pivotLocal - at) >= 0f ? axis : -axis;
                    Vector3 up = Mathf.Abs(Vector3.Dot(inward.normalized, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
                    yield return new Entry
                    {
                        levelId = ctx.Level.levelId, roomId = kv.Key, model = sw.model,
                        name = PartPrefix + sw.model + "_" + r.name.Substring(sw.replace.Length),
                        position = at, forward = up, up = inward.normalized,
                        hide = new List<string> { r.name }, colors = sw.colors,
                    };
                }
            }
        }

        /// <summary>Authored colour of an imported slot material. Blender writes the Principled base colour (linear)
        /// into the FBX and Unity copies the numbers into the colour property as if they were sRGB, so they are
        /// converted back here (otherwise every navy reads black).</summary>
        static (Color color, bool emissive) Authored(Material m)
        {
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.color : Color.white;
            c = c.gamma;
            bool emissive = m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.05f
                            && m.IsKeywordEnabled("_EMISSION");
            return (c, emissive);
        }

        static Material MaterialFor(ILevelStyle style, Entry e, Material imported)
        {
            if (imported == null) return null;
            string slot = imported.name;
            (Color color, bool emissive) = Authored(imported);
            ColorOverride over = e.colors.FirstOrDefault(o => o.slot == slot);
            if (over != null)
            {
                if (!string.IsNullOrEmpty(over.hex) && !ColorUtility.TryParseHtmlString(over.hex, out color))
                    throw new InvalidDataException($"[ArtParts] {e.levelId}/{e.model}: bad colour '{over.hex}' for slot {slot}");
                emissive |= over.unlit;
            }

            ComicLevelStyle comic = style is ComicCompiledStyle cc ? cc.Inner : style as ComicLevelStyle;
            if (comic != null) return ComicMaterial(comic, slot, color, emissive || e.unlit, styleInk: over == null || string.IsNullOrEmpty(over.hex));
            if (style is ArtLevelStyle art)
            {
                if (slot == e.clearGlassSlot)
                    return art.ClearPartGlass();
                if (e.artDetail)
                {
                    string palette = e.RecipeSlot(slot);
                    var recipes = Recipes(e.recipes);
                    if (!recipes.TryGetValue(palette, out Recipe detail))
                        throw new InvalidDataException($"[ArtParts] {e.model}: no Art_v2 recipe for {palette} ({slot})");
                    if (over == null && !ColorUtility.TryParseHtmlString(detail.baseColorSRGB, out color))
                        throw new InvalidDataException($"[ArtParts] {e.model}: invalid Art_v2 recipe color for {palette}");
                    bool panel = e.panelPlaneWS != Vector4.zero;
                    string key = "Detail_" + Strip(palette) + (panel ? "_" + e.name : "");
                    Material mat = art.PartMaterial(key, color, emissive || e.unlit || detail.emissionMultiplier > .5f,
                        RecipeMap(e.recipes, palette, detail), shade: over != null && over.shade > 0f ? Mathf.Clamp01(over.shade) : -1f);
                    if (panel)
                    {
                        mat.SetVector("_PanelPlaneWS", e.panelPlaneWS);
                        EditorUtility.SetDirty(mat);
                    }
                    return mat;
                }
                return art.PartMaterial(Strip(slot), color, emissive || e.unlit);
            }
            if (!string.IsNullOrEmpty(e.recipes) && Recipes(e.recipes).TryGetValue(slot, out Recipe recipe) && over == null)
                return RecipeMaterial(e.recipes, slot, recipe);
            return LitMaterial(slot, color, emissive);
        }

        /// <summary>Comic: the toon shader with the Fixture outline id (inked against walls and floor, not between the
        /// part's own slots); ink slots use the style's ink.</summary>
        static Material ComicMaterial(ComicLevelStyle comic, string slot, Color color, bool emissive, bool styleInk)
        {
            if (styleInk && slot.IndexOf("Ink", StringComparison.OrdinalIgnoreCase) >= 0) return comic.Mat("Ink");
            Material fixture = comic.Mat("Fixture");
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{ComicLevelStyle.MaterialPrefix}Part_{Strip(slot)}_{ColorUtility.ToHtmlStringRGB(color)}{(emissive ? "_U" : "")}", ComicLevelStyle.ToonShader);
            mat.CopyPropertiesFromMaterial(fixture);
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_AltColor", color);
            mat.SetFloat("_Mode", 0f);
            mat.SetFloat("_Unlit", emissive ? 1f : 0f);
            mat.SetFloat("_AltId", fixture.GetFloat("_ComicId"));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Fallback (styles without their own mapping yet): URP Lit, emissive slots URP Unlit (the generator's
        /// _EMISSION keyword does not survive into the build, see CLAUDE.md).</summary>
        static Material LitMaterial(string slot, Color color, bool emissive)
        {
            string shader = emissive ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit";
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"MAT_Part_{Strip(slot)}_{ColorUtility.ToHtmlStringRGB(color)}", shader);
            mat.SetColor("_BaseColor", color);
            if (!emissive && mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static readonly Dictionary<string, Dictionary<string, Recipe>> RecipeCache = new Dictionary<string, Dictionary<string, Recipe>>();

        /// <summary>Slot -> base map path (asset path, null when the recipe has none) of a pack's recipes (tests).</summary>
        public static Dictionary<string, string> RecipeBaseMaps(string path) =>
            Recipes(path).ToDictionary(kv => kv.Key, kv => string.IsNullOrEmpty(kv.Value.baseMap) ? null
                : RecipeAssetPath(path, kv.Value.baseMap));

        /// <summary>Reads <c>{"materialRecipes": {"M_X": {...}, ...}}</c>.</summary>
        static Dictionary<string, Recipe> Recipes(string path)
        {
            if (RecipeCache.TryGetValue(path, out Dictionary<string, Recipe> cached)) return cached;
            if (!File.Exists(path)) throw new FileNotFoundException($"[ArtParts] material recipes missing", path);
            string text = File.ReadAllText(path);
            var result = new Dictionary<string, Recipe>();
            int at = text.IndexOf("\"materialRecipes\"", StringComparison.Ordinal);
            if (at < 0) throw new InvalidDataException($"[ArtParts] {path}: no materialRecipes");
            var m = System.Text.RegularExpressions.Regex.Matches(text.Substring(at), "\"(M_[A-Za-z0-9_]+)\"\\s*:\\s*(\\{[^{}]*\\})");
            foreach (System.Text.RegularExpressions.Match match in m)
            {
                Recipe r = JsonUtility.FromJson<Recipe>(match.Groups[2].Value);
                if (result.ContainsKey(match.Groups[1].Value)) throw new InvalidDataException($"[ArtParts] {path}: duplicate recipe {match.Groups[1].Value}");
                result[match.Groups[1].Value] = r;
            }
            RecipeCache[path] = result;
            return result;
        }

        /// <summary>Textured pack material: URP Lit, base map (sRGB, repeat) times the recipe colour; emissive slots
        /// (light tubes, inlays) URP Unlit, brightened by the multiplier, since the generator's _EMISSION does not survive.</summary>
        static Material RecipeMaterial(string recipesPath, string slot, Recipe r)
        {
            if (!ColorUtility.TryParseHtmlString(r.baseColorSRGB, out Color color))
                throw new InvalidDataException($"[ArtParts] {recipesPath}: bad colour '{r.baseColorSRGB}' for {slot}");
            bool emissive = r.emissionMultiplier > 0.5f;
            string pack = Path.GetFileName(Path.GetDirectoryName(recipesPath));
            string shader = emissive ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit";
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial($"MAT_Part_{pack}_{Strip(slot)}", shader);
            if (emissive) color = Color.Lerp(color, Color.white, Mathf.Clamp01((r.emissionMultiplier - 1f) * 0.25f));
            mat.SetColor("_BaseColor", color);
            Texture2D map = RecipeMap(recipesPath, slot, r);
            mat.SetTexture("_BaseMap", map);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", map);
            if (!emissive)
            {
                mat.SetFloat("_Smoothness", r.smoothness);
                mat.SetFloat("_Metallic", r.metallic);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D RecipeMap(string path, string slot, Recipe recipe)
        {
            if (string.IsNullOrEmpty(recipe.baseMap)) return null;
            string texPath = RecipeAssetPath(path, recipe.baseMap);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath)
                ?? throw new FileNotFoundException($"[ArtParts] {path}: base map for {slot} missing", texPath);
        }

        static string RecipeAssetPath(string recipes, string relativeMap)
        {
            string file = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(recipes), relativeMap));
            string root = Directory.GetCurrentDirectory() + Path.DirectorySeparatorChar;
            if (!file.StartsWith(root, StringComparison.Ordinal))
                throw new InvalidDataException($"[ArtParts] {recipes}: recipe texture leaves the project");
            return file.Substring(root.Length).Replace('\\', '/');
        }

        static string Strip(string slot) => slot.StartsWith("M_", StringComparison.Ordinal) ? slot.Substring(2) : slot;
    }
}
