using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    // H1 only. The graduation spacing repeats at three scales, from the crank to
    // the floor to the visible depth of the masonry. No marks on the light bridges.
    static class Meridian
    {
        static readonly Color Bronze = new Color32(111, 81, 52, 255), Dark = new Color32(55, 46, 41, 255);
        static readonly Color Brass = new Color32(207, 166, 96, 255), Rim = new Color32(156, 119, 70, 255);

        public static void Dress(Transform hall, MirrorLayout mirror)
        {
            var s = new PaintedSheet();
            Vector3 Local(Vector3 p) => hall.InverseTransformPoint(p);
            foreach (CrankLayout crank in mirror.cranks)
            {
                s.Face(Local(crank.position + .814f * Vector3.up), Vector3.right, Vector3.forward);
                s.Arc(0, 0, .269f, .106f, 0, 360, 0, Dark);
                s.Arc(0, 0, .264f, .255f, 0, 360, .001f, Rim);
                s.Arc(0, 0, .177f, .171f, 0, 360, .001f, Bronze);
                Graduate(s, .247f, .003f, 60, .0038f, Brass);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 f = Quaternion.Euler(0, i * 90, 0) * Vector3.forward;
                    s.Face(Local(crank.position + .41f * Vector3.up - f * .243f), Vector3.Cross(Vector3.up, f), Vector3.up);
                    s.Panel(0, 0, .38f, .488f, 0, Dark);
                    s.Panel(0, 0, .36f, .468f, .002f, Bronze);
                    s.Panel(0, 0, .338f, .446f, .004f, Dark);
                    s.Arc(0, 0, .128f, .119f, 0, 360, .007f, Rim);
                    s.Arc(0, 0, .04f, 0, 0, 360, .01f, Brass);
                    s.Panel(0, 0, .009f, .337f, .009f, Rim);
                    s.Panel(0, 0, .306f, .009f, .009f, Rim);
                }
            }

            s.Face(Local(Vector3.up * .013f), Vector3.right, Vector3.forward);
            s.Arc(0, 0, 4.74f, 4.687f, 0, 360, 0, Bronze);
            s.Arc(0, 0, 4.676f, 4.66f, 0, 360, 0, Rim);
            Graduate(s, 4.63f, 0, 180, .023f, Bronze);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6;
                float x = 4.15f * Mathf.Cos(a), y = 4.15f * Mathf.Sin(a);
                s.Arc(x, y, .084f, .062f, 0, 360, 0, Bronze);
                s.Arc(x, y, .038f, 0, 0, 360, 0, Rim);
            }
            foreach (int k in new[] { -1, 1 })
            {
                s.Panel(k * 1.36f, -8, .044f, 6, 0, Bronze);
                s.Panel(k * 1.26f, -8, .012f, 6, 0, Rim);
                for (int i = 0; i < 30; ++i)
                    s.Panel(1.15f * k, -5.1f - i * .2f, i % 5 == 0 ? .175f : .062f, .024f, 0, Bronze);
                s.Face(Local(new Vector3(k * 3.25f, 0, -5.012f)), Vector3.right, Vector3.up);
                for (int level = 0; level < 4; ++level)
                {
                    float y = -.31f - 1.75f * level;
                    s.Rail(0, y, 3.44f, .115f, .032f, .06f, Dark);
                    s.Panel(0, y, 3.438f, .032f, .034f, Bronze);
                    for (int j = -2; j <= 2; j++) s.Panel(.60f * j, y, .069f, .069f, .036f, Rim);
                }
                s.Face(Local(Vector3.up * .013f), Vector3.right, Vector3.forward);
            }
            var sheet = s.Save(hall, "Meridian", group: "Monument");
            // Only the floor graduations take the hall's night reflection. Keep the crank and pit marks unchanged.
            sheet.sharedMaterial.SetFloat("_MeridianNightGain", 1.15f);
            UnityEditor.EditorUtility.SetDirty(sheet.sharedMaterial);
        }

        static void Graduate(PaintedSheet s, float radius, float depth, int count, float width, Color metal)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count, x = Mathf.Cos(a), y = Mathf.Sin(a);
                float inner = radius - width * (i % 5 == 0 ? 15 : 6);
                s.Line(inner * x, inner * y, radius * x, radius * y, width, depth, metal);
            }
        }
    }
}
