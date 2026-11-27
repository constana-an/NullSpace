using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch5 §2 generation of anamorph figures (levels without <c>figures</c> get nothing, so their scenes stay
    /// byte-identical). Two steps:
    /// <list type="number">
    /// <item><see cref="Build"/> (gameplay, from <see cref="LevelGameplayBuilder"/>): the <c>Anamorph</c> root with the
    /// <see cref="AnamorphSystem"/>, one <c>AnamorphFigure_&lt;id&gt;</c> per figure, and for bridges the inactive plank
    /// <c>AnamorphBridge_&lt;id&gt;</c> (BoxCollider) with its visual <c>AnamorphBridge_&lt;id&gt;_Visual</c>.</item>
    /// <item><see cref="BakePaint"/> (after the style's Decorate, so it sees the final render meshes): the outline is
    /// projected from the eye onto the <b>render meshes</b> of the current scene with the pose-bound room placed at the
    /// figure's pose, one mesh <c>AnamorphPaint_&lt;figure&gt;_&lt;object&gt;</c> per painted object under that object's
    /// room <c>Geometry</c> (paint on the door's own <c>ConcealPanel_&lt;socket&gt;</c> is the infill paint, hidden once
    /// the door is real); the stand marker <c>AnamorphMarker_&lt;figure&gt;</c> (ring + chevron) is dropped onto the
    /// floor under the eye, on the shell when the stand room rotates. Then the accidental-alignment check warns with the
    /// offending stand spots.</item>
    /// </list>
    /// All visuals are greybox placeholders with stable names and no colliders (§7.1).
    /// </summary>
    public static class AnamorphGameplayBuilder
    {
        public const string FigurePrefix = "AnamorphFigure_";
        public const string BridgePrefix = "AnamorphBridge_";
        public const string PaintPrefix = "AnamorphPaint_";
        public const string MarkerPrefix = "AnamorphMarker_";
        public const string PaintMaterialName = "MAT_Greybox_AnamorphPaint";
        public const string PlankMaterialName = "MAT_Greybox_AnamorphPlank";

        public const float PlankThickness = 0.25f, PlankOverhang = 0.6f;
        /// <summary>The plank's renderer sits this far above its collider: the overhang ends lie on the landings at the
        /// same height, and a coplanar top z-fights (flickers) there. Collision is unchanged.</summary>
        public const float PlankVisualLift = 0.005f;
        public const float DoorBar = 0.28f, BridgeBar = 0.22f, PlankStep = 1.0f;
        public const float MarkerRadius = 0.42f, MarkerWidth = 0.07f;
        public const float EyeHeight = 1.65f;
        /// <summary>Stand spots this close (across the floor) to the stand point are "the ring" and not checked.</summary>
        public const float CheckExclusionRadius = 1.5f;

        public static void Build(LevelLayout level, TextAsset levelJson, LevelBuildContext ctx, PlayerMotor player)
        {
            if (level.figures == null || level.figures.Count == 0) return;
            var root = new GameObject(AnamorphSystem.ObjectName);
            root.AddComponent<AnamorphSystem>().Configure(levelJson, player);
            Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            Material plankMat = GreyboxLevelStyle.GetOrCreateShaderMaterial(PlankMaterialName, "Universal Render Pipeline/Lit");
            plankMat.SetColor("_BaseColor", NullSpacePalette.Navy);
            plankMat.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(plankMat);

            int doors = 0, bridges = 0;
            foreach (FigureLayout figure in level.figures)
            {
                string label = $"Level '{level.levelId}': figure '{figure.id}'";
                GameObject plank = null;
                Renderer plankVisual = null;
                if (figure.IsBridge)
                {
                    bridges++;
                    RoomLayout room = level.RoomContaining((figure.from + figure.to) * 0.5f)
                                      ?? throw new FormatException($"{label}: bridge midpoint is not inside any room.");
                    if (room.IsRotatable || room.IsScalable)
                        throw new FormatException($"{label}: bridge room '{room.roomId}' must be neither rotatable nor scalable.");
                    (plank, plankVisual) = BuildPlank(figure, ctx.Rooms[room.roomId], cube, plankMat);
                }
                else doors++;

                var go = new GameObject(FigurePrefix + figure.id);
                go.transform.SetParent(root.transform, false);
                go.transform.position = figure.eye;
                RoomShell shell = null;
                if (figure.HasPose)
                {
                    if (!ctx.Rooms.TryGetValue(figure.pose.roomId, out Transform poseRoot))
                        throw new FormatException($"{label}: pose names unknown room '{figure.pose.roomId}'.");
                    shell = poseRoot.GetComponent<RoomShell>();
                }
                go.AddComponent<AnamorphFigure>().Configure(figure.id,
                    figure.IsDoor ? AnamorphShape.Door : AnamorphShape.Bridge,
                    figure.IsDoor ? figure.socket : null, level.FigureRoomId(figure), figure.eye, figure.ViewDirection,
                    figure.posTolerance, figure.angleTolerance, figure.hold, figure.timed, shell, figure.pose.pose,
                    plank, plankVisual);
            }
            Debug.Log($"[AnamorphGameplayBuilder] {level.levelId}: {doors} door figure(s), {bridges} bridge figure(s)");
        }

        static (GameObject, Renderer) BuildPlank(FigureLayout figure, Transform roomRoot, Mesh cube, Material mat)
        {
            Vector3 along = figure.to - figure.from;
            var go = new GameObject(BridgePrefix + figure.id);
            go.transform.SetParent(roomRoot, false);
            go.transform.SetPositionAndRotation((figure.from + figure.to) * 0.5f - Vector3.up * (PlankThickness * 0.5f),
                Quaternion.LookRotation(along.normalized, Vector3.up));
            Vector3 size = new Vector3(figure.width, PlankThickness, along.magnitude + PlankOverhang);
            go.AddComponent<BoxCollider>().size = size;
            var visual = new GameObject(BridgePrefix + figure.id + "_Visual");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = size;
            visual.transform.localPosition = Vector3.up * PlankVisualLift;
            visual.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            go.SetActive(false);
            return (go, renderer);
        }

        // ------------------------------------------------------------------------------------------------ paint

        /// <summary>Bakes every figure's paint and marker; call after the style decorated the scene.</summary>
        public static void BakePaint(LevelBuildContext ctx)
        {
            LevelLayout level = ctx.Level;
            if (level?.figures == null || level.figures.Count == 0) return;
            Scene scene = SceneManager.GetActiveScene();
            Material mat = GreyboxLevelStyle.GetOrCreateUnlitMaterial(PaintMaterialName, AnamorphFigure.Chalk);
            Transform fallbackOwner = UnityEngine.Object.FindObjectsByType<AnamorphSystem>(FindObjectsSortMode.None)
                .First(s => s.gameObject.scene == scene).transform;
            var figures = UnityEngine.Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => f.gameObject.scene == scene).ToDictionary(f => f.Id);

            foreach (FigureLayout layout in level.figures)
            {
                string label = $"Level '{level.levelId}': figure '{layout.id}'";
                AnamorphFigure figure = figures[layout.id];
                RoomShell shell = figure.PoseRoom;
                Vector3 savedPos = default;
                Quaternion savedRot = default;
                if (shell != null)
                {
                    savedPos = shell.transform.position;
                    savedRot = shell.transform.rotation;
                    Quaternion rot = RoomPose.All24[figure.PoseIndex].Rotation;
                    shell.transform.SetPositionAndRotation(RoomRotationMath.RootPositionFor(shell.PivotWorld, shell.LocalPivot, rot), rot);
                }
                try
                {
                    BakeFigure(level, layout, figure, ctx, scene, mat, fallbackOwner, label);
                }
                finally
                {
                    if (shell != null) shell.transform.SetPositionAndRotation(savedPos, savedRot);
                }
            }
            CheckFooting(level, figures.Values, scene);
        }

        /// <summary>
        /// Footing checks (<see cref="AnamorphFootingCheck"/>) against the built colliders: a stand spot where the player's
        /// capsule rests above the support (the eye height is unreachable) and a support edge proud of a plank end warn;
        /// overhang ridges are logged as info. Creates nothing (the scene fingerprint is unchanged).
        /// </summary>
        static void CheckFooting(LevelLayout level, IEnumerable<AnamorphFigure> figures, Scene scene)
        {
            PlayerMotor motor = UnityEngine.Object.FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None)
                .FirstOrDefault(m => m.gameObject.scene == scene);
            var capsule = motor != null ? motor.GetComponent<CapsuleCollider>() : null;
            float radius = capsule != null ? capsule.radius : 0.35f, height = capsule != null ? capsule.height : 1.8f;
            foreach (AnamorphFootingCheck.Finding finding in AnamorphFootingCheck.CheckAll(figures, EyeHeight, PlankOverhang, radius, height))
            {
                string line = $"[AnamorphGameplayBuilder] Level '{level.levelId}': figure '{finding.FigureId}': footing {finding.Kind}: {finding.Message}";
                if (finding.Warn) Debug.LogWarning(line);
                else Debug.Log(line);
            }
        }

        static void BakeFigure(LevelLayout level, FigureLayout layout, AnamorphFigure figure, LevelBuildContext ctx, Scene scene,
            Material mat, Transform fallbackOwner, string label)
        {
            List<Renderer> owners = CollectTargets(scene, out List<AnamorphPaintBaker.Target> targets);
            var strokes = Strokes(level, layout, ctx, label);
            Vector3 eye = layout.eye;
            var quads = new List<AnamorphPaintBaker.Quad>();
            foreach (var s in strokes)
                AnamorphPaintBaker.PaintStroke(targets, s.origin, s.along, s.across, p => (eye, p - eye), quads);
            if (quads.Count == 0)
                throw new InvalidOperationException($"{label}: no paint landed on any render mesh (is the outline in view from the eye?).");

            string infillName = layout.IsDoor ? GreyboxRoomSolver.ConcealPanelPrefix + layout.socket : null;
            var paint = new List<Renderer>();
            var infill = new List<Renderer>();
            foreach (var group in quads.GroupBy(q => q.Target).OrderBy(g => owners[g.Key].name, StringComparer.Ordinal))
            {
                Renderer target = owners[group.Key];
                Renderer r = EmitMesh($"{PaintPrefix}{layout.id}_{target.name}", OwnerOf(target, fallbackOwner), group, mat);
                (target.name == infillName ? infill : paint).Add(r);
            }

            // Stand marker: dropped onto the floor straight under the eye.
            Vector3 up = Vector3.up;
            var markerRenderers = new List<Renderer>();
            if (AnamorphPaintBaker.Cast(targets, eye, -up, EyeHeight + 1f, out AnamorphPaintBaker.Hit ground))
            {
                var markerQuads = new List<AnamorphPaintBaker.Quad>();
                foreach (var s in MarkerStrokes(ground.Point + up * 0.02f, layout.ViewDirection, up))
                    AnamorphPaintBaker.PaintStroke(targets, s.origin, s.along, s.across, p => (p + up * 0.6f, -up), markerQuads,
                        cell: 0.1f);
                foreach (var group in markerQuads.GroupBy(q => OwnerOf(owners[q.Target], fallbackOwner)).OrderBy(g => g.Key.name, StringComparer.Ordinal))
                    markerRenderers.Add(EmitMesh(MarkerPrefix + layout.id, group.Key, group, mat));
            }
            else Debug.LogWarning($"[AnamorphGameplayBuilder] {label}: no floor under the eye; no stand marker.");
            figure.SetPaint(paint.ToArray(), infill.ToArray(), markerRenderers.ToArray());

            CheckAlignment(level, layout, targets, strokes, quads, ground.Point, label);
        }

        /// <summary>The outline strokes of a figure (door frame around the opening on the eye's side, or bridge planks).</summary>
        static (Vector3 origin, Vector3 along, Vector3 across)[] Strokes(LevelLayout level, FigureLayout layout, LevelBuildContext ctx, string label)
        {
            if (layout.IsBridge)
                return AnamorphMath.BridgeStrokes(layout.from, layout.to, Vector3.up, layout.width, BridgeBar, PlankStep);
            foreach (RoomLayout room in level.rooms)
                foreach (DoorLayout door in room.doors)
                {
                    if (door.socketId != layout.socket) continue;
                    Transform socket = ctx.Rooms[room.roomId].Find($"{GreyboxRoomBuilder.DoorSocketsName}/{door.socketId}")
                                       ?? throw new InvalidOperationException($"{label}: socket '{door.socketId}' was not built.");
                    Vector3 outward = socket.forward, doorUp = socket.up;
                    float side = Vector3.Dot(layout.eye - socket.position, outward) < 0f ? -1f : 1f;
                    Vector3 sill = socket.position + outward * (side * (room.wallThickness * 0.5f + 0.01f));
                    return AnamorphMath.DoorFrameStrokes(sill, Vector3.Cross(doorUp, outward).normalized, doorUp, door.width, DoorBar);
                }
            throw new FormatException($"{label}: unknown socket '{layout.socket}'.");
        }

        static IEnumerable<(Vector3 origin, Vector3 along, Vector3 across)> MarkerStrokes(Vector3 c, Vector3 forward, Vector3 up)
        {
            Vector3 flat = Vector3.ProjectOnPlane(forward, up);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector3.ProjectOnPlane(Vector3.forward, up);
            flat.Normalize();
            Vector3 side = Vector3.Cross(up, flat);
            const int n = 28;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 p0 = c + (flat * Mathf.Cos(a0) + side * Mathf.Sin(a0)) * MarkerRadius;
                Vector3 p1 = c + (flat * Mathf.Cos(a1) + side * Mathf.Sin(a1)) * MarkerRadius;
                yield return (p0, p1 - p0, (c - p0).normalized * MarkerWidth);
            }
            // Chevron just outside the ring, pointing along the view.
            Vector3 tip = c + flat * (MarkerRadius + 0.32f);
            yield return (tip, (-flat + side) * 0.2f, (flat + side).normalized * 0.07f);
            yield return (tip, (-flat - side) * 0.2f, (flat - side).normalized * 0.07f);
        }

        /// <summary>Render meshes paint may land on: enabled, opaque, in this scene; not membranes, glass, text, the player or other anamorph parts.</summary>
        static List<Renderer> CollectTargets(Scene scene, out List<AnamorphPaintBaker.Target> targets)
        {
            var owners = new List<Renderer>();
            targets = new List<AnamorphPaintBaker.Target>();
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.gameObject.scene == scene)
                .OrderBy(r => HierarchyPath(r.transform), StringComparer.Ordinal);
            foreach (MeshRenderer r in renderers)
            {
                if (!r.enabled || r.sharedMaterial == null || r.sharedMaterial.renderQueue >= 2450) continue;
                if (r.name.StartsWith(GreyboxRoomBuilder.MembranePrefix, StringComparison.Ordinal)
                    || r.name.StartsWith("Anamorph", StringComparison.Ordinal)) continue;
                if (r.GetComponent<TextMesh>() != null || r.GetComponentInParent<PlayerMotor>() != null
                    || r.GetComponentInParent<WindowGlass>() != null) continue;
                Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                Matrix4x4 m = r.transform.localToWorldMatrix;
                Vector3[] v = mesh.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
                targets.Add(new AnamorphPaintBaker.Target(owners.Count, v, mesh.triangles));
                owners.Add(r);
            }
            return owners;
        }

        static string HierarchyPath(Transform t) => t.parent == null ? t.name : HierarchyPath(t.parent) + "/" + t.name;

        static Transform OwnerOf(Renderer target, Transform fallback)
        {
            RoomShell shell = target.GetComponentInParent<RoomShell>();
            if (shell == null) return fallback;
            return shell.transform.Find(GreyboxRoomBuilder.GeometryName) ?? shell.transform;
        }

        static Renderer EmitMesh(string name, Transform owner, IEnumerable<AnamorphPaintBaker.Quad> quads, Material mat)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (var q in quads)
            {
                int b = vertices.Count;
                vertices.Add(owner.InverseTransformPoint(q.A));
                vertices.Add(owner.InverseTransformPoint(q.B));
                vertices.Add(owner.InverseTransformPoint(q.C));
                vertices.Add(owner.InverseTransformPoint(q.D));
                triangles.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3, b, b + 2, b + 1, b, b + 3, b + 2 }); // both sides
            }
            var go = new GameObject(name);
            go.transform.SetParent(owner, false);
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // ------------------------------------------------------------------------------------------------ check

        /// <summary>§2.2 accidental alignments in the stand room: warns (does not fail) and lists the spots.</summary>
        static void CheckAlignment(LevelLayout level, FigureLayout layout, List<AnamorphPaintBaker.Target> targets,
            (Vector3 origin, Vector3 along, Vector3 across)[] strokes, List<AnamorphPaintBaker.Quad> quads, Vector3 standGround, string label)
        {
            RoomLayout stand = level.RoomContaining(layout.eye);
            if (stand == null || stand.GravityAxisDirection != Vector3.down) return; // only −Y stand rooms are sampled
            Vector3 up = Vector3.up;
            Vector3 centre = stand.position + new Vector3(0f, stand.size.y * 0.5f, 0f);
            Vector3 half = stand.size * 0.5f;
            float top = centre.y + half.y - 0.05f;
            var eyes = new List<Vector3>();
            const float margin = 0.4f;
            for (float x = -half.x + margin; x <= half.x - margin + 1e-4f; x += AnamorphAlignmentCheck.GridStep)
                for (float z = -half.z + margin; z <= half.z - margin + 1e-4f; z += AnamorphAlignmentCheck.GridStep)
                {
                    var from = new Vector3(centre.x + x, top, centre.z + z);
                    if (!AnamorphPaintBaker.Cast(targets, from, -up, stand.size.y, out AnamorphPaintBaker.Hit hit)) continue;
                    if (Vector3.Dot(hit.Normal, up) < 0.7f) continue;
                    if (level.pits.Any(p => new Bounds(p.center, p.size).Contains(hit.Point + up * 0.05f))) continue;
                    Vector3 eye = hit.Point + up * EyeHeight;
                    if (eye.y > top) continue;
                    eyes.Add(eye);
                }
            var samples = AnamorphAlignmentCheck.Thin(quads.Select(q => (q.Centre, q.SourceArea)).ToList());
            var findings = AnamorphAlignmentCheck.Check(eyes, layout.eye, standGround, up, layout.posTolerance,
                Mathf.Max(CheckExclusionRadius, layout.posTolerance), strokes, samples);
            if (findings.Count == 0)
            {
                Debug.Log($"[AnamorphGameplayBuilder] {label}: {quads.Count} paint quad(s), {eyes.Count} stand spot(s) checked, no accidental alignment.");
                return;
            }
            float farthest = findings.Max(f => f.Distance);
            int within5 = findings.Count(f => f.Distance <= 5f);
            // reported only: how much of the outline the paint covers from the flagged spots beyond 5 m (a far drawing that
            // shrinks onto one bar passes the paint-on-strokes test but leaves the outline open)
            var far = findings.Where(f => f.Distance > 5f).ToList();
            string farCover = far.Count == 0 ? ""
                : $", outline covered from those beyond 5 m: at most {far.Max(f => AnamorphAlignmentCheck.StrokeCoverage(f.Eye, strokes, samples)):P0}"
                  + $" (at the eye point {AnamorphAlignmentCheck.StrokeCoverage(layout.eye, strokes, samples):P0})";
            Debug.LogWarning($"[AnamorphGameplayBuilder] {label}: {findings.Count} accidental alignment spot(s) of {eyes.Count} in room '{stand.roomId}' "
                             + $"({within5} within 5 m of the eye point, farthest {farthest:0.0} m{farCover}): "
                             + string.Join("; ", findings.Take(8)) + (findings.Count > 8 ? "; …" : ""));
        }
    }
}
