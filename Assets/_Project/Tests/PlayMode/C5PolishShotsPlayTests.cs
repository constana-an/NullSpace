using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// c5-night-polish evidence shots (not a gameplay test). Ignored unless env C5POLISH_OUT names an output folder;
    /// 1920 × 1080 jpgs plus _log_*.txt.
    /// Fog: D2 / H1 / N5 at night (bridges revealed, moon slabs lit) with the night fog's deep veils off ("off" = the
    /// previous look) and on ("on"), plus one view twice 4 s apart (the veils drift).
    /// N5 night ending: the held N5 frame and the hall coda; env C5POLISH_FINALE = "name:r,g,b:intensity:arcTo;..." also
    /// renders candidate lamp colours over the held frame (the finale's shader globals set by hand).
    /// I7: the N5 entrance by day and by night, the renderers around the pier row (log), candidate entrance framings.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class C5PolishShots : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        static readonly Vector3 NightGoal = new Vector3(0f, 7.3f, 99.5f);
        const int W = 1920, H = 1080;
        static readonly System.Globalization.CultureInfo Ci = System.Globalization.CultureInfo.InvariantCulture;

        readonly List<string> m_Log = new List<string>();

        static string Out()
        {
            string outDir = System.Environment.GetEnvironmentVariable("C5POLISH_OUT");
            if (string.IsNullOrEmpty(outDir)) Assert.Ignore("evidence probe: set C5POLISH_OUT");
            Directory.CreateDirectory(outDir);
            return outDir;
        }

        static IEnumerator Wait(float s)
        {
            float t = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < t) yield return null;
        }

        Camera PrepareCamera()
        {
            var input = Motor.GetComponent<PlayerInputController>();
            if (input != null) input.enabled = false;
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
            var view = Motor.GetComponentInChildren<PlayerViewMotion>();
            if (view != null) view.enabled = false;
            return Motor.GetComponentInChildren<PlayerCamera>().GetComponent<Camera>();
        }

        // ------------------------------------------------------------------------------------------------ fog

        [UnityTest, Timeout(900000), AllowStuck("evidence probe teleports")]
        public IEnumerator Fog()
        {
            string outDir = Out();
            LogAssert.ignoreFailingMessages = true;
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            yield return LoadAndSettle();
            NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            yield return Wait(0.5f);
            Camera cam = PrepareCamera();
            Reveal("F_D_N");
            Reveal("F_HW_N");
            Reveal("F_HE_N");
            Material fog = Object.FindObjectsByType<BoulleeNightFog>(FindObjectsSortMode.None).Select(f => f.FogLook).First(m => m != null);
            float layerAlpha = fog.GetFloat("_LayerAlpha");
            m_Log.Add($"fog material {fog.name} _LayerAlpha={layerAlpha}");

            var views = new List<(string, Vector3, Vector3, Vector3, System.Action)>
            {
                ("d2_bridge_eye", new Vector3(-4.6f, -15.1f, -8.75f), new Vector3(-4.6f, -14.35f, -8.75f), new Vector3(-4.6f, -16f, 0f), null),
                ("d2_bank_down", new Vector3(-8f, -15.1f, -8.5f), new Vector3(-8f, -14.35f, -8.5f), new Vector3(-5f, -18.5f, -2f), null),
                ("d2_bank_wide", new Vector3(4f, -15.1f, -9.5f), new Vector3(4f, -14.35f, -9.5f), new Vector3(-2f, -17f, 2f), null),
                ("h1_fhwn_eye", new Vector3(-4.5f, 0.9f, 2.5f), new Vector3(-4.5f, 1.65f, 2.5f), new Vector3(-8f, 0f, -2f), null),
                ("h1_moon_north", new Vector3(0f, 0.9f, 3.5f), new Vector3(0f, 1.65f, 3.5f), new Vector3(0f, -1f, 9f),
                    () => MirrorSystem.Find().Mirror("M_H").SetYawImmediate(LevelC5NightAutoplay.MoonNorth)),
                ("h1_moon_nw_corner", new Vector3(-4.6f, 0.9f, 4.6f), new Vector3(-4.6f, 1.65f, 4.6f), new Vector3(-8f, -0.3f, 8f),
                    () => MirrorSystem.Find().Mirror("M_H").SetYawImmediate(LevelC5NightAutoplay.MoonNorthWest)),
                ("n5_gap", new Vector3(-4f, 0.9f, 86.5f), new Vector3(-4f, 1.65f, 86.5f), new Vector3(-2f, 0f, 96f),
                    () => MirrorSystem.Find().Mirror("M_N").SetYawImmediate(LevelC5NightAutoplay.MoonSphere)),
                ("n5_moon_top", new Vector3(-4f, 0.9f, 86.5f), new Vector3(0f, 9f, 84f), new Vector3(0f, 0f, 89.5f), null),
            };
            foreach (var v in views)
            {
                v.Item5?.Invoke();
                yield return Pose(cam, v.Item2, v.Item3, v.Item4);
                fog.SetFloat("_LayerAlpha", 0f);
                Write(cam, Path.Combine(outDir, "fog_off_" + v.Item1 + ".jpg"));
                fog.SetFloat("_LayerAlpha", layerAlpha);
                Write(cam, Path.Combine(outDir, "fog_on_" + v.Item1 + ".jpg"));
                // optional variants: C5POLISH_FOG = "name:alpha:r,g,b:scale;..." (the material put back afterwards)
                string vars = System.Environment.GetEnvironmentVariable("C5POLISH_FOG");
                if (!string.IsNullOrEmpty(vars))
                {
                    Color c0 = fog.GetColor("_LayerColor");
                    float s0 = fog.GetFloat("_LayerScale");
                    foreach (string var in vars.Split(';'))
                    {
                        string[] f = var.Split(':');
                        if (f.Length < 4) continue;
                        string[] rgb = f[2].Split(',');
                        fog.SetFloat("_LayerAlpha", float.Parse(f[1], Ci));
                        fog.SetColor("_LayerColor", new Color(float.Parse(rgb[0], Ci), float.Parse(rgb[1], Ci), float.Parse(rgb[2], Ci), 1f));
                        fog.SetFloat("_LayerScale", float.Parse(f[3], Ci));
                        Write(cam, Path.Combine(outDir, "fog_" + f[0] + "_" + v.Item1 + ".jpg"));
                    }
                    fog.SetFloat("_LayerAlpha", layerAlpha);
                    fog.SetColor("_LayerColor", c0);
                    fog.SetFloat("_LayerScale", s0);
                }
                m_Log.Add($"{v.Item1} feet={Motor.FeetPosition} room={RoomName}");
            }
            // the drift: the same view 4 s apart
            yield return Pose(cam, views[1].Item2, views[1].Item3, views[1].Item4);
            Write(cam, Path.Combine(outDir, "fog_flow_t0.jpg"));
            yield return Wait(4f);
            cam.transform.SetPositionAndRotation(views[1].Item3, Quaternion.LookRotation(views[1].Item4 - views[1].Item3, Vector3.up));
            Write(cam, Path.Combine(outDir, "fog_flow_t4.jpg"));
            File.WriteAllLines(Path.Combine(outDir, "_log_fog.txt"), m_Log);
        }

        IEnumerator Pose(Camera cam, Vector3 feet, Vector3 eye, Vector3 look)
        {
            Motor.MoveInput = Vector2.zero;
            Motor.Teleport(feet, Quaternion.identity);
            yield return Wait(1.2f);
            cam.fieldOfView = 70f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            yield return null;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
        }

        void Reveal(string id)
        {
            foreach (var f in Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (f.Id == id) f.SetRealImmediate(true);
        }

        // ------------------------------------------------------------------------------------------- N5 ending

        [UnityTest, Timeout(600000), AllowStuck("evidence probe teleports to the goal")]
        public IEnumerator NightEnding()
        {
            string outDir = Out();
            LogAssert.ignoreFailingMessages = true;
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            ComfortSettings.Rotation = RotationComfort.Smooth;
            yield return LoadAndSettle();
            NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            yield return Wait(0.5f);
            Motor.Teleport(NightGoal, Quaternion.identity);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 3f);
            // the finale as the player sees it (looking up from the disc), at the end of its reveal
            BoulleeNightFinale finale = BoulleeNightFinale.Active;
            Camera playerCam = Motor.GetComponentInChildren<PlayerCamera>().GetComponent<Camera>();
            yield return WaitUntil(() => finale.Elapsed >= BoulleeNightFinale.RevealSeconds, 10f);
            Vector3 eyeP = Motor.transform.position + Vector3.up * 0.7f;
            foreach (var (n, look) in new[] { ("finale_player_up", new Vector3(-6f, 20f, 112f)), ("finale_player_sarc", new Vector3(-2f, 7f, 104.5f)) })
            {
                playerCam.transform.SetPositionAndRotation(eyeP, Quaternion.LookRotation(look - eyeP, Vector3.up));
                Write(playerCam, Path.Combine(outDir, n + ".jpg"));
            }
            // the N5 star renderers (names with Star), and the player's look-up with their gain doubled
            var starRs = new List<Renderer>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.name.Contains("Star") || r.transform.position.z < 70f) continue;
                m_Log.Add($"star renderer {PathOf(r.transform)} enabled={r.enabled} mat={r.sharedMaterial?.name} shader={r.sharedMaterial?.shader.name} " +
                          $"gain={(r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Gain") ? r.sharedMaterial.GetFloat("_Gain") : -1f)}");
                if (r.enabled && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Gain")) starRs.Add(r);
            }
            var block = new MaterialPropertyBlock();
            foreach (Renderer r in starRs) { r.GetPropertyBlock(block); block.SetFloat("_Gain", r.sharedMaterial.GetFloat("_Gain") * 2.5f); r.SetPropertyBlock(block); }
            playerCam.transform.SetPositionAndRotation(eyeP, Quaternion.LookRotation(new Vector3(-6f, 20f, 112f) - eyeP, Vector3.up));
            Write(playerCam, Path.Combine(outDir, "finale_player_up_stars25.jpg"));
            foreach (Renderer r in starRs) r.SetPropertyBlock(null);
            // the night look's star holes (SHD_Boullee_Compiled mode 1, _Emissive) x2.5
            var holeRs = new List<Renderer>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && r.name.Contains("@Night") && r.transform.position.z > 70f && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Emissive"))
                {
                    holeRs.Add(r);
                    m_Log.Add($"hole renderer {PathOf(r.transform)} mat={r.sharedMaterial.name} _Emissive={r.sharedMaterial.GetFloat("_Emissive")}");
                }
            m_Log.Add($"finale star-hole gain {finale.StarHoleGain} at {finale.Elapsed:F2} s");
            yield return WaitUntil(() => !Puzzle.FinaleWatch, BoulleeNightFinale.Seconds + 2f);
            ChapterOutroDirector outro = Puzzle.Outro;
            StagedOutroShot shot = outro.Shot;
            var marks = new (string, float)[]
            {
                ("end_night_n5_held", StagedOutroShot.CutSeconds + shot.Glide + 0.2f),
                ("end_night_coda_held", shot.EndSeconds + 0.3f),
            };
            foreach ((string name, float t) in marks)
            {
                yield return WaitUntil(() => outro.Seconds >= t, 25f);
                Camera cam = outro.OutroCamera;
                Pose pose = shot.PoseAt(outro.Seconds);
                cam.transform.SetPositionAndRotation(pose.position, pose.rotation);
                cam.fieldOfView = shot.FieldOfViewAt(outro.Seconds);
                Write(cam, Path.Combine(outDir, name + ".jpg"));
                m_Log.Add($"{name} t={outro.Seconds:F2} eye={pose.position}");
            }
            // candidate lamps over the held N5 frame: hold the camera there
            string cands = System.Environment.GetEnvironmentVariable("C5POLISH_FINALE");
            if (!string.IsNullOrEmpty(cands))
            {
                Camera cam = outro.OutroCamera;
                outro.enabled = false;
                StagedOutroShot n5 = StagedOutroShot.MonumentNight;
                Pose held = n5.PoseAt(StagedOutroShot.CutSeconds + n5.Glide);
                Vector4 light = Shader.GetGlobalVector(BoulleeNightFinale.LightId);
                Vector4 arc = Shader.GetGlobalVector(BoulleeNightFinale.ArcId);
                m_Log.Add($"finale globals light={light} arc={arc} colour={Shader.GetGlobalVector(BoulleeNightFinale.ColourId)}");
                foreach (string c in cands.Split(';'))
                {
                    string[] f = c.Split(':');
                    if (f.Length < 4) continue;
                    string[] rgb = f[1].Split(',');
                    var col = new Vector4(float.Parse(rgb[0], Ci), float.Parse(rgb[1], Ci), float.Parse(rgb[2], Ci), 1f);
                    float intensity = float.Parse(f[2], Ci), arcTo = float.Parse(f[3], Ci);
                    finale.enabled = false;   // stop its Update from writing the globals back
                    Shader.SetGlobalVector(BoulleeNightFinale.ColourId, col);
                    Shader.SetGlobalVector(BoulleeNightFinale.LightId, new Vector4(light.x, light.y, light.z, intensity));
                    Shader.SetGlobalVector(BoulleeNightFinale.ArcId, new Vector4(arcTo, arc.y, arc.z, arc.w));
                    cam.fieldOfView = n5.FieldOfView;
                    cam.transform.SetPositionAndRotation(held.position, held.rotation);
                    yield return null;
                    Write(cam, Path.Combine(outDir, "cand_" + f[0] + ".jpg"));
                    m_Log.Add($"cand {f[0]} colour={col} intensity={intensity} arcTo={arcTo}");
                }
            }
            File.WriteAllLines(Path.Combine(outDir, "_log_end.txt"), m_Log);
        }

        // ---------------------------------------------------------------------------------------- I7 entrance

        [UnityTest, Timeout(900000), AllowStuck("evidence probe teleports")]
        public IEnumerator Entrance()
        {
            string outDir = Out();
            LogAssert.ignoreFailingMessages = true;
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument");
            GameProgress.Current.MarkSeen("dome:Level_C5_Monument:night");
            yield return LoadAndSettle();
            Camera cam = PrepareCamera();

            // what draws the pier row (z 86..87, y 0..4.5): name, path, bounds, shadow mode
            var pierBox = new Bounds(new Vector3(0f, 2.25f, 86.5f), new Vector3(40f, 4.5f, 1f));
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.bounds.Intersects(pierBox)) continue;
                Bounds b = r.bounds;
                if (b.size.magnitude > 60f) { m_Log.Add($"big {PathOf(r.transform)} size={b.size}"); continue; }
                m_Log.Add($"renderer {PathOf(r.transform)} centre={b.center} size={b.size} shadows={r.shadowCastingMode} mat={r.sharedMaterial?.name}");
            }
            foreach (Collider c in Physics.OverlapBox(pierBox.center, pierBox.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                m_Log.Add($"collider {PathOf(c.transform)} bounds={c.bounds.center} {c.bounds.size}");

            string[] times = { "day", "night" };
            foreach (string time in times)
            {
                if (time == "night") { NightDirector.Active.SetTimeForTest(TimeOfDay.Night); yield return Wait(0.5f); }
                var views = new (string, Vector3, Vector3, Vector3)[]
                {
                    ("i7_" + time + "_arrive", new Vector3(0f, 0.9f, 81.2f), new Vector3(0f, 1.65f, 81.2f), new Vector3(0f, 3.5f, 100f)),
                    ("i7_" + time + "_arrive_wide", new Vector3(0f, 0.9f, 81.2f), new Vector3(0f, 1.65f, 81.2f), new Vector3(-3f, 2.5f, 100f)),
                    // candidate B (framing): a rise over the pier row, held, looking at the sarcophagus and the exit above it
                    ("i7_" + time + "_rise_a", new Vector3(0f, 0.9f, 81.2f), new Vector3(0f, 5.6f, 82.2f), new Vector3(-1f, 9f, 103f)),
                    ("i7_" + time + "_rise_b", new Vector3(0f, 0.9f, 81.2f), new Vector3(1.5f, 6.4f, 83f), new Vector3(-1.5f, 13f, 104f)),
                };
                foreach (var v in views)
                {
                    yield return Pose(cam, v.Item2, v.Item3, v.Item4);
                    cam.fieldOfView = 74f;
                    Write(cam, Path.Combine(outDir, v.Item1 + ".jpg"));
                    m_Log.Add($"{v.Item1} feet={Motor.FeetPosition} room={RoomName}");
                }
                // candidate A (lower screen): the row's upper part not drawn above 2.1 m (mock: a clip plane through the
                // pier renderers is not available here, so the shot hides the pier renderers and keeps the rest)
                var hidden = new List<Renderer>();
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.enabled && r.bounds.size.magnitude < 12f && r.bounds.Intersects(pierBox) && r.bounds.center.y > 0.2f)
                    { r.enabled = false; hidden.Add(r); }
                yield return Pose(cam, views[0].Item2, views[0].Item3, views[0].Item4);
                cam.fieldOfView = 74f;
                Write(cam, Path.Combine(outDir, "i7_" + time + "_nopiers.jpg"));
                m_Log.Add($"i7_{time}_nopiers hid {hidden.Count}: " + string.Join(", ", hidden.Select(h => h.name).Distinct().Take(40)));
                foreach (Renderer r in hidden) r.enabled = true;
                // candidate A mock (the screen drawn only up to 2.1 m): the same view with everything nearer than z 87.2
                // clipped (oblique near plane), to be composited above the screen's 2.1 m line; the line's screen rows logged
                yield return Pose(cam, views[0].Item2, views[0].Item3, views[0].Item4);
                cam.fieldOfView = 74f;
                Vector4 plane = new Vector4(0f, 0f, 1f, -87.2f);
                Vector4 cp = Matrix4x4.Transpose(cam.cameraToWorldMatrix) * plane;
                cam.projectionMatrix = cam.CalculateObliqueMatrix(cp);
                Write(cam, Path.Combine(outDir, "i7_" + time + "_clip.jpg"));
                cam.ResetProjectionMatrix();
                foreach (float x in new[] { -10f, -5f, 0f, 5f, 10f })
                    m_Log.Add($"i7_{time} line x={x}: 2.1 m vp={cam.WorldToViewportPoint(new Vector3(x, 2.1f, 86f))} 4.5 m vp={cam.WorldToViewportPoint(new Vector3(x, 4.5f, 86f))}");
            }
            File.WriteAllLines(Path.Combine(outDir, "_log_entrance.txt"), m_Log);
        }

        static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        static void Write(Camera cam, string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.DefaultHDR);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var srgb = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, srgb);
            RenderTexture.active = srgb;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToJPG(90));
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            srgb.Release();
            Object.Destroy(srgb);
        }
    }
}
