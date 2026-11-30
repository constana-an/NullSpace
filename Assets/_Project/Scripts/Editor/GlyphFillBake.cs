using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Scene generation for chapter 5's flow marks (<see cref="MonumentGlyphs"/>, lead review 2026-11-29): the compiled
    /// Boullée walls are lit by their bake, not by URP's lights, so the stone inside a groove needs the wall's own light.
    /// For every mark's place (<see cref="NightLockMarkers.Spots"/>, <see cref="EclipseGlyphs.Spots"/>) this renders that
    /// patch of the room's compiled shell with its own shader (an orthographic 16 × 16 view straight at the wall, only the
    /// shell's renderers), in the day look and, in a hall with a night shell (<see cref="BoulleeHallVariant"/>), in the
    /// night look, with the directional lights off (the wall's real-time sun term is the shader's, at run time); light per
    /// unit albedo = colour / (wall key tint × exposure). The values and the compiled rooms'
    /// manifest hashes go into the scene (<see cref="GlyphFillTable"/>), so the game, the membranes' through-views and
    /// the menu backdrops need no camera. A room with no compiled shell (or a failed measure) is warned about and falls
    /// back to <see cref="MonumentGlyphs.FallbackDay"/> / Night.
    /// </summary>
    public static class GlyphFillBake
    {
        const int Size = 16;
        const int CaptureLayer = 31;

        public static void Bake(LevelBuildContext ctx)
        {
            if (ctx?.Level == null) return;
            List<RoomShell> rooms = ctx.Rooms.Values.Where(t => t != null).Select(t => t.GetComponent<RoomShell>()).Where(r => r != null).ToList();
            var spots = new List<MonumentGlyphs.Spot>();
            spots.AddRange(NightLockMarkers.Spots(ctx.Level, rooms));
            spots.AddRange(EclipseGlyphs.Spots(ctx.Level.levelId, rooms));
            spots.AddRange(NightStarMap.Spots(ctx.Level, rooms));
            if (spots.Count == 0) return;

            var entries = new List<GlyphFillTable.Entry>();
            BoulleeHallVariant[] halls = Object.FindObjectsByType<BoulleeHallVariant>(FindObjectsSortMode.None);
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false; // a placeholder shader would measure cyan
            // rendering makes URP add its per-light data to the scene's lights; the measure must leave the scene as it was
            var bare = new HashSet<Light>(Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(l => l.GetComponent<UniversalAdditionalLightData>() == null));
            try
            {
                foreach (MonumentGlyphs.Spot spot in spots)
                    entries.Add(Measure(ctx.Level.levelId, spot, rooms.First(r => r.RoomId == spot.RoomId),
                        halls.FirstOrDefault(h => h.RoomId == spot.RoomId)));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                foreach (Light l in bare)
                    if (l != null && l.TryGetComponent(out UniversalAdditionalLightData added)) Object.DestroyImmediate(added);
            }

            var go = new GameObject(GlyphFillTable.ObjectName);
            go.AddComponent<GlyphFillTable>().Set(entries);
            foreach (GlyphFillTable.Entry e in entries)
                Debug.Log($"[GlyphFill] {ctx.Level.levelId} {e.glyph} ({e.roomId}) day={Fmt(e.day)} night={Fmt(e.night)}"
                    + (e.fallback ? " FALLBACK" : $" hash={e.hash}"));
        }

        static string Fmt(Color c) => $"({c.r:F3}, {c.g:F3}, {c.b:F3})";

        /// <summary>The compiled room's manifest hash, or null without a compiled room.</summary>
        public static string ManifestHash(string levelId, string compiledRoomId)
        {
            string path = $"{BoulleeLevelStyle.CompiledFolder}/{levelId}/{compiledRoomId}/manifest.json";
            if (!File.Exists(path)) return null;
            const string key = "\"hash\":";
            string text = File.ReadAllText(path);
            int i = text.IndexOf(key, System.StringComparison.Ordinal);
            if (i < 0) return null;
            int a = text.IndexOf('"', i + key.Length), b = a >= 0 ? text.IndexOf('"', a + 1) : -1;
            return a >= 0 && b > a ? text.Substring(a + 1, b - a - 1) : null;
        }

        static GlyphFillTable.Entry Measure(string levelId, MonumentGlyphs.Spot spot, RoomShell room, BoulleeHallVariant hall)
        {
            var entry = new GlyphFillTable.Entry { glyph = spot.Glyph, roomId = spot.RoomId };
            string dayHash = ManifestHash(levelId, spot.RoomId);
            string nightHash = hall != null ? ManifestHash(levelId, spot.RoomId + "@Night") : null;
            Color? day = dayHash != null ? Capture(spot, room, hall, night: false) : null;
            Color? night = hall == null ? day : nightHash != null ? Capture(spot, room, hall, night: true) : null;
            if (day == null || night == null)
            {
                string why = dayHash == null ? "no compiled room" : hall != null && nightHash == null ? "no compiled night shell" : "the wall could not be measured";
                Debug.LogWarning($"[GlyphFill] {levelId} {spot.Glyph} ({spot.RoomId}): {why}; the groove uses the fallback wall light.");
                entry.day = MonumentGlyphs.FallbackDay;
                entry.night = MonumentGlyphs.FallbackNight;
                entry.fallback = true;
                entry.hash = "";
                return entry;
            }
            entry.day = day.Value;
            entry.night = night.Value;
            entry.hash = hall != null ? $"{dayHash}|{nightHash}" : dayHash;
            return entry;
        }

        /// <summary>Light per unit albedo on the wall at the spot, or null (no compiled stone there / not finite / black).</summary>
        static Color? Capture(MonumentGlyphs.Spot spot, RoomShell room, BoulleeHallVariant hall, bool night)
        {
            var restore = new List<System.Action>();
            if (hall != null) Look(hall, night, restore);
            Renderer[] shell = room.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMaterial != null
                    && r.sharedMaterial.shader.name == MonumentGlyphs.StoneShader)
                .ToArray();
            var layers = shell.Select(r => r.gameObject.layer).ToArray();
            // the bake alone: the wall's real-time main light term is added by the groove's shader at run time
            Light[] suns = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional && l.enabled).ToArray();
            foreach (Light l in suns) l.enabled = false;
            var camGo = new GameObject("GlyphFillCamera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            try
            {
                if (shell.Length == 0) return null;
                foreach (Renderer r in shell) r.gameObject.layer = CaptureLayer;
                var cam = camGo.AddComponent<Camera>();
                var data = camGo.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = false;
                data.renderShadows = false;
                cam.orthographic = true;
                cam.orthographicSize = 0.08f;
                cam.aspect = 1f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 1f;
                cam.cullingMask = 1 << CaptureLayer;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.transform.SetPositionAndRotation(spot.Position + spot.Normal * 0.3f, Quaternion.LookRotation(-spot.Normal, Vector3.up));
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var img = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true);
                img.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                img.Apply();
                RenderTexture.active = previous;
                Color sum = Color.black;
                int count = 0;
                foreach (Color c in img.GetPixels())
                {
                    if (c.a <= 0.5f || !(float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b))) continue;
                    sum += c;
                    count++;
                }
                Object.DestroyImmediate(img);
                if (count < Size * Size / 2) return null; // the wall is not there
                Color mean = sum / count;
                Material wall = shell.OrderBy(r => r.bounds.SqrDistance(spot.Position)).First().sharedMaterial;
                float exposure = wall.HasProperty("_Exposure") ? wall.GetFloat("_Exposure") : 1f;
                Color tint = MonumentGlyphs.StoneTintOf(spot.Backing).linear;
                var fill = new Color(mean.r / (tint.r * exposure), mean.g / (tint.g * exposure), mean.b / (tint.b * exposure), 1f);
                if (fill.maxColorComponent < 1e-4f) return null;
                return fill;
            }
            finally
            {
                for (int i = 0; i < shell.Length; i++) if (shell[i] != null) shell[i].gameObject.layer = layers[i];
                foreach (Light l in suns) if (l != null) l.enabled = true;
                Object.DestroyImmediate(camGo);
                rt.Release();
                Object.DestroyImmediate(rt);
                for (int i = restore.Count - 1; i >= 0; i--) restore[i]();
            }
        }

        /// <summary>Puts the hall in its day / night shell (through its serialized fields, undone by <paramref name="restore"/>).</summary>
        static void Look(BoulleeHallVariant hall, bool night, List<System.Action> restore)
        {
            var so = new SerializedObject(hall);
            foreach ((string field, bool on) in new[] { ("dayParts", !night), ("nightParts", night) })
            {
                SerializedProperty list = so.FindProperty(field);
                for (int i = 0; list != null && i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue is Renderer r)
                    {
                        bool was = r.enabled;
                        r.enabled = on;
                        restore.Add(() => r.enabled = was);
                    }
            }
            SerializedProperty filters = so.FindProperty("swapFilters");
            SerializedProperty meshes = so.FindProperty(night ? "swapNightMesh" : "swapDayMesh");
            SerializedProperty materials = so.FindProperty(night ? "swapNightMaterial" : "swapDayMaterial");
            for (int i = 0; filters != null && i < filters.arraySize; i++)
            {
                if (!(filters.GetArrayElementAtIndex(i).objectReferenceValue is MeshFilter f)) continue;
                Mesh mesh0 = f.sharedMesh;
                var r = f.GetComponent<Renderer>();
                Material mat0 = r != null ? r.sharedMaterial : null;
                if (meshes != null && i < meshes.arraySize && meshes.GetArrayElementAtIndex(i).objectReferenceValue is Mesh m) f.sharedMesh = m;
                if (r != null && materials != null && i < materials.arraySize && materials.GetArrayElementAtIndex(i).objectReferenceValue is Material mt)
                    r.sharedMaterial = mt;
                restore.Add(() => { f.sharedMesh = mesh0; if (r != null) r.sharedMaterial = mat0; });
            }
        }
    }
}
