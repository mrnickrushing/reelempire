// ReelEmpire play statistics: the game POSTs a JSON array of events to /v1/events (Game/App/Telemetry.cs); they're
// checked and stored in D1 (schema.sql). Nothing can be read back over HTTP: queries run with
// `wrangler d1 execute reelempire-stats --remote` (see README.md). No IPs or other request details are stored. A daily
// cron removes events older than a year.
//
// Delete account (Hud.Screens AskDelete):
//   POST /v1/forget        {"user": "<the install's hashed id>"}    removes every event that id sent
//   POST /v1/apple/revoke  {"authorizationCode": "..."}             ends Sign in with Apple for the game with Apple
//   POST /v1/apple/revoke  {"refreshToken": "..."}                  the same, for a sign-in made on Android (below)
//
// Sign in with Apple on Android (Game/Platform/AppleAccount.cs): the game opens Apple's page for the Services ID
// com.rushingtech.reel.signin. Apple posts its answer to
//   POST /v1/apple/berth   (form)   the identity token is checked against Apple's keys, the code traded for a refresh
//                                   token (kept only to end the sign-in on Delete account), and both held ten minutes;
//                                   the page sends the browser back to reelempire://berth?state=... and nothing else
//   POST /v1/apple/unload  {"key": "<43 chars>"}   the phone that started it takes the answer: state = SHA-256(key),
//                                   and the token's nonce must be SHA-256("nonce:" + key). {token, given, refresh} or 404.
// Revoking needs three secrets from a Sign in with Apple key that covers the bundle id: SIWA_TEAM_ID, SIWA_KEY_ID,
// SIWA_PRIVATE_KEY (the .p8). Unset: 503 {"revoked": false}, and the game points the player at iPhone Settings.

const MAX_BODY = 64 * 1024, MAX_EVENTS = 50, MAX_KEYS = 40, MAX_STR = 160;
const NAME = /^[A-Za-z][A-Za-z0-9._-]{0,63}$/;
const HEX64 = /^[0-9a-f]{64}$/;

// All the games' servers share one Cloudflare account and its free daily allowance of database writes, so each game
// files at most a day's share (many times what its players send). Rows are numbered in the order they arrive: there is
// room while the last DAY_SHARE numbers reach back before today. Each insert checks it, so posts that overlap can't slip
// past. What doesn't fit is dropped with a 200: the game resends a refused batch at once, for as long as it is refused.
const DAY_SHARE = 3000;
const ROOM = `WHERE COALESCE((SELECT MAX(id) FROM events), 0) < ${DAY_SHARE} ` +
  `OR (SELECT received FROM events WHERE id > (SELECT MAX(id) FROM events) - ${DAY_SHARE} ORDER BY id LIMIT 1) < ?`;

// Posts from one address: 30 a minute (GATE in wrangler.toml). The address is only counted inside Cloudflare's limiter
// for that minute; it is not stored.
const busy = async (req, env) => req.method === "POST" && env.GATE
  && !(await env.GATE.limit({ key: req.headers.get("cf-connecting-ip") || "" })).success;

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (url.pathname === "/v1/health") return new Response("ok");
    if (await busy(req, env)) return url.pathname === "/v1/events" ? new Response("0") : new Response("slow down", { status: 429 });
    if (url.pathname === "/v1/forget") return forget(req, env);
    if (url.pathname === "/v1/apple/revoke") return revokeApple(req, env);
    if (url.pathname === "/v1/apple/berth") return berth(req, env);
    if (url.pathname === "/v1/apple/unload") return unload(req, env);
    if (url.pathname !== "/v1/events") return new Response("not found", { status: 404 });
    if (req.method !== "POST") return new Response("POST only", { status: 405 });

    const text = await req.text();
    if (text.length > MAX_BODY) return new Response("too large", { status: 413 });
    let events;
    try { events = JSON.parse(text); } catch { return new Response("bad json", { status: 400 }); }
    if (!Array.isArray(events) || events.length === 0 || events.length > MAX_EVENTS) return new Response("expected 1-50 events", { status: 422 });

    const now = new Date().toISOString();
    const rows = [];
    for (const e of events) {
      const r = check(e);
      if (typeof r === "string") return new Response(r, { status: 422 });   // all or nothing, like the game expects
      rows.push(r);
    }
    const stmt = env.DB.prepare(
      "INSERT INTO events (received, sent, user, session, type, test, value, step, step_index, level, location, day, minutes, version, platform, model, payload) " +
      "SELECT ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ? " + ROOM);
    await env.DB.batch(rows.map(r => stmt.bind(now, r.sent, r.user, r.session, r.type, r.test, r.value,
      r.p["Game.goal"] ?? null, int(r.p["Game.goalIndex"]), int(r.p["Game.stars"]), r.p["Game.harbour"] ?? null,
      int(r.p["Game.harbours"]), int(r.p["Game.minutesPlayed"]), r.p["App.version"] ?? null,
      r.p["Device.platform"] ?? null, r.p["Device.model"] ?? null, JSON.stringify(r.p), now.slice(0, 10))));
    return new Response(String(rows.length));
  },

  async scheduled(_event, env) {
    await clearBerths(env);
    await env.DB.prepare("DELETE FROM events WHERE received < ?").bind(new Date(Date.now() - 365 * 86400e3).toISOString()).run();
  },
};

const BUNDLE_ID = "com.rushingtech.reel";
const answer = (status, body) => new Response(JSON.stringify(body), { status, headers: { "content-type": "application/json" } });

async function small(req) {
  if (req.method !== "POST") return null;
  const text = await req.text();
  if (text.length > 2048) return null;
  try { const v = JSON.parse(text); return v && typeof v === "object" && !Array.isArray(v) ? v : null; } catch { return null; }
}

// Only the install itself knows its hashed id, so sending it is what proves the request.
async function forget(req, env) {
  const body = await small(req);
  if (!body || typeof body.user !== "string" || !HEX64.test(body.user)) return answer(422, { forgotten: false });
  await env.DB.prepare("DELETE FROM events WHERE user = ?").bind(body.user).run();
  return answer(200, { forgotten: true });
}

async function revokeApple(req, env) {
  const body = await small(req);
  const code = body && typeof body.authorizationCode === "string" ? body.authorizationCode : "";
  const held = body && typeof body.refreshToken === "string" ? body.refreshToken : "";
  if ((code.length < 8 || code.length > 1024) && (held.length < 8 || held.length > 1024)) return answer(422, { revoked: false });
  if (!env.SIWA_TEAM_ID || !env.SIWA_KEY_ID || !env.SIWA_PRIVATE_KEY) return answer(503, { revoked: false });
  try {
    const client = held ? WEB_CLIENT : BUNDLE_ID;
    const secret = await appleSecret(env, client);
    const send = (path, params) => fetch("https://appleid.apple.com" + path, {
      method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({ client_id: client, client_secret: secret, ...params }).toString(),
    });
    if (held) {
      const gone = await send("/auth/revoke", { token: held, token_type_hint: "refresh_token" });
      return answer(gone.ok ? 200 : 502, { revoked: gone.ok });
    }
    const exchange = await send("/auth/token", { grant_type: "authorization_code", code });
    const refresh = exchange.ok ? (await exchange.json()).refresh_token : null;
    if (typeof refresh !== "string" || refresh.length === 0) return answer(502, { revoked: false });
    const done = await send("/auth/revoke", { token: refresh, token_type_hint: "refresh_token" });
    return answer(done.ok ? 200 : 502, { revoked: done.ok });
  } catch {
    return answer(502, { revoked: false });   // nothing about the code or the error is logged
  }
}

// Apple's "client secret": a five-minute JWT signed ES256 with the Sign in with Apple key.
async function appleSecret(env, client = BUNDLE_ID) {
  const enc = v => (typeof v === "string" ? btoa(v) : btoa(String.fromCharCode(...new Uint8Array(v)))).replaceAll("+", "-").replaceAll("/", "_").replaceAll("=", "");
  const der = Uint8Array.from(atob(String(env.SIWA_PRIVATE_KEY).replace(/-{5}[^-]+-{5}/g, "").replace(/\s/g, "")), ch => ch.charCodeAt(0));
  const key = await crypto.subtle.importKey("pkcs8", der, { name: "ECDSA", namedCurve: "P-256" }, false, ["sign"]);
  const now = Math.floor(Date.now() / 1000);
  const unsigned = enc(JSON.stringify({ alg: "ES256", kid: env.SIWA_KEY_ID })) + "." +
    enc(JSON.stringify({ iss: env.SIWA_TEAM_ID, sub: client, aud: "https://appleid.apple.com", iat: now, exp: now + 300 }));
  return unsigned + "." + enc(await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, key, new TextEncoder().encode(unsigned)));
}

// ---- Sign in with Apple on Android ----

const WEB_CLIENT = "com.rushingtech.reel.signin";
const BERTH_SECONDS = 600;
const KEY = /^[A-Za-z0-9_-]{43}$/;
const unb64 = s => { const t = s.replace(/-/g, "+").replace(/_/g, "/"); return Uint8Array.from(atob(t + "===".slice((t.length + 3) % 4)), ch => ch.charCodeAt(0)); };
const claimsIn = part => { try { return JSON.parse(new TextDecoder().decode(unb64(part))); } catch { return null; } };
const hashed = async text => btoa(String.fromCharCode(...new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)))))
  .replaceAll("+", "-").replaceAll("/", "_").replaceAll("=", "");
const clearBerths = env => env.DB.prepare("DELETE FROM apple_berths WHERE at < ?").bind(Math.floor(Date.now() / 1000) - BERTH_SECONDS).run();

let keyRing = null, keyRingAt = 0;
// Claims of an identity token Apple signed for the Services ID that hasn't expired; else null.
async function signedByApple(jwt) {
  if (typeof jwt !== "string" || jwt.length > 4096) return null;
  const [h, b, sig] = jwt.split(".");
  const head = h && claimsIn(h), claims = b && claimsIn(b);
  if (!sig || !head || !claims || head.alg !== "RS256") return null;
  if (claims.iss !== "https://appleid.apple.com" || claims.aud !== WEB_CLIENT || !(claims.exp > Date.now() / 1000) || typeof claims.sub !== "string") return null;
  for (const refetch of [false, true]) {
    if (refetch || !keyRing || Date.now() - keyRingAt > 3600e3) {
      const r = await fetch("https://appleid.apple.com/auth/keys");
      if (!r.ok) return null;
      keyRing = (await r.json()).keys || []; keyRingAt = Date.now();
    }
    const jwk = keyRing.find(k => k.kid === head.kid);
    if (!jwk) continue;
    try {
      const key = await crypto.subtle.importKey("jwk", { kty: "RSA", n: jwk.n, e: jwk.e, alg: "RS256", ext: true }, { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" }, false, ["verify"]);
      return (await crypto.subtle.verify("RSASSA-PKCS1-v1_5", key, unb64(sig), new TextEncoder().encode(h + "." + b))) ? claims : null;
    } catch { return null; }
  }
  return null;
}

// Apple's refresh token for the code, if the worker has its key and the answer is for the same Apple user; else "".
async function refreshFor(env, code, sub) {
  if (!code || code.length > 1024 || !env.SIWA_TEAM_ID || !env.SIWA_KEY_ID || !env.SIWA_PRIVATE_KEY) return "";
  try {
    const r = await fetch("https://appleid.apple.com/auth/token", {
      method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({ client_id: WEB_CLIENT, client_secret: await appleSecret(env, WEB_CLIENT), grant_type: "authorization_code",
        code, redirect_uri: "https://reelempire-stats.mrnickrushing.workers.dev/v1/apple/berth" }).toString(),
    });
    if (!r.ok) return "";
    const got = await r.json();
    const who = typeof got.id_token === "string" ? claimsIn(got.id_token.split(".")[1] || "") : null;
    return who && who.sub === sub && typeof got.refresh_token === "string" ? got.refresh_token : "";
  } catch { return ""; }
}

async function berth(req, env) {
  if (req.method !== "POST") return new Response("POST only", { status: 405 });
  const text = await req.text();
  if (text.length > 16384) return new Response("too large", { status: 413 });
  await clearBerths(env);
  const form = new URLSearchParams(text);
  const state = KEY.test(form.get("state") || "") ? form.get("state") : "";
  let outcome = "failed";
  if (form.get("error") === "user_cancelled_authorize") outcome = "cancelled";
  else if (state) {
    const claims = await signedByApple(form.get("id_token"));
    if (claims && typeof claims.nonce === "string") {
      let given = "";
      try { given = String(JSON.parse(form.get("user") || "{}")?.name?.firstName ?? "").slice(0, 40); } catch { given = ""; }
      const refresh = await refreshFor(env, form.get("code"), claims.sub);
      await env.DB.prepare("INSERT INTO apple_berths (state, token, nonce, given, refresh, at) VALUES (?, ?, ?, ?, ?, ?) " +
        "ON CONFLICT (state, token) DO UPDATE SET refresh = excluded.refresh WHERE apple_berths.refresh = ''")
        .bind(state, form.get("id_token"), claims.nonce, given, refresh, Math.floor(Date.now() / 1000)).run();
      outcome = "ok";
    }
  }
  const back = "reelempire://berth?state=" + state + (outcome === "ok" ? "" : "&amp;error=" + outcome);
  return new Response(`<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta http-equiv="refresh" content="0;url=${back}"><title>Reel Empire</title>
<style>body{margin:0;min-height:100vh;display:grid;place-content:center;text-align:center;background:linear-gradient(#0b4f6c,#063246);color:#fff;font:18px system-ui,sans-serif}a{display:inline-block;margin-top:16px;padding:13px 30px;border-radius:30px;background:#ffc53d;color:#3a2600;font-weight:700;text-decoration:none}</style>
</head><body><p>Back to the harbour&hellip;</p><p><a href="${back}">Open Reel Empire</a></p></body></html>`,
    { headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store", "referrer-policy": "no-referrer" } });
}

async function unload(req, env) {
  const body = await small(req);
  if (!body || typeof body.key !== "string" || !KEY.test(body.key)) return answer(422, { error: "bad key" });
  const now = Math.floor(Date.now() / 1000);
  // Left in place until it lapses: a phone whose connection dropped asks again with the key only it holds.
  const row = await env.DB.prepare("SELECT token, given, refresh FROM apple_berths WHERE state = ? AND nonce = ? AND at >= ? ORDER BY at DESC LIMIT 1")
    .bind(await hashed(body.key), await hashed("nonce:" + body.key), now - BERTH_SECONDS).first();
  const claims = row ? claimsIn(row.token.split(".")[1] || "") : null;      // Apple's signature was checked on arrival
  if (!claims || !(claims.exp > now)) return answer(404, { error: "nothing waiting" });
  return answer(200, { token: row.token, given: row.given, refresh: row.refresh });
}

function check(e) {
  if (!e || typeof e !== "object" || Array.isArray(e)) return "event is not an object";
  if (typeof e.type !== "string" || !NAME.test(e.type)) return "bad type";
  if (typeof e.clientUser !== "string" || !HEX64.test(e.clientUser)) return "bad clientUser";
  const p = e.payload ?? {};
  if (typeof p !== "object" || Array.isArray(p)) return "bad payload";
  const keys = Object.keys(p);
  if (keys.length > MAX_KEYS) return "too many payload keys";
  const clean = {};
  for (const k of keys) {
    const v = p[k];
    if (!NAME.test(k)) return "bad payload key";
    if (typeof v !== "string" && typeof v !== "number" && typeof v !== "boolean") return "payload values are strings, numbers or booleans";
    clean[k] = typeof v === "string" ? v.slice(0, MAX_STR) : v;
  }
  return {
    type: e.type, user: e.clientUser, p: clean,
    session: typeof e.sessionID === "string" ? e.sessionID.slice(0, 64) : null,
    sent: typeof e.receivedAt === "string" ? e.receivedAt.slice(0, 32) : null,
    test: e.isTestMode === true || e.isTestMode === "true" ? 1 : 0,
    value: typeof e.floatValue === "number" && isFinite(e.floatValue) ? e.floatValue : null,
  };
}

function int(v) { const n = parseInt(v, 10); return Number.isFinite(n) ? n : null; }
