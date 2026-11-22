using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Ch5 §1 SCALE verb for a scene: the <c>RoomScale</c> root with <see cref="RoomScaleController"/>, the greybox
    /// <see cref="RoomScalePreview"/> (preview-line material + one inactive TextMesh label per door of the scalable
    /// rooms; the style's Decorate gives them the depth-tested lettering material) and the placeholder
    /// <see cref="RoomScaleAudio"/>. Levels without a scalable room get nothing, so their scenes stay byte-identical.
    /// </summary>
    public static class ScaleGameplayBuilder
    {
        public const string LabelPrefix = "ScaleLabel_";
        const float LetterHeight = 0.32f;

        public static void Build(LevelLayout level, PlayerMotor player)
        {
            if (!level.rooms.Any(r => r.IsScalable)) return;
            var go = new GameObject(RoomScaleController.ObjectName);
            var preview = new GameObject("Preview").AddComponent<RoomScalePreview>();
            preview.transform.SetParent(go.transform, false);
            preview.LineMaterial = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Preview_Line", GreyboxLevelStyle.PreviewLineShader);
            int labels = level.rooms.Where(r => r.IsScalable).Sum(r => r.doors.Count);
            for (int i = 0; i < labels; i++)
            {
                var label = new GameObject(LabelPrefix + i);
                label.transform.SetParent(preview.transform, false);
                var mesh = label.AddComponent<TextMesh>();
                mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                mesh.fontSize = 64;
                mesh.characterSize = LetterHeight / 6.4f;
                mesh.anchor = TextAnchor.LowerCenter;
                mesh.alignment = TextAlignment.Center;
                var renderer = label.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = mesh.font.material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                label.SetActive(false);
                preview.Labels.Add(mesh);
            }
            var controller = go.AddComponent<RoomScaleController>();
            controller.Player = player;
            controller.Preview = preview;
            controller.ScaleAudio = go.AddComponent<RoomScaleAudio>();
            Debug.Log($"[ScaleGameplayBuilder] {level.levelId}: {level.rooms.Count(r => r.IsScalable)} scalable room(s), {labels} label(s)");
        }
    }
}
