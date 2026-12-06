using UnityEditor;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Import settings for the Blender art kit (Tools/Blender/build_kit.py → Art/Models/*.fbx): metres 1:1, no
    /// materials, no lightmap UVs, no animation / rig / cameras / lights, authored flat normals kept, readable (the art
    /// style copies module vertices into per-part meshes at generation time).
    /// </summary>
    public sealed class ModuleImportPostprocessor : AssetPostprocessor
    {
        public const string ModelsFolder = "Assets/_Project/Art/Models/";
        /// <summary>Hand-made parts (ArtParts.cs): several meshes per file and named material slots, which the
        /// generator maps to the level style's materials. Materials are imported (embedded, never extracted) only so
        /// the slot names and authored colours survive; no renderer keeps them.</summary>
        public const string PartsFolder = ModelsFolder + "Parts/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelsFolder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true; // vertices carry the final Unity-space positions
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.generateSecondaryUV = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.weldVertices = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = false;
            importer.optimizeMeshVertices = false;
            importer.isReadable = true;
            importer.addCollider = false;
            if (assetPath.StartsWith(PartsFolder))
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                // Opt-in art receiver / occluder geometry is used by the editor's lightmap unwrap.
                importer.isReadable = System.IO.Path.GetFileName(assetPath).StartsWith("SM_Bake_", System.StringComparison.Ordinal);
            }
        }
    }
}
