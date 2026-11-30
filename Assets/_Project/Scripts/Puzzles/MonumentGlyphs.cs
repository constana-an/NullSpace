using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Small runtime-made marks for chapter 5's flow hints (user 2026-11-29): crescents and short brass strips cut into
    /// the stone. Each is one flat quad on the wall face drawn by <c>SHD_GlyphRecess</c>, which marches the view into a
    /// groove 2–3 cm deep (its lip casts its own shadow; a brass strip sits a little below the face). No outline, no
    /// collider, never in a compiled room or the level JSON, so collision, light paths and figure sight lines are
    /// untouched. Shared by <see cref="NightLockMarkers"/> and <see cref="EclipseGlyphs"/>.
    /// </summary>
    public static class MonumentGlyphs
    {
        public const string ShaderResource = "SHD_GlyphRecess";

        /// <summary>Unlit brass: aged dark bronze (metal albedo).</summary>
        public static readonly Color BrassDark = new Color(0.30f, 0.21f, 0.12f, 1f);
        /// <summary>A lit lock's brass: the chapter's gilt bronze (<c>ChapterView.Accent(5)</c>, #C89B54).</summary>
        public static readonly Color BrassLit = new Color(0.784f, 0.608f, 0.329f, 1f);
        /// <summary>A lit brass strip's own glow (unlit, added): the same gold, soft.</summary>
        public static readonly Color BrassGlow = new Color(0.784f, 0.608f, 0.329f, 1f) * 0.55f;
        /// <summary>A lit crescent: a soft cold white filling the groove's floor (unlit, added; HDR, a little bloom).</summary>
        public static readonly Color MoonGlow = new Color(0.85f, 1.0f, 1.35f, 1f);

        public const float Metallic = 0.9f;
        public const float Roughness = 0.35f;
        /// <summary>Groove depth into the stone, metres.</summary>
        public const float GrooveDepth = 0.025f;
        /// <summary>A brass strip's top below the wall face, and its margin to the groove's walls.</summary>
        public const float InlayDepth = 0.006f, InlayMargin = 0.007f;
        /// <summary>A recess quad's lift off the wall face (no z-fighting; the groove is drawn below it).</summary>
        public const float RecessLift = 0.002f;
        /// <summary>Lift of a flat unlit mark (<see cref="Place"/>) off the wall face.</summary>
        public const float Lift = 0.012f;
        /// <summary>A crescent's bite: the disc minus the same disc shifted by this × radius along +X (horns towards +X).</summary>
        public const float Bite = 0.48f;

        static readonly int ShapeId = Shader.PropertyToID("_Shape"), HalfId = Shader.PropertyToID("_Half"),
            RadiusId = Shader.PropertyToID("_Radius"), BiteId = Shader.PropertyToID("_Bite"), DepthId = Shader.PropertyToID("_Depth"),
            InlayId = Shader.PropertyToID("_Inlay"), InlayMarginId = Shader.PropertyToID("_InlayMargin"),
            InlayDepthId = Shader.PropertyToID("_InlayDepth"), BrassId = Shader.PropertyToID("_BrassColor"),
            MetallicId = Shader.PropertyToID("_Metallic"), RoughnessId = Shader.PropertyToID("_Roughness"),
            GlowColorId = Shader.PropertyToID("_GlowColor"), GlowId = Shader.PropertyToID("_Glow"),
            TexId = Shader.PropertyToID("_Tex0"), TexMeanId = Shader.PropertyToID("_TexMean"), TintId = Shader.PropertyToID("_StoneTint"),
            UnlitTintId = Shader.PropertyToID("_StoneUnlit"),
            TileId = Shader.PropertyToID("_Tile"), UAxisId = Shader.PropertyToID("_UAxis"), ExposureId = Shader.PropertyToID("_Exposure");

        static readonly int FillDayId = Shader.PropertyToID("_FillDay"), FillNightId = Shader.PropertyToID("_FillNight"),
            NightMixId = Shader.PropertyToID("_NightMix");

        /// <summary>Fallback light on the wall (per unit albedo) when no compiled wall could be measured (warned at generation).</summary>
        public static readonly Color FallbackDay = new Color(0.9f, 0.88f, 0.84f, 1f), FallbackNight = new Color(0.07f, 0.075f, 0.095f, 1f);

        /// <summary>A mark's place on a wall: world position on the wall face, world normal towards the viewer, its room.</summary>
        public struct Spot
        {
            public string Glyph;
            public string RoomId;
            public Vector3 Position, Normal;
            /// <summary>The stone at the mark when it is not the plain wall (<see cref="StoneBacking"/>); null = the wall.</summary>
            public StoneBacking Backing;
        }

        /// <summary>
        /// The stone a mark is cut into when a slab of another colour lies behind it (the crypt door's crescent): its
        /// material key and sRGB tint, as its owner gives them. Only the unlit groove takes the tint; the lit mark keeps
        /// the wall's, so it stays as bright as on the plain wall. The texture and its scale stay the wall's. The fill
        /// measure divides by this tint too (the camera sees the slab), so it is part of the stored fill's key.
        /// </summary>
        public sealed class StoneBacking
        {
            public readonly string Key;
            public readonly Color Tint;
            /// <summary>How far the slab stands out of the wall face, metres: the groove is cut from its face.</summary>
            public readonly float Proud;

            public StoneBacking(string key, Color tint, float proud = 0f)
            {
                Key = key;
                Tint = tint;
                Proud = Mathf.Max(0f, proud);
            }
        }

        /// <summary>A mark's quad lift off the wall face: above the slab it is cut into, if any.</summary>
        public static float LiftOf(StoneBacking backing) => RecessLift + (backing != null ? backing.Proud : 0f);

        /// <summary>The stone tint (sRGB) at a mark: its backing's, or the plain wall's.</summary>
        public static Color StoneTintOf(StoneBacking backing) => backing != null ? backing.Tint : WallTint;

        /// <summary>The compiled Boullée shell's shader: the stone the grooves are cut into.</summary>
        public const string StoneShader = "NullSpace/SHD_Boullee_Compiled";
        /// <summary>The chapter's wall key (Tools/Blender/ch5/boullee/bpal.py KEYS["wall"]): sRGB tint, Ashlar texture.</summary>
        public static readonly Color WallTint = new Color(0xAA / 255f, 0xA6 / 255f, 0x9E / 255f, 1f);
        /// <summary>Metres per Ashlar texture repeat (bpal: ASHLAR_MODULE (1.2, 0.6) x ASHLAR_BLOCKS 4).</summary>
        public static readonly Vector2 AshlarTile = new Vector2(4.8f, 2.4f);

        /// <summary>A rectangle <paramref name="width"/> × <paramref name="height"/> centred in the local XY plane.</summary>
        public static Mesh Bar(float width, float height)
        {
            float x = width * 0.5f, y = height * 0.5f;
            var mesh = new Mesh { name = "Glyph_Quad" };
            mesh.SetVertices(new[] { new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y), new Vector3(x, -y) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material Material(string name)
        {
            Shader shader = Resources.Load<Shader>(ShaderResource);
            if (shader == null) return null;
            var m = new Material(shader) { name = name };
            m.SetFloat(DepthId, GrooveDepth);
            m.SetFloat(MetallicId, Metallic);
            m.SetFloat(RoughnessId, Roughness);
            m.SetFloat(BiteId, Bite);
            return m;
        }

        /// <summary>
        /// A brass strip <paramref name="width"/> × <paramref name="height"/> in a groove of that size cut into the wall
        /// face at <paramref name="localFace"/> (normal <paramref name="localNormal"/> towards the viewer, up
        /// <paramref name="localUp"/>): dark bronze, unlit.
        /// </summary>
        public static MeshRenderer Inlay(Transform parent, string name, float width, float height,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp, Transform stone)
        {
            Material m = Material("MAT_" + name);
            if (m != null)
            {
                m.SetFloat(ShapeId, 0f);
                m.SetVector(HalfId, new Vector4(width * 0.5f, height * 0.5f, 0f, 0f));
                m.SetFloat(InlayId, 1f);
                m.SetFloat(InlayMarginId, InlayMargin);
                m.SetFloat(InlayDepthId, InlayDepth);
                m.SetColor(GlowColorId, BrassGlow);
            }
            MeshRenderer r = Place(parent, name, Bar(width, height), m, localFace + localNormal.normalized * RecessLift, localNormal, localUp);
            MatchStone(r, stone);
            ApplyFill(r, GlyphFillTable.Find());
            SetBrass(r, false);
            return r;
        }

        /// <summary>A crescent of outer radius <paramref name="radius"/> cut into the wall face (horns towards local +X),
        /// or into the slab <paramref name="backing"/> lying there.</summary>
        public static MeshRenderer Crescent(Transform parent, string name, float radius,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp, Transform stone, StoneBacking backing = null)
        {
            Material m = Material("MAT_" + name);
            if (m != null)
            {
                m.SetFloat(ShapeId, 1f);
                m.SetFloat(RadiusId, radius);
                m.SetFloat(InlayId, 0f);
                m.SetColor(GlowColorId, MoonGlow);
                m.SetFloat(GlowId, 0f);
            }
            // the quad covers the crescent: the outer disc's bounds
            MeshRenderer r = Place(parent, name, Bar(radius * 2f + 0.01f, radius * 2f + 0.01f), m, localFace + localNormal.normalized * LiftOf(backing),
                localNormal, localUp);
            MatchStone(r, stone, backing);
            ApplyFill(r, GlyphFillTable.Find());
            return r;
        }

        /// <summary>
        /// A plain groove <paramref name="width"/> × <paramref name="height"/> (no strip) cut into the wall face; its long
        /// axis follows <paramref name="localUp"/> (any direction in the wall). Lit like a crescent (<see cref="SetGlow"/>).
        /// </summary>
        public static MeshRenderer Groove(Transform parent, string name, float width, float height,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp, Transform stone, Color glow)
        {
            Material m = Material("MAT_" + name);
            if (m != null)
            {
                m.SetFloat(ShapeId, 0f);
                m.SetVector(HalfId, new Vector4(width * 0.5f, height * 0.5f, 0f, 0f));
                m.SetFloat(InlayId, 0f);
                m.SetColor(GlowColorId, glow);
                m.SetFloat(GlowId, 0f);
            }
            return Finish(parent, name, Bar(width + 0.01f, height + 0.01f), m, localFace, localNormal, localUp, stone);
        }

        /// <summary>A ring groove of centre-line radius <paramref name="radius"/>, <paramref name="width"/> wide.</summary>
        public static MeshRenderer Ring(Transform parent, string name, float radius, float width,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp, Transform stone, Color glow)
        {
            Material m = Material("MAT_" + name);
            if (m != null)
            {
                m.SetFloat(ShapeId, 2f);
                m.SetFloat(RadiusId, radius);
                m.SetVector(HalfId, new Vector4(width * 0.5f, 0f, 0f, 0f));
                m.SetFloat(InlayId, 0f);
                m.SetColor(GlowColorId, glow);
                m.SetFloat(GlowId, 0f);
            }
            float size = 2f * radius + width + 0.01f;
            return Finish(parent, name, Bar(size, size), m, localFace, localNormal, localUp, stone);
        }

        /// <summary>
        /// One groove <paramref name="width"/> wide round three sides of a box (<paramref name="half"/> = its half size to
        /// the groove's centre line): along the top, down the side at <paramref name="mirror"/> (1 = +X, -1 = -X) and back
        /// along the bottom as far as <paramref name="lowerEnd"/> (X before mirroring).
        /// </summary>
        public static MeshRenderer Bracket(Transform parent, string name, Vector2 half, float lowerEnd, float mirror, float width,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp, Transform stone, Color glow)
        {
            Material m = Material("MAT_" + name);
            if (m != null)
            {
                m.SetFloat(ShapeId, 4f);
                m.SetVector(HalfId, new Vector4(width * 0.5f, half.x, half.y, lowerEnd));
                m.SetFloat(BiteId, mirror);
                m.SetFloat(InlayId, 0f);
                m.SetColor(GlowColorId, glow);
                m.SetFloat(GlowId, 0f);
            }
            return Finish(parent, name, Bar(2f * half.x + width + 0.01f, 2f * half.y + width + 0.01f), m, localFace, localNormal, localUp, stone);
        }

        /// <summary>Inner / outer radius of a star groove.</summary>
        public const float StarInner = 0.45f;

        /// <summary>A five-point star groove of outer radius <paramref name="radius"/>, a point towards <paramref name="localUp"/>.</summary>
        public static MeshRenderer Star(Transform parent, string name, float radius,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp, Transform stone, Color glow)
        {
            Material m = Material("MAT_" + name);
            if (m != null)
            {
                m.SetFloat(ShapeId, 3f);
                m.SetFloat(RadiusId, radius);
                m.SetFloat(BiteId, StarInner);
                m.SetFloat(InlayId, 0f);
                m.SetColor(GlowColorId, glow);
                m.SetFloat(GlowId, 0f);
            }
            float size = 2f * radius + 0.01f;
            return Finish(parent, name, Bar(size, size), m, localFace, localNormal, localUp, stone);
        }

        static MeshRenderer Finish(Transform parent, string name, Mesh mesh, Material m,
            Vector3 localFace, Vector3 localNormal, Vector3 localUp, Transform stone)
        {
            MeshRenderer r = Place(parent, name, mesh, m, localFace + localNormal.normalized * RecessLift, localNormal, localUp);
            MatchStone(r, stone);
            ApplyFill(r, GlyphFillTable.Find());
            return r;
        }

        /// <summary>Signed distance to a five-point star (negative inside; same as the shader's SdStar5).</summary>
        public static float StarDistance(Vector2 p, float r, float rf = StarInner)
        {
            var k1 = new Vector2(0.809016994375f, -0.587785252292f);
            var k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            Vector2 ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        /// <summary>
        /// A renderer-only child of <paramref name="parent"/> at <paramref name="localPosition"/>, lying in the plane whose
        /// normal is <paramref name="localNormal"/> (towards the viewer; the quad's +Z points into the wall), with
        /// <paramref name="localUp"/> as its up.
        /// </summary>
        public static MeshRenderer Place(Transform parent, string name, Mesh mesh, Material material,
            Vector3 localPosition, Vector3 localNormal, Vector3 localUp)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.LookRotation(-localNormal, localUp);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        /// <summary>An unlit, double-sided material of <paramref name="color"/> (null without URP's Unlit shader).</summary>
        public static Material Unlit(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            var m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            return m;
        }

        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer != null && renderer.sharedMaterial != null) renderer.sharedMaterial.SetColor("_BaseColor", color);
        }

        /// <summary>
        /// The groove's stone = the wall's: the texture, texture mean and exposure of the compiled Boullée shell under
        /// <paramref name="stone"/> (the room), the wall key's tint and module, UVs along the wall. Without a compiled shell
        /// (another style) the groove keeps the plain tint. With a <paramref name="backing"/> the unlit groove has its tint.
        /// </summary>
        public static void MatchStone(Renderer glyph, Transform stone, StoneBacking backing = null)
        {
            Material m = glyph != null ? glyph.sharedMaterial : null;
            if (m == null) return;
            m.SetVector(TintId, (Vector4)WallTint.linear); // linear already: SetVector, not SetColor (no sRGB conversion)
            m.SetVector(UnlitTintId, (Vector4)StoneTintOf(backing).linear);
            m.SetVector(TileId, AshlarTile);
            // u runs level along the wall, whatever way the quad is turned in it (a slanted groove keeps the wall's courses)
            Vector3 normal = -glyph.transform.forward, along = Vector3.Cross(normal, Vector3.up);
            m.SetVector(UAxisId, along.sqrMagnitude > 1e-6f ? along.normalized : glyph.transform.right);
            Material wall = WallMaterial(stone);
            if (wall == null) return;
            if (wall.HasProperty(TexId)) m.SetTexture(TexId, wall.GetTexture(TexId));
            if (wall.HasProperty(TexMeanId)) m.SetFloat(TexMeanId, wall.GetFloat(TexMeanId));
            if (wall.HasProperty(ExposureId)) m.SetFloat(ExposureId, wall.GetFloat(ExposureId));
            foreach (string f in new[] { "_RealtimeSun" })
                if (wall.HasProperty(f)) m.SetFloat(f, wall.GetFloat(f));
            foreach (string v in new[] { "_WallSun", "_PitFade" })
                if (wall.HasProperty(v)) m.SetVector(v, wall.GetVector(v));
        }

        /// <summary>The wall light for this mark: the generation-time table entry by name, or the fallback.</summary>
        public static void ApplyFill(Renderer glyph, GlyphFillTable table)
        {
            Material m = glyph != null ? glyph.sharedMaterial : null;
            if (m == null) return;
            Color day = FallbackDay, night = FallbackNight;
            if (table != null && table.TryGet(glyph.name, out GlyphFillTable.Entry e)) { day = e.day; night = e.night; }
            m.SetVector(FillDayId, (Vector4)day);     // linear light: no sRGB conversion
            m.SetVector(FillNightId, (Vector4)night);
        }

        /// <summary>Which of the two measured lights the wall shows now (the hall's night shell, or the level's night).</summary>
        public static void SetNight(Renderer glyph, bool night)
        {
            Material m = glyph != null ? glyph.sharedMaterial : null;
            if (m != null && m.GetFloat(NightMixId) != (night ? 1f : 0f)) m.SetFloat(NightMixId, night ? 1f : 0f);
        }

        public static Color FillOf(Renderer glyph, bool night) =>
            glyph != null && glyph.sharedMaterial != null ? (Color)glyph.sharedMaterial.GetVector(night ? FillNightId : FillDayId) : Color.clear;

        /// <summary>The compiled shell's material in <paramref name="room"/> (the day shell's first), or null.</summary>
        public static Material WallMaterial(Transform room)
        {
            if (room == null) return null;
            Material night = null;
            foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
            {
                Material m = r.sharedMaterial;
                if (m == null || m.shader == null || m.shader.name != StoneShader) continue;
                if (!r.name.Contains("@Night")) return m;
                if (night == null) night = m;
            }
            return night;
        }

        /// <summary>A strip's brass: dark bronze, or the chapter gold with a soft glow.</summary>
        public static void SetBrass(Renderer renderer, bool lit)
        {
            Material m = renderer != null ? renderer.sharedMaterial : null;
            if (m == null) return;
            m.SetColor(BrassId, lit ? BrassLit : BrassDark);
            m.SetFloat(GlowId, lit ? 1f : 0f);
        }

        /// <summary>A crescent's glow, 0 (carved) … 1 (the floor of the groove filled with moon white).</summary>
        public static void SetGlow(Renderer renderer, float glow)
        {
            Material m = renderer != null ? renderer.sharedMaterial : null;
            if (m != null) m.SetFloat(GlowId, Mathf.Clamp01(glow));
        }

        public static float GlowOf(Renderer renderer) =>
            renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.GetFloat(GlowId) : 0f;

        public static Color BrassOf(Renderer renderer) =>
            renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.GetColor(BrassId) : Color.clear;

        /// <summary>Signed distance to a crescent of radius <paramref name="radius"/> (negative inside; same as the shader).</summary>
        public static float CrescentDistance(Vector2 p, float radius)
        {
            float outer = p.magnitude - radius;
            float bite = (p - new Vector2(Bite * radius, 0f)).magnitude - radius;
            return Mathf.Max(outer, -bite);
        }
    }
}
