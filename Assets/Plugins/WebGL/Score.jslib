// unityroom のスコアランキングへ、生き残った秒数を送る。
// 決まりは unityroom 公式のライブラリ（MIT）と同じ：送る内容に、合言葉で作った印（HMAC-SHA256）を付ける。
// 名前は送らない（だれの記録かは、unityroom のほうで決まる）。unityroom にログインしている人だけが入れる。
mergeInto(LibraryManager.library, {
  SushiSendScore: function (board, score, key) {
    var path = "/gameplay_api/v1/scoreboards/" + board + "/scores";
    var value = UTF8ToString(score), secret = UTF8ToString(key).trim();
    window.sushiScoreState = 1;   // 1 送っている / 2 送れた / 3 送れなかった / 4 ログインしていない
    var turn = window.sushiScoreTurn = (window.sushiScoreTurn || 0) + 1;
    function done(state) { if (turn === window.sushiScoreTurn) window.sushiScoreState = state; }
    function send(left) {
      var time = Math.floor(Date.now() / 1000).toString(), text = new TextEncoder();
      var raw = Uint8Array.from(atob(secret), function (c) { return c.charCodeAt(0); });
      return crypto.subtle.importKey("raw", raw, { name: "HMAC", hash: "SHA-256" }, false, ["sign"])
        .then(function (k) { return crypto.subtle.sign("HMAC", k, text.encode("POST\n" + path + "\n" + time + "\n" + value)); })
        .then(function (sign) {
          var hex = Array.from(new Uint8Array(sign)).map(function (b) { return b.toString(16).padStart(2, "0"); }).join("");
          return fetch(path, { method: "POST", body: new URLSearchParams({ score: value }), headers: { "X-Unityroom-Signature": hex, "X-Unityroom-Timestamp": time } });
        })
        .then(function (r) { 
          if (r.status === 401) return r.text().then(function (t) {
            if (t.indexOf("login_required") < 0) throw new Error(401);
            done(4);
          });
          if (!r.ok) throw new Error(r.status);
          done(2);
        })
        // つながりにくいときは、6秒待ってもう1回だけ送る
        .catch(function () { if (left > 0) setTimeout(function () { send(left - 1); }, 6000); else done(3); });
    }
    try { send(1); } catch (e) { done(3); }   // 送れなくても、ゲームは止めない
  },
  SushiScoreState: function () { return window.sushiScoreState || 0; }
});
