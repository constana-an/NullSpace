using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Playtests;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    // Only mesh and material references cross from the M9 review scene into the campaign.
    // The pivots below are in Unity metres, not the FBX object's local space.
    internal sealed class C8ArtLibrary
    {
        const string Root = "Assets/_Project/Art/Garden";
        readonly Dictionary<string,Material> surfaces = new();
        readonly Dictionary<(string group,bool split),Transform> models = new();
        readonly Transform staging;
        readonly GardenM1.Piece[] catalogue, parts;

        public C8ArtLibrary()
        {
            staging = new GameObject("C8 import").transform;
            catalogue = Read("M9/GardenM9");
            parts = Read("P5/P5");
        }

        static GardenM1.Piece[] Read(string path) =>
            JsonUtility.FromJson<GardenM1.Data>(File.ReadAllText(Root+path+".json")).geometry;

        public void Finish() => Object.DestroyImmediate(staging.gameObject);

        public Material Surface(string tone)
        {
            // The M8 review materials keep their authored studio lighting.
            if (tone=="paint") tone="GardenInk";
            if (tone=="needle") tone="PineInk";
            if (tone=="mountain") tone="Cliff";
            if (surfaces.TryGetValue(tone,out var m)) return m;
            string version = tone switch {
                "Limewash" => "M9",
                "haze" or "mirror" or "cloud" or "inkstone" or "cascade" => "M8",
                "silk" or "lacquer" or "lakelet" => "M5",
                "blue" or "paper" or "amber" or "luna" or "jadeleaf" or "karst" or "rib" => "M4",
                "MorningSky" or "PineInk" or "GardenInk" or "ContactShade" or "Ripples" or "NightPlaster" or "Cliff" or "CloudBank" or "Shallows" or "Cascade" or "Twilight" or "LandscapeScreen" or "BridgeBay" or "GardenCraft" or "LampCourt" or "HallPaper" => "P5",
                _ => "M2"
            };
            var path = Root+version+"/"+tone+".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m || !m.shader || ShaderUtil.ShaderHasError(m.shader)) throw new InvalidDataException(path);
            surfaces.Add(tone,m);
            return m;
        }

        Transform Load(string group, bool split)
        {
            if (models.TryGetValue((group,split),out var result)) return result;
            string file = (split ? new[]{"P5"} : new[]{"M9","M8","M7","M6"})
                .Select(version => Root+version+"/"+group+".fbx").First(File.Exists);
            var importer = (ModelImporter)AssetImporter.GetAtPath(file);
            if (!importer.bakeAxisConversion || importer.generateSecondaryUV || !importer.preserveHierarchy ||
                importer.materialImportMode!=ModelImporterMaterialImportMode.None || importer.addCollider)
                throw new InvalidDataException("C8 model import settings: "+file);
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file),staging,false).transform;
            var items = model.GetComponentsInChildren<MeshRenderer>().ToDictionary(r=>r.name);
            var rows = (split ? parts : catalogue).Where(e=>e.group==group).ToArray();
            float Error() => rows.Max(e=>Vector3.Distance(items[e.name].bounds.center,
                new Vector3(e.center[0],e.center[1],e.center[2])));
            if (Error()>.015f) model.Rotate(0,180,0,Space.World);
            if (items.Count!=rows.Length || Error()>.015f) throw new InvalidDataException(file+" scale/axes");
            foreach (var e in rows)
            {
                var r = items[e.name];
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                if (mesh.subMeshCount!=1 || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0) ||
                    !mesh.HasVertexAttribute(VertexAttribute.Tangent) ||
                    !mesh.HasVertexAttribute(e.tone=="paint" ? VertexAttribute.Color : VertexAttribute.TexCoord1))
                    throw new InvalidDataException("C8 mesh channels: "+e.name);
                r.sharedMaterial = Surface(e.tone switch {
                    "paper" when group=="Glow" => "HallPaper",
                    "wall" when group=="Bamboo" => "Limewash",
                    "jade" when e.name.Contains("SouthRange") || group=="Stone" => "mountain",
                    "karst" when group=="Stone" => "mountain",
                    _ => e.tone
                });
            }
            models.Add((group,split),model);
            return model;
        }

        // Authoring batches have a common origin. Rebuild the path to each mesh so that
        // no neighbouring mesh, animation, physics component or stale GI index is copied.
        public Transform Place(Transform parent, string group, Vector3 at, Vector3 pivot=default,
            Vector3 scale=default, float yaw=0, Func<string,bool> select=null, bool split=false, bool vista=false)
        {
            var source = Load(group,split);
            var anchor = new GameObject(group).transform;
            anchor.SetParent(parent,false);
            anchor.SetLocalPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            anchor.localScale = scale==default ? Vector3.one : scale;
            foreach (var r in source.GetComponentsInChildren<MeshRenderer>())
            {
                if (select!=null && !select(r.name)) continue;
                var node = new GameObject(r.name).transform;
                node.SetParent(anchor,false);
                node.SetLocalPositionAndRotation(r.transform.position-pivot,r.transform.rotation);
                node.localScale = r.transform.lossyScale;
                node.gameObject.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                var visual = node.gameObject.AddComponent<MeshRenderer>();
                visual.sharedMaterial = r.sharedMaterial;
                if (vista)
                {
                    node.gameObject.layer = 1; // TransparentFX, omitted from framing cameras.
                    // Only the solid, always-present roof skin casts a shadow.
                    // Never depend on the camera's choice of ornamental LOD.
                    bool cover=group=="Roof" && r.name.EndsWith("_tile_0");
                    bool foliage=group is "Bamboo" or "Willow" or "Plum" or "Grass";
                    visual.shadowCastingMode = cover || foliage
                        ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                }
            }
            // Keep the roof and supporting beams at every distance. The painted tile
            // relief alone has 18k faces per bay. Only the fine layers need LOD.
            if (split && vista && group=="Roof")
            {
                var detail=anchor.GetComponentsInChildren<MeshRenderer>()
                    .Where(r=>r.name.EndsWith("_paint_4") || r.name.EndsWith("_tile_2") ||
                              r.name.EndsWith("_timber_3")).ToArray();
                var trim=detail.Where(r=>!r.name.EndsWith("_paint_4")).ToArray();
                if (detail.Length>0)
                {
                    var lod=anchor.gameObject.AddComponent<LODGroup>();
                    lod.SetLODs(detail.Length==trim.Length
                        ? new[]{new LOD(.13f,trim)}
                        : new[]{new LOD(.42f,detail),new LOD(.13f,trim)});
                    lod.RecalculateBounds();
                    // Long galleries stretch one bay across several spans. Measure
                    // the detail against the roof depth, not its full ridge length.
                    var scale3=anchor.lossyScale;
                    lod.size*=Mathf.Min(1,1.4f*scale3.z/Mathf.Max(scale3.x,scale3.z));
                }
            }
            if (split && vista && group=="Grass")
            {
                var lod=anchor.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.068f,anchor.GetComponentsInChildren<MeshRenderer>())});
                lod.RecalculateBounds();
            }
            if (anchor.childCount==0) throw new InvalidDataException("Empty C8 selection "+group);
            return anchor;
        }
    }
}
