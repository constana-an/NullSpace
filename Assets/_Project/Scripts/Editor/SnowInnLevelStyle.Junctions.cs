using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Review 2026-12-08 (art direction): "the materials each do their own thing" - the dawn pool reflects the far window
    /// frame crisply while the deck beside it is one even wood colour and the yard is flat white snow. Not a sharper wood
    /// texture or dirt everywhere: three junctions only, where water, feet and warmth actually meet the material -
    ///  1. the deck planks along the garden pool's edges are damp (a darker, glossier margin of uneven width);
    ///  2. at every ground-level door of an exterior room the snow under the threshold is trodden thin (a darker sill patch
    ///     where the ground shows through, then a compacted fan into the yard);
    ///  3. at the foot of every standing-door post the snow has melted back (a dark ring) and the post is wet a hand high.
    /// Transparent overlays a few millimetres proud of the surfaces (the bath wear's helpers). Renderers only.
    /// </summary>
    public sealed partial class SnowInnLevelStyle
    {
        static int JunctionWear(LevelBuildContext ctx)
        {
            if (LoadPlaces(ctx.Level.levelId) == null) return 0;   // the snow inn levels only
            var rng = new System.Random(81208);
            float R() => (float)rng.NextDouble();
            int n = 0;
            Material damp = WetMaterial("DeckDamp", new Color(0.035f, 0.02f, 0.012f, 0.7f), 0.6f);
            Material thin = WetMaterial("SnowThin", new Color(0.22f, 0.23f, 0.27f, 0.38f), 0.30f);
            Material packed = WetMaterial("SnowPacked", new Color(0.42f, 0.45f, 0.53f, 0.25f), 0.40f);
            Material melt = WetMaterial("SnowMelt", new Color(0.22f, 0.24f, 0.30f, 0.45f), 0.45f);
            Material wetWood = WetMaterial("PostWet", new Color(0.04f, 0.026f, 0.018f, 0.55f), 0.5f);

            foreach (RoomLayout room in ctx.Level.rooms)
            {
                if (!ctx.Rooms.TryGetValue(room.roomId, out Transform root)) continue;
                Transform geometry = root.Find(GreyboxRoomBuilder.GeometryName) ?? root;
                Transform sockets = root.Find(GreyboxRoomBuilder.DoorSocketsName);
                Transform g = null;
                Transform Group()
                {
                    if (g != null) return g;
                    g = new GameObject("SnowInnJunctionWear").transform;
                    g.SetParent(geometry, false);
                    return g;
                }
                float hx = room.size.x * 0.5f - 0.02f, hz = room.size.z * 0.5f - 0.02f;

                // 1. damp planks round a pool whose rim is flush with a deck (the garden pool)
                var deck = new List<Transform>();
                if (room.roomId == "Room_POND")
                    foreach (PoolLayout pool in room.pools.Where(p => p.id == "Pool_A"))
                    {
                        Vector3 c = pool.center, s = pool.size;
                        n += Patch(Group(), $"Damp_{pool.id}", damp,
                            RectRing(c.x, c.z, s.x * 0.5f, s.z * 0.5f, 0f, 0.46f, R, hx, hz), c.y + s.y + 0.003f);
                        deck.Add(Group().Find($"Damp_{pool.id}"));
                        // two plank-long dark streaks where the water was slopped over (along the edge facing the deck)
                        for (int i = 0; i < 2; i++)
                        {
                            float z = c.z - s.z * 0.25f + i * s.z * 0.45f + (R() - 0.5f) * 0.6f;
                            n += Patch(Group(), $"Damp_{pool.id}_Slop{i}", damp,
                                Blob(c.x + s.x * 0.5f + 0.42f, z, 0.32f + R() * 0.1f, R, 2.4f, Mathf.PI * 0.5f), c.y + s.y + 0.004f);
                            deck.Add(Group().Find($"Damp_{pool.id}_Slop{i}"));
                        }
                    }

                if (room.roomId == "Room_POND" && ctx.Level.levelId == "Level_C6_SnowInn")
                {
                    // The switch now sits on the approach side of the screen. The spout remains above Pool A.
                    Vector3 handle = room.poolInlets.Single(p => p.id == "Inlet_A").position;
                    Material bracket = Lit("InletScreenMount", Hex("#6F503B"), .22f);
                    Part("InletScreenMount", Group(), handle + new Vector3(0f, 0f, .118f),
                        new Vector3(.48f, .42f, .25f), bracket);
                    n++;
                }
                if (room.roomId == "Room_DESCENT")
                {
                    Material wetStone = WetMaterial("DescentTreadDamp", new Color(.081f, .069f, .063f, .32f), .63f);
                    // Melt runs down one exposed flank, not six dark stamps through the middle.
                    foreach (FixtureLayout tread in room.fixtures.Where(f =>
                        f.id.StartsWith("DescentStep_") && f.size.z < .4f && f.center.z > 5.6f))
                    {
                        float t = Mathf.InverseLerp(5.55f, 7.61f, tread.center.z);
                        n += Patch(Group(), $"Wet_{tread.id}", wetStone,
                            Blob(.48f + .22f * t, tread.center.z - .015f, .106f, R, 2.5f + 2f * t),
                            tread.center.y + tread.size.y * .5f + .0075f);
                    }
                    // A low morning rake across the first three stone treads. Aim across the trail,
                    // not down it: the approach rock, shelter and second landing stay in ambient light.
                    var rake = new GameObject("DescentThresholdMorningRake").AddComponent<Light>();
                    rake.transform.SetParent(Group(), false);
                    rake.transform.localPosition = new Vector3(-1.92f, 3.71f, 7.25f);
                    rake.transform.localRotation = Quaternion.LookRotation(new Vector3(1f, -.28f, -.08f));
                    rake.type = LightType.Spot;
                    rake.color = Hex("#CDDDF6");
                    rake.range = 3.6f;
                    rake.intensity = 5f;
                    rake.spotAngle = 56f;
                    rake.innerSpotAngle = 36f;
                    rake.shadows = LightShadows.None;
                    n++;
                    // The old landing already bends east; give its continuation the same soft lamp motif
                    // as the preceding route. No light or dressing in the goal trigger.
                    var bend = new GameObject("DescentExitBendLight").AddComponent<Light>();
                    bend.transform.SetParent(Group(), false);
                    bend.transform.localPosition = new Vector3(2.22f, .78f, -7.80f);
                    bend.type = LightType.Point;
                    bend.color = Hex("#FFE0B2");
                    bend.intensity = 1.35f;
                    bend.range = 3.6f;
                    bend.shadows = LightShadows.None;
                    n++;
                }

                Drape(deck.Where(t => t != null).ToList(), root);
                if (!room.IsExterior || sockets == null) continue;
                var drape = new List<Transform>();   // snow patches laid on the real snow surface afterwards
                var ice = room.iceFloors.Where(f => string.IsNullOrEmpty(f.face) || f.face == "Floor")
                    .Select(f => new Rect(f.center.x - f.size.x * 0.5f, f.center.z - f.size.z * 0.5f, f.size.x, f.size.z)).ToList();
                bool OnIce(Vector2 p) => ice.Any(r => r.Contains(p));

                // Courtyard lamp pools and an asymmetric worn handling area, without light over the full yard.
                // The cold strip stays mechanically legible; these marks are only on the walkable snow beside it.
                void LampPool(string name, Vector3 pos, float range, float intensity)
                {
                    var light = new GameObject(name).AddComponent<Light>();
                    light.transform.SetParent(Group(), false);
                    light.transform.localPosition = pos;
                    light.type = LightType.Point;
                    light.color = Hex("#FFCA92");
                    light.range = range;
                    light.intensity = intensity;
                    light.shadows = LightShadows.None;
                }
                if (room.roomId == "Room_COURT")
                {
                    // The stone lanterns' own pools come from SnowInnActLook (night only, every lantern; review v2 §2-4,
                    // merged 2026-12-10): a static pool here doubled the SE lantern at night.
                    LampPool("CourtyardStandingGatePool", new Vector3(3.1f, 0.34f, -5.9f), 2.6f, 0.46f);
                    LampPool("PineRoomThresholdPool", new Vector3(-7.9f, 0.42f, -8.9f), 2.8f, 0.60f);
                    // Split tread marks on the snow flank the launch spur; the east-west ice stays clean.
                    for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < 9; k++)
                    {
                        Vector2 p = new Vector2(-8f + side * (1.30f + .07f * R()), -8.85f + .32f * k);
                        string id = $"CourtyardFreightTread_{side}_{k}";
                        n += Patch(Group(), id, k % 3 == 0 ? thin : packed,
                            Blob(p.x, p.y, .12f + .04f * R(), R, 1.55f, .06f), .004f);
                        drape.Add(Group().Find(id));
                    }
                    string recovery = "CourtyardFreightWestFooting";
                    n += Patch(Group(), recovery, thin, Blob(-9.37f, -5.01f, .27f, R, 1.25f, .02f), .027f);
                    // Unlike the other marks, this one sits ON the glazed lane to mark the short side-push stance.
                    // The ice's original renderer is still visible under the transparent worn patch.
                    // A timber rub rail caps the existing stone kerb, not a new obstruction on the ice.
                    FixtureLayout kerb = room.fixtures.First(f => f.id == "Kerb_COURT_N");
                    Material cap = Lit("FreightRubWood", Hex("#785B47"), .28f);
                    for (int k = 0; k < 3; k++)
                    {
                        Part($"CourtyardRubRail_{k}", Group(),
                            new Vector3(kerb.center.x - 5.12f + k * .77f, kerb.center.y + kerb.size.y * .5f + .022f, kerb.center.z),
                            new Vector3(.72f, .048f, .20f), cap);
                        n++;
                    }
                }
                if (room.roomId == "Room_YARD" && ctx.Level.levelId == "Level_C6_SnowInn")
                {
                    n += YardSnow(Group(), room, ice.Single());
                    // Preserve the RNG sequence for all subsequent thresholds and rooms.
                    // The replaced 13 blobs each drew one radius and 14 outline samples.
                    for (int i = 0; i < 13 * 15; ++i) R();
                }
                else if (room.roomId == "Room_YARD")
                {
                    // (the SE stone lantern's pool: SnowInnActLook, night only - see COURT above)
                    // A worn walking line from the entry toward the covered gate, not a second ice line.
                    for (int k = 0; k < 13; k++)
                    {
                        Vector2 p = new Vector2(0.9f + Mathf.Sin(k * 0.25f) * 0.33f, -8.5f + 0.42f * k);
                        if (OnIce(p)) continue;
                        string id = $"SnowYardTravel{k}";
                        n += Patch(Group(), id, packed, Blob(p.x, p.y, 0.34f + 0.09f * R(), R, 1.45f, .04f),
                            0.004f + k * 0.0002f);
                        drape.Add(Group().Find(id));
                    }
                }

                // 2. trodden thin snow under every ground-level door (wall doors and standing-door faces)
                foreach (DoorLayout door in room.DoorsAndFaces())
                {
                    if (door.IsHatch || door.elevation > 0.05f) continue;
                    Transform socket = sockets.Find(door.socketId);
                    if (socket == null) continue;
                    Vector2 At(float x, float into)   // socket space (x across, into the room = -z) to room xz
                    {
                        Vector3 w = socket.TransformPoint(new Vector3(x, 0f, -into));
                        Vector3 l = geometry.InverseTransformPoint(w);
                        return new Vector2(l.x, l.z);
                    }
                    if (OnIce(At(0f, 0.6f))) continue;   // the ice strip owns that threshold
                    float wHalf = door.width * 0.5f;
                    // overlapping soft blobs, not one outline: where they overlap (the line everyone walks) the snow
                    // reads darkest; the edge wanders. Thin (ground showing) right under the sill, packed further out.
                    for (int k = 0; k < 7; k++)
                    {
                        float x = Mathf.Lerp(-wHalf * 0.7f, wHalf * 0.7f, k / 6f) + (R() - 0.5f) * 0.15f;
                        Vector2 c = At(x, 0.18f + R() * 0.22f);
                        string id = $"SnowThin_{door.socketId}_{k}";
                        n += Patch(Group(), id, thin, Blob(c.x, c.y, 0.2f + R() * 0.1f, R), 0.004f);
                        drape.Add(Group().Find(id));
                    }
                    float reach = 1.6f + R() * 0.6f;
                    for (int k = 0; k < 12; k++)
                    {
                        float t = (k + R() * 0.6f) / 12f;                       // along the walked line
                        float spread = Mathf.Lerp(wHalf * 0.75f, wHalf * 0.3f, t);
                        Vector2 c = At((R() - 0.5f) * 2f * spread, 0.2f + t * reach);
                        string id = $"SnowPacked_{door.socketId}_{k}";
                        n += Patch(Group(), id, packed, Blob(c.x, c.y, Mathf.Lerp(0.5f, 0.3f, t) * (0.8f + 0.4f * R()), R, 1f + R() * 0.4f, R() * Mathf.PI), 0.0025f + k * 0.0002f);
                        drape.Add(Group().Find(id));
                    }
                }

                // 3. melt rings at the standing-door posts, and the post wet a hand high
                foreach (Renderer post in geometry.GetComponentsInChildren<Renderer>(true)
                             .Where(r => r.name.StartsWith("DoorFrame_") && (r.name.EndsWith("_JambL") || r.name.EndsWith("_JambR"))
                                         && room.standingDoors.Any(sd => r.name.Contains(sd.front?.socketId ?? "\0") || r.name.Contains(sd.back?.socketId ?? "\0"))))
                {
                    Bounds b = post.bounds;
                    Vector3 foot = geometry.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                    if (foot.y > 0.1f) continue;
                    if (OnIce(new Vector2(foot.x, foot.z))) continue;
                    float r0 = Mathf.Max(b.extents.x, b.extents.z);
                    n += Patch(Group(), $"SnowMelt_{post.name}", melt,
                        Blob(foot.x, foot.z, r0 + 0.16f + R() * 0.06f, R, 1.25f, R() * Mathf.PI), 0.006f);
                    drape.Add(Group().Find($"SnowMelt_{post.name}"));
                    var sleeve = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(sleeve.GetComponent<Collider>());
                    sleeve.name = $"PostWet_{post.name}";
                    sleeve.transform.SetParent(Group(), false);
                    sleeve.transform.position = new Vector3(b.center.x, b.min.y + 0.09f, b.center.z);
                    sleeve.transform.rotation = post.transform.rotation;
                    Vector3 ls = post.transform.lossyScale;
                    sleeve.transform.localScale = new Vector3(Mathf.Abs(ls.x) + 0.008f, 0.18f, Mathf.Abs(ls.z) + 0.008f);
                    var sr = sleeve.GetComponent<Renderer>();
                    sr.sharedMaterial = wetWood;
                    sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    n++;
                }
                Drape(drape.Where(t => t != null).ToList(), root);
            }
            Debug.Log($"[SnowInnLevelStyle] {ctx.Level.levelId}: junction wear, {n} parts");
            return n;
        }

        // Two flat patches follow the cut in SM_YD_YardGround. No transparent pass over the ice.
        static int YardSnow(Transform parent, RoomLayout room, Rect ice)
        {
            float hx = room.size.x * .5f, hz = room.size.z * .5f;
            var corner = room.fixtures.First(f => f.id == "Dressing_E1_YardSoutheast").center;
            int Slab(string side, float lo, float hi, Vector4 lanterns)
            {
                Material m = GreyboxLevelStyle.GetOrCreateShaderMaterial(MaterialPrefix + "YardSnow" + side, "NullSpace/Inn/YardSnow");
                m.SetVector("_HalfSize", new Vector4(hx, hz, 0, 0));
                m.SetVector("_Lanterns", lanterns);
                m.SetVector("_Corner", new Vector4(corner.x, corner.z, 0, 0));
                m.SetTexture("_Detail", UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesFolder + "/TEX_SnowInn_Detail.png"));
                UnityEditor.EditorUtility.SetDirty(m);
                var edge = new List<Vector2> { new(-hx, lo), new(hx, lo), new(hx, hi), new(-hx, hi) };
                return Patch(parent, "YardSnow" + side, m, (edge, null), .002f);
            }
            // Lantern positions in SnowInnOpening/build_yard.py, in room metres.
            return Slab("South", -hz, ice.yMin - .01f, new Vector4(-4.72f, -1.5f, 4.10f, -1.91f))
                 + Slab("North", ice.yMax + .01f, hz, new Vector4(-5.54f, 6.76f, 6.38f, 6.87f));
        }

        /// <summary>Lays flat patches onto the snow the player actually sees (the exterior's snow meshes stand above the
        /// room floor plane): temporary mesh colliders on every enabled snow renderer near the room, a ray down through
        /// each patch vertex, 6 mm above the hit. The colliders are removed again (presentation adds no collider).</summary>
        static void Drape(List<Transform> patches, Transform room)
        {
            if (patches.Count == 0) return;
            var area = new Bounds(patches[0].GetComponent<Renderer>().bounds.center, Vector3.zero);
            foreach (Transform p in patches) area.Encapsulate(p.GetComponent<Renderer>().bounds);
            area.Expand(new Vector3(1f, 1f, 1f));
            var temp = new List<MeshCollider>();
            try
            {
                foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    // any opaque surface the patches lie on (compiled deck boards, snow slabs, art parts); not the
                    // patches themselves, nothing transparent, nothing that already has a collider
                    if (!r.enabled || patches.Contains(r.transform) || !r.bounds.Intersects(area)
                        || r.sharedMaterials.Any(m => m == null || m.renderQueue >= 2500)
                        || !r.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null
                        || mf.sharedMesh.vertexCount > 80000 || r.bounds.size.x > 40f || r.bounds.size.z > 40f   // not the skyline
                        || r.GetComponent<Collider>() != null) continue;
                    var mc = r.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    temp.Add(mc);
                }
                if (temp.Count == 0) return;   // (no SyncTransforms: a new collider registers at its pose; a sync would
                                               //  also refresh other colliders' bounds and trip the collider-contract check)
                foreach (Transform p in patches)
                {
                    Mesh mesh = p.GetComponent<MeshFilter>().sharedMesh;
                    Vector3[] v = mesh.vertices;
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3 w = p.TransformPoint(v[i]);
                        float best = float.NegativeInfinity;
                        // the highest upward-facing surface within a hand of the patch's plane (not a curb or a footing)
                        foreach (RaycastHit h in Physics.RaycastAll(w + Vector3.up * 0.12f, Vector3.down, 0.4f))
                            if (h.collider is MeshCollider mc && temp.Contains(mc) && h.normal.y > 0.7f) best = Mathf.Max(best, h.point.y);
                        if (best > float.NegativeInfinity) v[i] = p.InverseTransformPoint(new Vector3(w.x, best + 0.006f, w.z));
                    }
                    mesh.vertices = v;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                }
            }
            finally
            {
                foreach (MeshCollider mc in temp) Object.DestroyImmediate(mc);
            }
        }
    }
}
