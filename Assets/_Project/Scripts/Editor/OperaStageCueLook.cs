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

            var sg = stage.Find("Geometry");
            var wg = wing.Find("Geometry");
            FinishPaintedDoor(sg);
            PaintConcealedFlat(sg, blue, Finish("ScenicPaint"));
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
            var workDoor = wg.Find("DoorFrame_Socket_WR_W_Head");
            workDoor.GetComponent<MeshRenderer>().sharedMaterial = timber;
            foreach (var suffix in new[] { "_JambL", "_JambR" })
                wg.Find("DoorFrame_Socket_WR_W" + suffix).GetComponent<MeshRenderer>().sharedMaterial = timber;
            // The stage's side of the same door (110): the two rooms' walls overlap here, so both frames stand in one
            // place and share their jamb faces. One timber for both, or the jambs z-fight (2026-12-11).
            foreach (var suffix in new[] { "_Head", "_JambL", "_JambR" })
                sg.Find("DoorFrame_Socket_STAGE_E" + suffix).GetComponent<MeshRenderer>().sharedMaterial = timber;

            // A recognizable proscenium at the back wall, outside the graph aperture and sightline to the moon sensor.
            var set = Mount(stage, "Painted door proscenium", new Vector3(0, 0, 4.97f));
            set.localScale = new Vector3(1, 1, .46f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = side * 1.86f;
                Block(set, "Walnut pilaster", x, 1.86f, -.06f, .48f, 3.71f, .19f, timber);
                Block(set, "Casing bead", x - side * .18f, 1.72f, -.179f, .044f, 3.23f, .058f, brass);
                for (int i = 0; i < 3; i++)
                    Block(set, "Pilaster flute", x + (i - 1) * .075f, 1.65f, -.165f, .027f, 2.66f, .029f, dark);
                Block(set, "Plinth", x, .125f, -.11f, .65f, .25f, .25f, timber);
                // 2 mm short of the frieze end; front off the crimson field, back off the painted canvas (z-fighting)
                Block(set, "Capital", x, 3.55f, -.108f, .636f, .19f, .274f, brass);
            }
            Block(set, "Timber frieze", 0, 3.74f, -.085f, 4.36f, .35f, .25f, timber);
            Block(set, "Crimson frieze field", 0, 3.74f, -.225f, 4.01f, .195f, .052f, velvet);
            Block(set, "Gold crown", 0, 3.95f, -.13f, 4.55f, .075f, .29f, brass);
            Block(set, "Gold bead", 0, 3.53f, -.13f, 4.28f, .040f, .25f, brass);
            var rake = Mount(stage, "Warm set rake", new Vector3(0, 3.6f, 2.2f)).gameObject.AddComponent<Light>();
            rake.color = new Color(1f, .74f, .48f);
            rake.range = 5.1f;
            rake.intensity = 2f;
            // The stock platform has painted hills on every vertical board, including the grand drape.
            foreach (var part in curtain.GetComponentsInChildren<MeshRenderer>())
                if (part.name.Contains("_Hill_") || part.name.Contains("_Star_") || part.name.EndsWith("_Sky"))
                    part.enabled = false;
            carriage.SetFabric(OperaStageFinish.Drape(curtain.transform, velvet, brass));
            OperaStageFinish.Lighting(ctx, stage, rake);
            foreach (var flat in platforms.Where(p => p.Id.StartsWith("Fly_Moon")))
            {
                foreach (var part in flat.GetComponentsInChildren<MeshRenderer>())
                    if (part.name.Contains("_Hill_")) part.sharedMaterial = blue;
                    else if (part.name.EndsWith("_Sky")) part.sharedMaterial = blue;
                Block(flat.transform, "Moon flat rail", 0, -1.94f, -.13f, 3.62f, .105f, .065f, blue);
                Block(flat.transform, "Moon flat beading", 0, -1.88f, -.154f, 3.61f, .022f, .036f, brass); // ends inside the rail's
                Block(flat.transform, "Scenic brace", 0, 0, .137f, .104f, 4f, .084f, timber)
                    .localRotation = Quaternion.Euler(0, 0, 31);
                foreach (int side in new[] { -1, 1 })
                    Block(flat.transform, "Scenic stile", side * 1.71f, 0, .125f, .11f, 3.97f, .082f, timber);
            }
        }

        // Mount each render-only piece beside the original frame so the existing reveal/reset owns its visibility.
        static void FinishPaintedDoor(Transform stageGeometry)
        {
            const string prefix = "DoorFrame_Socket_STAGE_Paint_";
            var head = stageGeometry.Find(prefix + "Head");
            var l = stageGeometry.Find(prefix + "JambL");
            var r = stageGeometry.Find(prefix + "JambR");
            bool shown = head.GetComponent<MeshRenderer>().enabled;
            var wood = Finish("ScenicTimber");
            var pine = Finish("SceneryPine");
            var linen = Finish("SceneryCanvas");
            var bronze = Finish("PatinatedTrim");
            var gilt = Finish("Gold");
            var black = Finish("ScenicIron");

            foreach (var part in new[] { l, r, head })
                part.GetComponent<MeshRenderer>().sharedMaterial = wood;

            // The lip of the stock frame is the aperture limit. No new trim crosses that line.
            float face = head.localPosition.z - head.localScale.z * .5f;
            float width = head.localScale.x;
            float height = head.localPosition.y + .5f * head.localScale.y;
            void Strip(string name, float x, float y, float z, float w, float h, float d, Material m)
            {
                var piece = Block(stageGeometry, prefix + name, x, y, z, w, h, d, m);
                var renderer = piece.GetComponent<MeshRenderer>();
                renderer.enabled = shown;
                // These are applied finishes on the existing shadow-casting door.
                renderer.shadowCastingMode = ShadowCastingMode.Off;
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
            // A thin, non-colliding strap set into the stage-side decking, before the actual portal plane.
            Strip("Worn flush threshold", 0, .006f, face-.055f, width-.023f, .008f, .104f, bronze);
            Strip("Worn threshold lip", 0, .010f, face-.099f, width-.031f, .004f, .013f, gilt);
            for (int i=-2; i<=2; i++)
                Strip("Threshold pin", i*.408f, .0105f, face-.049f, .016f, .003f, .015f, black);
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
            // Canvas between the proscenium pilasters (inner edges ±1.62) and up behind the timber frieze (3.57).
            Block(holder, "Painted canvas", 0, 1.81f, 4.975f, 3.30f, 3.58f, .02f, paint)
                .GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // Ground row: low painted hills standing in front of the canvas foot.
            var rows = new (float x, float h, float w, float tilt)[] { (-1.12f, .62f, 1.30f, 7f), (-.10f, .44f, 1.50f, -5f), (1.05f, .70f, 1.25f, -8f) };
            foreach (var r in rows)
                Block(holder, "Ground row", r.x, r.h * .5f - .12f, 4.93f, r.w, r.h + .24f, .03f, backdrop)
                    .localRotation = Quaternion.Euler(0, 0, r.tilt);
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
