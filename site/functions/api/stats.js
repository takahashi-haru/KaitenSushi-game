// 数えた結果を返す。合言葉（STATS_KEY）を知っている人だけが見られる。
export async function onRequestGet({ request, env }) {
  const key = request.headers.get("X-Key") || "";
  if (!env.STATS_KEY || key !== env.STATS_KEY) return new Response("合言葉がちがいます", { status: 403 });
  const { results } = await env.DB.prepare("SELECT site, day, kind, mode, result, sec, n, firsts, todays FROM plays ORDER BY day").all();
  return Response.json(results, { headers: { "Cache-Control": "no-store" } });
}
