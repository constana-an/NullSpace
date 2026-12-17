using System;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    // Only the player route from the prompt corner to the north set: no new collider or interaction.
    static class OperaStageCueLook
    {
        const string Art = "Assets/_Project/Art/Chapter7/OperaReference/";
        static Material Finish(string name) => AssetDatabase.LoadAssetAtPath<Material>(Art + "Materials/M_C7R_" + name + ".mat")
            ?? throw new InvalidOperationException("Opera stage finish missing: " + name);

        // wing_covers.py places each fixed case and sliding leaf about the CLOSED platform pivot.
        // Leave the authored colliders, slot children and driven transforms in charge of motion.
        static void DressCovers(LevelBuildContext ctx, Material oak, Material brass, Material iron)
        {
            const string path = "Assets/_Project/Art/Chapter7/OperaKit/m3mach/WingCovers.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model) throw new InvalidOperationException("Missing opera cover model: " + path);
            var parts = model.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);

            void Dress(Transform root, string id, float yaw)
            {
                if (!OperaLevelStyle.IsCompiled(root)) return;
                var leaf = root.GetComponentsInChildren<MovingPlatform>(true).Single(p => p.Id == id).transform;
                var geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                foreach (Transform child in leaf)
                    if (child.name == $"Platform_{id}_Deck" || child.name.StartsWith($"Platform_{id}_Rim"))
                        child.GetComponent<MeshRenderer>().enabled = false;
                if (id == "WinchCover")
                    foreach (string suffix in new[] { "Base", "Left", "Right", "Top" })
                        geometry.Find("Fixture_Winch" + suffix).GetComponent<MeshRenderer>().enabled = false;

                void Mount(string role, Transform parent)
                {
                    var src = parts[id + role];
                    var go = new GameObject("OperaCover_" + id + role);
                    go.transform.SetParent(parent, false);
                    go.transform.SetPositionAndRotation(leaf.position, root.rotation * Quaternion.Euler(0, yaw, 0));
                    go.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = src.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m.name switch
                    {
                        "HandledBrass" => brass,
                        "Iron" => iron,
                        "OiledOak" => oak,
                        _ => throw new InvalidOperationException("Unknown opera cover material " + m.name)
                    }).ToArray();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                Mount("Case", geometry);
                Mount("Leaf", leaf);
            }
            Dress(ctx.Rooms["Room_WINGL"], "WinchCover", 0);
            Dress(ctx.Rooms["Room_WINGR"], "PromptRoll", -90);
        }

        public static void Build(LevelBuildContext ctx)
        {
            var stage = ctx.Rooms["Room_STAGE"];
            var wing = ctx.Rooms["Room_WINGR"];
            var timber = OperaStageFinish.Finish(Finish("WorkOak"),false);
            var brass = OperaStageFinish.Finish(Finish("Brass"),true);
            var velvet = Finish("Curtain");
            var dark = Finish("Black");
            var blue = Finish("CupolaBlue");
            var oak = Finish("StageWood");

            if (!OperaChapterReviewBuild.IsFirstPlayBuild)
            {
                DressCovers(ctx, timber, brass, Finish("ScenicIron"));
                var pit = ctx.Rooms["Room_PIT"];
                if (OperaLevelStyle.IsCompiled(pit))
                {
                    const string deck = "Assets/_Project/Art/Chapter7/OperaKit/m3stage/T_m3stage_StageOak";
                    var liftOak = new Material(oak) { name = "Lift oak" };
                    liftOak.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(deck + ".png"));
                    liftOak.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(deck + "_N.png"));
                    liftOak.EnableKeyword("_NORMALMAP");
                    liftOak.SetColor("_BaseColor",new Color(.89f,.83f,.74f));
                    liftOak.SetFloat("_Smoothness",.34f);
                    var lift = pit.GetComponentsInChildren<MovingPlatform>().Single(p => p.Id == "PitLift");
                    OperaStageFinish.LiftDeck(lift.transform,OperaStageFinish.Asset("LiftOak",liftOak),
                        Finish("RigCastIron"),brass);
                }
            }

            var sg = stage.Find("Geometry");
            var wg = wing.Find("Geometry");
            FinishPaintedDoor(sg, brass);
            PaintConcealedFlat(sg, blue, Finish("ScenicPaint"));
            // The upper horn used to disappear behind the raised moon batten.
            // Only trim the stage's enamel silhouette, about the original focal
            // point. The .8 m sensor, stand, line of sight, colour and feedback
            // never change. Keep the blue edge the same physical width.
            var emblem = sg.Find(C7GreyboxDressing.EmblemPrefix+"Sensor_Moon");
            if (emblem != null && emblem.TryGetComponent(out SensorEmblem moonMark))
            {
                const float fit = .68f;
                var aim = moonMark.Sensor.WorldCenter;
                emblem.position += (1-fit)*Vector3.ProjectOnPlane(aim-emblem.position,emblem.forward);
                emblem.localScale = new Vector3(fit,fit,1);
                const float rim = C7GreyboxDressing.MoonLine/fit;
                var face = emblem.Find(emblem.name+"_Face").GetComponent<MeshFilter>();
                var old = face.sharedMesh;
                face.sharedMesh = SensorEmblem.Crescent("SensorEmblem_Face",
                    C7GreyboxDressing.MoonRadius-rim, C7GreyboxDressing.MoonBite,
                    C7GreyboxDressing.MoonBiteRadius+rim);
                if (old != null && !AssetDatabase.Contains(old)) UnityEngine.Object.DestroyImmediate(old);
            }
            sg.Find("Floor").GetComponent<MeshRenderer>().sharedMaterial = oak;
            foreach (Transform part in sg)
                if (part.name.StartsWith("Wall_North"))
                    part.GetComponent<MeshRenderer>().sharedMaterial = blue;
            wg.Find("Floor").GetComponent<MeshRenderer>().sharedMaterial = Finish("BackstageOak");
            foreach (Transform part in wg)
                if (part.name.StartsWith("Fixture_PromptDesk") || part.name.StartsWith("Fixture_Cue"))
                    part.GetComponent<MeshRenderer>().sharedMaterial = timber;

            var platforms = stage.GetComponentsInChildren<MovingPlatform>();
            var moon = platforms.Single(p => p.Id == "Fly_MoonR");
            var curtain = platforms.Single(p => p.Id == "GrandCurtain");
            // No unobstructed view of the north set from the work door. Use the visible end of its fly lines instead.
            var winch = Mount(wing, "Prompt side fly lines", new Vector3(-2.94f, -.72f, -4.54f));
            winch.localRotation = Quaternion.Euler(0, -90, 0);
            Block(winch, "Oak backplate", 0, 1.57f, 0, .76f, 1.62f, .1f, timber);
            Block(winch, "Recess", 0, 1.58f, -.057f, .66f, 1.46f, .025f, dark);
            foreach (int side in new[] { -1, 1 })
            {
                Block(winch, "Frame stile", side * .365f, 1.57f, -.09f, .076f, 1.64f, .13f, timber);
                Block(winch, "Mount cap", side * .265f, 2.301f, -.16f, .078f, .045f, .023f, brass);
            }
            Block(winch, "Head", 0, 2.36f, -.11f, .82f, .125f, .17f, timber);
            Block(winch, "Foot", 0, .78f, -.11f, .82f, .10f, .17f, timber);
            OperaStageFinish.Winch(winch, brass);
            OperaStageFinish.Lever(wing.GetComponentInChildren<CueGo>().transform, timber, brass);
            Weight(winch, -.17f, moon, blue, brass, dark);
            var carriage = Weight(winch, .17f, curtain, velvet, brass, dark);
            // The two faces of 110 coincide. Only the uncompiled fallback needs the
            // old timber swap. The compiled pair already shares the fixed-door profile.
            if (!OperaLevelStyle.IsCompiled(stage) && !OperaLevelStyle.IsCompiled(wing))
                foreach (var suffix in new[] { "_Head", "_JambL", "_JambR" })
                {
                    wg.Find("DoorFrame_Socket_WR_W" + suffix).GetComponent<MeshRenderer>().sharedMaterial = timber;
                    sg.Find("DoorFrame_Socket_STAGE_E" + suffix).GetComponent<MeshRenderer>().sharedMaterial = timber;
                }

            OperaTheatreFinish.MoonProscenium(stage);
            var rake = Mount(stage, "Warm set rake", new Vector3(0, 3.6f, 2.2f)).gameObject.AddComponent<Light>();
            rake.color = new Color(1f, .74f, .48f);
            rake.range = 5.1f;
            rake.intensity = 2f;
            // The stock platform has painted hills on every vertical board, including the grand drape.
            foreach (var part in curtain.GetComponentsInChildren<MeshRenderer>())
                if (part.name.Contains("_Hill_") || part.name.Contains("_Star_") || part.name.EndsWith("_Sky") || part.name.EndsWith("_Deck"))
                    part.enabled = false;
            carriage.SetFabric(OperaStageFinish.Drape(curtain.transform, velvet, brass, Finish("RigCastIron")));
            OperaStageFinish.SideMask(stage, velvet);
            OperaStageFinish.Lighting(ctx, stage, rake);
            foreach (var flat in platforms.Where(p => p.Id.StartsWith("Fly_Moon")))
            {
                // Preserve the visible backing and the boxed physical wing.
                // Retire the stock quad sprites, dotted stars and gold rim.
                foreach (var part in flat.GetComponentsInChildren<MeshRenderer>())
                    if (part.name.Contains("_Hill_") || part.name.Contains("_Star_") || part.name.Contains("_Rim"))
                        part.enabled = false;
                    else if (part.name.EndsWith("_Sky")) part.sharedMaterial = blue;
                OperaTheatreFinish.DescendingShore(flat.transform, flat.Id=="Fly_MoonL" ? -1 : 1);
                Block(flat.transform, "Moon flat rail", 0, -1.94f, -.128f, 3.59f, .103f, .048f, blue);
                Block(flat.transform, "Scenic brace", 0, 0, .137f, .104f, 4f, .084f, timber)
                    .localRotation = Quaternion.Euler(0, 0, 31);
                foreach (int side in new[] { -1, 1 })
                {
                    var leaf = flat.transform;
                    Block(leaf, "Scenic stile", side * 1.71f, 0, .125f, .11f, 3.97f, .082f, timber);
                    Block(leaf, "Scenic back rail", 0, side*1.79f, .147f, 3.441f, .137f, .078f, timber);
                    Block(leaf, "Corner strap", side*1.68f, -1.78f, .192f, .18f, .317f, .026f, dark);
                    Block(leaf, "Pick plate", side*1.34f, 1.846f, .19f, .16f, .269f, .042f, dark);
                    Block(leaf, "Pick return", side*1.34f, 1.932f, .032f, .145f, .076f, .337f, dark);
                    Block(leaf, "Pick pin", side*1.34f, 1.925f, -.141f, .067f, .017f, .067f, brass,
                        PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
                    foreach (float h in new[] {1.766f,1.899f})
                        Block(leaf, "Coach bolt", side*1.34f, h, .214f, .046f, .046f, .029f, brass, PrimitiveType.Sphere);
                }
                flat.gameObject.AddComponent<OperaFlyLoftShade>();
            }
        }

        // Mount each render-only piece beside the original frame so the existing reveal/reset owns its visibility.
        // Cut each member from a single uninterrupted part of the stage
        // oak atlas. Box UVs put the grain across the 2.2 m span and stretch
        // every growth ring across the narrow top of the threshold.
        static Mesh RevealBoard(Transform board, Material oak, bool upright, string key)
        {
            var filter = board.GetComponent<MeshFilter>();
            var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
            mesh.name = key;
            var points = mesh.vertices;
            var normals = mesh.normals;
            var uv = new Vector2[points.Length];
            for (int i=0; i<points.Length; ++i)
            {
                Vector3 p = Vector3.Scale(points[i], board.localScale);
                float along = upright ? p.y : p.x;
                float across = upright ? p.x : p.y;
                // Continuous growth lines on the long faces, end grain on
                // the cut faces. Avoid seams in the source at U=.50 and .60.
                float u = Mathf.Abs(normals[i].z) > .5f ? across : p.z;
                float v = (upright ? Mathf.Abs(normals[i].y) : Mathf.Abs(normals[i].x)) > .5f ? across : along;
                uv[i] = new Vector2(.55f + .255f*u, .5f + .432f*v);
            }
            mesh.uv = uv;
            mesh.RecalculateTangents();
            filter.sharedMesh = OperaStageFinish.Asset(key, mesh);
            board.GetComponent<MeshRenderer>().sharedMaterial = oak;
            return filter.sharedMesh;
        }

        static void FinishPaintedDoor(Transform stageGeometry, Material brass)
        {
            const string prefix = "DoorFrame_Socket_STAGE_Paint_";
            var head = stageGeometry.Find(prefix + "Head");
            var l = stageGeometry.Find(prefix + "JambL");
            var r = stageGeometry.Find(prefix + "JambR");
            bool shown = head.GetComponent<MeshRenderer>().enabled;
            var wood = Finish("ScenicTimber");
            const string deck = "Assets/_Project/Art/Chapter7/OperaKit/m3stage/T_m3stage_StageOak";
            var oak = new Material(wood) { name = "Reveal oak" };
            oak.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(deck + ".png"));
            oak.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(deck + "_N.png"));
            oak.SetTextureScale("_BaseMap", Vector2.one);
            oak.SetTextureOffset("_BaseMap", Vector2.zero);
            oak.EnableKeyword("_NORMALMAP");
            oak.SetColor("_BaseColor", new Color(.97f,.9f,.81f));
            oak.SetFloat("_Smoothness", .38f);
            oak = OperaStageFinish.Asset("RevealOak", oak);
            var rail = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Sill bronze" };
            rail.SetColor("_BaseColor", new Color(.81f, .595f, .338f));
            rail.SetFloat("_Metallic", .47f);
            rail.SetFloat("_Smoothness", .52f);
            rail = OperaStageFinish.Asset("SillBronze", rail);
            var pine = Finish("SceneryPine");
            var linen = Finish("SceneryCanvas");
            var bronze = Finish("PatinatedTrim");
            var gilt = Finish("Gold");
            var black = Finish("ScenicIron");

            r.GetComponent<MeshFilter>().sharedMesh = RevealBoard(l, oak, true, "PaintedJamb");
            r.GetComponent<MeshRenderer>().sharedMaterial = oak;
            RevealBoard(head, oak, false, "PaintedHead");

            // The lip of the stock frame is the aperture limit. No new trim crosses that line.
            float face = head.localPosition.z - head.localScale.z * .5f;
            float width = head.localScale.x;
            float height = head.localPosition.y + .5f * head.localScale.y;
            Transform Strip(string name, float x, float y, float z, float w, float h, float d, Material m,
                PrimitiveType shape = PrimitiveType.Cube)
            {
                var piece = Block(stageGeometry, prefix + name, x, y, z, w, h, d, m, shape);
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.enabled = shown;
                // These are applied finishes on the existing shadow-casting door.
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return piece;
            }

            foreach (int side in new[] { -1, 1 })
            {
                var jamb = side < 0 ? l : r;
                float x = Mathf.Abs(jamb.localPosition.x);
                // The compiled backdrop has a dark rebate wider than the working
                // frame. Close it with a stepped casing, clear of the 2.2 m opening.
                Strip("Outer casing", side*(x+.200f), 1.185f, face+.009f, .310f, 2.374f, .056f, wood);
                Strip("Casing inlay", side*(x+.285f), 1.188f, face-.026f, .026f, 2.367f, .020f, bronze);
                Strip("Casing foot", side*(x+.224f), .134f, face-.020f, .247f, .271f, .069f, pine);
                Strip("Canvas stile", side*x, height*.5f, face-.022f, .121f, height-.014f, .046f, linen);
                Strip("Painted narrow bead", side*(x-.054f), (height-.12f)*.5f, face-.053f,
                    .018f, height-.12f, .021f, gilt);
                Strip("Scribed outer edge", side*(x+.053f), (height-.13f)*.5f, face-.049f,
                    .010f, height-.16f, .017f, bronze);
                // Timber cleats are visible from a three-quarter view, outside the clear opening.
                Strip("Pine return", side*(x+.101f), 1.08f, face+.082f, .064f, 2.09f, .23f, pine);
                Strip("Iron cleat", side*(x+.137f), .26f, face+.043f, .022f, .22f, .225f, black);
                Strip("Iron cleat high", side*(x+.137f), 1.98f, face+.043f, .022f, .15f, .225f, black);
                foreach (float y in new[] { .232f, 1.96f })
                    Strip("Recessed screw", side*(x+.012f), y, face-.051f, .022f, .022f, .017f, bronze);
            }
            float yh = head.localPosition.y;
            // Keep both lines of the live number plate visible from the approach and the stairs.
            Strip("Scenic overdoor", 0, height+.069f, face+.007f, width+.874f, .156f, .062f, wood);
            Strip("Overdoor velvet", 0, height+.085f, face-.031f, width+.687f, .111f, .020f, Finish("Curtain"));
            Strip("Overdoor crown", 0, height+.15f, face-.025f, width+.934f, .035f, .080f, bronze);
            Strip("Overdoor fillet", 0, height+.04f, face-.049f, width+.718f, .018f, .023f, gilt);
            foreach (int side in new[] { -1, 1 })
            {
                const float inner = .83f;
                float span = width*.5f + .437f - inner;
                float center = side*(inner + span*.5f);
                Strip("Shoulder", center, height+.307f, face+.007f, span, .32f, .062f, wood);
                Strip("Shoulder velvet", center, height+.31f, face-.031f, span-.088f, .246f, .020f, Finish("Curtain"));
                Strip("Shoulder crown", center, height+.467f, face-.025f, span+.038f, .047f, .08f, bronze);
            }
            Strip("Canvas lintel", 0, yh, face-.024f, width+.268f, .12f, .052f, linen);
            Strip("Gilt lintel bead", 0, yh-.052f, face-.059f, width+.29f, .020f, .019f, gilt);
            Strip("Lifted edge of canvas", 0, yh+.045f, face-.051f, width+.261f, .012f, .021f, bronze);
            Strip("Batten cap", 0, yh+.093f, face+.000f, width+.31f, .032f, .174f, pine);
            // An inset fan on each shoulder echoes the fanlight at the ticket
            // window. Leave the centre clear for the live destination plaque.
            foreach (int side in new[] { -1, 1 })
            {
                float cx = side * (.83f + width * .5f + .437f) * .5f;
                float y = height + .228f;
                // The plaque is mounted on a pair of short stays above the rail.
                Strip("Number stay", side*.48f, 2.686f, face+.092f, .069f, .352f, .063f, bronze);
                Strip("Stay foot", side*.48f, 2.534f, face+.056f, .117f, .079f, .149f, rail);
                Strip("Fan rail", cx, y-.011f, face-.055f, .555f, .021f, .024f, rail);
                for (int k=-3; k<=3; ++k)
                {
                    float angle = k * 21f * Mathf.Deg2Rad;
                    float len = .138f + .051f * Mathf.Sin(angle) * Mathf.Sin(angle);
                    float radius = .038f + len*.5f;
                    Strip("Fan ray", cx + Mathf.Sin(angle)*radius, y + Mathf.Cos(angle)*radius,
                        face-.056f, .014f, len, .021f, rail).localRotation = Quaternion.Euler(0,0,-21f*k);
                }
                Strip("Fan boss", cx, y+.018f, face-.073f, .096f, .072f, .037f, gilt, PrimitiveType.Sphere);
                Strip("Rebate shadow", side*1.334f, 1.185f, face-.026f, .039f, 2.33f, .022f, black);
                Strip("Rebate bead", side*1.334f, 1.189f, face-.042f, .012f, 2.316f, .018f, brass);
                foreach (float y0 in new[]{.21f, 2.055f})
                {
                    Strip("Escutcheon", side*1.335f, y0, face-.059f, .085f, .147f, .024f, bronze);
                    Strip("Escutcheon pin", side*1.335f, y0, face-.078f, .036f, .036f, .021f, gilt, PrimitiveType.Sphere);
                }
            }

            // The compiled boards stop short of the folded film. Bridge the
            // whole reveal to the far face, with a dark key under the brass
            // rail. The top stays within 16 mm of the original walking plane.
            float run = head.localScale.z;
            Strip("Threshold bed", 0, -.011f, face+run*.5f, width, .035f, run, black);
            var saddle = Strip("Oak saddle", 0, .005f, face+run*.5f, width-.004f, .013f, run-.008f, oak);
            RevealBoard(saddle, oak, false, "PaintedSaddle");
            Strip("Worn flush threshold", 0, .006f, face-.055f, width-.023f, .009f, .104f, rail);
            Strip("Worn threshold lip", 0, .010f, face-.099f, width-.031f, .004f, .013f, gilt);
            Strip("Trailing rail", 0, .010f, face+.261f, width-.006f, .007f, .062f, rail);
            foreach (float dz in new[]{.021f,.225f})
                Strip("Saddle joint", 0, .012f, face+dz, width-.005f, .002f, .008f, black);
            foreach (float dz in new[]{-.048f, .261f})
            for (int i=-3; i<=3; i++)
            {
                float x = i * .335f;
                float top = dz < 0 ? .0105f : .0135f;
                Strip("Screw cup", x, top, face+dz, .031f, .0005f, .031f, black, PrimitiveType.Cylinder);
                Strip("Threshold pin", x, top+.0003f, face+dz, .024f, .004f, .024f, brass, PrimitiveType.Sphere);
                Strip("Pin slot", x, top+.002f, face+dz, .016f, .001f, .003f, black)
                    .localRotation = Quaternion.Euler(0, i*32f+17f, 0);
            }
        }

        /// <summary>
        /// c7 playtest 2026-12-10: until a GO reveals 113 the doorway's wall infill (<c>ConcealPanel_Socket_STAGE_Paint</c>)
        /// was the bright greybox wall colour, a door-shaped slab in the blue backdrop that read as a dead door. It now
        /// takes the backdrop blue, and a painted canvas fills the whole proscenium (wider and taller than the door, no
        /// frame or number) with a low ground row in front, so before GO the back wall reads as a painted scenery flat.
        /// Everything hangs under the infill, so the existing conceal / reveal (<see cref="GreyboxRoomBuilder.ApplyConcealedLook"/>,
        /// which toggles the infill object) hides it with the infill at GO and brings it back on Reset or a checkpoint.
        /// Render only: no collider, the infill's own collider is unchanged.
        /// </summary>
        static void PaintConcealedFlat(Transform stageGeometry, Material backdrop, Material paint)
        {
            const string socket = "Socket_STAGE_Paint";
            var panel = stageGeometry.Find(GreyboxRoomSolver.ConcealPanelPrefix + socket)
                ?? throw new InvalidOperationException("Opera painted door has no concealed infill: " + socket);
            if (Quaternion.Angle(panel.localRotation, Quaternion.identity) > .01f)
                throw new InvalidOperationException("Opera painted door infill is rotated: " + socket);
            panel.GetComponent<MeshRenderer>().sharedMaterial = backdrop;
            // A holder in the geometry's own metres under the (scaled) infill.
            var holder = new GameObject("Painted scenery flat").transform;
            holder.SetParent(panel, false);
            Vector3 s = panel.localScale;
            holder.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            holder.localPosition = new Vector3(-panel.localPosition.x / s.x, -panel.localPosition.y / s.y, -panel.localPosition.z / s.z);
            // The stock cube's near side is upside-down: the original tree line
            // hung from the top and the moon sat on the floor. Give this one
            // painted flat an upright -Z face. The set, not the shared source
            // texture, owns the portrait crop and the moonlit paper water.
            var face = new Mesh {
                name = "Moon canvas",
                vertices = new[] {new Vector3(-1.65f,.01f,4.965f), new Vector3(-1.65f,3.60f,4.965f),
                    new Vector3(1.65f,3.60f,4.965f), new Vector3(1.65f,.01f,4.965f)},
                uv = new[] {new Vector2(.171f,.362f),new Vector2(.171f,.897f),
                    new Vector2(.735f,.897f),new Vector2(.735f,.362f)},
                triangles = new[] {0,1,2,0,2,3}
            };
            face.RecalculateNormals();
            face.RecalculateTangents();
            var scenic = new Material(paint) { name = "Moon over the orchestra" };
            scenic.SetColor("_EmissionColor",new Color(2.12f,2.05f,1.89f));
            var picture = Mount(holder,"Painted canvas",Vector3.zero);
            picture.gameObject.AddComponent<MeshFilter>().sharedMesh = OperaStageFinish.Asset("UprightMoon",face);
            var renderer = picture.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = OperaStageFinish.Asset("MoonPigment",scenic);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            OperaTheatreFinish.MoonWater(holder);
        }

        static OperaCueCounterweight Weight(Transform rack, float x, MovingPlatform batten, Material enamel, Material brass, Material dark)
        {
            Block(rack, "Fly line", x, 1.57f, -.125f, .036f, 1.43f, .037f, brass);
            foreach (float dx in new[] { -.109f, .109f })
                Block(rack, "Guide", x + dx, 1.57f, -.145f, .026f, 1.42f, .046f, dark);
            var weight = Mount(rack, batten.Id + " counterweight", new Vector3(x, 1.05f, -.18f));
            Block(weight, "Cast carriage", 0, 0, 0, .207f, .38f, .11f, dark);
            Block(weight, "Batten finish", 0, 0, -.069f, .161f, .305f, .042f, enamel);
            foreach (float y in new[] { -.103f, .103f })
                Block(weight, "Beaded edge", 0, y, -.099f, .167f, .034f, .033f, brass);
            var carriage = weight.gameObject.AddComponent<OperaCueCounterweight>();
            carriage.Configure(batten, 1.07f, 1.68f);
            return carriage;
        }

        static Transform Mount(Transform parent, string name, Vector3 point)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = point;
            return t;
        }

        static Transform Block(Transform parent, string name, float x, float y, float z,
            float w, float h, float d, Material material, PrimitiveType primitive = PrimitiveType.Cube)
        {
            var cube = GameObject.CreatePrimitive(primitive);
            UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = new Vector3(x, y, z);
            cube.transform.localScale = new Vector3(w, h, d);
            cube.GetComponent<MeshRenderer>().sharedMaterial = material;
            return cube.transform;
        }
    }
}
