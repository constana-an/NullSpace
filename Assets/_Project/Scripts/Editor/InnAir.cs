using System.Linq;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // One batch per space. UV1 holds the motion family and independent phases.
    // The old world-space particle system covers the mountains at the gate.
    static class InnAir
    {
        const float BayPitch = 1.5f;
        internal static Vector3 ScreenCenter(RoomLayout room) => new Vector3(0, 1.74f, -room.size.z * .5f + .09f);

        public static void Dress(LevelBuildContext ctx, string textures)
        {
            var material = GreyboxLevelStyle.GetOrCreateShaderMaterial("MAT_Art_InnAir", "NullSpace/Inn/Air");
            material.SetTexture("_Puff", AssetDatabase.LoadAssetAtPath<Texture2D>(textures + "/TEX_SnowInn_Steam.png"));
            EditorUtility.SetDirty(material);
            var rng = new System.Random(614);
            float R() => (float)rng.NextDouble();
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform parent)) continue;
                var air = new PaintedSheet();
                void Motes(int mode, Vector3 centre, float w, float d, int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 p = centre + new Vector3((R() - .5f) * w, 0, (R() - .5f) * d);
                        air.Quad(p, p, p, p, Color.white, Color.white, new Vector2(mode + .999f * R(), R()));
                    }
                }
                switch (room.roomId)
                {
                    case "Room_YARD":
                    case "Room_COURT":
                    case "Room_GATE":
                        float width = room.size.x - 2.1f, depth = room.size.z - 1.4f;
                        Motes(0, Vector3.up * 3, width, depth, (int)(width * depth * 5));
                        Motes(1, Vector3.up * .14f, width - 2f, depth, 21);
                        break;
                    case "Room_POND":
                        // Only the open strip of water. Both covered galleries stay dry.
                        Motes(0, new Vector3(-5.45f, 3.45f, .45f), 2.6f, 5.6f, 122);
                        break;
                    case "Room_BATH":
                        foreach (var pool in room.fixtures.Where(f =>
                                     f.id == "Dressing_SouthBath" || f.id == "Dressing_SoutheastSoakingTub"))
                        {
                            Vector3 top = pool.center + Vector3.up * (pool.size.y * .5f);
                            bool small = pool.size.x < 2;
                            Motes(2, top, pool.size.x - .69f, pool.size.z - .58f, small ? 19 : 78);
                            Motes(3, top, pool.size.x - 1.1f, pool.size.z - .74f, small ? 8 : 44);
                        }
                        Vector3 center = ScreenCenter(room);
                        Vector3 window = parent.TransformPoint(center);
                        material.SetVector("_BathScreens", new Vector4(window.x, window.y, window.z, BayPitch));
                        EditorUtility.SetDirty(material);
                        Screens(parent, center);
                        break;
                    default: continue;
                }
                air.Save(parent, room.roomId, true, "Inn", material, 7f);
            }
        }

        // Backlit cypress lattice on the blank south wall, above the wet stone skirt.
        static void Screens(Transform parent, Vector3 center)
        {
            var s = new PaintedSheet();
            Color wood = new Color32(68, 43, 32, 255), bar = new Color32(118, 72, 47, 255);
            for (int bay = -2; bay <= 2; bay++)
            {
                s.Face(center + Vector3.right * (BayPitch * bay), Vector3.left, Vector3.up);
                s.Rail(0, 0, 1.334f, 1.315f, .019f, .118f, wood);
                Color low = new Color32(222, 148, 87, 255), high = new Color32(255, 228, 174, 255);
                s.Quad(s.P(-.61f, -.59f, .022f), s.P(.61f, -.59f, .022f),
                    s.P(.61f, .59f, .022f), s.P(-.61f, .59f, .022f), low, high);
                for (int j = -2; j <= 2; j++) s.Panel(.203f * j, 0, j == 0 ? .039f : .014f, 1.19f, .025f, bar);
                for (int j = -2; j <= 2; j++) s.Panel(0, .211f * j, 1.23f, .016f, .028f, bar);
                s.Rail(0, -.654f, 1.4f, .07f, .084f, .14f, wood);
            }
            s.Save(parent, "BathLights", group: "Inn");
        }
    }
}
