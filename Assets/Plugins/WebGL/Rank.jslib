// 高級のみんなのランキング（専用サイトと unityroom の両方）。記録を送り、名前の入力と順位表をゲームの上に出す。
// ゲームの中の文字ではなくページの部品で作るので、スマホのキーボードも、日本語の名前も使える。
// 受け取る側は site/functions/api/rank.js。
// 送るもの：生き残った秒数、本人が入れた名前、同じブラウザかを見分けるための、でたらめに作った番号だけ。
mergeInto(LibraryManager.library, {
  $SushiRank: {
    server: null,        // 送り先。null なら、ランキングは使えない
    me: "", box: {},
    turn: 0,             // 何回目の開店か（前の回の返事が遅れて届いても、今の回に混ぜない）
    next: null, ticket: null,   // 次の回の券と、今の回の券
    state: 0,            // 0 なし / 1 送っている / 2 送れた / 3 送れなかった
    id: 0, place: 0, better: false,
    panel: null,

    ready: function () {
      if (SushiRank.server !== null) return SushiRank.server !== "";
      var host = location.hostname, site = "taberaretetamaruka.pages.dev";
      var mine = host === site || host.slice(-site.length - 1) === "." + site || host === "localhost" || host === "127.0.0.1";
      SushiRank.server = mine ? "/api/rank" : host === "87664.play.unityroom.com" ? "https://" + site + "/api/rank" : "";
      if (!SushiRank.server) return false;
      try { SushiRank.box = window.localStorage; SushiRank.me = SushiRank.box.sushiPlayer || ""; } catch (e) { SushiRank.box = {}; }
      if (!/^[0-9a-f]{32}$/.test(SushiRank.me)) {
        SushiRank.me = Array.from(crypto.getRandomValues(new Uint8Array(16))).map(function (b) { return b.toString(16).padStart(2, "0"); }).join("");
        SushiRank.keep("sushiPlayer", SushiRank.me);
      }
      return true;
    },
    keep: function (key, value) {
      try { if (value === null) delete SushiRank.box[key]; else SushiRank.box[key] = value; } catch (e) { }
    },

    // 送って、返事を受け取る。つながらないときは、間を空けて left 回まで送り直す
    call: function (data, left) {
      data.me = SushiRank.me;
      return fetch(SushiRank.server, { method: "POST", body: JSON.stringify(data) }).then(function (r) {
        if (r.status >= 500) throw new Error(r.status);
        return r.json().then(function (d) { d.status = r.status; return d; });
      }).catch(function (e) {
        if (!left) throw e;
        return new Promise(function (done) { setTimeout(done, 2500); }).then(function () { return SushiRank.call(data, left - 1); });
      });
    },
    ask: function () {
      return SushiRank.call({ act: "start" }, 2).then(function (d) { return d.token || null; }, function () { return null; });
    },

    // 前に送れなかった記録があれば、送り直す
    resend: function () {
      var wait = null;
      try { wait = JSON.parse(SushiRank.box.sushiRankWait || "null"); } catch (e) { }
      if (!wait) return Promise.resolve();
      return SushiRank.call({ act: "add", token: wait.token, ms: wait.ms, name: wait.name }, 0)
        .then(function (d) {
          SushiRank.keep("sushiRankWait", null);
          // 今の回の記録が、送り直しでやっと届いた
          if (d.id && SushiRank.state === 3 && wait.token === SushiRank.ticket) { SushiRank.took(d); return true; }
        }, function () { });
    },

    prepare: function () {
      if (!SushiRank.ready()) return;
      SushiRank.ask().then(function (t) { if (!SushiRank.next) SushiRank.next = t; });
      SushiRank.resend();
    },

    // 開店したとき。もらっておいた券を使い、次の回の券をもらっておく
    start: function () {
      if (!SushiRank.ready()) return;
      var turn = ++SushiRank.turn;
      SushiRank.state = SushiRank.id = SushiRank.place = 0;
      SushiRank.better = false;
      SushiRank.ticket = SushiRank.next;
      SushiRank.next = null;
      SushiRank.ask().then(function (t) {
        if (turn !== SushiRank.turn) { if (!SushiRank.next) SushiRank.next = t; return; }
        if (!SushiRank.ticket) SushiRank.ticket = t; else SushiRank.next = t;
      });
    },

    took: function (d) {
      SushiRank.state = 2;
      SushiRank.id = d.id;
      SushiRank.place = d.place;
      SushiRank.better = d.better;
    },

    add: function (ms) {
      if (!SushiRank.ready()) return;
      var turn = SushiRank.turn, token = SushiRank.ticket;
      if (!token) { SushiRank.state = 3; return; }
      SushiRank.state = 1;
      var name = SushiRank.box.sushiRankName || "";
      SushiRank.keep("sushiRankWait", JSON.stringify({ token: token, ms: ms, name: name }));   // 送れるまで覚えておく
      SushiRank.call({ act: "add", token: token, ms: ms, name: name }, 2).then(function (d) {
        SushiRank.keep("sushiRankWait", null);
        if (turn !== SushiRank.turn) return;
        if (d.id) SushiRank.took(d); else SushiRank.state = 3;
      }, function () { if (turn === SushiRank.turn) SushiRank.state = 3; });
    },

    // ---- 順位表と、名前の入力 ----
    make: function (tag, parent, name, words) {
      var e = document.createElement(tag);
      if (name) e.className = name;
      if (words) e.textContent = words;   // 名前は必ず文字として入れる（命令として読まれないように）
      parent.appendChild(e);
      return e;
    },
    close: function () {
      if (!SushiRank.panel) return;
      SushiRank.panel.remove();
      SushiRank.panel = null;
      if (Module.canvas) Module.canvas.focus();
    },
    open: function (naming) {
      if (!SushiRank.ready() || SushiRank.panel) return;
      if (!document.getElementById("sushiRankStyle")) {
        var style = SushiRank.make("style", document.head);
        style.id = "sushiRankStyle";
        style.textContent = "#sushiRank{position:fixed;inset:0;z-index:5;display:flex;align-items:center;justify-content:center;background:rgba(0,0,0,.72);color:#fff;"
          + "font:16px/1.4 'Hiragino Sans','Noto Sans JP','Yu Gothic',Meiryo,sans-serif;text-align:left}"
          + "#sushiRank *{box-sizing:border-box}"
          + "#sushiRank .in{width:min(560px,94%);max-height:94%;display:flex;flex-direction:column;background:#1f0b10;border:2px solid #d9a441;border-radius:16px;padding:12px 16px;outline:none}"
          + "#sushiRank .top{display:flex;align-items:center;justify-content:space-between;gap:12px}"
          + "#sushiRank h2{margin:0;font-size:20px;line-height:1.3;color:#ffd75a}"
          + "#sushiRank button{font-family:inherit;font-size:16px;font-weight:bold;line-height:1;color:#fff;background:#4d332e;border:0;border-radius:10px;padding:0 16px;height:44px;cursor:pointer;white-space:nowrap}"
          + "#sushiRank button.go{background:#c71f1f}#sushiRank button:disabled{opacity:.5}"
          + "#sushiRank form{display:flex;gap:8px;margin:8px 0 0}"
          + "#sushiRank input{flex:1;min-width:0;height:44px;font-family:inherit;font-size:20px;font-weight:bold;color:#111;background:#fff;border:0;border-radius:10px;padding:0 12px;-webkit-user-select:text;user-select:text}"
          + "#sushiRank button:focus-visible,#sushiRank input:focus{outline:3px solid #ffd75a}"
          + "#sushiRank .note{margin:6px 0 0;font-size:13px;min-height:18px;color:#e9d8c8}#sushiRank .note.bad{color:#ff9a86;font-weight:bold}"
          + "#sushiRank .list{overflow-y:auto;-webkit-overflow-scrolling:touch;overscroll-behavior:contain;margin-top:8px;min-height:60px;touch-action:pan-y}"
          + "#sushiRank .row{display:flex;gap:10px;padding:6px 10px;border-radius:8px}#sushiRank .row:nth-child(odd){background:rgba(255,255,255,.08)}"
          + "#sushiRank .row.mine{background:#b9800f}#sushiRank .no{width:54px;flex:none;font-weight:bold}#sushiRank .row:nth-child(-n+3) .no{color:#ffd75a}#sushiRank .row.mine .no{color:#fff}"
          + "#sushiRank .who{flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-weight:bold}#sushiRank .sec{flex:none;font-variant-numeric:tabular-nums}";
      }
      var panel = document.createElement("div");
      panel.id = "sushiRank";
      // ここで押したキーや指の動きを、ゲームとページに渡さない
      ["keydown", "keyup", "keypress", "touchstart", "touchmove", "touchend", "wheel", "dblclick", "mousedown", "mouseup", "pointerdown", "pointerup"].forEach(function (name) {
        panel.addEventListener(name, function (e) { e.stopPropagation(); });
      });
      panel.addEventListener("keydown", function (e) { if (e.key === "Escape") SushiRank.close(); });
      panel.addEventListener("click", function (e) { if (e.target === panel && !naming) SushiRank.close(); });
      var box = SushiRank.make("div", panel, "in");
      box.tabIndex = -1;
      box.setAttribute("role", "dialog");
      box.setAttribute("aria-label", "みんなのランキング");
      var top = SushiRank.make("div", box, "top"), title = SushiRank.make("h2", top, "", "みんなのランキング（高級）");
      var shut = SushiRank.make("button", top, "", "閉じる");
      shut.type = "button";
      shut.onclick = SushiRank.close;

      var note = null;
      function say(words, bad) { note.textContent = words; note.className = bad ? "note bad" : "note"; }
      if (SushiRank.state === 2 && SushiRank.id) {
        var id = SushiRank.id, form = SushiRank.make("form", box), input = SushiRank.make("input", form), go = SushiRank.make("button", form, "go", "決定");
        if (naming) title.textContent = SushiRank.place <= 100 ? "ランクイン！ 第 " + SushiRank.place + " 位" : "名前を入れてください";
        input.type = "text";
        input.placeholder = "名前（8文字まで）";
        input.setAttribute("aria-label", "ランキングに出す名前");
        input.autocomplete = "off";
        input.enterKeyHint = "done";
        input.value = SushiRank.box.sushiRankName || "";
        go.type = "submit";
        note = SushiRank.make("p", box, "note", "みんなに見えます。本名は入れないでください");
        // 日本語を変換している途中の Enter では、決定しない
        input.addEventListener("keydown", function (e) { if (e.key === "Enter" && (e.isComposing || e.keyCode === 229)) e.preventDefault(); });
        form.addEventListener("submit", function (e) {
          e.preventDefault();
          if (go.disabled) return;
          var name = input.value.trim();
          if (!name) { say("名前を入れてください", true); return; }
          if (Array.from(name).length > 8) { say("名前は8文字までです", true); return; }
          go.disabled = true;
          say("送っています…");
          SushiRank.call({ act: "name", id: id, name: name }, 1).then(function (d) {
            go.disabled = false;
            if (!d.id) { say(d.error || "名前を付けられませんでした", true); return; }
            SushiRank.keep("sushiRankName", d.name);
            if (id === SushiRank.id) SushiRank.took(d);
            naming = false;
            input.blur();
            title.textContent = "みんなのランキング（高級）";
            say("「" + d.name + "」で、第 " + d.place + " 位にのりました！");
            show();
            if (SushiRank.panel === panel) shut.focus();   // Enter をもう一度押すと閉じる
          }, function () { go.disabled = false; say("つながりませんでした。もう一度押してください", true); });
        });
      }

      var list = SushiRank.make("div", box, "list");
      function show() {
        if (!list.firstChild) list.textContent = "読みこんでいます…";
        SushiRank.call({ act: "list" }, 1).then(function (d) {
          list.textContent = "";
          var mine = null;
          (d.list || []).forEach(function (r, i) {
            var row = SushiRank.make("div", list, r.mine ? "row mine" : "row");
            SushiRank.make("span", row, "no", (i + 1) + "位");
            SushiRank.make("span", row, "who", r.name);
            SushiRank.make("span", row, "sec", (r.ms >= 90000 ? "クリア！ " : "") + (Math.floor(r.ms / 10) / 100).toFixed(2) + "秒");
            if (r.id === SushiRank.id || (r.mine && !mine)) mine = row;
          });
          if (!list.firstChild) list.textContent = "まだ記録がありません。高級で60秒をこえると、のります";
          if (mine) list.scrollTop = Math.max(0, mine.offsetTop - list.offsetTop - list.clientHeight / 2);
        }, function () { list.textContent = "読みこめませんでした。電波を確かめて、開き直してください"; });
      }

      // ゲームの画面だけを大きくしているときは、重ねて出せないので元に戻す
      var full = document.fullscreenElement;
      if (full && full.tagName === "CANVAS") { document.exitFullscreen(); full = null; }
      (full || document.body).appendChild(panel);
      SushiRank.panel = panel;
      (naming && input ? input : box).focus();
      SushiRank.resend().then(function (late) {
        if (SushiRank.panel !== panel) return;
        if (late) { SushiRank.close(); SushiRank.open(SushiRank.better); } else show();
      });
    }
  },

  SushiRankPrepare__deps: ["$SushiRank"],
  SushiRankPrepare: function () { try { SushiRank.prepare(); } catch (e) { } },
  SushiRankStart__deps: ["$SushiRank"],
  SushiRankStart: function () { try { SushiRank.start(); } catch (e) { } },   // うまくいかなくても、ゲームは止めない
  SushiRankAdd__deps: ["$SushiRank"],
  SushiRankAdd: function (ms) { try { SushiRank.add(ms); } catch (e) { SushiRank.state = 3; } },
  SushiRankShow__deps: ["$SushiRank"],
  SushiRankShow: function (naming) { try { SushiRank.open(naming !== 0); } catch (e) { SushiRank.close(); } },
  SushiRankShown__deps: ["$SushiRank"],
  SushiRankShown: function () { return SushiRank.panel ? 1 : 0; },
  SushiRankState__deps: ["$SushiRank"],
  SushiRankState: function () { return SushiRank.state; },
  SushiRankPlace__deps: ["$SushiRank"],
  SushiRankPlace: function () { return SushiRank.place; },
  SushiRankBetter__deps: ["$SushiRank"],
  SushiRankBetter: function () { return SushiRank.better ? 1 : 0; }
});
