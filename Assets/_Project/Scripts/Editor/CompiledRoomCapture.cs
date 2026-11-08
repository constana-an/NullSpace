using System;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Art check for compiled rooms: regenerates the levels, opens Sandbox_Paper_01 and renders the Blender hero
    /// camera poses through the level's own player camera (its renderer, post volume, real-time objects) into
    /// Screenshots/H3_unity_*.png; stats to Logs/compiled_room_capture.json. Reads the scene, saves nothing.
    /// Batch: unity run ... -executeMethod NullSpace.EditorTools.CompiledRoomCapture.RunBatch
    /// </summary>
    public static class CompiledRoomCapture
    {
        const string Level = "Sandbox_Paper_01";

        // name, Blender camera position, Blender look target, lens (mm, 36 mm sensor), Blender shift_y, level
        static readonly (string name, Vector3 pos, Vector3 look, float lens, float shift, bool level)[] Shots =
        {
            ("a", new Vector3(3.25f, -3.45f, 1.55f), new Vector3(-3.3f, 3.5f, 1.55f), 16f, 0.13f, true),
            ("b", new Vector3(1.4f, -2.9f, 1.55f), new Vector3(-0.3f, 0.6f, 7.0f), 13f, 0f, false),
            ("c", new Vector3(1.9f, -1.7f, 1.65f), new Vector3(40f, 3f, 4.5f), 17f, 0f, false),
            ("d", new Vector3(0.6f, 0.9f, 1.6f), new Vector3(2.4f, 4.6f, 1.35f), 22f, 0f, false),
        };

        public static void RunBatch()
        {
            try
            {
                Run();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("NULL SPACE/Art/Capture Compiled Room (Sandbox_Paper_01)")]
        public static void Run()
        {
            if (!Environment.GetCommandLineArgs().Contains("-nogenerate")) LevelSceneGenerator.GenerateAll();
            EditorSceneManager.OpenScene($"{LevelSceneGenerator.ScenesFolder}/{Level}.unity", OpenSceneMode.Single);
            var level = LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{Level}.json"));
            var view = UnityEngine.Object.FindAnyObjectByType<MembraneThroughView>();
            view?.RefreshInEditor(level);
            Camera cam = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .First(c => c.GetComponent<NullSpace.Player.PlayerCamera>() != null);

            Directory.CreateDirectory("Screenshots");
            if (Environment.GetCommandLineArgs().Contains("-experiments")) { Experiments(cam); return; }
            foreach (var s in Shots) Render(cam, s);

            Transform shell = GameObject.Find($"Room_H/{GreyboxRoomBuilder.GeometryName}/{CompiledPaperStyle.ShellName}")?.transform;
            long tris = 0, texBytes = 0;
            string tex = "-";
            if (shell != null)
            {
                foreach (MeshFilter f in shell.parent.GetComponentsInChildren<MeshFilter>())
                    if (f.GetComponent<Renderer>().enabled && (f.name == CompiledPaperStyle.ShellName || f.name.EndsWith(CompiledPaperStyle.BakedFrameSuffix)))
                        tris += f.sharedMesh.triangles.Length / 3;
                var light = shell.GetComponent<Renderer>().sharedMaterial.GetTexture("_LightMap") as Texture2D;
                texBytes = Profiler.GetRuntimeMemorySizeLong(light);
                tex = $"{light.width}x{light.height} {light.format} mips={light.mipmapCount}";
            }
            string json = $"{{\"compiled\": {(shell != null ? "true" : "false")}, \"bakedTris\": {tris}, \"lightmap\": \"{tex}\", " +
                          $"\"lightmapEditorBytes\": {texBytes}, \"throughView\": {(view != null ? "true" : "false")}}}";
            File.WriteAllText("Logs/compiled_room_capture.json", json);
            Debug.Log("[CompiledRoomCapture] " + json);
        }

        /// <summary>
        /// Ablation (lead request 2026-11-07): the same poses with one presentation factor switched off at a time, plus
        /// a raw linear HDR capture (no post) for an offline Blender-view-transform comparison.
        /// Writes Screenshots/H3x_&lt;variant&gt;_&lt;shot&gt;.png (+ .exr for the hdr variant).
        /// </summary>
        static void Experiments(Camera cam)
        {
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var shells = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(r => r.sharedMaterial != null && r.sharedMaterial.shader.name == CompiledPaperStyle.ShellShader)
                .Select(r => r.sharedMaterial).Distinct().ToList();
            var volume = UnityEngine.Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None)
                .FirstOrDefault(v => v.name == "CompiledPaperVolume");
            UnityEngine.Rendering.Universal.Bloom bloom = null;
            volume?.sharedProfile.TryGet(out bloom);
            var variants = new (string name, Action on, Action off, bool hdr)[]
            {
                ("base", () => { }, () => { }, false),
                ("nopost", () => data.renderPostProcessing = false, () => data.renderPostProcessing = true, false),
                ("nofibre", () => shells.ForEach(m => m.SetFloat("_FibreAmount", 0f)), () => shells.ForEach(m => m.SetFloat("_FibreAmount", 0.045f)), false),
                ("noshadow", () => shells.ForEach(m => m.SetFloat("_ShadowStrength", 0f)), () => shells.ForEach(m => m.SetFloat("_ShadowStrength", 0.45f)), false),
                ("nobloom", () => { if (bloom != null) bloom.active = false; }, () => { if (bloom != null) bloom.active = true; }, false),
                ("hdr", () => data.renderPostProcessing = false, () => data.renderPostProcessing = true, true),
            };
            foreach (var v in variants)
            {
                v.on();
                foreach (var s in Shots.Take(2)) Render(cam, s, $"H3x_{v.name}_{s.name}", v.hdr);
                v.off();
            }
        }

        static void Render(Camera cam, (string name, Vector3 pos, Vector3 look, float lens, float shift, bool level) s,
            string file = null, bool hdr = false)
        {
            const int w = 1920, h = 1080;
            file ??= $"H3_unity_{s.name}";
            Vector3 U(Vector3 b) => new Vector3(b.x, b.z, b.y);   // Blender (x, y, z) -> Unity (x, z, y)
            Transform t = cam.transform;
            Vector3 p0 = t.position;
            Quaternion r0 = t.rotation;
            bool phys = cam.usePhysicalProperties;
            Vector2 sensor = cam.sensorSize, shift = cam.lensShift;
            float focal = cam.focalLength;
            Camera.GateFitMode gate = cam.gateFit;
            RenderTexture target = cam.targetTexture;
            var rt = hdr ? new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 4 }
                : new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            try
            {
                Vector3 pos = U(s.pos), fwd = U(s.look) - pos;
                if (s.level) fwd.y = 0f;
                t.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, Vector3.up));
                cam.usePhysicalProperties = true;
                cam.sensorSize = new Vector2(36f, 20.25f);
                cam.gateFit = Camera.GateFitMode.Horizontal;
                cam.focalLength = s.lens;
                cam.lensShift = new Vector2(0f, s.shift * 36f / 20.25f);
                cam.targetTexture = rt;
                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(w, h, hdr ? TextureFormat.RGBAHalf : TextureFormat.RGB24, false, hdr);
                img.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                img.Apply();
                RenderTexture.active = null;
                if (hdr) File.WriteAllBytes($"Screenshots/{file}.exr", img.EncodeToEXR(Texture2D.EXRFlags.None));
                else File.WriteAllBytes($"Screenshots/{file}.png", img.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(img);
            }
            finally
            {
                cam.targetTexture = target;
                t.SetPositionAndRotation(p0, r0);
                cam.usePhysicalProperties = phys;
                cam.sensorSize = sensor;
                cam.lensShift = shift;
                cam.focalLength = focal;
                cam.gateFit = gate;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
