using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Playtest 2026-11-12 (chapter 2): lettering on a wall must not overlap other lettering. Every generated scene's
    /// wall labels (TextMesh lines, door room plates, nameplate boards, signs, power signs, level numerals) are compared
    /// pairwise: two labels facing the same way on the same wall plane may not cover each other.
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class DoorLabelOverlapTests
    {
        static IEnumerable<string> Scenes() =>
            Directory.Exists(LevelSceneGenerator.ScenesFolder)
                ? Directory.GetFiles(LevelSceneGenerator.ScenesFolder, "*.unity").Select(p => p.Replace('\\', '/')).OrderBy(p => p)
                : Enumerable.Empty<string>();

        struct Label
        {
            public string Name;
            public Transform Group;
            public Bounds Bounds;
        }

        /// <summary>The label that owns <paramref name="t"/> (a nameplate's lines and board are one label), or null.</summary>
        static Transform LabelGroup(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                string n = p.name;
                if (n == GreyboxRoomBuilder.NameplateName || n.StartsWith(PowerIndicator.SignPrefix) || n.StartsWith("RoomPlate_")
                    || n.StartsWith("Sign_") || n == ArtLevelNumeral.ObjectName || n == GreyboxRoomBuilder.GateSignName)
                    return p;
            }
            // a line drawn again just beside itself (a thicker stroke) is one label with it
            while (t.parent != null && t.parent.TryGetComponent(out TextMesh _)) t = t.parent;
            return t.TryGetComponent(out TextMesh _) ? t : null;
        }

        static List<Label> Labels(Scene scene)
        {
            var labels = new List<Label>();
            foreach (Renderer r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(false)))
            {
                if (!r.enabled || r is LineRenderer) continue;
                Transform group = LabelGroup(r.transform);
                if (group == null) continue;
                if (r.TryGetComponent(out TextMesh tm) && string.IsNullOrWhiteSpace(tm.text)) continue;
                labels.Add(new Label { Name = Path(r.transform), Group = group, Bounds = r.bounds });
            }
            return labels;
        }

        static string Path(Transform t)
        {
            var parts = new List<string>();
            for (int i = 0; t != null && i < 4; t = t.parent, i++) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        static int ThinAxis(Bounds b) => b.size.x <= b.size.y && b.size.x <= b.size.z ? 0 : b.size.y <= b.size.z ? 1 : 2;

        /// <summary>Overlap of two wall labels in their shared plane (m along each in-plane axis), or false.</summary>
        static bool Covers(Bounds a, Bounds b)
        {
            int axis = ThinAxis(a);
            if (axis != ThinAxis(b)) return false;
            if (Mathf.Abs(a.center[axis] - b.center[axis]) > 0.25f) return false; // different walls / far apart
            const float slack = 0.01f;
            for (int i = 0; i < 3; i++)
            {
                if (i == axis) continue;
                if (Mathf.Min(a.max[i], b.max[i]) - Mathf.Max(a.min[i], b.min[i]) <= slack) return false;
            }
            return true;
        }

        [TestCaseSource(nameof(Scenes))]
        public void WallLabels_DoNotOverlap(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                List<Label> labels = Labels(scene);
                var hits = new List<string>();
                for (int i = 0; i < labels.Count; i++)
                    for (int j = i + 1; j < labels.Count; j++)
                        if (labels[i].Group != labels[j].Group && Covers(labels[i].Bounds, labels[j].Bounds)
                            // Ch6 §3.3: the two faces of a standing door carry back-to-back plates (facing opposite ways)
                            && Vector3.Dot(labels[i].Group.forward, labels[j].Group.forward) > -0.5f)
                            hits.Add($"{labels[i].Name} x {labels[j].Name}");
                Assert.IsEmpty(hits, $"{scene.name}: overlapping wall labels:\n  " + string.Join("\n  ", hits));
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
