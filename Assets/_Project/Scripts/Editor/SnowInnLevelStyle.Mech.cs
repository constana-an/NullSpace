using System.Collections.Generic;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    public sealed partial class SnowInnLevelStyle : IPowerIndicatorStyle
    {
        SnowInnPowerLook m_PowerLook;

        /// <summary>C6-MECH (review 2-10: the ivory card with a red door glyph lying on the ice read as an unexplained
        /// mark): the plate's sign is a cedar plaque (Blender, SM_SnowInnMech_PowerPlaque) with the door glyph in the
        /// powered door's own frame colour and the same lens as the door-head lamp; door-head lamps stay as Greybox.</summary>
        public IPowerIndicatorLook PowerIndicatorLook => m_PowerLook ??= new SnowInnPowerLook();

        /// <summary>SHD_SnowInn_ShojiPaper lattice = the C6-MECH kumiko grid (Tools/Blender/ch6/mech/build_mech.py
        /// KUMIKO_CELL): the drawn lines sit under the real bars, so a lit panel shows the bars' shadow lines, not a second
        /// grid. Bars every 0.25 m across, 2.6 / 6 m up, from the paper centre.</summary>
        public static readonly Vector4 MechKumikoCell = new Vector4(0.25f, 2.6f / 6f, 0f, 0f);
        public const float MechKumikoBar = 0.014f;

        /// <summary>Gate plaques: a standing door's two tags move from beside the jamb into the clear band between the
        /// C6-MECH gate's head rail (top 2.44 m) and kabuki beam (bottom 3.23 m), centred, 1.2x (review §0: read from
        /// across the yard). Socket space; the tags stay back to back.</summary>
        public const float MechGatePlaqueY = 2.84f, MechGatePlaqueScale = 1.2f;

        /// <summary>C6-MECH presentation tweaks that need the generated scene (runs at the end of Decorate, before
        /// ArtParts places the C6-MECH models). Never a collider, never gameplay state.</summary>
        static void InstallMech(LevelBuildContext ctx)
        {
            int tags = 0;
            if (Object.FindAnyObjectByType<NullSpace.Puzzles.ShojiSystem>(FindObjectsInactive.Include) != null)
            {
                Material paper = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "ShojiPaper", ShojiPaperShader);
                paper.SetVector("_Cell", MechKumikoCell);
                paper.SetFloat("_Bar", MechKumikoBar);
                EditorUtility.SetDirty(paper);
            }
            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (room.standingDoors == null || !ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                if (sockets == null) continue;
                foreach (StandingDoorLayout sd in room.standingDoors)
                foreach (bool back in new[] { false, true })
                {
                    Transform socket = sockets.Find(sd.FaceDoor(back).socketId);
                    DoorNameplate plate = socket != null ? socket.GetComponentInChildren<DoorNameplate>(true) : null;
                    if (plate == null) continue;
                    Transform pt = plate.transform;
                    pt.localPosition = new Vector3(0f, MechGatePlaqueY, pt.localPosition.z);
                    pt.localScale = Vector3.one * MechGatePlaqueScale;
                    MountGateSign(socket);   // review 2026-12-08: the rule text on its own lintel board (SnowInnLevelStyle.Review1208.cs)
                    ClearGateSign(socket, pt);
                    tags++;
                }
            }
            Debug.Log($"[SnowInnLevelStyle] {ctx.Level.levelId}: C6-MECH {tags} standing-door tags moved to the gate plaque band");
        }

        /// <summary>Top of the gate plaque band in socket space (kabuki beam bottom 3.23 m, 3 cm margin).</summary>
        const float MechGatePlaqueTop = 3.20f;

        /// <summary>A door with a passage rule carries a GateSign text ("PLAYER ONLY", GreyboxRoomBuilder, ~2.57 m) on the
        /// same face: lift the plaque above it inside the band, smaller if it must be (DoorLabelOverlapTests).</summary>
        static void ClearGateSign(Transform socket, Transform plate)
        {
            Transform sign = socket.Find(GateSignBoardName) ?? socket.Find(GreyboxRoomBuilder.GateSignName);
            Renderer sr = sign != null ? sign.GetComponent<Renderer>() : null;
            if (sr == null) return;
            float signTop = socket.InverseTransformPoint(sr.bounds.max).y;
            signTop = Mathf.Max(signTop, socket.InverseTransformPoint(sr.bounds.min).y);
            foreach (float scale in new[] { MechGatePlaqueScale, 1.0f, 0.85f })
            {
                plate.localScale = Vector3.one * scale;
                plate.localPosition = new Vector3(0f, MechGatePlaqueY, plate.localPosition.z);
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (Renderer r in plate.GetComponentsInChildren<Renderer>(true))
                    foreach (Vector3 c in Corners(r.bounds))
                    {
                        float y = socket.InverseTransformPoint(c).y;
                        lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                    }
                if (lo == float.MaxValue) return;
                float lift = Mathf.Max(0f, signTop + 0.03f - lo);
                plate.localPosition += new Vector3(0f, lift, 0f);
                if (hi + lift <= MechGatePlaqueTop) return;
            }
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        /// <summary>
        /// The SnowInn power sign (S10B contract: children Board, Glyph_JambL / JambR / Head, Lamp). Door-head lamps are the
        /// Greybox lens (same size, same lit / unlit materials) so the sign's lamp and the door's lamp read as one language.
        /// </summary>
        sealed class SnowInnPowerLook : IPowerIndicatorLook
        {
            public const string PlaqueModel = "SnowInnMech/SM_SnowInnMech_PowerPlaque";
            public const string PlaqueMap = "Assets/_Project/Art/Models/Parts/SnowInnMech/Textures/T_SnowInnMech_PowerPlaque.png";

            public Material Lit { get; } = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerLampOn", PowerIndicator.LitColor);
            public Material Unlit { get; } = GreyboxLevelStyle.GetOrCreateUnlitMaterial("MAT_Greybox_PowerLampOff", PowerIndicator.UnlitColor);

            static Mesh Cube => Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            public Renderer BuildLamp(GameObject lamp, DoorLayout door)
            {
                lamp.transform.localScale = new Vector3(PowerIndicatorDecor.LampWidth, PowerIndicatorDecor.LampHeight, PowerIndicatorDecor.LampDepth);
                lamp.AddComponent<MeshFilter>().sharedMesh = Cube;
                var r = lamp.AddComponent<MeshRenderer>();
                r.sharedMaterial = Unlit;
                r.shadowCastingMode = ShadowCastingMode.Off;   // as the Greybox lamp (fingerprint-identical door lamps)
                return r;
            }

            public Renderer BuildSign(Transform sign, DoorLayout target)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtParts.ModelPath(PlaqueModel));
                MeshFilter source = model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
                var board = new GameObject(NameplateDecor.BoardName);
                board.transform.SetParent(sign, false);
                var br = board.AddComponent<MeshRenderer>();
                if (source != null && source.sharedMesh != null)
                {
                    board.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                    Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "MechPlaque", "Universal Render Pipeline/Lit");
                    m.SetColor("_BaseColor", Color.white);
                    m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PlaqueMap));
                    m.SetFloat("_Smoothness", 0.25f);
                    EditorUtility.SetDirty(m);
                    br.sharedMaterial = m;
                }
                else
                {
                    Debug.LogWarning($"[SnowInnLevelStyle] {PlaqueModel} missing: Greybox-sized plain board");
                    board.transform.localScale = new Vector3(PowerIndicatorDecor.SignSize, PowerIndicatorDecor.SignSize, PowerIndicatorDecor.SignDepth);
                    board.AddComponent<MeshFilter>().sharedMesh = Cube;
                    br.sharedMaterial = SnowInnLevelStyle.Lit("MechPlaquePlain", Hex("#4A3226"), 0.2f);
                }
                br.shadowCastingMode = ShadowCastingMode.Off;
                // the glyph in the indicated door's frame colour: lacquer red only for a reconfigurable door, else brass
                Material glyph = target.IsReconfigurable
                    ? SnowInnLevelStyle.Lit("MechGlyphRed", NullSpace.Core.NullSpacePalette.SignalRed, 0.55f)
                    : SnowInnLevelStyle.Lit("MechGlyphBrass", Hex("#B48C4C"), 0.45f);
                const float z = -0.0075f;   // 1.5 mm proud of the plaque face (z -0.006)
                foreach (var (name, center, size) in new[]
                         {
                             ("Glyph_JambL", new Vector3(-0.15f, -0.08f, z), new Vector3(0.05f, 0.4f, 0.004f)),
                             ("Glyph_JambR", new Vector3(0.15f, -0.08f, z), new Vector3(0.05f, 0.4f, 0.004f)),
                             ("Glyph_Head", new Vector3(0f, 0.145f, z), new Vector3(0.35f, 0.05f, 0.004f)),
                         })
                {
                    var g = new GameObject(name);
                    g.transform.SetParent(sign, false);
                    g.transform.localPosition = center;
                    g.transform.localScale = size;
                    g.AddComponent<MeshFilter>().sharedMesh = Cube;
                    var gr = g.AddComponent<MeshRenderer>();
                    gr.sharedMaterial = glyph;
                    gr.shadowCastingMode = ShadowCastingMode.Off;
                }
                var lamp = new GameObject("Lamp");
                lamp.transform.SetParent(sign, false);
                lamp.transform.localPosition = new Vector3(0f, 0.215f, -(PowerIndicatorDecor.SignDepth * 0.5f + 0.01f));
                lamp.transform.localScale = new Vector3(0.22f, 0.045f, 0.03f);
                lamp.AddComponent<MeshFilter>().sharedMesh = Cube;
                var lr = lamp.AddComponent<MeshRenderer>();
                lr.sharedMaterial = Unlit;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                // PowerIndicatorDecor puts the sign 0.3 m past the tray towards the face centre: in LANE / BATHG / STOREK
                // that is on the ice slot, under the opaque 2.2 cm ice sheet and in the box's path. Shift the sign's
                // children beside the slot (sign space y = across the slot for a floor tray); the sign object, its
                // PowerIndicator and the child names stay.
                Vector3 shift = OffIce(sign);
                if (shift != Vector3.zero)
                    foreach (Transform c in sign) c.localPosition += shift;
                return lr;
            }

            static readonly Vector3 SignHalf = new Vector3(0.36f, 0.36f, 0.05f);

            static bool OnIce(NullSpace.Puzzles.IceSurface[] ice, Transform sign, Vector3 worldCenter)
            {
                Vector3 up = -sign.forward;
                foreach (NullSpace.Puzzles.IceSurface s in ice)
                    if (s.WorldRect.FacesUp(up) && s.WorldRect.Overlaps(worldCenter, SignHalf, sign.rotation, up)) return true;
                return false;
            }

            static Vector3 OffIce(Transform sign)
            {
                Transform room = sign.parent != null ? sign.parent.parent : null;
                if (room == null) return Vector3.zero;
                var ice = room.GetComponentsInChildren<NullSpace.Puzzles.IceSurface>(true);
                if (ice.Length == 0 || !OnIce(ice, sign, sign.position)) return Vector3.zero;
                Vector3 best = Vector3.zero;
                float bestD = float.MaxValue;
                foreach (float d in new[] { 1.1f, -1.1f, 1.4f, -1.4f, 1.8f, -1.8f })
                {
                    Vector3 local = new Vector3(0f, d, 0f);
                    Vector3 w = sign.TransformPoint(local);
                    if (OnIce(ice, sign, w)) continue;
                    Vector3 flat = Vector3.ProjectOnPlane(w - room.position, Vector3.up);
                    float score = flat.magnitude + Mathf.Abs(d) * 0.5f;
                    if (score < bestD) { bestD = score; best = local; }
                }
                return best;
            }

            public void Finish(LevelBuildContext ctx) { }
        }
    }
}
