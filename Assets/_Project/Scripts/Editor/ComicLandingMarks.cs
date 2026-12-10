using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Landing frames painted on a face of a rotatable comic room (playtest 2026-12-07, A-1: after the fold back from
    /// P_f1 the drop into T lands on the T_02 floor hatch; two low-key light L corners mark the solid floor beside it).
    /// Data: <c>Data/Styles/ComicLandingMarks.json</c> (presentation, not level JSON). Each entry names a room face and
    /// two opposite corners of the frame in the room frame; the coordinate across the face is ignored (the marks lie on
    /// its inner surface). The marks show only while that face is the floor (<see cref="FaceDownMarks"/>). Renderers
    /// only; no colliders.
    /// </summary>
    public static class ComicLandingMarks
    {
        public const string DataPath = "Assets/_Project/Data/Styles/ComicLandingMarks.json";
        public const string Prefix = "LandingMark_";
        /// <summary>Paint thickness and its lift off the surface (inside the room).</summary>
        public const float Thickness = 0.006f, Lift = 0.004f;

        [Serializable] public sealed class Frame
        {
            public string levelId, roomId, face, id, color = "#DCEFF2", why;
            public Vector3 from, to;
            public float arm = 0.8f, width = 0.1f;
        }
        [Serializable] sealed class FrameFile { public Frame[] frames; }

        public static IReadOnlyList<Frame> Load()
        {
            if (!File.Exists(DataPath)) return Array.Empty<Frame>();
            FrameFile file = JsonUtility.FromJson<FrameFile>(File.ReadAllText(DataPath));
            return file?.frames ?? Array.Empty<Frame>();
        }

        public static int Apply(LevelBuildContext ctx, Material template)
        {
            int n = 0;
            foreach (Frame f in Load())
            {
                if (f.levelId != ctx.Level.levelId) continue;
                string where = $"[ComicLandingMarks] {f.levelId}/{f.roomId}/{f.id}";
                RoomLayout layout = ctx.Level.rooms.FirstOrDefault(r => r.roomId == f.roomId)
                                    ?? throw new InvalidDataException($"{where}: no such room");
                if (!ctx.Rooms.TryGetValue(f.roomId, out Transform root)) throw new InvalidDataException($"{where}: room not built");
                RoomShell shell = root.GetComponent<RoomShell>() ?? throw new InvalidDataException($"{where}: no RoomShell");
                if (!shell.IsRotatable) throw new InvalidDataException($"{where}: the room never turns; paint it in the room instead");
                Vector3 normal = FaceNormal(f.face) ?? throw new InvalidDataException($"{where}: unknown face '{f.face}'");
                if (!ColorUtility.TryParseHtmlString(f.color, out Color color)) throw new InvalidDataException($"{where}: bad color '{f.color}'");

                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                var parent = new GameObject(Prefix + f.id).transform;
                parent.SetParent(geometry, false);
                Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(ComicLevelStyle.MaterialPrefix + "LandingMark", ComicLevelStyle.ToonShader);
                mat.CopyPropertiesFromMaterial(template);
                mat.SetColor("_BaseColor", color);
                mat.SetColor("_AltColor", color);

                // the face's inner surface, in the room frame (origin = floor-top centre)
                Vector3 size = layout.size, centre = new Vector3(0f, size.y * 0.5f, 0f);
                int axis = Mathf.Abs(normal.x) > 0.5f ? 0 : Mathf.Abs(normal.y) > 0.5f ? 1 : 2;
                // size is the interior: the face's inner surface is half the size from the centre
                float plane = centre[axis] + normal[axis] * (size[axis] * 0.5f - Lift - Thickness * 0.5f);
                Vector3 a = f.from, b = f.to;
                a[axis] = plane; b[axis] = plane;
                var renderers = new List<Renderer>();
                renderers.AddRange(Corner(parent, f, mat, a, b, axis, "A"));
                renderers.AddRange(Corner(parent, f, mat, b, a, axis, "B"));
                foreach (Renderer r in renderers)
                {
                    if (r.GetComponent<Collider>() != null) throw new InvalidOperationException($"{where}: marks must not collide");
                    r.enabled = false;   // FaceDownMarks shows them in the pose
                }
                parent.gameObject.AddComponent<FaceDownMarks>().Configure(shell, normal, renderers.ToArray());
                n++;
            }
            return n;
        }

        /// <summary>An L at <paramref name="corner"/> with arms running toward <paramref name="opposite"/> along both face axes.</summary>
        static IEnumerable<Renderer> Corner(Transform parent, Frame f, Material mat, Vector3 corner, Vector3 opposite, int axis, string tag)
        {
            for (int k = 0; k < 3; k++)
            {
                if (k == axis) continue;
                float dir = Mathf.Sign(opposite[k] - corner[k]);
                Vector3 pos = corner, scale = Vector3.zero;
                scale[axis] = Thickness;
                int other = 3 - axis - k;
                pos[k] += dir * f.arm * 0.5f;
                pos[other] += Mathf.Sign(opposite[other] - corner[other]) * f.width * 0.5f;
                scale[k] = f.arm;
                scale[other] = f.width;
                var go = new GameObject($"{Prefix}{f.id}_{tag}{"XYZ"[k]}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                yield return r;
            }
        }

        static Vector3? FaceNormal(string face) => face switch
        {
            "East" => Vector3.right, "West" => Vector3.left, "North" => Vector3.forward, "South" => Vector3.back,
            "Ceiling" => Vector3.up, "Floor" => Vector3.down, _ => (Vector3?)null,
        };
    }
}
