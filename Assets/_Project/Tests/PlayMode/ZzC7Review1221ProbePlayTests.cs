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

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Evidence probe for the ch7 playtest review of 2026-12-21 (items 4 and 7): what makes the white blob over door 107's
    /// number, and what the slanted rod with a round head seen through door 104 is. Frames with each suspect switched off,
    /// and a log of the renderers round the pit sensor. Ignored unless C7REVIEW_OUT names a folder.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ZzC7Review1221ProbePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C7_Opera";
        const int W = 1600, H = 900;

        [UnityTest, Timeout(600000), AllowStuck("evidence probe teleports")]
        public IEnumerator PitLintel_AndTheStallsThroughDoor104()
        {
            string dir = System.Environment.GetEnvironmentVariable("C7REVIEW_OUT");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("evidence probe: set C7REVIEW_OUT");
            Directory.CreateDirectory(dir);
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            var log = new List<string>();
            FollowSpot spot = FollowSpot.All.Single(s => s != null && s.Id == LevelC7OperaAutoplay.GallerySpot);
            spot.SetAim(LevelC7OperaAutoplay.GalleryLintel);
            yield return WaitSeconds(1f);
            LightSensor sensor = Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None).Single(s => s.Id == "Sensor_Pit");
            log.Add($"sensor active={sensor.IsActive} centre={sensor.WorldCenter}");
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.bounds.SqrDistance(sensor.WorldCenter) > .8f * .8f) continue;
                Material m = r.sharedMaterial;
                string colour = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-";
                string glow = m != null && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-";
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                log.Add($"{Path(r.transform)} mat={(m ? m.name : "-")} shader={(m ? m.shader.name : "-")} base={colour} emit={glow} " +
                        $"block={block.GetColor("_BaseColor")} bounds={r.bounds.center}/{r.bounds.size}");
            }

            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
            var view = Motor.GetComponentInChildren<PlayerViewMotion>();
            if (view != null) view.enabled = false;
            Camera cam = Motor.GetComponentInChildren<PlayerCamera>().GetComponent<Camera>();
            Transform beams = Object.FindAnyObjectByType<LightBeamSystem>().transform;
            Renderer[] Beam(string suffix) => beams.Cast<Transform>()
                .Where(t => t.gameObject.activeSelf && t.name.StartsWith("LightBeam_" + spot.Id) && t.name.EndsWith(suffix))
                .Select(t => t.GetComponent<Renderer>()).ToArray();
            Renderer[] pool = Beam("_Hit"), shaft = beams.Cast<Transform>()
                .Where(t => t.gameObject.activeSelf && t.name.StartsWith("LightBeam_" + spot.Id + "_") && !t.name.EndsWith("_Hit"))
                .Select(t => t.GetComponent<Renderer>()).ToArray();
            Renderer face = sensor.GetComponent<Renderer>();
            log.Add($"pool={pool.Length} shaft={shaft.Length} sensorRenderer={(face ? face.sharedMaterial.name : "-")}");
            foreach (Renderer r in pool.Concat(shaft))
                log.Add($"beam {r.name} pos={r.transform.position} scale={r.transform.localScale}");

            var spots = new (string, Vector3, Vector3)[]
            {
                ("107_aisle", new Vector3(0f, 0f, 33f), new Vector3(0f, 2.9f, 40.4f)),
                ("107_close", new Vector3(0f, 0f, 38.3f), new Vector3(0f, 2.9f, 40.4f)),
            };
            foreach (var (name, feet, look) in spots)
            {
                foreach (var (variant, off) in new (string, Renderer[])[]
                         {
                             ("as_is", new Renderer[0]), ("no_pool", pool), ("no_sensor", new[] { face }),
                             ("no_shaft", shaft), ("none", pool.Concat(shaft).Append(face).ToArray()),
                         })
                {
                    foreach (Renderer r in off) if (r) r.forceRenderingOff = true;
                    yield return Shoot(cam, dir, $"{name}_{variant}", feet, look, log);
                    foreach (Renderer r in off) if (r) r.forceRenderingOff = false;
                }
            }

            // door 104 from the foyer in act 2 (its door has power): a through-view (a cube captured in the stalls), the
            // captures as they were (spots in them) and as they are now
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == "act2");
            Assert.IsTrue(Puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == "act2" && Puzzle.State == PuzzleState.Playing && Puzzle.FadeAlpha <= 0f, 12f);
            spot.SetAim(LevelC7OperaAutoplay.GalleryLintel);
            var through = Object.FindAnyObjectByType<MembraneThroughView>();
            Vector3 foyer = new Vector3(0f, 0f, 8.4f), into = new Vector3(.6f, 1.3f, 20f);
            foreach (bool old in new[] { true, false })
            {
                LightBeamSystem.SpotsInThroughViews = old;
                Motor.Teleport(foyer, Quaternion.identity);
                yield return WaitSeconds(.5f);
                through.MarkAllStale();
                yield return WaitSeconds(2f);
                yield return Shoot(cam, dir, old ? "104_through_spots_captured" : "104_through_spots_left_out", foyer, into, log);
            }
            LightBeamSystem.SpotsInThroughViews = false;
            // what the cube sees: the capture point of door 104's partner (inside the stalls' south door)
            Vector3 c = new Vector3(0f, 1.65f, 14.45f);
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.bounds.center.z < 14f || r.bounds.center.z > 24f || r.bounds.size.magnitude > 4f) continue;
                if (Mathf.Abs(r.bounds.center.x) > 4f) continue;
                log.Add($"near104 {Path(r.transform)} centre={r.bounds.center} size={r.bounds.size} off={r.forceRenderingOff}");
            }
            cam.fieldOfView = 90f;
            foreach (var (name, dirn) in new[] { ("cap_fwd", new Vector3(0f, -.25f, 1f)), ("cap_right_down", new Vector3(.6f, -.5f, 1f)),
                                                ("cap_left_down", new Vector3(-.6f, -.5f, 1f)), ("cap_down", new Vector3(0f, -1f, .4f)) })
            {
                cam.transform.SetPositionAndRotation(c, Quaternion.LookRotation(dirn, Vector3.up));
                yield return ShootHere(cam, dir, name, log);
            }
            File.WriteAllLines(System.IO.Path.Combine(dir, "probe.txt"), log);
        }

        /// <summary>Item 3: the numbered things in the hand, held and looked at (right mouse), as the player sees them.</summary>
        [UnityTest, Timeout(600000), AllowStuck("evidence probe teleports")]
        public IEnumerator HeldNumbers()
        {
            string dir = System.Environment.GetEnvironmentVariable("C7REVIEW_OUT");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("evidence probe: set C7REVIEW_OUT");
            Directory.CreateDirectory(dir);
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            var acts = ActDirector.Active;
            int index = acts.Layout.acts.FindIndex(a => a.id == "act2");
            Assert.IsTrue(Puzzle.RequestActSwitch(index, acts.Layout.acts[index].startVia));
            yield return WaitUntil(() => acts.CurrentId == "act2" && Puzzle.State == PuzzleState.Playing && Puzzle.FadeAlpha <= 0f, 12f);
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
            Motor.Teleport(new Vector3(0f, 0f, 6f), Quaternion.identity);
            yield return WaitSeconds(.5f);
            Camera.SetPitch(0f);
            UnityEngine.Camera cam = Camera.ViewCamera;
            CarrySystem carry = CarrySystem.Find();
            var log = new List<string>();
            foreach (string item in new[] { "Tag_07", "Ticket_07", "Tag_13", "Ticket_13", "Page_13" })
            {
                string from = carry.Location(item).SlotId;
                if (!carry.Take(item)) { log.Add($"{item}: cannot take (at {carry.Location(item)})"); continue; }
                yield return WaitSeconds(.4f);
                Write(cam, System.IO.Path.Combine(dir, $"held_{item}.jpg"));
                carry.SetInspecting(true);
                yield return WaitSeconds(.6f);
                Write(cam, System.IO.Path.Combine(dir, $"held_{item}_inspect.jpg"));
                carry.SetInspecting(false);
                log.Add($"{item}: from {from}, back {carry.Place(from)}");
                yield return WaitSeconds(.3f);
            }
            File.WriteAllLines(System.IO.Path.Combine(dir, "held.txt"), log);
        }

        /// <summary>Re-review: the bright patch above locker 07 (seen from the cloakroom entrance once the curtain went up).
        /// Lists what is there and shoots it with each suspect switched off.</summary>
        [UnityTest, Timeout(600000), AllowStuck("evidence probe teleports")]
        public IEnumerator CloakLockerPatch()
        {
            string dir = System.Environment.GetEnvironmentVariable("C7REVIEW_OUT");
            if (string.IsNullOrEmpty(dir)) Assert.Ignore("evidence probe: set C7REVIEW_OUT");
            Directory.CreateDirectory(dir);
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) doc.enabled = false;
            var view = Motor.GetComponentInChildren<PlayerViewMotion>();
            if (view != null) view.enabled = false;
            Camera cam = Motor.GetComponentInChildren<PlayerCamera>().GetComponent<Camera>();
            Transform room = Graph.Rooms.Single(r => r.RoomId == "Room_CLOAK").transform;
            Vector3 feet = room.TransformPoint(new Vector3(.2f, 0f, -2.2f)), patch = room.TransformPoint(new Vector3(0f, 1.9f, 1.95f));
            var log = new List<string>();
            var near = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                .Where(r => r.enabled && r.bounds.SqrDistance(patch) < .15f * .15f).ToArray();
            foreach (Renderer r in near)
            {
                Material m = r.sharedMaterial;
                log.Add($"near {Path(r.transform)} mat={(m ? m.name : "-")} shader={(m ? m.shader.name : "-")} " +
                        $"smooth={(m && m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1)} " +
                        $"metal={(m && m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1)} probe={r.reflectionProbeUsage} " +
                        $"lightmap={r.lightmapIndex} bounds={r.bounds.center}/{r.bounds.size}");
            }
            var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                .Where(l => l.enabled && l.type != LightType.Directional && (l.transform.position - patch).magnitude < l.range + .1f).ToArray();
            foreach (Light l in lights)
                log.Add($"light {Path(l.transform)} type={l.type} int={l.intensity} range={l.range} pos={l.transform.position} mode={l.lightmapBakeType}");
            foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                if (p.bounds.Contains(patch)) log.Add($"probe {Path(p.transform)} mode={p.mode} box={p.boxProjection} int={p.intensity}");
            yield return Shoot(cam, dir, "cloak_as_is", feet, patch, log);
            foreach (Light l in lights)
            {
                l.enabled = false;
                yield return Shoot(cam, dir, "cloak_no_" + l.name, feet, patch, log);
                l.enabled = true;
            }
            foreach (Renderer r in near) r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            yield return Shoot(cam, dir, "cloak_no_probe", feet, patch, log);
            foreach (Renderer r in near)
            {
                foreach (Material m in r.materials) if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            }
            yield return Shoot(cam, dir, "cloak_no_probe_matte", feet, patch, log);
            foreach (Renderer r in near) r.forceRenderingOff = true;
            yield return Shoot(cam, dir, "cloak_near_hidden", feet, patch, log);
            File.WriteAllLines(System.IO.Path.Combine(dir, "cloak.txt"), log);
        }

        IEnumerator ShootHere(Camera cam, string dir, string name, List<string> log)
        {
            Vector3 p = cam.transform.position; Quaternion q = cam.transform.rotation;
            Motor.Teleport(new Vector3(p.x, 0f, p.z + .6f), Quaternion.identity);
            yield return WaitSeconds(.6f);
            cam.transform.SetPositionAndRotation(p, q);
            cam.fieldOfView = 90f;
            log.Add($"{name} room={RoomName}");
            Write(cam, System.IO.Path.Combine(dir, name + ".jpg"));
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        IEnumerator Shoot(Camera cam, string dir, string name, Vector3 feet, Vector3 look, List<string> log)
        {
            Motor.MoveInput = Vector2.zero;
            Motor.Teleport(feet, Quaternion.identity);
            yield return WaitSeconds(1f);
            Vector3 eye = feet + Vector3.up * 1.65f;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            yield return null;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            log.Add($"{name} room={RoomName} eye={eye}");
            Write(cam, System.IO.Path.Combine(dir, name + ".jpg"));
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
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            srgb.Release();
            Object.Destroy(srgb);
        }
    }
}
