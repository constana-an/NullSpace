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
        }
    }
}
