using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 5 probes for the integration branch (c5-flow r3, lead 2026-11-30). [Explicit]: they run only when a filter
    /// names this class. They write under Screenshots/c5_r3/integration/ only (never over the accepted player_in_h1
    /// images):
    /// <list type="bullet">
    /// <item><see cref="MirrorState_OneAndFiveStars"/>: the player's body on H1's island at night, 1 star then 5; every
    /// mirror light's state. Fails unless the hall's mirror has no light (HasLight false) and the light and mirror state
    /// are the same at 1 and 5 stars. Then names the renderer of the bright disc seen through the dome's square opening.</item>
    /// <item><see cref="CryptCrescent_OneAndThreeLocks"/>: the crypt door's crescent on its slab with 1 of 3 and 3 of 3
    /// locks latched, by day and at night, from the hall floor; the player's own camera.</item>
    /// </list>
    /// </summary>
    [Explicit, PrebuildSetup(typeof(GeneratedScenesSetup))] // class-level: a method-level [Explicit] runs in every sharded run (the shard filter names the class)
    public class ZzC5IntegrationProbe : LevelRobotFixture
    {
        protected override string SceneName => LevelC5MonumentAutoplay.Id;
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "c5_r3", "integration"));
        readonly StringBuilder m_Log = new StringBuilder();
        string m_File = "state.txt";

        static BoulleeDomeReveal Reveal => Object.FindAnyObjectByType<BoulleeDomeReveal>();

        void Note(string s) { m_Log.AppendLine(s); Debug.Log("[ProbeC5] " + s); }

        void State(string name)
        {
            Camera cam = Camera.ViewCamera;
            BoulleeHallVariant hall = Object.FindObjectsByType<BoulleeHallVariant>(FindObjectsSortMode.None).First(h => h.RoomId == "Room_H1");
            BoulleeDomeReveal dome = Reveal;
            RoomVisibility vis = Object.FindAnyObjectByType<RoomVisibility>();
            NightStarMap map = NightStarMap.Active;
            string G(MeshRenderer r) => $"{r.name}={MonumentGlyphs.GlowOf(r):F3}/night{r.sharedMaterial.GetFloat("_NightMix"):F0}";
            Note($"{name}: feet={Motor.FeetPosition:F3} body={Motor.transform.position:F3} grounded={Motor.IsGrounded} room={RoomName}"
                + $" cam={cam.transform.position:F3} euler={cam.transform.eulerAngles:F2} fov={cam.fieldOfView:F1} ownCamera={cam == Camera.GetComponent<Camera>()}"
                + $" time={LevelTime.LevelCurrent} hallNight={hall.Night} dome={dome.State} domeT={dome.Elapsed:F2} holdsView={dome.HoldsView} dark={dome.DarkWeight:F3}/{dome.DarkTarget:F3} ringsAtRest={dome.RingsAtRest}"
                + $" stars=[{string.Join(",", NightDirector.Active.Stars.Sorted())}]"
                + $" culling={(vis != null ? vis.Describe() : "none")}"
                + $" {Lights()}"
                + $" glow: {string.Join(" ", map.Outline.Concat(map.Goal).Select(G))}");
        }

        static string Lights()
        {
            const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            string One(Light l) => l == null ? "NULL"
                : $"{l.name}(on={l.isActiveAndEnabled} colour=({l.color.r:F3},{l.color.g:F3},{l.color.b:F3}) intensity={l.intensity:F3} euler={l.transform.eulerAngles:F1})";
            string rigs = string.Join(" ", Object.FindObjectsByType<BoulleeNightLight>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Select(n => $"nightLight[{n.name} on={n.isActiveAndEnabled} night={n.Night} mainLight={One((Light)typeof(BoulleeNightLight).GetField("mainLight", Private).GetValue(n))}]"));
            string suns = string.Join(" ", Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(l => l.type == LightType.Directional).Select(One));
            string mirrors = string.Join(" ", Object.FindObjectsByType<BoulleeMirrorLight>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(m =>
            {
                var c = (MirrorController)typeof(BoulleeMirrorLight).GetField("mirror", Private).GetValue(m);
                float unlit = (float)typeof(BoulleeMirrorLight).GetField("unlitFactor", Private).GetValue(m);
                return $"mirrorLight[{m.name} active={m.Active} look={m.Colour}/{m.Intensity:F3} unlitFactor={unlit:F3} "
                    + (c == null ? "mirror=NULL]" : $"mirror={c.Id} room={c.RoomId} HasLight={c.HasLight} yaw={c.Yaw:F2} committed={c.CommittedYaw:F2} initial={c.InitialYaw:F2} light={c.CurrentLight:F3}]");
            }));
            return $"{mirrors} {(rigs.Length > 0 ? rigs : "nightLight[none]")} directional: {suns} sun={One(RenderSettings.sun)}"
                + $" ambient={RenderSettings.ambientSkyColor} _BoulleeNight={Shader.GetGlobalFloat(BoulleeNightLight.NightId):F0}";
        }

        /// <summary>Renders the player's own camera where it is (only its FOV and target are changed for the shot).</summary>
        void Render(string folder, string name, float fov)
        {
            string dir = Path.Combine(Root, folder);
            Directory.CreateDirectory(dir);
            Camera cam = Camera.ViewCamera;
            float f0 = cam.fieldOfView;
            cam.fieldOfView = fov;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            BoulleeFarSilhouette far = Object.FindAnyObjectByType<BoulleeFarSilhouette>(FindObjectsInactive.Include);
            State(folder + "/" + name);
            Note($"   farSilhouette enabled={(far != null && far.enabled)} shownLastFrame={(far != null && far.ShownLastFrame)}");
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".jpg"), tex.EncodeToJPG(88));
            RenderTexture.active = null;
            cam.targetTexture = null;
            cam.fieldOfView = f0;
            Object.Destroy(rt); Object.Destroy(tex);
        }

        /// <summary>The body under the eye point, the player's own camera turned to the target; settled.</summary>
        IEnumerator Stand(Vector3 eye, Vector3 look)
        {
            Vector3 d = look - eye;
            Motor.Teleport(new Vector3(eye.x, 0f, eye.z), Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f));
            yield return WaitSeconds(1.5f);
            Vector3 from = Camera.ViewCamera.transform.position, to = look - from;
            Camera.SetPitch(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
            yield return WaitSeconds(1.5f);
            Assert.AreEqual("Room_H1", RoomName);
            Assert.IsTrue(Motor.IsGrounded, "grounded");
            var body = Motor.GetComponent<Collider>();
            string under = string.Join(", ", Physics.OverlapSphere(Motor.FeetPosition, 0.45f, ~0, QueryTriggerInteraction.Ignore)
                .Where(c => c != body).Select(c => $"{c.name}(top={c.bounds.max.y:F2}, {c.bounds.min:F1}..{c.bounds.max:F1})"));
            Note($"   standing at {Motor.FeetPosition:F3}; near the feet: {under}");
            Assert.AreEqual(0f, Motor.FeetPosition.y, 0.05f, "on the hall's floor level");
            Assert.AreEqual(eye.x, Motor.FeetPosition.x, 0.05f);
            Assert.AreEqual(eye.z, Motor.FeetPosition.z, 0.05f);
            Assert.Less(Vector3.Angle(Camera.ViewCamera.transform.forward, look - Camera.ViewCamera.transform.position), 1f, "aimed");
        }

        IEnumerator DomeSettled(string what)
        {
            yield return WaitUntil(() => Reveal.State == BoulleeDomeReveal.Phase.Done && !Reveal.HoldsView, 90f);
            yield return WaitSeconds(4f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, Reveal.State, what);
            Assert.IsFalse(Reveal.HoldsView, what);
            Note($"{what}: dome done, dark={Reveal.DarkWeight:F3}, room={RoomName}, feet={Motor.FeetPosition:F2}");
        }

        /// <summary>Hides, one at a time, every renderer whose bounds the pixel's view ray crosses and notes those that
        /// change the pixel (1280 x 720, y down). No image is saved; everything is put back.</summary>
        void FindDisc(Vector2 pixel, float fov)
        {
            Camera cam = Camera.ViewCamera;
            float f0 = cam.fieldOfView;
            RenderTexture target0 = cam.targetTexture, active0 = RenderTexture.active;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(5, 5, TextureFormat.RGB24, false);
            float Sample()
            {
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(pixel.x - 2f, 720f - pixel.y - 3f, 5, 5), 0, 0);
                tex.Apply();
                return tex.GetPixels().Average(c => c.grayscale);
            }
            try
            {
                cam.fieldOfView = fov;
                cam.targetTexture = rt;
                float lit = Sample(), again = Sample();
                Ray ray = cam.ScreenPointToRay(new Vector3(pixel.x, 720f - pixel.y, 0f));
                Note($"disc: pixel={pixel} brightness={lit:F3} again={again:F3} ray={ray.origin:F2} -> {ray.direction:F3}");
                if (lit < 0.6f) { Note("   not on the bright disc: nothing can be concluded"); return; }
                int tried = 0, found = 0;
                foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.forceRenderingOff || !r.bounds.IntersectRay(ray, out float distance)) continue;
                    tried++;
                    r.forceRenderingOff = true;
                    float without;
                    try { without = Sample(); }
                    finally { r.forceRenderingOff = false; }
                    if (Mathf.Abs(without - lit) < 0.1f) continue;
                    found++;
                    string path = r.name;
                    for (Transform t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                    Material m = r.sharedMaterial;
                    Note($"   hiding {path} changes it to {without:F3}: bounds at {distance:F1} m, {r.bounds.center:F1} size {r.bounds.size:F1}, "
                        + (m != null ? $"material {m.name}, shader {m.shader.name}" : "no material"));
                }
                Note($"   renderers tried={tried}, changed the pixel={found}, after restoring={Sample():F3} (none changed: skybox, or not a Renderer)");
            }
            finally
            {
                cam.targetTexture = target0;
                cam.fieldOfView = f0;
                RenderTexture.active = active0;
                Object.Destroy(rt);
                Object.Destroy(tex);
            }
        }

        // ---- mirror ----------------------------------------------------------------------------------------------

        /// <summary>The hall's mirror lights: active ones (the eye is in their hall) with their controller, as text.</summary>
        static List<string> MirrorStates(out bool anyLight, out int active)
        {
            const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var states = new List<string>();
            anyLight = false;
            active = 0;
            foreach (BoulleeMirrorLight m in Object.FindObjectsByType<BoulleeMirrorLight>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                         .OrderBy(m => m.Hall.center.x).ThenBy(m => m.Hall.center.y).ThenBy(m => m.Hall.center.z))
            {
                if (!m.Active) continue;
                active++;
                var c = (MirrorController)typeof(BoulleeMirrorLight).GetField("mirror", Private).GetValue(m);
                Assert.IsNotNull(c, $"{m.name}: an active mirror light without its mirror");
                anyLight |= c.HasLight;
                states.Add($"{c.Id} HasLight={c.HasLight} yaw={c.Yaw:F3} committed={c.CommittedYaw:F3} light={c.CurrentLight:F4} "
                    + $"look={m.Colour}/{m.Intensity:F3}");
            }
            return states;
        }

        static string MainLight()
        {
            Light l = RenderSettings.sun;
            return l == null ? "NULL" : $"colour=({l.color.r:F3},{l.color.g:F3},{l.color.b:F3}) intensity={l.intensity:F3} euler={l.transform.eulerAngles:F1}";
        }

        [UnityTest, AllowStuck("probe")]
        public IEnumerator MirrorState_OneAndFiveStars()
        {
            m_File = "mirror_state.txt";
            yield return LoadAndSettle();
            NightDirector night = NightDirector.Active;
            Vector3 island = new Vector3(0f, 1.6f, 3f), look = new Vector3(0f, 4.9f, 16f);
            Motor.Teleport(new Vector3(island.x, 0f, island.z), Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_H1", 5f);
            yield return DomeSettled("day");
            night.SetTimeForTest(TimeOfDay.Night);
            yield return WaitSeconds(1f);
            yield return DomeSettled("night");

            var runs = new List<(List<string> mirrors, string light)>();
            foreach (string[] stars in new[] { new[] { "Star_W" }, new[] { "Star_S", "Star_H", "Star_E", "Star_D" } })
            {
                foreach (string id in stars) night.LightStarForTest(id);
                yield return Stand(island, look);
                yield return WaitSeconds(5f);
                string label = stars.Length == 1 ? "1_star" : "5_stars";
                State("mirror/" + label);
                List<string> mirrors = MirrorStates(out bool anyLight, out int active);
                Note($"   {label}: active mirror lights={active}: {string.Join(" | ", mirrors)}; main light {MainLight()}");
                Assert.Greater(active, 0, $"{label}: the eye is in H1, so its mirror light is active");
                Assert.IsFalse(anyLight, $"{label}: HasLight is true: the dim night light has another cause (stop, tell the lead)");
                runs.Add((mirrors, MainLight()));
            }
            CollectionAssert.AreEqual(runs[0].mirrors, runs[1].mirrors, "the mirror state at 1 and 5 stars");
            Assert.AreEqual(runs[0].light, runs[1].light, "the main light at 1 and 5 stars");
            Note("RESULT mirror: HasLight=false at 1 and 5 stars, mirror and main light identical");

            // after both checks: what is the bright disc seen through the dome's square opening (studs_D_S_5's view)?
            yield return Stand(new Vector3(3.5f, 1.6f, -4.3f), new Vector3(4f, 8f, -13f));
            FindDisc(new Vector2(502f, 352f), 80f);
        }

        // ---- crescent ----------------------------------------------------------------------------------------------

        /// <summary>
        /// The body on a place to stand in H1 from which the crescent is seen (line of sight from the eye), the camera
        /// at it. Candidates: a 1 m grid within 18 m of the mark; for each, the ray starts ABOVE the candidate (the mark's
        /// height + 12 m, under the dome) and goes down; the first upward-facing hit counts if it is above H1's pit floor
        /// (the room's floor, 9 m under the island: standing there sends the player back to the island). Nearest first; a candidate counts
        /// only if the player really stands there in Room_H1.
        /// </summary>
        IEnumerator StandBefore(Transform mark)
        {
            Vector3 at = mark.position, normal = -mark.forward; // the quad's +Z points into the wall
            Vector3 flat = new Vector3(normal.x, 0f, normal.z).normalized;
            float eyeHeight = Camera.ViewCamera.transform.position.y - Motor.FeetPosition.y;
            float pitFloor = Graph.Rooms.First(r => r.RoomId == "Room_H1").transform.position.y; // room origin = floor top
            var stands = new System.Collections.Generic.List<(float d, RaycastHit hit)>();
            for (int ix = -18; ix <= 18; ix++)
            for (int iz = -18; iz <= 18; iz++)
            {
                Vector3 p = new Vector3(at.x + ix, at.y + 12f, at.z + iz);
                float d = new Vector2(p.x - at.x, p.z - at.z).magnitude;
                if (d < 3f || d > 18f || Vector3.Dot(new Vector3(p.x - at.x, 0f, p.z - at.z), flat) <= 0f) continue; // in front of the wall
                RaycastHit hit = Physics.RaycastAll(p, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => !h.collider.transform.IsChildOf(Motor.transform)).OrderBy(h => h.distance).FirstOrDefault(); // not the player's own body
                if (hit.collider == null) continue;
                if (hit.normal.y < 0.9f || hit.point.y < pitFloor + 1f) continue; // not the pit bottom
                Vector3 eye = hit.point + Vector3.up * eyeHeight;
                Vector3 front = at + normal * 0.05f;
                if (Physics.Linecast(eye, front, ~0, QueryTriggerInteraction.Ignore)) continue; // the crescent is not seen from there
                stands.Add((Vector3.Distance(eye, at), hit));
            }
            Note($"   crescent at {at:F2}: {stands.Count} candidate stand(s) with a line of sight");
            foreach ((float d, RaycastHit hit) in stands.OrderBy(x => x.d).Take(12))
            {
                Vector3 feet = hit.point;
                Vector3 look = new Vector3(at.x - feet.x, 0f, at.z - feet.z);
                Motor.Teleport(feet, Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look.normalized : -flat, Vector3.up));
                yield return WaitSeconds(1.5f);
                if (RoomName != "Room_H1" || !Motor.IsGrounded || (Motor.FeetPosition - feet).sqrMagnitude > 0.05f * 0.05f)
                {
                    Note($"   crescent: {d:F1} m away ({feet:F2}, on {hit.collider.name}) is not a place to stand (room {RoomName}, grounded {Motor.IsGrounded}, feet {Motor.FeetPosition:F2})");
                    continue;
                }
                Vector3 to = at - Camera.ViewCamera.transform.position;
                Camera.SetPitch(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
                yield return WaitSeconds(1.5f);
                Assert.Less(Vector3.Angle(Camera.ViewCamera.transform.forward, at - Camera.ViewCamera.transform.position), 1f, "aimed");
                Note($"   crescent at {at:F3} normal {normal:F3}; standing {d:F1} m away at {Motor.FeetPosition:F3} on {hit.collider.name}");
                yield break;
            }
            Assert.Fail("no place to stand in H1 with a line of sight to the crescent");
        }

        [UnityTest, AllowStuck("probe")]
        public IEnumerator CryptCrescent_OneAndThreeLocks()
        {
            m_File = "crescent_state.txt";
            yield return LoadAndSettle();
            NightLockMarkers marks = NightLockMarkers.Active;
            Assert.IsNotNull(marks, "the crypt door's marks");
            Material moon = marks.Moon.sharedMaterial;
            Note($"crescent stone: _StoneTint={moon.GetVector("_StoneTint")} _StoneUnlit={moon.GetVector("_StoneUnlit")} "
                + $"fill day={MonumentGlyphs.FillOf(marks.Moon, false)} night={MonumentGlyphs.FillOf(marks.Moon, true)} "
                + $"backing={(NightLockMarkers.MoonBacking != null ? NightLockMarkers.MoonBacking.Key : "none")}");
            GlyphFillTable table = GlyphFillTable.Find();
            if (table != null && table.TryGet(NightLockMarkers.MoonName, out GlyphFillTable.Entry e))
                Note($"crescent fill entry: source={e.source} hash={e.hash} key={e.key}");
            Transform slab0 = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t.name.Contains("H1Moon_Field"));
            Note($"slab object in the scene: {(slab0 != null ? slab0.name : "none (the compiled shell may hold it as one mesh)")}");

            Motor.Teleport(new Vector3(0f, 0f, 3f), Quaternion.identity);
            yield return WaitUntil(() => RoomName == "Room_H1", 5f);
            yield return DomeSettled("day");
            foreach (TimeOfDay time in new[] { TimeOfDay.Day, TimeOfDay.Night })
            {
                if (time == TimeOfDay.Night)
                {
                    // back in the hall's reveal trigger (the island, as MirrorState does): the night moment plays on the
                    // next walk into the hall, so from the south platform the dome would stay Waiting
                    Motor.Teleport(new Vector3(0f, 0f, 3f), Quaternion.identity);
                    yield return WaitSeconds(0.5f);
                    NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
                    yield return WaitSeconds(1f);
                    yield return DomeSettled("night");
                }
                foreach (string[] locks in new[] { LevelC5NightAutoplay.Locks.Take(1).ToArray(), LevelC5NightAutoplay.Locks })
                {
                    Graph.RestoreLatches(locks);
                    yield return StandBefore(marks.Moon.transform);
                    yield return WaitSeconds(2f);
                    Assert.AreEqual(locks.Length == LevelC5NightAutoplay.Locks.Length, marks.AllLatched);
                    string name = $"crescent_{(time == TimeOfDay.Day ? "day" : "night")}_{locks.Length}of3";
                    Note($"   {name}: latched=[{string.Join(",", locks)}] glow={MonumentGlyphs.GlowOf(marks.Moon):F3} "
                        + $"nightMix={moon.GetFloat("_NightMix"):F0} ticks=[{string.Join(",", marks.Ticks.Select(t => MonumentGlyphs.GlowOf(t).ToString("F0")))}]");
                    Render(".", name, 40f);
                    Render(".", name + "_close", 12f);
                }
            }
        }

        public override void TearDown()
        {
            Directory.CreateDirectory(Root);
            File.WriteAllText(Path.Combine(Root, m_File), m_Log.ToString());
            base.TearDown();
        }
    }
}
