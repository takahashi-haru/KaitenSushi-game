using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 材質・画面効果・シーンの準備と、Mac アプリの書き出し。
public static class SushiSetup
{
    const string Scene = "Assets/Scenes/Main.unity";

    [MenuItem("Sushi/1 準備する")]
    public static void Setup()
    {
        Directory.CreateDirectory("Assets/Resources");
        SaveMaterial("BaseLit", "Universal Render Pipeline/Lit", m => { });
        SaveMaterial("BaseGlow", "Universal Render Pipeline/Lit", m =>
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        });
        SaveMaterial("BaseFood", "Universal Render Pipeline/Lit", m =>
        {
            m.EnableKeyword("_EMISSION");
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_BumpMap", SaveFlatBump());
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        });
        SaveMaterial("BaseFade", "Universal Render Pipeline/Unlit", m =>
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("SHADOWCASTER", false);
            m.renderQueue = (int)RenderQueue.Transparent;
        });
        SavePost();

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        pipeline.msaaSampleCount = 4;
        pipeline.shadowDistance = 34f;
        pipeline.mainLightShadowmapResolution = 2048;
        EditorUtility.SetDirty(pipeline);

        EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene), Scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        PlayerSettings.productName = "KaitenSushi";
        PlayerSettings.companyName = "KaitenSushi";
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        AssetDatabase.SaveAssets();
    }

    static void SaveMaterial(string name, string shader, System.Action<Material> set)
    {
        string path = "Assets/Resources/" + name + ".mat";
        AssetDatabase.DeleteAsset(path);
        var m = new Material(Shader.Find(shader));
        set(m);
        AssetDatabase.CreateAsset(m, path);
    }

    static Texture2D SaveFlatBump()
    {
        const string path = "Assets/Resources/FlatBump.asset";
        AssetDatabase.DeleteAsset(path);
        var t = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
        var px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0.5f, 0.5f, 1f, 1f);
        t.SetPixels(px);
        t.Apply();
        AssetDatabase.CreateAsset(t, path);
        return t;
    }

    // 光のにじみ・色の調整・ふちの暗さ・奥のぼかし
    static void SavePost()
    {
        const string path = "Assets/Resources/Post.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = Add<Bloom>(profile);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.4f);
        bloom.scatter.Override(0.65f);
        Add<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
        var color = Add<ColorAdjustments>(profile);
        color.postExposure.Override(0.32f);
        color.contrast.Override(12f);
        color.saturation.Override(12f);
        var vignette = Add<Vignette>(profile);
        vignette.intensity.Override(0.3f);
        vignette.smoothness.Override(0.45f);
        var dof = Add<DepthOfField>(profile);
        dof.mode.Override(DepthOfFieldMode.Gaussian);
        dof.gaussianStart.Override(17f);
        dof.gaussianEnd.Override(34f);
        dof.gaussianMaxRadius.Override(1.2f);
        dof.highQualitySampling.Override(true);
        EditorUtility.SetDirty(profile);
    }

    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var c = profile.Add<T>();
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    // ブラウザ版（Builds/Web フォルダ）。itch.io などに、中身をまとめて zip にして上げる
    [MenuItem("Sushi/3 ブラウザ版を書き出す")]
    public static void BuildWeb() => WriteWeb("Builds/Web", true);

    // unityroom 用（Builds/unityroom フォルダ）。Build の中の4つのファイルを、投稿画面で選ぶ
    [MenuItem("Sushi/4 unityroom 用を書き出す")]
    public static void BuildUnityroom() => WriteWeb("Builds/unityroom", false);

    // 両方を続けて書き出す
    public static void BuildWebAll()
    {
        BuildUnityroom();
        BuildWeb();
    }

    // fallback：どのサーバーに置いても動く形（.unityweb）にするか。unityroom は .gz の形で上げるので、使わない
    static void WriteWeb(string folder, bool fallback)
    {
        // ブラウザ版はスマホ向けの画質設定を使う。ぼやけないように少しだけ上げる
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
        pipeline.renderScale = 1f;
        pipeline.msaaSampleCount = 2;
        pipeline.shadowDistance = 34f;
        EditorUtility.SetDirty(pipeline);

        PlayerSettings.WebGL.template = "PROJECT:Sushi";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = fallback;
        PlayerSettings.WebGL.dataCaching = true;
        // 早く始められるように、使っていないコードを削って、読みこむ量を小さくする
        var web = UnityEditor.Build.NamedBuildTarget.WebGL;
        PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.High);
        PlayerSettings.SetIl2CppCodeGeneration(web, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
        Debug.Log("[Sushi] code optimization was " + UnityEditor.WebGL.UserBuildSettings.codeOptimization);
        UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSizeLTO;
        // Unity のロゴの画面は出さない（その分、2秒ほど早く始まる）
        PlayerSettings.SplashScreen.show = false;
        AssetDatabase.SaveAssets();

        // 投稿に使うファイルを途中で壊さないように、別の場所へ書き出して試すとき用
        folder = (System.Environment.GetEnvironmentVariable("SUSHI_OUT") ?? "Builds") + folder.Substring("Builds".Length);
        // ランキングの合言葉は、unityroom 用に書き出す間だけ入れる（GitHub にも専用サイトにも出さない）
        const string secret = ".secret/unityroom_key.txt", inside = "Assets/Resources/RankingKey.txt";
        AssetDatabase.DeleteAsset(inside);
        if (!fallback)
        {
            if (!System.IO.File.Exists(secret)) throw new System.IO.FileNotFoundException("ランキングの合言葉がありません", secret);
            System.IO.File.Copy(secret, inside, true);
            AssetDatabase.ImportAsset(inside);
        }
        UnityEditor.Build.Reporting.BuildReport report;
        try { report = BuildPipeline.BuildPlayer(new[] { Scene }, folder, BuildTarget.WebGL, BuildOptions.None); }
        finally { AssetDatabase.DeleteAsset(inside); }
        Debug.Log("[Sushi] web build " + folder + " " + report.summary.result + " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }

    [MenuItem("Sushi/2 Mac アプリを書き出す")]
    public static void Build()
    {
        var report = BuildPipeline.BuildPlayer(new[] { Scene }, (System.Environment.GetEnvironmentVariable("SUSHI_OUT") ?? "Builds") + "/KaitenSushi.app", BuildTarget.StandaloneOSX, BuildOptions.None);
        Debug.Log("[Sushi] build " + report.summary.result + " errors=" + report.summary.totalErrors);
        if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }
}
