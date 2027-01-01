import test from "node:test";
import assert from "node:assert/strict";
import { gzipSync } from "node:zlib";
import { createHash, randomBytes } from "node:crypto";
import { handleRequest } from "../src/index.js";
import { createMemoryEnv } from "./memory-env.js";

function request(path, options = {}) {
  return new Request("https://example.test" + path, options);
}

async function json(res) {
  return { status: res.status, body: await res.json() };
}

async function signIn(env, subject = "pilot-1") {
  const verifier = "a".repeat(43);
  const challenge = createHash("sha256").update(verifier).digest("base64url");
  const start = await handleRequest(request(`/v1/auth/google/start?redirect=${encodeURIComponent("http://127.0.0.1:9/callback")}&challenge=${challenge}&testSubject=${subject}`), env);
  assert.equal(start.status, 302);
  const location = new URL(start.headers.get("location"));
  const code = location.searchParams.get("code");
  const exchanged = await json(await handleRequest(request("/v1/auth/exchange", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ code, verifier })
  }), env));
  assert.equal(exchanged.status, 200);
  return exchanged.body;
}

async function setCallsign(env, token, callsign) {
  return json(await handleRequest(request("/v1/me", {
    method: "PATCH",
    headers: { authorization: "Bearer " + token, "content-type": "application/json" },
    body: JSON.stringify({ callsign })
  }), env));
}

function recordBytes(score = 88) {
  const record = {
    recordSchema: 1,
    samples: [{ timeSeconds: 1, latitude: -26.1, longitude: 28.2, onGround: true }],
    claimedScore: score
  };
  return gzipSync(Buffer.from(JSON.stringify(record)));
}

async function submit(env, token, { score = 88, airport = "FAOR", family = "cessna-172", title = "Cessna 172 G1000", turnstile = "test-token" } = {}) {
  const gzip = recordBytes(score);
  const hash = createHash("sha256").update(gzip).digest("hex");
  const start = await json(await handleRequest(request("/v1/submissions", {
    method: "POST",
    headers: { authorization: "Bearer " + token, "content-type": "application/json" },
    body: JSON.stringify({
      airport, runway: "03L", aircraftTitle: title, aircraftFamily: family, score, grade: "Good",
      windKt: 8, appVersion: "1.0.0", scorerVersion: "1.0.0", recordBytes: gzip.length, recordSha256: hash,
      turnstileToken: turnstile, touchdownUtc: "2027-01-01T12:00:00Z"
    })
  }), env));
  return { start, gzip, hash };
}

test("health and public board need no auth", async () => {
  const env = createMemoryEnv();
  const health = await json(await handleRequest(request("/v1/health"), env));
  assert.equal(health.status, 200);
  const board = await json(await handleRequest(request("/v1/boards/FAOR"), env));
  assert.equal(board.status, 200);
  assert.deepEqual(board.body.rows, []);
});

test("submit without session is 401", async () => {
  const env = createMemoryEnv();
  const res = await json(await handleRequest(request("/v1/submissions", {
    method: "POST",
    headers: { "content-type": "application/json" },
    body: JSON.stringify({ airport: "FAOR", score: 80, turnstileToken: "test-token", recordBytes: 10 })
  }), env));
  assert.equal(res.status, 401);
});

test("submit without callsign is 400", async () => {
  const env = createMemoryEnv();
  const session = await signIn(env);
  const { start } = await submit(env, session.accessToken);
  assert.equal(start.status, 400);
  assert.equal(start.body.error, "callsign");
});

test("submit without Turnstile is 400", async () => {
  const env = createMemoryEnv();
  const session = await signIn(env);
  await setCallsign(env, session.accessToken, "FAOR-1");
  const { start } = await submit(env, session.accessToken, { turnstile: "" });
  assert.equal(start.status, 400);
  assert.equal(start.body.error, "turnstile");
});

test("duplicate callsign is 409", async () => {
  const env = createMemoryEnv();
  const first = await signIn(env, "a");
  const second = await signIn(env, "b");
  assert.equal((await setCallsign(env, first.accessToken, "SameSign")).status, 200);
  const taken = await setCallsign(env, second.accessToken, "samesign");
  assert.equal(taken.status, 409);
});

test("complete publishes best score and keeps lower run stored", async () => {
  const env = createMemoryEnv();
  const session = await signIn(env);
  await setCallsign(env, session.accessToken, "CoachOne");

  const high = await submit(env, session.accessToken, { score: 92 });
  assert.equal(high.start.status, 200);
  const id = high.start.body.submissionId;
  const put = await handleRequest(request(`/v1/submissions/${id}/record`, {
    method: "PUT",
    headers: { authorization: "Bearer " + session.accessToken },
    body: high.gzip
  }), env);
  assert.equal(put.status, 200);
  const done = await json(await handleRequest(request(`/v1/submissions/${id}/complete`, {
    method: "POST",
    headers: { authorization: "Bearer " + session.accessToken }
  }), env));
  assert.equal(done.status, 200);

  const low = await submit(env, session.accessToken, { score: 70 });
  await handleRequest(request(`/v1/submissions/${low.start.body.submissionId}/record`, {
    method: "PUT",
    headers: { authorization: "Bearer " + session.accessToken },
    body: low.gzip
  }), env);
  await handleRequest(request(`/v1/submissions/${low.start.body.submissionId}/complete`, {
    method: "POST",
    headers: { authorization: "Bearer " + session.accessToken }
  }), env);

  const board = await json(await handleRequest(request("/v1/boards/FAOR?family=cessna-172"), env));
  assert.equal(board.body.rows.length, 1);
  assert.equal(board.body.rows[0].score, 92);
  assert.equal(board.body.rows[0].aircraftTitle, "Cessna 172 G1000");
  assert.equal(board.body.rows[0].windKt, 8);
  assert.equal(env._tables.submission.length, 2);
});

test("hash mismatch is 409", async () => {
  const env = createMemoryEnv();
  const session = await signIn(env);
  await setCallsign(env, session.accessToken, "HashPilot");
  const started = await submit(env, session.accessToken, { score: 80 });
  const other = recordBytes(10);
  const put = await json(await handleRequest(request(`/v1/submissions/${started.start.body.submissionId}/record`, {
    method: "PUT",
    headers: { authorization: "Bearer " + session.accessToken },
    body: other
  }), env));
  assert.equal(put.status, 409);
});

test("stranger cannot download a recording", async () => {
  const env = createMemoryEnv();
  const owner = await signIn(env, "owner");
  await setCallsign(env, owner.accessToken, "OwnerOne");
  const started = await submit(env, owner.accessToken);
  const id = started.start.body.submissionId;
  await handleRequest(request(`/v1/submissions/${id}/record`, {
    method: "PUT",
    headers: { authorization: "Bearer " + owner.accessToken },
    body: started.gzip
  }), env);
  await handleRequest(request(`/v1/submissions/${id}/complete`, {
    method: "POST",
    headers: { authorization: "Bearer " + owner.accessToken }
  }), env);

  const stranger = await handleRequest(request(`/v1/records/${id}`), env);
  assert.equal(stranger.status, 403);

  const own = await handleRequest(request(`/v1/records/${id}`, {
    headers: { authorization: "Bearer " + owner.accessToken }
  }), env);
  assert.equal(own.status, 200);

  const mod = await handleRequest(request(`/v1/records/${id}`, {
    headers: { authorization: "Bearer mod-token" }
  }), env);
  assert.equal(mod.status, 200);
});

test("moderator hide removes the public row and keeps the recording", async () => {
  const env = createMemoryEnv();
  const session = await signIn(env);
  await setCallsign(env, session.accessToken, "HideMe");
  const started = await submit(env, session.accessToken);
  const id = started.start.body.submissionId;
  await handleRequest(request(`/v1/submissions/${id}/record`, {
    method: "PUT",
    headers: { authorization: "Bearer " + session.accessToken },
    body: started.gzip
  }), env);
  await handleRequest(request(`/v1/submissions/${id}/complete`, {
    method: "POST",
    headers: { authorization: "Bearer " + session.accessToken }
  }), env);
  const hide = await json(await handleRequest(request(`/v1/moderation/submissions/${id}/hide`, {
    method: "POST",
    headers: { authorization: "Bearer mod-token" }
  }), env));
  assert.equal(hide.status, 200);
  const board = await json(await handleRequest(request("/v1/boards/FAOR"), env));
  assert.equal(board.body.rows.length, 0);
  assert.equal(env._records.size, 1);
});

test("delete account removes recordings and public rows", async () => {
  const env = createMemoryEnv();
  const session = await signIn(env);
  await setCallsign(env, session.accessToken, "GoneSoon");
  const started = await submit(env, session.accessToken);
  const id = started.start.body.submissionId;
  await handleRequest(request(`/v1/submissions/${id}/record`, {
    method: "PUT",
    headers: { authorization: "Bearer " + session.accessToken },
    body: started.gzip
  }), env);
  await handleRequest(request(`/v1/submissions/${id}/complete`, {
    method: "POST",
    headers: { authorization: "Bearer " + session.accessToken }
  }), env);
  const deleted = await json(await handleRequest(request("/v1/me", {
    method: "DELETE",
    headers: { authorization: "Bearer " + session.accessToken }
  }), env));
  assert.equal(deleted.status, 200);
  assert.equal(env._records.size, 0);
  const board = await json(await handleRequest(request("/v1/boards/FAOR"), env));
  assert.equal(board.body.rows.length, 0);
});

test("twenty-first submit in one day is rejected", async () => {
  const env = createMemoryEnv();
  const session = await signIn(env);
  await setCallsign(env, session.accessToken, "CapPilot");
  for (let i = 0; i < 20; i++) {
    const started = await submit(env, session.accessToken, { score: 60 + (i % 10) });
    assert.equal(started.start.status, 200);
    await handleRequest(request(`/v1/submissions/${started.start.body.submissionId}/record`, {
      method: "PUT",
      headers: { authorization: "Bearer " + session.accessToken },
      body: started.gzip
    }), env);
    const done = await handleRequest(request(`/v1/submissions/${started.start.body.submissionId}/complete`, {
      method: "POST",
      headers: { authorization: "Bearer " + session.accessToken }
    }), env);
    assert.equal(done.status, 200);
  }
  const extra = await submit(env, session.accessToken, { score: 99 });
  assert.equal(extra.start.status, 429);
});
