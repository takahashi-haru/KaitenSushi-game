using UnityEditor;

// Blender で作った 3D モデルを読みこむときの設定（材質はゲーム側で付ける）。
public class SushiImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Resources/Sushi/")) return;
        var importer = (ModelImporter)assetImporter;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.importAnimation = false;
        importer.importCameras = false;
        importer.importLights = false;
    }
}
