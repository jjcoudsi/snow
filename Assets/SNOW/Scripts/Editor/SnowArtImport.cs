// PROTOTYPE - NOT FOR PRODUCTION
// Import settings for the Blender-made models in Assets/SNOW/Resources/Art (see Tools/Blender):
// static meshes only, hierarchy and material names kept (SnowArt.cs rebuilds materials from them).
using UnityEditor;

namespace Snow.EditorTools
{
  public class SnowArtImport : AssetPostprocessor
  {
    void OnPreprocessModel()
    {
      if (!assetPath.Replace('\\', '/').StartsWith("Assets/SNOW/Resources/Art/")) return;
      var mi = (ModelImporter)assetImporter;
      mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = false;
      mi.importCameras = false; mi.importLights = false; mi.importVisibility = false; mi.importBlendShapes = false;
      mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
      mi.addCollider = false; mi.isReadable = false; mi.preserveHierarchy = true;
      mi.importTangents = ModelImporterTangents.None;
      mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
    }
  }
}
