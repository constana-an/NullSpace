using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NullSpace.Core;
using NullSpace.Rendering;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Boullee_v1 doors in compiled rooms (A4; ArtBible/Chapter5_Boullee_Direction.md §9, look-dev rules §1). The stone
    /// of the niche (threshold, socles, architrave, attic with the plaque's bed, cornice) is in the compiled shell; this
    /// adds the parts the runtime owns:
    /// <list type="bullet">
    /// <item>door frames: the gameplay renderers <c>DoorFrame_&lt;socket&gt;_JambL / _JambR / _Head</c> keep their names
    /// and objects but get the Blender rebated brass frame (<c>SM_Ch5_DoorFrame_&lt;w&gt;x&lt;h&gt;x&lt;f&gt;[_Red]</c>,
    /// red lacquer for Reconfigurable doors) and the prop material (CONNECT still flashes them through _BaseColor);</item>
    /// <item>nameplates: the board is hidden, an inlaid polished dark plaque with a brass fillet (<c>SM_Ch5_Plaque_130x90</c>)
    /// takes its place, the letters turn gilt with a dark relief shadow (SHD_Boullee_Letter via <see cref="BoulleeTextShadow"/>);</item>
    /// <item>membranes: the RoomGraph's sealed / open / offline materials become SHD_Boullee_Membrane (a dark stone door /
    /// a luminous alabaster veil / a dim veil); the RoomGraph still swaps them by state.</item>
    /// </list>
    /// A missing model keeps the greybox part (warning). Never a collider.
    /// </summary>
    public static class BoulleeDoorStyle
    {
        public const string MembraneShader = "NullSpace/SHD_Boullee_Membrane";
        public const string PlaqueModel = "SM_Ch5_Plaque_130x90";
        /// <summary>A7 (Ch5_A7_Plan P2.5): the nameplate (board, plaque, letters) is drawn at this scale about its origin
        /// (the board's bottom edge over the frame); = bshapes.PLATE_SCALE (the compiled attic's bed is cut to it).</summary>
        public const float PlaqueScale = 0.6f;
        /// <summary>A7 (P2.2): the light an open membrane shows from the room behind it: daylight (warm white) and night
        /// (cool) rooms.</summary>
        public static readonly Color FarDay = new Color(0.62f, 0.56f, 0.46f), FarNight = new Color(0.20f, 0.25f, 0.36f);

        public static void Decorate(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            if (compiled.Count == 0) return;
            Material prop = BoulleeShadowHallStyle.PropMaterial();
            SetMembranes(ctx);
            int frames = 0, plaques = 0;
            foreach (string roomId in compiled.Keys)
            {
                if (!ctx.Rooms.TryGetValue(roomId, out Transform root)) continue;
                RoomLayout room = ctx.Level.Room(roomId);
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                if (geometry == null || sockets == null) continue;
                foreach (DoorLayout door in room.doors)
                {
                    Transform socket = sockets.Find(door.socketId);
                    if (socket == null) continue;
                    frames += Frame(geometry, socket, door, room, prop);
                    plaques += Plaque(socket, prop);
                }
            }
            MembraneTints(ctx, compiled);
            DoorLamps(ctx, compiled);
            Debug.Log($"[BoulleeDoorStyle] {ctx.Level.levelId}: {frames} frame part(s), {plaques} plaque(s) from Blender");
        }

        /// <summary>A7 (P2.1): in night rooms the baked door downlight does not reach the run-time door parts (brass
        /// frame, enamel lining, plaque): a small unshadowed point light at the lamp lights them (the compiled shell
        /// ignores additional lights, so the stone is not lit twice).</summary>
        static void DoorLamps(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            int n = 0;
            foreach (var kv in compiled)
            {
                if (!kv.Value.Manifest.night || !ctx.Rooms.TryGetValue(kv.Key, out Transform root)) continue;
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                if (sockets == null) continue;
                foreach (DoorLayout door in ctx.Level.Room(kv.Key).doors)
                {
                    Transform socket = sockets.Find(door.socketId);
                    if (socket == null || door.IsHatch) continue;
                    var go = new GameObject($"BoulleeDoorLamp_{door.socketId}");
                    go.transform.SetParent(socket, false);
                    go.transform.localPosition = new Vector3(0f, door.height + 0.5f, -1.3f);   // in front, below the plaque's line
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 4.0f;
                    l.intensity = DoorLampIntensity;
                    l.color = new Color(1f, 0.83f, 0.66f);
                    l.shadows = LightShadows.None;
                    l.renderMode = LightRenderMode.ForcePixel;
                    n++;
                }
            }
            if (n > 0) Debug.Log($"[BoulleeDoorStyle] {ctx.Level.levelId}: {n} night door lamp(s)");
        }

        public const float DoorLampIntensity = 0.9f;

        /// <summary>A7: every membrane of a compiled room tints its open veil with the light of the partner's room.</summary>
        static void MembraneTints(LevelBuildContext ctx, IReadOnlyDictionary<string, BoulleeCompiledRoom> compiled)
        {
            var sockets = new List<string>();
            var renderers = new List<Renderer>();
            foreach (string roomId in compiled.Keys)
            {
                if (!ctx.Rooms.TryGetValue(roomId, out Transform root)) continue;
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName);
                if (geometry == null) continue;
                foreach (DoorLayout door in ctx.Level.Room(roomId).doors)
                {
                    Transform m = geometry.Find(GreyboxRoomBuilder.MembranePrefix + door.socketId);
                    if (m == null || !m.TryGetComponent(out Renderer r)) continue;
                    sockets.Add(door.socketId);
                    renderers.Add(r);
                }
            }
            if (sockets.Count == 0) return;
            string[] rooms = compiled.Keys.ToArray();
            Color[] colours = rooms.Select(id => compiled[id].Manifest.night ? FarNight : FarDay).ToArray();
            new GameObject("BoulleeMembraneTint").AddComponent<BoulleeMembraneTint>()
                .Configure(sockets.ToArray(), renderers.ToArray(), rooms, colours);
        }

        static void SetMembranes(LevelBuildContext ctx)
        {
            Material M(string name, float state)
            {
                Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Membrane{name}", MembraneShader);
                m.CopyPropertiesFromMaterial(new Material(m.shader));   // the shader's defaults are the look (generated asset)
                m.SetFloat("_State", state);
                m.SetFloat("_Exposure", BoulleeLevelStyle.Exposure);
                EditorUtility.SetDirty(m);
                return m;
            }
            if (Shader.Find(MembraneShader) == null) { Debug.LogWarning($"[BoulleeDoorStyle] {MembraneShader} missing; greybox membranes kept."); return; }
            ctx.Graph.MembraneOpen = M("Open", 0f);
            ctx.Graph.MembraneSealed = M("Sealed", 1f);
            ctx.Graph.MembraneOffline = M("Offline", 2f);
        }

        public const string LetterShader = "NullSpace/SHD_Boullee_Letter";
        /// <summary>A14: width (m, on the plaque) of the incised letters' walls.</summary>
        public const float LetterCutDepth = 0.007f;

        static Material LetterMaterial()
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Letters", LetterShader);
            m.CopyPropertiesFromMaterial(new Material(m.shader));
            // A7 (P2.5): letters incised in the limestone plaque: a dark cut face, a pale lower lip (the cut's lit
            // lower wall) instead of A4's gilt-with-shadow relief
            m.SetColor("_Gilt", new Color(0.045f, 0.043f, 0.04f, 1f));
            m.SetColor("_Relief", new Color(0.55f, 0.53f, 0.49f, 0.75f));
            m.SetVector("_ReliefOffset", new Vector4(0f, 0.003f, 0.002f, 0f));
            // A14 (Ch5_A14_Plan P1.5): the A7 letters still read printed (a flat dark fill + an offset pale copy below
            // it); now a real V-cut drawn inside each glyph: shadowed upper wall, lit lower wall, the floor between
            m.SetFloat("_CutDepth", LetterCutDepth);
            m.SetColor("_CutFloor", new Color(0.055f, 0.052f, 0.048f, 1f));
            m.SetColor("_CutShadow", new Color(0.012f, 0.011f, 0.01f, 1f));
            m.SetColor("_CutLip", new Color(0.5f, 0.485f, 0.45f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        static string Cm(float metres) => Mathf.RoundToInt(metres * 100f).ToString(CultureInfo.InvariantCulture);

        static int Frame(Transform geometry, Transform socket, DoorLayout door, RoomLayout room, Material prop)
        {
            if (door.IsFold || door.IsCut || door.frameThickness <= 0f || door.IsHatch || door.LocalUp != Vector3.up) return 0;
            string name = $"SM_Ch5_DoorFrame_{Cm(door.width)}x{Cm(door.height)}x{Cm(door.frameThickness)}"
                          + (door.IsReconfigurable ? "_Red" : "");
            GameObject model = BoulleeShadowHallStyle.Load(name);
            if (model == null)
            {
                Debug.LogWarning($"[BoulleeDoorStyle] {room.roomId}/{door.socketId}: no {name}.fbx (build_props.py); greybox frame kept.");
                return 0;
            }
            int n = 0;
            foreach (string part in new[] { "JambL", "JambR", "Head" })
            {
                Transform target = geometry.Find($"DoorFrame_{door.socketId}_{part}");
                MeshFilter src = model.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name == $"Frame_{part}");
                if (target == null || src == null || !target.TryGetComponent(out MeshFilter dst) || !target.TryGetComponent(out MeshRenderer r))
                    continue;
                // socket space → the part's pose; the model root sits at the socket (sill centre on the wall's centre plane)
                Matrix4x4 local = model.transform.worldToLocalMatrix * src.transform.localToWorldMatrix;
                Matrix4x4 world = socket.localToWorldMatrix * local;
                target.SetPositionAndRotation(world.GetColumn(3), world.rotation);
                target.localScale = Vector3.one;
                dst.sharedMesh = src.sharedMesh;
                r.sharedMaterial = prop;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
                n++;
            }
            return n;
        }

        /// <summary>A11 (Ch5_A11_Plan P2.5): the plaque is the attic's stone; the door lamp lit it four times brighter
        /// than the baked attic round it (the compiled shell ignores the lamps), a pale card. Same prop material, a
        /// quarter of the lamps.</summary>
        static Material PlaqueMaterial(Material prop)
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Plaque", prop.shader.name);
            m.CopyPropertiesFromMaterial(prop);
            m.SetFloat("_Lamps", 0.25f);
            // A14 (Ch5_A14_Plan P1.5): the hall's SH ambient is navy (the oculus sky); mixed with the warm door lamp it
            // turned the pale plaque lavender. The ambient is made neutral grey for the plaque (lowering it instead
            // left the plaque unreadable from afar in the dark corners, where the ambient is all the light it gets)
            m.SetFloat("_AmbientGrey", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static int Plaque(Transform socket, Material prop)
        {
            Transform plate = socket.Find(GreyboxRoomBuilder.NameplateName);
            if (plate == null) return 0;
            Transform nameLine = plate.Find(GreyboxRoomBuilder.NameplateNameLine);
            Transform linkLine = plate.Find(GreyboxRoomBuilder.NameplateLinkLine);
            GameObject model = BoulleeShadowHallStyle.Load(PlaqueModel);
            if (nameLine == null || linkLine == null || !nameLine.gameObject.activeSelf || plate.Find(NameplateDecor.StylePlateName) != null)
                return 0;
            if (model == null)
            {
                Debug.LogWarning($"[BoulleeDoorStyle] no {PlaqueModel}.fbx; greybox board kept.");
                return 0;
            }
            // where NameplateDecor would put its board (centre between the lines, just behind the letters); named
            // StylePlate so NameplateDecor leaves this plate alone
            float centre = (nameLine.localPosition.y + linkLine.localPosition.y) * 0.5f + 0.02f;
            GameObject plaque = BoulleeShadowHallStyle.Place(model, plate, new Vector3(0f, centre, 0.012f), Quaternion.identity, PlaqueMaterial(prop), ShadowCastingMode.Off);
            plaque.name = NameplateDecor.StylePlateName;
            plate.localScale = Vector3.one * PlaqueScale;      // A7: about the board's bottom edge (the bed is cut to it)
            Material letters = LetterMaterial();
            foreach (Transform line in new[] { nameLine, linkLine })
            {
                if (!line.TryGetComponent(out TextMesh text)) continue;
                // gilt with a relief shadow (SHD_Boullee_Letter, put on at run time: the generator gives every
                // TextMesh the plain lettering material last). The TextMesh keeps the link-only colour contract.
                text.color = NullSpacePalette.Navy;
                line.gameObject.AddComponent<BoulleeTextShadow>().Configure(letters, hideUnlinked: line == linkLine);
            }
            return 1;
        }
    }
}
