using UnityEngine;

// ▶ を押すと自動でゲームを組み立てる（シーンは空でよい）。
public static class Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run()
    {
        if (Object.FindAnyObjectByType<SushiGame>() != null) return;
        SushiGame.PreparePage();
        // 画面の書き換えに合わせて描く（ずれるとカクついて、操作も遅れて感じる）
        if (Application.platform == RuntimePlatform.WebGLPlayer) Application.targetFrameRate = -1;
        else
        {
            QualitySettings.vSyncCount = Screen.currentResolution.refreshRateRatio.value > 100 ? 2 : 1;
            Application.targetFrameRate = 60;
            QualitySettings.maxQueuedFrames = 1;   // 描く前の絵をためない（押してから画面に出るまでを短くする）
        }
        var game = new GameObject("SushiGame").AddComponent<SushiGame>();
        game.Build();
        AutoQuality.Attach(game);
        Perf.Attach(game);
    }
}
