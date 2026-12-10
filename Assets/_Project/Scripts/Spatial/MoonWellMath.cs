using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Zone_D_Night_MoonRelay_v0.1.md §3.1 scheme B (user 2026-12-02), pure: a moon well's grate is lit when the light the
    /// catch mirror reflects reaches it, i.e. none of its four corners lies in the shadow of a caster on the light plane
    /// (the same plane and convention as the shadow surfaces). Below the grate the well passes light only along its own
    /// axis, so the fed mirror's incoming light is a constant (<see cref="ShadowBridgeMath.TryLight"/> with the axis).
    /// Same numbers as <c>Tools/LevelSolver/check_ch5.grate_lit</c>.
    /// </summary>
    public static class MoonWellMath
    {
        /// <summary>
        /// The grate (square, side <paramref name="size"/>, centre x / z <paramref name="center"/>) is out of every caster's
        /// shadow under <paramref name="light"/> (travel direction, must point down) on the plane y = <paramref name="planeY"/>.
        /// </summary>
        public static bool GrateClear(Vector3 light, Vector2 center, float size, float planeY,
            IEnumerable<(Vector3 center, Vector3 size)> casters)
        {
            float h = size * 0.5f;
            var corners = new[]
            {
                new Vector2(center.x - h, center.y - h), new Vector2(center.x - h, center.y + h),
                new Vector2(center.x + h, center.y - h), new Vector2(center.x + h, center.y + h),
            };
            foreach (var (c, s) in casters)
            {
                Vector2[] poly = ShadowBridgeMath.ShadowPolygon(new Vector2(c.x, c.z), new Vector2(s.x, s.z) * 0.5f,
                    c.y - s.y * 0.5f, c.y + s.y * 0.5f, light, planeY);
                foreach (Vector2 p in corners)
                    if (ShadowBridgeMath.Inside(poly, p)) return false;
            }
            return true;
        }
    }
}
