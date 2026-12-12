// ReelEmpire play statistics: the game POSTs a JSON array of events to /v1/events (Game/App/Telemetry.cs); they're
// checked and stored in D1 (schema.sql). Nothing can be read back over HTTP: queries run with
// `wrangler d1 execute reelempire-stats --remote` (see README.md). No IPs or other request details are stored. A daily
// cron removes events older than a year.
//
// Delete account (Hud.Screens AskDelete):
//   POST /v1/forget        {"user": "<the install's hashed id>"}    removes every event that id sent
//   POST /v1/apple/revoke  {"authorizationCode": "..."}             ends Sign in with Apple for the game with Apple
// Revoking needs three secrets from a Sign in with Apple key that covers the bundle id: SIWA_TEAM_ID, SIWA_KEY_ID,
// SIWA_PRIVATE_KEY (the .p8). Unset: 503 {"revoked": false}, and the game points the player at iPhone Settings.

const MAX_BODY = 64 * 1024, MAX_EVENTS = 50, MAX_KEYS = 40, MAX_STR = 160;
const NAME = /^[A-Za-z][A-Za-z0-9._-]{0,63}$/;
const HEX64 = /^[0-9a-f]{64}$/;

export default {
  async fetch(req, env) {
    const url = new URL(req.url);
    if (url.pathname === "/v1/health") return new Response("ok");
    if (url.pathname === "/v1/forget") return forget(req, env);
    if (url.pathname === "/v1/apple/revoke") return revokeApple(req, env);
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
      "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)");
    await env.DB.batch(rows.map(r => stmt.bind(now, r.sent, r.user, r.session, r.type, r.test, r.value,
      r.p["Game.goal"] ?? null, int(r.p["Game.goalIndex"]), int(r.p["Game.stars"]), r.p["Game.harbour"] ?? null,
      int(r.p["Game.harbours"]), int(r.p["Game.minutesPlayed"]), r.p["App.version"] ?? null,
      r.p["Device.platform"] ?? null, r.p["Device.model"] ?? null, JSON.stringify(r.p))));
    return new Response(String(rows.length));
  },

  async scheduled(_event, env) {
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
  if (code.length < 8 || code.length > 1024) return answer(422, { revoked: false });
  if (!env.SIWA_TEAM_ID || !env.SIWA_KEY_ID || !env.SIWA_PRIVATE_KEY) return answer(503, { revoked: false });
  try {
    const secret = await appleSecret(env);
    const send = (path, params) => fetch("https://appleid.apple.com" + path, {
      method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" },
      body: new URLSearchParams({ client_id: BUNDLE_ID, client_secret: secret, ...params }).toString(),
    });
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
async function appleSecret(env) {
  const enc = v => (typeof v === "string" ? btoa(v) : btoa(String.fromCharCode(...new Uint8Array(v)))).replaceAll("+", "-").replaceAll("/", "_").replaceAll("=", "");
  const der = Uint8Array.from(atob(String(env.SIWA_PRIVATE_KEY).replace(/-{5}[^-]+-{5}/g, "").replace(/\s/g, "")), ch => ch.charCodeAt(0));
  const key = await crypto.subtle.importKey("pkcs8", der, { name: "ECDSA", namedCurve: "P-256" }, false, ["sign"]);
  const now = Math.floor(Date.now() / 1000);
  const unsigned = enc(JSON.stringify({ alg: "ES256", kid: env.SIWA_KEY_ID })) + "." +
    enc(JSON.stringify({ iss: env.SIWA_TEAM_ID, sub: BUNDLE_ID, aud: "https://appleid.apple.com", iat: now, exp: now + 300 }));
  return unsigned + "." + enc(await crypto.subtle.sign({ name: "ECDSA", hash: "SHA-256" }, key, new TextEncoder().encode(unsigned)));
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
