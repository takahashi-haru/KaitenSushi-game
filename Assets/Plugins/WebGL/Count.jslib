// 遊ばれた回数を数えるための合図。
// 専用サイトでは index.html の sushiCount が数える。
// unityroom では index.html を使えないので、ここで同じものを用意して、専用サイトへ送る。
// 送るのは「開いた・始めた・終わった」、難しさ、秒数、初めてかどうかだけ（名前や、人を見分ける番号は送らない）。
// それ以外の場所では、何もしない。
mergeInto(LibraryManager.library, {
  SushiCount: function (kind, mode, result, seconds) {
    try {
      var name = UTF8ToString(kind);
      if (!window.sushiCount && location.hostname === "87664.play.unityroom.com") {
        var box = {}, server = "https://taberaretetamaruka.pages.dev/api/count";
        try { box = window.localStorage; } catch (e) { }
        window.sushiCount = function (kind, mode, result, seconds) {
          try {
            var today = new Date(Date.now() + 9 * 3600000).toISOString().slice(0, 10);   // 日本の日付
            var last = box["sushiDay_" + kind];
            try { box["sushiDay_" + kind] = today; } catch (e) { }
            var body = JSON.stringify({ kind: kind, mode: mode, result: result, seconds: seconds, first: !last, today: last !== today });
            if (!navigator.sendBeacon || !navigator.sendBeacon(server, body))
              fetch(server, { method: "POST", body: body, mode: "no-cors", keepalive: true }).catch(function () { });
          } catch (e) { }   // 数えられなくても、ゲームは止めない
        };
        window.sushiCount("open", 0, "", 0);
      }
      // ready は「ゲームの準備ができた」の合図。数える用意をするだけ
      if (window.sushiCount && name !== "ready") window.sushiCount(name, mode, UTF8ToString(result), seconds);
    } catch (e) { }
  }
});
