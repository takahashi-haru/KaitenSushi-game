// 高級のみんなのランキング。専用サイトと unityroom の両方から使う。
//   start … 開店の前に「券」をもらう。券には渡した時刻と、にせものを防ぐ印が入っている
//   add   … 券と生き残った秒数を送って、記録を残す。券をもらってからの時間より長い記録は受けつけない
//   name  … 残した記録に名前を付ける
//   list  … 100位までを見る
// 1人（1つのブラウザ）につき、いちばん良い記録を1つだけのせる。時間がたっても消さない。
const UNITYROOM = "https://87664.play.unityroom.com";   // unityroom でこのゲームが動いている場所
const LINE = 60, GOAL = 90;        // ランクインの秒数と、閉店の秒数
const SIZE = 100;                  // 何位まで見せるか
const NAME_LENGTH = 8;
const NO_NAME = "ななし";

// 使えない言葉。ひらがな・小文字にそろえてから比べる
const BAD = ["まんこ", "ちんこ", "ちんぽ", "ちんちん", "せっくす", "おなにー", "れいぷ", "きちがい", "しね", "死ね", "ころす", "殺す", "氏ね",
  "sex", "fuck", "penis", "nigger", "nigga", "porn", "http"];

// 1人ごとに、いちばん良い記録だけを取り出す
const BEST = "(SELECT id, ms, name, owner FROM (SELECT id, ms, name, owner, ROW_NUMBER() OVER (PARTITION BY owner ORDER BY ms DESC, id) AS n FROM ranks WHERE hidden = 0) WHERE n = 1)";

const text = new TextEncoder();
const hex = (buffer) => [...new Uint8Array(buffer)].map((b) => b.toString(16).padStart(2, "0")).join("");

async function sign(secret, value) {
  const key = await crypto.subtle.importKey("raw", text.encode(secret), { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  return hex(await crypto.subtle.sign("HMAC", key, text.encode(value)));
}

// 見えない文字や、重ねて長くのびる記号を取りのぞく
function clean(name) {
  if (typeof name !== "string" || name.length > 100) return "";
  return name.normalize("NFC").replace(/[\p{C}\p{Zl}\p{Zp}]/gu, "").replace(/\p{M}{2,}/gu, "").replace(/\s+/gu, " ").trim();
}

// 名前に問題があれば、その説明を返す。なければ空
function problem(name) {
  if (!/[\p{L}\p{N}\p{Extended_Pictographic}]/u.test(name)) return "名前を入れてください";
  if ([...name].length > NAME_LENGTH) return "名前は" + NAME_LENGTH + "文字までです";
  const plain = name.normalize("NFKC").toLowerCase().replace(/[ァ-ヶ]/g, (c) => String.fromCharCode(c.charCodeAt(0) - 0x60));
  const tight = plain.replace(/[^\p{L}\p{N}ー]/gu, "");
  return BAD.some((word) => tight.includes(word)) ? "その名前は使えません" : "";
}

// その記録が何位か。better は、同じ人の中でいちばん良い記録か
async function placeOf(db, id) {
  const row = await db.prepare("SELECT id, ms, name, owner FROM ranks WHERE id = ?").bind(id).first();
  const top = await db.prepare("SELECT id, ms FROM ranks WHERE hidden = 0 AND owner = ? ORDER BY ms DESC, id LIMIT 1").bind(row.owner).first();
  if (!top) return { id, place: 0, better: false, name: row.name };
  const above = await db.prepare(`SELECT COUNT(*) AS n FROM ${BEST} WHERE ms > ?1 OR (ms = ?1 AND id < ?2)`).bind(top.ms, top.id).first();
  return { id, place: above.n + 1, better: top.id === id, name: row.name };
}

export async function onRequestPost({ request, env }) {
  const from = request.headers.get("Origin");
  const site = from === new URL(request.url).origin ? "web" : from === UNITYROOM ? "unityroom" : "";
  const headers = { "Cache-Control": "no-store", "Vary": "Origin" };
  if (site === "unityroom") headers["Access-Control-Allow-Origin"] = UNITYROOM;
  const reply = (data, status = 200) => Response.json(data, { status, headers });
  if (!site) return reply({ error: "ここからは使えません" }, 403);
  if (!env.RANK_KEY) return reply({ error: "準備中です" }, 503);

  const body = await request.text();
  if (body.length > 1000) return reply({ error: "長すぎます" }, 413);
  let d;
  try { d = JSON.parse(body); } catch { d = null; }
  if (!d || typeof d !== "object") return reply({ error: "読めません" }, 400);

  if (d.act === "start") {
    const value = Date.now() + "." + crypto.randomUUID();
    return reply({ token: value + "." + await sign(env.RANK_KEY, value) });
  }

  // ここから先は、どのブラウザかの番号がいる。番号そのものは残さず、元に戻せない形にして使う
  if (typeof d.me !== "string" || !/^[0-9a-f]{32}$/.test(d.me)) return reply({ error: "番号がありません" }, 400);
  const owner = (await sign(env.RANK_KEY, "owner." + d.me)).slice(0, 32);

  if (d.act === "list") {
    const { results } = await env.DB.prepare(`SELECT id, ms, name, owner FROM ${BEST} ORDER BY ms DESC, id LIMIT ${SIZE}`).all();
    return reply({ list: results.map((r) => ({ id: r.id, ms: r.ms, name: r.name, mine: r.owner === owner })) });
  }

  if (d.act === "add") {
    const ms = d.ms, line = Number(env.RANK_LINE) || LINE;   // RANK_LINE は、手元で試すときだけ使う
    if (!Number.isInteger(ms) || ms < line * 1000 || ms > GOAL * 1000) return reply({ error: "ランクインの秒数ではありません" }, 400);
    const part = typeof d.token === "string" ? d.token.split(".") : [];
    if (part.length !== 3 || part[2] !== await sign(env.RANK_KEY, part[0] + "." + part[1])) return reply({ error: "券がちがいます" }, 400);
    if (Date.now() - Number(part[0]) < ms) return reply({ error: "時間が合いません" }, 400);

    let name = clean(d.name);
    if (problem(name)) name = NO_NAME;
    const day = new Date(Date.now() + 9 * 3600000).toISOString().slice(0, 10);
    // 本人がもう超えている古い記録は片づける（同じ名前の中で、いちばん良いものは必ず残る）
    await env.DB.prepare(`DELETE FROM ranks WHERE owner = ?1 AND hidden = 0 AND EXISTS
      (SELECT 1 FROM ranks b WHERE b.owner = ?1 AND b.name = ranks.name AND b.hidden = 0 AND (b.ms > ranks.ms OR (b.ms = ranks.ms AND b.id < ranks.id)))`).bind(owner).run();
    // 送り直しで同じ券が2回来ても、記録は1つだけ
    await env.DB.prepare("INSERT INTO ranks (ms, name, owner, token, site, day) VALUES (?, ?, ?, ?, ?, ?) ON CONFLICT (token) DO NOTHING")
      .bind(ms, name, owner, part[1], site, day).run();
    const row = await env.DB.prepare("SELECT id FROM ranks WHERE token = ? AND owner = ?").bind(part[1], owner).first();
    if (!row) return reply({ error: "その券はもう使われています" }, 400);
    return reply(await placeOf(env.DB, row.id));
  }

  if (d.act === "name") {
    const name = clean(d.name), wrong = problem(name);
    if (wrong) return reply({ error: wrong }, 422);
    if (!Number.isInteger(d.id)) return reply({ error: "記録がありません" }, 400);
    const done = await env.DB.prepare("UPDATE ranks SET name = ? WHERE id = ? AND owner = ? AND hidden = 0").bind(name, d.id, owner).run();
    if (!done.meta.changes) return reply({ error: "記録が見つかりません" }, 404);
    // ランキングにのるのは1人1つなので、のっている記録（いちばん良いもの）にも、今の名前を付ける。名前なしで閉じた記録にも付ける
    await env.DB.prepare(`UPDATE ranks SET name = ?1 WHERE owner = ?2 AND hidden = 0 AND
      (name = ?3 OR id = (SELECT id FROM ranks WHERE owner = ?2 AND hidden = 0 ORDER BY ms DESC, id LIMIT 1))`).bind(name, owner, NO_NAME).run();
    return reply(await placeOf(env.DB, d.id));
  }
  return reply({ error: "読めません" }, 400);
}
