using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5 §2 footing of the anamorph figures in the generated <c>Level_C5_Monument</c> (<see cref="AnamorphFootingCheck"/>,
    /// the same check the generator logs): no stand spot where the player's capsule rests above the support (the eye
    /// height would be unreachable) and no support edge proud of a plank end. Overhang ridges are info only.
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class AnamorphFootingTests
    {
        /// <summary>
        /// Figures with known footing warnings waiting on a data fix — remove an id when its fix lands (the test fails
        /// while a listed figure is already clean, so the list cannot go stale). Empty = strict.
        /// F_S2 (day, zone S): its eye stands on S3's Step06 beside Step07's riser; the capsule rests on Step07's edge,
        /// +0.187 m (reported 2026-11-27, waiting on the lead's decision).
        /// </summary>
        static readonly string[] PendingDataFix = { "F_S2" };

        [Test]
        public void Monument_Figures_HaveNoFootingWarnings()
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/Level_C5_Monument.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var figures = Object.FindObjectsByType<AnamorphFigure>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(f => f.gameObject.scene == scene).ToList();
                Assert.Greater(figures.Count, 0, "the monument has figures");
                PlayerMotor motor = Object.FindObjectsByType<PlayerMotor>(FindObjectsSortMode.None).First(m => m.gameObject.scene == scene);
                var capsule = motor.GetComponent<CapsuleCollider>();
                var findings = AnamorphFootingCheck.CheckAll(figures, AnamorphGameplayBuilder.EyeHeight,
                    AnamorphGameplayBuilder.PlankOverhang, capsule.radius, capsule.height);
                foreach (var f in findings) Debug.Log($"[AnamorphFooting] {(f.Warn ? "WARN" : "info")} {f}");

                var unexpected = findings.Where(f => f.Warn && !PendingDataFix.Contains(f.FigureId)).ToList();
                Assert.IsEmpty(unexpected, "footing warnings:\n  " + string.Join("\n  ", unexpected));
                var clean = PendingDataFix.Where(id => !findings.Any(f => f.Warn && f.FigureId == id)).ToList();
                Assert.IsEmpty(clean, "no footing warning left for " + string.Join(", ", clean)
                                      + ": the data fix landed, remove it from PendingDataFix");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
