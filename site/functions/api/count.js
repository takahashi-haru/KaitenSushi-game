// ゲームからの合図を受け取って、回数を1つ増やす。IP アドレスや端末の情報は残さない。
const LIMIT = [60, 75, 90];                       // 難しさごとの閉店の秒数
const UNITYROOM = "https://87664.play.unityroom.com";   // unityroom でこのゲームが動いている場所
const RESULTS = ["caught", "knocked", "clear"];

export async function onRequestPost({ request, env }) {
  const no = (status) => new Response(null, { status });
  // 専用サイトと unityroom のこのゲーム以外から送られたものは数えない
  const from = request.headers.get("Origin");
  const site = from === new URL(request.url).origin ? "web" : from === UNITYROOM ? "unityroom" : "";
  if (!site) return no(403);
  const text = await request.text();
  if (text.length > 300) return no(413);
  let d;
  try { d = JSON.parse(text); } catch { return no(400); }
  if (!d || !["open", "start", "end"].includes(d.kind)) return no(400);

  let mode = 0, result = "", sec = 0;
  if (d.kind !== "open") {
    mode = d.mode;
    if (![0, 1, 2].includes(mode)) return no(400);
  }
  if (d.kind === "end") {
    result = d.result;
    if (!RESULTS.includes(result) || typeof d.seconds !== "number" || !(d.seconds >= 0 && d.seconds < LIMIT[mode] + 1)) return no(400);
    sec = Math.min(LIMIT[mode], Math.floor(d.seconds));
  }
  const day = new Date(Date.now() + 9 * 3600000).toISOString().slice(0, 10);
  await env.DB.prepare(
    `INSERT INTO plays (site, day, kind, mode, result, sec, n, firsts, todays) VALUES (?, ?, ?, ?, ?, ?, 1, ?, ?)
     ON CONFLICT (site, day, kind, mode, result, sec) DO UPDATE SET n = n + 1, firsts = firsts + excluded.firsts, todays = todays + excluded.todays`
  ).bind(site, day, d.kind, mode, result, sec, d.first === true ? 1 : 0, d.today === true ? 1 : 0).run();
  return no(204);
}
