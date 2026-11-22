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
            Debug.Log($"[BoulleeDoorStyle] {ctx.Level.levelId}: {frames} frame part(s), {plaques} plaque(s) from Blender");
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

        static Material LetterMaterial()
        {
            Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial($"{BoulleeLevelStyle.MaterialPrefix}Letters", LetterShader);
            m.CopyPropertiesFromMaterial(new Material(m.shader));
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
            GameObject plaque = BoulleeShadowHallStyle.Place(model, plate, new Vector3(0f, centre, 0.012f), Quaternion.identity, prop, ShadowCastingMode.Off);
            plaque.name = NameplateDecor.StylePlateName;
            Material letters = LetterMaterial();
            foreach (Transform line in new[] { nameLine, linkLine })
            {
                if (!line.TryGetComponent(out TextMesh text)) continue;
                // gilt with a relief shadow (SHD_Boullee_Letter, put on at run time: the generator gives every
                // TextMesh the plain lettering material last). The TextMesh keeps the link-only colour contract.
                text.color = NullSpacePalette.Navy;
                line.gameObject.AddComponent<BoulleeTextShadow>().Configure(letters);
            }
            return 1;
        }
    }
}
