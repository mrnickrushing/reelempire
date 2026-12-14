// Sign in with Apple on Android: the answer is held under the state and only the phone's key unloads it.
// Run in Tools/stats-worker: node --test
import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { DatabaseSync } from "node:sqlite";
import worker from "../worker.js";

const rsa = await crypto.subtle.generateKey({ name: "RSASSA-PKCS1-v1_5", modulusLength: 2048, publicExponent: new Uint8Array([1, 0, 1]), hash: "SHA-256" }, true, ["sign", "verify"]);
const jwk = await crypto.subtle.exportKey("jwk", rsa.publicKey);
const sent = [];
const realFetch = globalThis.fetch;
globalThis.fetch = async (url, init) => {
  url = String(url);
  if (url.endsWith("/auth/keys")) return new Response(JSON.stringify({ keys: [{ kty: "RSA", kid: "r1", n: jwk.n, e: jwk.e }] }));
  if (url.startsWith("https://appleid.apple.com/auth/")) {
    const form = new URLSearchParams(String(init.body));
    sent.push({ url, form });
    if (url.endsWith("/revoke")) return new Response("");
    const sub = form.get("code") === "stranger" ? "999.other" : "001.harbour.002";
    return new Response(JSON.stringify({ refresh_token: "rt-" + form.get("code"), id_token: "h." + Buffer.from(JSON.stringify({ sub })).toString("base64url") + ".s" }));
  }
  return realFetch(url, init);
};

const u = x => Buffer.from(x).toString("base64url");
const sha = async t => u(new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(t))));
async function idToken(over) {
  const t = Math.floor(Date.now() / 1000);
  const h = u(JSON.stringify({ alg: "RS256", kid: "r1" }));
  const b = u(JSON.stringify({ iss: "https://appleid.apple.com", aud: "com.rushingtech.reel.signin", sub: "001.harbour.002", iat: t, exp: t + 600, ...over }));
  return h + "." + b + "." + u(await crypto.subtle.sign("RSASSA-PKCS1-v1_5", rsa.privateKey, new TextEncoder().encode(h + "." + b)));
}

const db = new DatabaseSync(":memory:");
db.exec(readFileSync(new URL("../schema.sql", import.meta.url), "utf8"));
const st = (sql, a = []) => ({ bind: (...b) => st(sql, b), first: async () => db.prepare(sql).get(...a) ?? null, run: async () => db.prepare(sql).run(...a) });
const ec = await crypto.subtle.generateKey({ name: "ECDSA", namedCurve: "P-256" }, true, ["sign"]);
const p8 = "-----BEGIN PRIVATE KEY-----\n" + Buffer.from(await crypto.subtle.exportKey("pkcs8", ec.privateKey)).toString("base64") + "\n-----END PRIVATE KEY-----";
const env = { DB: { prepare: sql => st(sql) }, SIWA_TEAM_ID: "T", SIWA_KEY_ID: "K", SIWA_PRIVATE_KEY: p8 };

const berth = f => worker.fetch(new Request("https://w/v1/apple/berth", { method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" }, body: new URLSearchParams(f).toString() }), env);
const unload = key => worker.fetch(new Request("https://w/v1/apple/unload", { method: "POST", body: JSON.stringify({ key }) }), env);
const back = async r => new URL(/url=([^"]+)"/.exec(await r.text())[1].replace(/&amp;/g, "&").replace("reelempire://", "https://x/"));
const newKey = () => u(crypto.getRandomValues(new Uint8Array(32)));

test("held under the state, link back carries the state only, the key unloads it (again after a drop)", async () => {
  const key = newKey(), state = await sha(key), tok = await idToken({ nonce: await sha("nonce:" + key) });
  const link = await back(await berth({ state, id_token: tok, code: "c1", user: JSON.stringify({ name: { firstName: "Mo" } }) }));
  assert.deepEqual([...link.searchParams.keys()], ["state"]);
  assert.equal((await unload(state)).status, 404);
  assert.deepEqual(await (await unload(key)).json(), { token: tok, given: "Mo", refresh: "rt-c1" });
  assert.equal((await unload(key)).status, 200);
  assert.equal(sent.find(c => c.url.endsWith("/token")).form.get("client_id"), "com.rushingtech.reel.signin");
});

test("wrong audience, forged, expired, cancelled and odd states are refused; strangers' answers don't count", async () => {
  const key = newKey(), state = await sha(key), nonce = await sha("nonce:" + key);
  for (const t of [await idToken({ nonce, aud: "com.rushingtech.reel" }), (await idToken({ nonce })).replace(/\.[^.]+$/, "." + u(new Uint8Array(256))), await idToken({ nonce, exp: 3 })])
    assert.equal((await back(await berth({ state, id_token: t }))).searchParams.get("error"), "failed");
  assert.equal((await back(await berth({ state, error: "user_cancelled_authorize" }))).searchParams.get("error"), "cancelled");
  assert.equal((await back(await berth({ state: "\"><b>", id_token: await idToken({ nonce }) }))).searchParams.get("state"), "");
  await berth({ state, id_token: await idToken({ nonce: "elsewhere" }) });
  assert.equal((await unload(key)).status, 404);
  const real = await idToken({ nonce, sub: "001.harbour.002", iat: 1 });
  await berth({ state, id_token: real, code: "stranger" });
  const got = await (await unload(key)).json();
  assert.equal(got.token, real);
  assert.equal(got.refresh, "", "a refresh token for another Apple user is dropped");
});

test("Delete account on Android revokes the held refresh token for the Services ID", async () => {
  const r = await worker.fetch(new Request("https://w/v1/apple/revoke", { method: "POST", body: JSON.stringify({ refreshToken: "rt-123456789" }) }), env);
  assert.equal(r.status, 200);
  const last = sent.at(-1);
  assert.ok(last.url.endsWith("/revoke"));
  assert.equal(last.form.get("client_id"), "com.rushingtech.reel.signin");
});
