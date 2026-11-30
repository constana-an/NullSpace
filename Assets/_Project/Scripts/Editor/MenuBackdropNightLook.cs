using System;
using System.Linq;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// The night version of a menu backdrop (user 2026-11-29: chapter 5 after the night ending). Puts a freshly built
    /// Boullée level scene into the night look it would switch to in play, before
    /// <see cref="MenuBackdropScenes.Strip"/> removes the components that know it: every hall's own night shell, swaps
    /// and hidden day shafts (<see cref="BoulleeHallVariant"/>), the night ambient and moon
    /// (<see cref="BoulleeNightLight"/>), the camera hall's night grade, the cornice studs lit (all five stars are, on a
    /// save with that ending), and one small moonlit glint off the hall's mirror. It reads those components through
    /// their serialized fields and only changes objects of this scene: shared materials are copied, never written.
    /// Throws when the level has no night look, so a missing compile shows at generation and not as a day picture.
    /// </summary>
    public static class MenuBackdropNightLook
    {
        public const string GlintName = "MenuNight_MirrorGlint";
        static readonly Color StarLit = new Color(2.2f, 1.95f, 1.35f, 1f);
        static readonly Color Moon = new Color(0.70f, 0.80f, 1f, 1f);

        public static void Apply(Scene scene, Vector3 eye)
        {
            BoulleeHallVariant[] halls = All<BoulleeHallVariant>(scene);
            BoulleeHallVariant hall = halls.FirstOrDefault(h => h.Hall.Contains(eye));
            if (hall == null) throw new InvalidOperationException($"Menu backdrop {scene.name}: no hall with a night look around the camera at {eye}.");
            foreach (BoulleeHallVariant h in halls) Night(h, h == hall);
            foreach (BoulleeNightLight light in All<BoulleeNightLight>(scene)) Rig(light);
            Stars(scene);
            Glint(hall);
        }

        static T[] All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        static T[] Refs<T>(SerializedObject so, string field) where T : UnityEngine.Object
        {
            SerializedProperty list = so.FindProperty(field);
            if (list == null) throw new InvalidOperationException($"{so.targetObject.GetType().Name}.{field} is gone; update MenuBackdropNightLook.");
            return Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as T).ToArray();
        }

        static SerializedProperty Field(SerializedObject so, string field) =>
            so.FindProperty(field) ?? throw new InvalidOperationException($"{so.targetObject.GetType().Name}.{field} is gone; update MenuBackdropNightLook.");

        static void Night(BoulleeHallVariant hall, bool camera)
        {
            var so = new SerializedObject(hall);
            foreach (Renderer r in Refs<Renderer>(so, "dayParts")) if (r != null) r.enabled = false;
            foreach (Renderer r in Refs<Renderer>(so, "nightParts")) if (r != null) r.enabled = true;
            MeshFilter[] filters = Refs<MeshFilter>(so, "swapFilters");
            Mesh[] meshes = Refs<Mesh>(so, "swapNightMesh");
            Material[] materials = Refs<Material>(so, "swapNightMaterial");
            for (int i = 0; i < filters.Length; i++)
            {
                if (filters[i] == null) continue;
                filters[i].sharedMesh = meshes[i];
                if (filters[i].TryGetComponent(out Renderer r)) r.sharedMaterial = materials[i];
            }
            Renderer[] tinted = Refs<Renderer>(so, "tinted");
            SerializedProperty tint = Field(so, "tintNight"), property = Field(so, "tintProperty");
            for (int i = 0; i < tinted.Length; i++)
            {
                if (tinted[i] == null) continue;
                Color night = tint.GetArrayElementAtIndex(i).colorValue;
                if (night.maxColorComponent <= 0f || night.a <= 0f) { tinted[i].enabled = false; continue; } // the day's sun shaft
                var copy = new Material(tinted[i].sharedMaterial) { name = tinted[i].sharedMaterial.name + "_MenuNight" };
                copy.SetColor(property.GetArrayElementAtIndex(i).stringValue, night);
                tinted[i].sharedMaterial = copy;
            }
            // The grades' weights follow the camera in play; in the menu it never leaves this hall.
            foreach ((string field, bool on) in new[] { ("dayGrade", false), ("nightGrade", camera) })
                if (Field(so, field).objectReferenceValue is GameObject grade)
                {
                    grade.SetActive(on);
                    if (on && grade.TryGetComponent(out Volume volume)) volume.weight = 1f;
                }
        }

        /// <summary>Night ambient (the anchor captures it afterwards) and the main light as the moon.</summary>
        static void Rig(BoulleeNightLight night)
        {
            var so = new SerializedObject(night);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Field(so, "ambientSky").colorValue;
            RenderSettings.ambientEquatorColor = Field(so, "ambientEquator").colorValue;
            RenderSettings.ambientGroundColor = Field(so, "ambientGround").colorValue;
            if (Field(so, "mainLight").objectReferenceValue is Light main)
            {
                main.color = Field(so, "moonColour").colorValue;
                main.intensity = Field(so, "moonIntensity").floatValue;
                Vector3 travel = Field(so, "moonTravel").vector3Value;
                if (travel.sqrMagnitude > 1e-6f) main.transform.rotation = Quaternion.LookRotation(travel, Vector3.forward);
            }
            foreach (Light lamp in Refs<Light>(so, "lamps"))
                if (lamp != null)
                {
                    lamp.color = Field(so, "lampNightColour").colorValue;
                    lamp.intensity *= Field(so, "lampNightFactor").floatValue;
                }
        }

        static void Stars(Scene scene)
        {
            foreach (BoulleeNightStarCrown crown in All<BoulleeNightStarCrown>(scene))
                foreach (Renderer stud in Refs<Renderer>(new SerializedObject(crown), "beacons"))
                {
                    if (stud == null) continue;
                    var lit = new Material(stud.sharedMaterial) { name = "MenuNight_Star" };
                    lit.SetColor("_BaseColor", StarLit);
                    stud.sharedMaterial = lit;
                }
        }

        /// <summary>The moon on the mirror: a small cold point light in front of the hall mirror's face.</summary>
        static void Glint(BoulleeHallVariant hall)
        {
            NullSpace.Puzzles.MirrorController mirror = All<NullSpace.Puzzles.MirrorController>(hall.gameObject.scene)
                .FirstOrDefault(m => hall.Hall.Contains(m.transform.position));
            if (mirror == null) throw new InvalidOperationException($"Menu backdrop: {hall.RoomId} has no mirror for the moonlight.");
            var go = new GameObject(GlintName);
            go.transform.SetParent(hall.transform.parent, false);
            Renderer face = mirror.GetComponentsInChildren<Renderer>(true).OrderByDescending(r => r.bounds.size.sqrMagnitude).FirstOrDefault();
            Vector3 centre = face != null ? face.bounds.center : mirror.transform.position + Vector3.up;
            go.transform.position = centre + Vector3.up * 1.2f;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Moon;
            light.intensity = 3f;
            light.range = 5f;
            light.shadows = LightShadows.None;
        }
    }
}
