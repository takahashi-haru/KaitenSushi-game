using UnityEditor;

// お寿司のモデルは、ゲームの中で部品をまとめるので、形のデータを読めるようにして取りこむ。
public class SushiModelImport : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Resources/Sushi/")) return;
        var model = (ModelImporter)assetImporter;
        model.isReadable = true;
        model.meshCompression = ModelImporterMeshCompression.Medium;   // ブラウザ版の読みこみを速くする
    }

    public override uint GetVersion() => 2;
}
