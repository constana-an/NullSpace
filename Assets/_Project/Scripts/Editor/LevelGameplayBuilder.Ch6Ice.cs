using System;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    public static partial class LevelGameplayBuilder
    {
        const string IceMaterialName = "MAT_Greybox_Ch6_Ice";
        const string SteamMaterialName = "MAT_Greybox_Ch6_Steam";

        /// <summary>
        /// Ch6 §1.4 (W1): ice blocks (<c>Collision/Ice_&lt;id&gt;</c> collider + <c>Geometry/Ice_&lt;id&gt;</c> renderer +
        /// <c>InteractionPoints/IceBlock_&lt;id&gt;</c> <see cref="IceBlock"/>) and the <c>Steam</c> scene object, only in
        /// levels with <c>ice</c> (other scenes stay byte-identical).
        /// </summary>
        static void BuildCh6Ice(LevelLayout level, LevelBuildContext ctx)
        {
            if (!level.rooms.Any(r => r.ice != null && r.ice.Count > 0)) return;
            Material ice = IceMaterial();
            Texture2D atlas = level.levelId == "Level_C6_SnowInn" ? MeltPuffAtlas() : null;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cube = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            foreach (RoomLayout room in level.rooms)
                if (room.ice != null && room.ice.Count > 0 && ctx.Rooms.TryGetValue(room.roomId, out Transform roomRoot))
                    foreach (IceLayout block in room.ice)
                        BuildIceBlock(room, block, roomRoot, ice, cube, atlas);

            var steam = new GameObject(SteamSystem.ObjectName).AddComponent<SteamSystem>();
            steam.Graph = ctx.Graph;
            steam.SteamMaterial = SteamMaterial();
        }

        /// <summary>
        /// Room-local centre and size of an ice block. A seal fills its door's opening (the membrane box, its thin axis
        /// widened to the wall / slab thickness, so the ice is flush on both faces); a box block stands on
        /// <see cref="IceLayout.center"/> (bottom-face centre).
        /// </summary>
        public static void IceBlockBounds(RoomLayout room, IceLayout block, Transform roomRoot, out Vector3 center, out Vector3 size)
        {
            if (!block.IsSeal)
            {
                center = block.center + Vector3.up * (block.size.y * 0.5f);
                size = block.size;
                return;
            }
            Transform collision = roomRoot.Find(GreyboxRoomBuilder.CollisionName);
            Transform membrane = collision != null ? collision.Find(GreyboxRoomBuilder.MembranePrefix + block.seal) : null;
            BoxCollider box = membrane != null ? membrane.GetComponent<BoxCollider>() : null;
            if (box == null)
                throw new InvalidOperationException($"Ice '{block.id}' in room '{room.roomId}': no membrane collider for '{block.seal}'.");
            center = membrane.localPosition + membrane.localRotation * box.center;
            size = box.size;
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            size[thin] = room.wallThickness;
        }

        // Keep the atlas in the generated materials folder and share it across the four
        // blocks. Refill the same asset on regeneration so references remain stable.
        static Texture2D MeltPuffAtlas()
        {
            const string path = GreyboxLevelStyle.MaterialsFolder + "/MAT_Greybox_Ch6_MeltPuffs.asset";
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (atlas == null)
            {
                atlas = new Texture2D(SteamLook.AtlasSize, SteamLook.AtlasSize, TextureFormat.RGBA32, false);
                AssetDatabase.CreateAsset(atlas, path);
            }
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.SetPixels32(SteamLook.AtlasPixels());
            atlas.Apply(false);
            EditorUtility.SetDirty(atlas);
            return atlas;
        }

        static void BuildIceBlock(RoomLayout room, IceLayout block, Transform roomRoot, Material material, Mesh cube, Texture2D atlas)
        {
            IceBlockBounds(room, block, roomRoot, out Vector3 center, out Vector3 size);
            Transform geometry = roomRoot.Find(GreyboxRoomBuilder.GeometryName);
            Transform collision = roomRoot.Find(GreyboxRoomBuilder.CollisionName);
            Transform points = roomRoot.Find(GreyboxRoomBuilder.InteractionPointsName);

            var visual = new GameObject(IceBlock.PartPrefix + block.id);
            visual.transform.SetParent(geometry, false);
            visual.transform.localPosition = center;
            visual.transform.localScale = size;
            visual.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;

            var col = new GameObject(IceBlock.PartPrefix + block.id);
            col.transform.SetParent(collision, false);
            col.transform.localPosition = center;
            var box = col.AddComponent<BoxCollider>();
            box.size = size;

            var point = new GameObject(IceBlock.ObjectPrefix + block.id);
            point.transform.SetParent(points != null ? points : roomRoot, false);
            point.transform.localPosition = center;
            point.AddComponent<IceBlock>().Configure(block.id, room.roomId, block.seal, box, renderer, atlas);
        }

        static Material IceMaterial()
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(IceMaterialName, "Universal Render Pipeline/Lit");
            Color c = Color.Lerp(NullSpacePalette.Ivory, new Color(0.55f, 0.78f, 0.95f), 0.6f);
            c.a = 0.82f;
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", 0.9f);
            MakeTransparent(mat);
            return mat;
        }

        static Material SteamMaterial()
        {
            Material mat = GreyboxLevelStyle.GetOrCreateShaderMaterial(SteamMaterialName, "Universal Render Pipeline/Particles/Unlit");
            mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.6f));
            MakeTransparent(mat);
            return mat;
        }

        static void MakeTransparent(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
        }
    }
}
