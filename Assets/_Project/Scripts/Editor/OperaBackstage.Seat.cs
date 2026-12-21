using System.IO;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;

namespace NullSpace.EditorTools
{
    public static partial class OperaBackstage
    {
        /// <summary>Height of the cut figures on the post's and the tray's brass plates: about two thirds of the old black
        /// signs' white figures, so "13" reads from the aisle 3-4 m off (re-review 2026-12-21: 3 cm did not; the old white figures were about 8 and 11.5 cm).</summary>
        public const float Seat13NumberHeight = .062f, Tray13NumberHeight = .08f;
        /// <summary>Side quest N3's view, stalls-local: seat 13's seated eye, and where it looks (the proscenium).</summary>
        public static readonly Vector3 SeatEyeLocal = new Vector3(-1.5f, 1.22f, .62f), SeatAimLocal = new Vector3(0f, 2.75f, 13f);
        /// <summary>Stalls-local depth of the portal surface; its half width between the piers, and above the plinths.</summary>
        public const float PortalDepth = 12.6f, PortalHalfWide = 5.55f, PortalPlinthHalf = 5.39f;
        /// <summary>Stage-local: the second camera's near plane, and the house curtain (just behind it, 6.2 m drop).</summary>
        public const float StageClipLocalZ = -4.7f, HouseCurtainLocalZ = -4.35f, HouseCurtainX = -.95f,
            HouseCurtainTop = 6.25f, HouseCurtainDrop = 6.2f;

        /// <summary>
        /// Side quest N3: seat 13 = the aisle seat of west row 05. The post and the tray are level JSON fixtures (their
        /// colliders and slots are the solver's); this dresses them, numbers them, and adds the seat's interaction box
        /// (1–2 cm proud of the row's block, so nobody can stand anywhere new) with the <see cref="AudienceSeat"/> view.
        /// </summary>
        static void BuildAudienceSeat(LevelBuildContext ctx, Material side13)
        {
            Transform stalls = ctx.Rooms["Room_STALLS"], stage = ctx.Rooms["Room_STAGE"];
            // review 2026-12-21: on the main line's way, so a small brass plate with the number cut in (serif place
            // font, dark), not a big white-on-black sign; the post itself still marks the seat
            Font font = SnowInnLevelStyle.PlaceFont();
            Material ink = SnowInnLevelStyle.PlaceTextMaterial(font);

            foreach (string id in new[] { "Seat13_Post", "Tray13_Stand" })
            {
                Bounds b = TakeFixtures(stalls, id);
                bool post = id == "Seat13_Post";
                // the number faces whoever comes down the aisle from the foyer (the post) or through its door (the tray)
                var rig = Mount(stalls, "N3 " + id, new Vector3(b.center.x, b.min.y, b.center.z));
                rig.localRotation = Quaternion.Euler(0f, post ? 0f : 180f, 0f);
                Side13(rig, post ? "SeatPost" : "TicketStand", Vector3.zero, side13);
                // on the modelled plate (build_side13.py, plaque): digits stay out of the mesh and its textures
                float high = post ? .770f : .832f, face = post ? -.1075f : -.2015f;
                var text = Mount(rig, "Number", new Vector3(0, high, face)).gameObject.AddComponent<TextMesh>();
                text.font = font;
                text.GetComponent<MeshRenderer>().sharedMaterial = ink;
                text.fontSize = 0;
                text.characterSize = (post ? Seat13NumberHeight : Tray13NumberHeight) * 10f / 56f;
                text.anchor = TextAnchor.MiddleCenter;
                text.color = CutInk;
                text.text = "13";
                Thicken(text);
            }
            HideSlotPlate(stalls, "Seat13_Clip");
            HideSlotPlate(stalls, "Tray_13");

            // review 2026-12-21: both looks from the seat itself, seated eye height, the rows ahead and the proscenium in
            // frame; after the dark the opening shows the stage (AudienceSeatView) and a house curtain goes up
            Vector3 aim = stalls.TransformPoint(SeatAimLocal);
            Transform seatEye = Eye(stalls, "Seat 13 eye", SeatEyeLocal, aim);
            Transform stageEye = Eye(stalls, "Seat 13 stage view", SeatEyeLocal, aim);
            var seat = Mount(stalls, "Seat 13", new Vector3(-1.5f, 0f, .6f));
            var box = seat.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, .235f, 0f);
            box.size = new Vector3(.62f, .47f, .62f);
            AudienceSeatView view = BuildSeatStageView(stalls, stage, seat);
            seat.gameObject.AddComponent<AudienceSeat>().Configure("Seat13_Clip", "Ticket_13", seatEye, stageEye, view, "Room_STAGE");
        }

        /// <summary>Valance's lower edge over the stalls' proscenium (m2aud_stalls.py, proscenium: the drapery call with
        /// valance=True), room-local height at <paramref name="x"/>.</summary>
        static float ValanceBottom(float x)
        {
            float t = Mathf.Clamp01((x + 5.58f) / 11.16f), s = Mathf.Sin(2f * Mathf.PI * t);
            return 3.69f + .92f * Mathf.Pow(Mathf.Abs(2f * t - 1f), 1.5f) + .54f * s * s;
        }

        /// <summary>
        /// The surface that shows the stage: the stalls' proscenium opening between the stone piers, from the apron
        /// (the aisle's floor in the middle) up to the valance, 6 cm behind the swags' lowest brass and in front of
        /// the side drapes, door 107 and the valance's face.
        /// </summary>
        static Mesh PortalOpening()
        {
            var xs = new System.Collections.Generic.List<float> { -PortalHalfWide, -PortalPlinthHalf };
            void Run(float a, float b, int n) { for (int i = 1; i <= n; i++) xs.Add(Mathf.Lerp(a, b, i / (float)n)); }
            Run(-PortalPlinthHalf, -1.5f, 20);
            Run(-1.5f, 1.5f, 12);
            Run(1.5f, PortalPlinthHalf, 20);
            xs.Add(PortalHalfWide);
            var v = new System.Collections.Generic.List<Vector3>();
            var tri = new System.Collections.Generic.List<int>();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float a = xs[i], b = xs[i + 1], mid = Mathf.Abs((a + b) * .5f);
                float low = mid < 1.5f ? .003f : mid > PortalPlinthHalf ? 1.49f : .85f;
                int k = v.Count;
                v.Add(new Vector3(a, low, PortalDepth));
                v.Add(new Vector3(a, ValanceBottom(a) + .015f, PortalDepth));
                v.Add(new Vector3(b, ValanceBottom(b) + .015f, PortalDepth));
                v.Add(new Vector3(b, low, PortalDepth));
                tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = "Seat 13 proscenium opening" };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static AudienceSeatView BuildSeatStageView(Transform stalls, Transform stage, Transform seat)
        {
            var opening = new GameObject("Seat 13 proscenium view");
            opening.transform.SetParent(stalls, false);
            opening.AddComponent<MeshFilter>().sharedMesh = OperaStageFinish.Asset("Seat13PortalOpening", PortalOpening());
            var portal = opening.AddComponent<MeshRenderer>();
            portal.sharedMaterial = OperaStageFinish.Asset("Seat13Portal",
                new Material(Shader.Find("NullSpace/SHD_SeatPortal")) { name = "Seat13Portal" });
            portal.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            portal.receiveShadows = false;
            portal.enabled = false;

            Transform clip = Mount(stage, "Seat 13 view clip", new Vector3(0f, 0f, StageClipLocalZ));
            clip.localRotation = Quaternion.identity; // forward = into the stage, away from the house

            // the house curtain: the grand curtain's own cloth, three widths across the opening as the seat sees it
            Transform curtain = null;
            MovingPlatform grand = null;
            foreach (MovingPlatform p in stage.GetComponentsInChildren<MovingPlatform>(true))
                if (p.Id == "GrandCurtain") grand = p;
            Transform cloth = grand != null ? grand.transform.Find("Velvet and woven borders") : null;
            if (cloth != null)
            {
                curtain = Mount(stage, "Seat 13 house curtain", new Vector3(HouseCurtainX, HouseCurtainTop, HouseCurtainLocalZ));
                var source = cloth.GetComponent<MeshRenderer>();
                Mesh pleats = cloth.GetComponent<MeshFilter>().sharedMesh;
                for (int i = -1; i <= 1; i++)
                {
                    var width = new GameObject("House curtain width " + (i + 2));
                    width.transform.SetParent(curtain, false);
                    width.transform.localPosition = new Vector3(i * 6.76f, 0f, 0f);
                    width.transform.localScale = new Vector3(1f, HouseCurtainDrop / 3.76f, 1f);
                    width.AddComponent<MeshFilter>().sharedMesh = pleats;
                    var r = width.AddComponent<MeshRenderer>();
                    r.sharedMaterials = source.sharedMaterials;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                curtain.gameObject.SetActive(false);
            }
            var lamp = Mount(stage, "Seat 13 front-of-house light", new Vector3(HouseCurtainX, 3.4f, -8f));
            lamp.rotation = Quaternion.LookRotation(stage.TransformPoint(new Vector3(HouseCurtainX, 2.6f, -4.4f)) - lamp.position, Vector3.up);
            var light = lamp.gameObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 14f;
            light.spotAngle = 100f;
            light.innerSpotAngle = 60f;
            light.intensity = 10f;
            light.color = new Color(1f, .82f, .62f);
            light.shadows = LightShadows.None;
            light.enabled = false;

            var view = seat.gameObject.AddComponent<AudienceSeatView>();
            view.Configure(portal, clip, curtain, light);
            return view;
        }

        static Transform Eye(Transform room, string name, Vector3 local, Vector3 lookAt)
        {
            Transform eye = Mount(room, name, local);
            eye.rotation = Quaternion.LookRotation(lookAt - eye.position, Vector3.up);
            return eye;
        }
    }
}
