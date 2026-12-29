// unityroom などの、こちらで作った index.html を使えないサイトでも、同じように遊べるようにページを整える。
mergeInto(LibraryManager.library, {
  // 音を出すかどうかをスマホに伝える。
  // 「playback」にすると、iPhone がマナーモードでも動画と同じように音が出る。
  // ゲームの音を「なし」にしたら「ambient」に戻す（スマホで聞いている音楽を止めないため）
  SushiAudioSession: function (on) {
    try { if (navigator.audioSession) navigator.audioSession.type = on ? "playback" : "ambient"; } catch (e) { }
  },

  // ブラウザの音の仕組みが起きているか。はじめて画面をさわるまでは、眠っていて音が出ない
  SushiAudioAwake__deps: ["$WEBAudio"],
  SushiAudioAwake: function () {
    var c = WEBAudio.audioContext;
    return !c || c.state === "running" ? 1 : 0;
  },

  SushiPageSetup__deps: ["$WEBAudio"],
  SushiPageSetup: function () {
    // iPhone は、指を離したときにしか音を始めさせてくれない（Unity は触れたときに始めようとする）。
    // ほかのアプリから戻って音が止まったときも、次に触れば鳴るようにする
    ["touchend", "pointerup", "click", "keydown"].forEach(function (name) {
      window.addEventListener(name, function () {
        var c = WEBAudio.audioContext;
        if (c && c.state !== "running" && c.state !== "closed") c.resume().catch(function () { });
      }, true);
    });

    // 画面の細かさ。スマホで粗くならないようにしつつ（unityroom はスマホだと 1 倍にするため）、
    // 大きな窓では、描く点の数が 1920×1080 くらいを超えないようにする（超えると重くなる）
    var fit = function () {
      var area = Math.max(1, window.innerWidth * window.innerHeight);
      Module.devicePixelRatio = Math.max(0.5, Math.min(window.devicePixelRatio || 1, 2, Math.sqrt(1920 * 1080 / area)));
    };
    fit();
    window.addEventListener("resize", fit);

    // 指をすべらせたときに、ページが動いたり拡大されたりしないようにする
    var canvas = Module.canvas;
    if (canvas) canvas.style.touchAction = "none";
    ["touchmove", "gesturestart", "dblclick"].forEach(function (name) {
      document.addEventListener(name, function (e) { e.preventDefault(); }, { passive: false });
    });
    var style = document.createElement("style");
    style.textContent = "html,body{overscroll-behavior:none;-webkit-user-select:none;user-select:none;-webkit-touch-callout:none}";
    document.head.appendChild(style);

    // X の投稿画面を開くのをブラウザに止められたときに出すリンク
    if (!window.sushiShowLink) window.sushiShowLink = function (address) {
      var link = document.createElement("a");
      link.href = address;
      link.target = "_blank";
      link.rel = "noopener";
      link.textContent = "ここを押すと X が開きます";
      link.style.cssText = "position:fixed;left:50%;bottom:12px;transform:translateX(-50%);z-index:3;background:#fff;color:#111;"
        + "padding:12px 22px;border-radius:12px;font:bold 16px/1.4 sans-serif;text-decoration:none";
      link.onclick = function () { link.remove(); };
      document.body.appendChild(link);
      setTimeout(function () { link.remove(); }, 8000);
    };
  }
});
