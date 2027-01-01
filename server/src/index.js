const CALLSIGN = /^[A-Za-z0-9][A-Za-z0-9 _.-]{1,22}[A-Za-z0-9]$/;
const MAX_RECORD_BYTES = 8 * 1024 * 1024;
const DAILY_CAP = 20;
const SESSION_DAYS = 30;
const BOARD_CACHE_SECONDS = 15;

export default {
  async fetch(request, env, ctx) {
    try {
      return await handleRequest(request, env, ctx);
    } catch (error) {
      return json({ error: "server_error", message: error.message || "The request failed." }, 500);
    }
  }
};

export async function handleRequest(request, env) {
  const url = new URL(request.url);
  if (request.method === "OPTIONS") return cors(new Response(null, { status: 204 }), env);

  const path = url.pathname.replace(/\/+$/, "") || "/";

  if (request.method === "GET" && path === "/v1/health") {
    return json({ ok: true, version: "1.0.0" });
  }

  if (request.method === "GET" && (path === "/boards" || path.startsWith("/boards/"))) {
    return html(boardPage(path === "/boards" ? "" : decodeURIComponent(path.slice("/boards/".length)), env));
  }

  if (request.method === "GET" && path === "/turnstile") {
    return html(turnstilePage(url, env));
  }

  if (request.method === "POST" && path === "/v1/turnstile/ticket") {
    return issueTicket(request, env);
  }

  const boardMatch = path.match(/^\/v1\/boards\/([^/]+)$/);
  if (request.method === "GET" && boardMatch) {
    return getBoard(decodeURIComponent(boardMatch[1]), url, env);
  }

  const familiesMatch = path.match(/^\/v1\/boards\/([^/]+)\/families$/);
  if (request.method === "GET" && familiesMatch) {
    return getFamilies(decodeURIComponent(familiesMatch[1]), env);
  }

  const entryMatch = path.match(/^\/v1\/boards\/([^/]+)\/entries\/([^/]+)$/);
  if (request.method === "GET" && entryMatch) {
    return getEntry(decodeURIComponent(entryMatch[1]), decodeURIComponent(entryMatch[2]), env);
  }

  if (request.method === "GET" && (path === "/auth/google" || path === "/v1/auth/google/start")) {
    return startAuth("google", url, env);
  }
  if (request.method === "GET" && (path === "/auth/microsoft" || path === "/v1/auth/microsoft/start")) {
    return startAuth("microsoft", url, env);
  }
  if (request.method === "GET" && (path === "/auth/callback/google" || path === "/v1/auth/google/callback")) {
    return finishAuth("google", url, env);
  }
  if (request.method === "GET" && (path === "/auth/callback/microsoft" || path === "/v1/auth/microsoft/callback")) {
    return finishAuth("microsoft", url, env);
  }

  if (request.method === "POST" && path === "/v1/auth/exchange") return exchangeCode(request, env);
  if (request.method === "POST" && path === "/v1/auth/refresh") return refreshSession(request, env);
  if (request.method === "POST" && path === "/v1/auth/logout") return logout(request, env);

  if (path === "/v1/me" && request.method === "GET") return getMe(request, env);
  if (path === "/v1/me" && request.method === "PATCH") return saveCallsign(request, env);
  if (path === "/v1/me/callsign" && request.method === "PUT") return saveCallsign(request, env);
  if (path === "/v1/me" && request.method === "DELETE") return deleteAccount(request, env);

  if (request.method === "POST" && path === "/v1/submissions") return startSubmission(request, env);

  const recordPut = path.match(/^\/v1\/submissions\/([^/]+)\/record$/);
  if (request.method === "PUT" && recordPut) return putRecord(decodeURIComponent(recordPut[1]), request, env);

  const complete = path.match(/^\/v1\/submissions\/([^/]+)\/complete$/);
  if (request.method === "POST" && complete) return completeSubmission(decodeURIComponent(complete[1]), request, env);

  const recording = path.match(/^\/v1\/(?:records|submissions)\/([^/]+)(?:\/recording)?$/);
  if (request.method === "GET" && recording && (path.startsWith("/v1/records/") || path.endsWith("/recording"))) {
    return getRecording(decodeURIComponent(recording[1]), request, env);
  }

  const hide = path.match(/^\/v1\/moderation\/(?:hide|submissions\/([^/]+)\/hide)$/);
  if (request.method === "POST" && (path === "/v1/moderation/hide" || hide)) {
    const body = path === "/v1/moderation/hide" ? await readJson(request) : {};
    const id = hide && hide[1] ? decodeURIComponent(hide[1]) : body.id;
    return hideSubmission(id, request, env);
  }

  return json({ error: "not_found", message: "Unknown path." }, 404);
}

async function issueTicket(request, env) {
  const body = await readJson(request);
  const ok = await verifyTurnstile(body.token, env);
  if (!ok) return json({ error: "turnstile", message: "Turnstile verification failed." }, 400);
  const ticket = randomToken();
  await env.DB.prepare("INSERT INTO turnstile_ticket (ticket_hash, expires_utc) VALUES (?, ?)")
    .bind(await sha256(ticket), plusMinutes(10)).run();
  return json({ ticket, expiresUtc: plusMinutes(10) });
}

async function startAuth(provider, url, env) {
  if (!providerConfigured(provider, env)) {
    return json({ error: "not_configured", message: provider + " sign-in is not configured yet." }, 503);
  }
  const ticket = url.searchParams.get("ticket") || "";
  if (ticket) {
    const row = await env.DB.prepare("SELECT ticket_hash FROM turnstile_ticket WHERE ticket_hash = ? AND expires_utc > ?")
      .bind(await sha256(ticket), now()).first();
    if (!row) return json({ error: "turnstile", message: "The sign-in ticket is missing or expired." }, 400);
    await env.DB.prepare("DELETE FROM turnstile_ticket WHERE ticket_hash = ?").bind(await sha256(ticket)).run();
  } else if (!env.TEST_MODE) {
    return json({ error: "turnstile", message: "Sign-in needs a Turnstile ticket." }, 400);
  }

  const redirect = url.searchParams.get("redirect") || "";
  if (!isLoopback(redirect)) {
    return json({ error: "redirect", message: "The desktop redirect must be a loopback HTTP URL." }, 400);
  }
  const challenge = url.searchParams.get("challenge") || "";
  const state = randomToken();
  await env.DB.prepare("INSERT INTO oauth_pending (state, provider, redirect, challenge, created_utc) VALUES (?, ?, ?, ?, ?)")
    .bind(state, provider, redirect, challenge, now()).run();

  if (env.TEST_MODE) {
    const subject = url.searchParams.get("testSubject") || "test-pilot";
    return finishAuth(provider, new URL(`${origin(env)}/v1/auth/${provider}/callback?code=${encodeURIComponent("test:" + subject)}&state=${encodeURIComponent(state)}`), env);
  }

  const callback = `${origin(env)}/v1/auth/${provider}/callback`;
  const target = provider === "google"
    ? `https://accounts.google.com/o/oauth2/v2/auth?${new URLSearchParams({
        client_id: env.GOOGLE_CLIENT_ID,
        redirect_uri: callback,
        response_type: "code",
        scope: "openid profile",
        state
      })}`
    : `https://login.microsoftonline.com/common/oauth2/v2.0/authorize?${new URLSearchParams({
        client_id: env.MICROSOFT_CLIENT_ID,
        redirect_uri: callback,
        response_type: "code",
        scope: "openid profile",
        state
      })}`;
  return Response.redirect(target, 302);
}

async function finishAuth(provider, url, env) {
  const state = url.searchParams.get("state") || "";
  const pending = await env.DB.prepare("SELECT * FROM oauth_pending WHERE state = ?").bind(state).first();
  if (!pending) return json({ error: "state", message: "The sign-in state is unknown." }, 400);
  await env.DB.prepare("DELETE FROM oauth_pending WHERE state = ?").bind(state).run();

  const code = url.searchParams.get("code") || "";
  if (!code) return redirectLoopback(pending.redirect, { error: "denied", message: "Sign-in was cancelled." });

  const subject = await exchangeProvider(provider, code, pending.challenge, env);
  if (!subject) return redirectLoopback(pending.redirect, { error: "provider", message: "The provider login failed." });

  let account = await env.DB.prepare("SELECT * FROM account WHERE provider = ? AND provider_subject = ?")
    .bind(provider, subject).first();
  if (!account) {
    const id = crypto.randomUUID();
    await env.DB.prepare("INSERT INTO account (id, provider, provider_subject, created_utc) VALUES (?, ?, ?, ?)")
      .bind(id, provider, subject, now()).run();
    account = { id, callsign: null };
  }

  const oneTime = randomToken();
  await env.DB.prepare("INSERT INTO auth_code (code_hash, account_id, challenge, expires_utc) VALUES (?, ?, ?, ?)")
    .bind(await sha256(oneTime), account.id, pending.challenge, plusMinutes(10)).run();
  return redirectLoopback(pending.redirect, { code: oneTime });
}

async function exchangeProvider(provider, code, challenge, env) {
  if (env.TEST_MODE && code.startsWith("test:")) return code.slice(5);
  const callback = `${origin(env)}/v1/auth/${provider}/callback`;
  const body = new URLSearchParams({
    code,
    client_id: provider === "google" ? env.GOOGLE_CLIENT_ID : env.MICROSOFT_CLIENT_ID,
    client_secret: provider === "google" ? env.GOOGLE_CLIENT_SECRET : env.MICROSOFT_CLIENT_SECRET,
    redirect_uri: callback,
    grant_type: "authorization_code"
  });
  const tokenUrl = provider === "google"
    ? "https://oauth2.googleapis.com/token"
    : "https://login.microsoftonline.com/common/oauth2/v2.0/token";
  const tokenRes = await fetch(tokenUrl, { method: "POST", headers: { "content-type": "application/x-www-form-urlencoded" }, body });
  if (!tokenRes.ok) return null;
  const tokens = await tokenRes.json();
  const userUrl = provider === "google"
    ? "https://openidconnect.googleapis.com/v1/userinfo"
    : "https://graph.microsoft.com/oidc/userinfo";
  const userRes = await fetch(userUrl, { headers: { authorization: `Bearer ${tokens.access_token}` } });
  if (!userRes.ok) return null;
  const profile = await userRes.json();
  return profile.sub || null;
}

async function exchangeCode(request, env) {
  const body = await readJson(request);
  const row = await env.DB.prepare("SELECT * FROM auth_code WHERE code_hash = ? AND expires_utc > ?")
    .bind(await sha256(body.code || ""), now()).first();
  if (!row) return json({ error: "code", message: "The sign-in code is missing or expired." }, 400);
  if (row.challenge) {
    const expected = await sha256Base64Url(body.verifier || "");
    if (expected !== row.challenge) return json({ error: "pkce", message: "The sign-in verifier did not match." }, 400);
  }
  await env.DB.prepare("DELETE FROM auth_code WHERE code_hash = ?").bind(row.code_hash).run();
  return json(await createSession(row.account_id, env));
}

async function refreshSession(request, env) {
  const body = await readJson(request);
  const hash = await sha256(body.refreshToken || "");
  const row = await env.DB.prepare("SELECT * FROM session WHERE refresh_hash = ? AND refresh_expires_utc > ?")
    .bind(hash, now()).first();
  if (!row) return json({ error: "session", message: "The session has expired. Sign in again." }, 401);
  await env.DB.prepare("DELETE FROM session WHERE refresh_hash = ?").bind(hash).run();
  return json(await createSession(row.account_id, env));
}

async function logout(request, env) {
  const session = await requireSession(request, env);
  if (session.error) return session.error;
  await env.DB.prepare("DELETE FROM session WHERE account_id = ?").bind(session.account.id).run();
  return json({ ok: true });
}

async function getMe(request, env) {
  const session = await requireSession(request, env);
  if (session.error) return session.error;
  return json({ callsign: session.account.callsign, provider: session.account.provider });
}

async function saveCallsign(request, env) {
  const session = await requireSession(request, env);
  if (session.error) return session.error;
  const body = await readJson(request);
  const callsign = String(body.callsign || "").trim();
  if (callsign.length < 3 || callsign.length > 24 || !CALLSIGN.test(callsign)) {
    return json({ error: "callsign", message: "A callsign must be 3 to 24 characters." }, 400);
  }
  const key = callsign.toLowerCase();
  const taken = await env.DB.prepare("SELECT id FROM account WHERE callsign_normalized = ? AND id != ?")
    .bind(key, session.account.id).first();
  if (taken) return json({ error: "taken", message: "That callsign is already in use." }, 409);
  await env.DB.prepare("UPDATE account SET callsign = ?, callsign_normalized = ? WHERE id = ?")
    .bind(callsign, key, session.account.id).run();
  await env.DB.prepare("UPDATE board_best SET callsign = ? WHERE account_id = ?")
    .bind(callsign, session.account.id).run();
  return json({ callsign, provider: session.account.provider });
}

async function deleteAccount(request, env) {
  const session = await requireSession(request, env);
  if (session.error) return session.error;
  const rows = await env.DB.prepare("SELECT id, record_key FROM submission WHERE account_id = ?")
    .bind(session.account.id).all();
  for (const row of rows.results || []) {
    if (row.record_key) await env.RECORDS.delete(row.record_key);
  }
  await env.DB.prepare("DELETE FROM board_best WHERE account_id = ?").bind(session.account.id).run();
  await env.DB.prepare("UPDATE submission SET status = 'hidden' WHERE account_id = ?").bind(session.account.id).run();
  await env.DB.prepare("DELETE FROM submission WHERE account_id = ?").bind(session.account.id).run();
  await env.DB.prepare("DELETE FROM session WHERE account_id = ?").bind(session.account.id).run();
  await env.DB.prepare("DELETE FROM submit_day WHERE account_id = ?").bind(session.account.id).run();
  await env.DB.prepare("DELETE FROM account WHERE id = ?").bind(session.account.id).run();
  return json({ ok: true });
}

async function startSubmission(request, env) {
  const session = await requireSession(request, env);
  if (session.error) return session.error;
  if (!session.account.callsign) return json({ error: "callsign", message: "Choose a callsign before submitting." }, 400);
  const length = Number(request.headers.get("content-length") || 0);
  if (length > MAX_RECORD_BYTES) return json({ error: "too_large", message: "The submission is larger than 8 MB." }, 413);
  const body = await readJson(request);
  if (!(await verifyTurnstile(body.turnstileToken, env))) {
    return json({ error: "turnstile", message: "Turnstile verification failed." }, 400);
  }
  const airport = String(body.airport || "").trim().toUpperCase();
  const score = Number(body.score);
  if (!airport) return json({ error: "airport", message: "The airport code is empty." }, 400);
  if (!Number.isFinite(score) || score < 0 || score > 100) {
    return json({ error: "score", message: "The score must be between 0 and 100." }, 400);
  }
  const bytes = Number(body.recordBytes || 0);
  if (bytes <= 0 || bytes > MAX_RECORD_BYTES) {
    return json({ error: "record", message: "The landing record is missing or larger than 8 MB." }, 400);
  }
  const today = now().slice(0, 10);
  const day = await env.DB.prepare("SELECT count FROM submit_day WHERE account_id = ? AND utc_date = ?")
    .bind(session.account.id, today).first();
  if ((day?.count || 0) >= DAILY_CAP) {
    return json({ error: "cap", message: "This account has already submitted 20 landings today." }, 429);
  }

  const id = crypto.randomUUID();
  const key = `records/${id}.json.gz`;
  await env.DB.prepare(`INSERT INTO submission (
      id, account_id, airport, runway, aircraft_family, aircraft_title, score, grade, wind_kt, touchdown_utc,
      app_version, scorer_version, coach_started, free_flight, crash, record_sha256, record_key, record_bytes,
      report_json, status, created_utc
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, 'pending', ?)`)
    .bind(
      id,
      session.account.id,
      airport,
      String(body.runway || ""),
      String(body.aircraftFamily || "other"),
      String(body.aircraftTitle || ""),
      Math.round(score),
      String(body.grade || ""),
      Number(body.windKt ?? body.wind ?? 0),
      String(body.touchdownUtc || now()),
      String(body.appVersion || body.coachVersion || ""),
      String(body.scorerVersion || ""),
      body.coachStarted ? 1 : 0,
      body.freeFlight ? 1 : 0,
      body.crash ? 1 : 0,
      String(body.recordSha256 || ""),
      key,
      bytes,
      body.report ? JSON.stringify(body.report) : null,
      now()
    ).run();
  return json({ submissionId: id, id, uploadPath: `/v1/submissions/${id}/record` });
}

async function putRecord(id, request, env) {
  const session = await requireSession(request, env);
  if (session.error) return session.error;
  const row = await env.DB.prepare("SELECT * FROM submission WHERE id = ?").bind(id).first();
  if (!row || row.account_id !== session.account.id) return json({ error: "not_found", message: "Unknown submission." }, 404);
  const bytes = new Uint8Array(await request.arrayBuffer());
  if (bytes.byteLength === 0 || bytes.byteLength > MAX_RECORD_BYTES) {
    return json({ error: "record", message: "The landing record is missing or larger than 8 MB." }, 400);
  }
  const hash = await sha256Bytes(bytes);
  if (row.record_sha256 && row.record_sha256 !== hash) {
    return json({ error: "hash", message: "The recording hash did not match." }, 409);
  }
  await env.RECORDS.put(row.record_key, bytes);
  await env.DB.prepare("UPDATE submission SET record_sha256 = ?, record_bytes = ? WHERE id = ?")
    .bind(hash, bytes.byteLength, id).run();
  return json({ ok: true });
}

async function completeSubmission(id, request, env) {
  const session = await requireSession(request, env);
  if (session.error) return session.error;
  const row = await env.DB.prepare("SELECT * FROM submission WHERE id = ?").bind(id).first();
  if (!row || row.account_id !== session.account.id) return json({ error: "not_found", message: "Unknown submission." }, 404);
  const object = await env.RECORDS.get(row.record_key);
  if (!object) return json({ error: "record", message: "The recording has not been uploaded." }, 400);
  const bytes = new Uint8Array(await object.arrayBuffer());
  const hash = await sha256Bytes(bytes);
  if (row.record_sha256 && row.record_sha256 !== hash) {
    return json({ error: "hash", message: "The recording hash did not match." }, 409);
  }
  const samplesOk = await recordingHasSamples(bytes);
  if (!samplesOk) return json({ error: "samples", message: "The recording has no samples." }, 400);

  await env.DB.prepare("UPDATE submission SET status = 'public' WHERE id = ?").bind(id).run();
  const today = now().slice(0, 10);
  await env.DB.prepare(`INSERT INTO submit_day (account_id, utc_date, count) VALUES (?, ?, 1)
    ON CONFLICT(account_id, utc_date) DO UPDATE SET count = count + 1`)
    .bind(session.account.id, today).run();
  await refreshBest(row.airport, row.aircraft_family, session.account.id, env);
  const rank = await rankFor(row.airport, row.aircraft_family, session.account.id, env);
  return json({ ok: true, submissionId: id, rank, score: row.score });
}

async function getBoard(airport, url, env) {
  const ident = airport.trim().toUpperCase();
  const family = (url.searchParams.get("family") || url.searchParams.get("aircraftFamily") || "").trim();
  const limit = Math.min(50, Math.max(1, Number(url.searchParams.get("limit") || 50)));
  let query = `SELECT b.*, a.callsign AS live_callsign FROM board_best b
     JOIN account a ON a.id = b.account_id
     WHERE b.airport = ?`;
  const binds = [ident];
  if (family && family.toLowerCase() !== "any") {
    query += " AND b.aircraft_family = ?";
    binds.push(family);
  }
  query += " ORDER BY b.score DESC, b.touchdown_utc ASC LIMIT ?";
  binds.push(limit);
  const rows = await env.DB.prepare(query).bind(...binds).all();
  const list = (rows.results || []).map((row, index) => publicRow(row, index + 1));
  return json({ airport: ident, family: family || "any", rows: list }, 200, { "cache-control": `public, max-age=${BOARD_CACHE_SECONDS}` });
}

async function getFamilies(airport, env) {
  const ident = airport.trim().toUpperCase();
  const rows = await env.DB.prepare("SELECT DISTINCT aircraft_family FROM board_best WHERE airport = ? ORDER BY aircraft_family")
    .bind(ident).all();
  return json({ airport: ident, families: (rows.results || []).map((row) => row.aircraft_family) });
}

async function getEntry(airport, id, env) {
  const row = await env.DB.prepare("SELECT * FROM submission WHERE id = ? AND airport = ? AND status = 'public'")
    .bind(id, airport.trim().toUpperCase()).first();
  if (!row) return json({ error: "not_found", message: "Unknown board entry." }, 404);
  const account = await env.DB.prepare("SELECT callsign FROM account WHERE id = ?").bind(row.account_id).first();
  return json({
    ...publicRow({ ...row, title: row.aircraft_title, live_callsign: account?.callsign, submission_id: row.id }, 0),
    report: row.report_json ? JSON.parse(row.report_json) : null
  });
}

async function getRecording(id, request, env) {
  const row = await env.DB.prepare("SELECT * FROM submission WHERE id = ?").bind(id).first();
  if (!row) return json({ error: "not_found", message: "Unknown recording." }, 404);
  const moderator = isModerator(request, env);
  const session = moderator ? null : await requireSession(request, env);
  if (!moderator && session.error) return json({ error: "forbidden", message: "Only the submitting pilot or a moderator can download a recording." }, 403);
  if (!moderator && session.account.id !== row.account_id) {
    return json({ error: "forbidden", message: "Only the submitting pilot or a moderator can download a recording." }, 403);
  }
  const object = await env.RECORDS.get(row.record_key);
  if (!object) return json({ error: "not_found", message: "The recording is gone." }, 404);
  return new Response(object.body, {
    headers: {
      "content-type": "application/gzip",
      "content-disposition": `attachment; filename="${id}.json.gz"`
    }
  });
}

async function hideSubmission(id, request, env) {
  if (!isModerator(request, env)) return json({ error: "forbidden", message: "A moderator token is required." }, 403);
  const row = await env.DB.prepare("SELECT * FROM submission WHERE id = ?").bind(id).first();
  if (!row) return json({ error: "not_found", message: "Unknown submission." }, 404);
  await env.DB.prepare("UPDATE submission SET status = 'hidden' WHERE id = ?").bind(id).run();
  await refreshBest(row.airport, row.aircraft_family, row.account_id, env);
  return json({ ok: true });
}

async function refreshBest(airport, family, accountId, env) {
  const best = await env.DB.prepare(`SELECT s.*, a.callsign FROM submission s
      JOIN account a ON a.id = s.account_id
      WHERE s.airport = ? AND s.aircraft_family = ? AND s.account_id = ? AND s.status = 'public'
      ORDER BY s.score DESC, s.touchdown_utc ASC LIMIT 1`)
    .bind(airport, family, accountId).first();
  if (!best) {
    await env.DB.prepare("DELETE FROM board_best WHERE airport = ? AND aircraft_family = ? AND account_id = ?")
      .bind(airport, family, accountId).run();
    return;
  }
  await env.DB.prepare(`INSERT INTO board_best (
      airport, aircraft_family, account_id, submission_id, score, grade, title, wind_kt, runway, callsign, touchdown_utc
    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
    ON CONFLICT(airport, aircraft_family, account_id) DO UPDATE SET
      submission_id = excluded.submission_id, score = excluded.score, grade = excluded.grade, title = excluded.title,
      wind_kt = excluded.wind_kt, runway = excluded.runway, callsign = excluded.callsign, touchdown_utc = excluded.touchdown_utc`)
    .bind(airport, family, accountId, best.id, best.score, best.grade, best.aircraft_title, best.wind_kt, best.runway, best.callsign, best.touchdown_utc)
    .run();
}

async function rankFor(airport, family, accountId, env) {
  const rows = await env.DB.prepare("SELECT account_id FROM board_best WHERE airport = ? AND aircraft_family = ? ORDER BY score DESC, touchdown_utc ASC")
    .bind(airport, family).all();
  const index = (rows.results || []).findIndex((row) => row.account_id === accountId);
  return index < 0 ? null : index + 1;
}

async function recordingHasSamples(bytes) {
  try {
    const stream = new Blob([bytes]).stream().pipeThrough(new DecompressionStream("gzip"));
    const text = await new Response(stream).text();
    const record = JSON.parse(text);
    return Array.isArray(record.samples) && record.samples.length > 0;
  } catch {
    return false;
  }
}

async function createSession(accountId, env) {
  const account = await env.DB.prepare("SELECT * FROM account WHERE id = ?").bind(accountId).first();
  const accessToken = randomToken();
  const refreshToken = randomToken();
  const expiresUtc = plusDays(SESSION_DAYS);
  await env.DB.prepare("INSERT INTO session (token_hash, refresh_hash, account_id, expires_utc, refresh_expires_utc) VALUES (?, ?, ?, ?, ?)")
    .bind(await sha256(accessToken), await sha256(refreshToken), accountId, expiresUtc, expiresUtc).run();
  return {
    accessToken,
    refreshToken,
    expiresUtc,
    provider: account.provider,
    callsign: account.callsign
  };
}

async function requireSession(request, env) {
  const header = request.headers.get("authorization") || "";
  const token = header.startsWith("Bearer ") ? header.slice(7) : "";
  if (!token) return { error: json({ error: "auth", message: "Sign in first." }, 401) };
  const row = await env.DB.prepare("SELECT * FROM session WHERE token_hash = ? AND expires_utc > ?")
    .bind(await sha256(token), now()).first();
  if (!row) return { error: json({ error: "auth", message: "Sign in first." }, 401) };
  const account = await env.DB.prepare("SELECT * FROM account WHERE id = ?").bind(row.account_id).first();
  if (!account) return { error: json({ error: "auth", message: "Sign in first." }, 401) };
  return { account, session: row };
}

function isModerator(request, env) {
  const header = request.headers.get("authorization") || "";
  const token = header.startsWith("Bearer ") ? header.slice(7) : "";
  return Boolean(env.MODERATOR_TOKEN) && token === env.MODERATOR_TOKEN;
}

async function verifyTurnstile(token, env) {
  if (env.TEST_MODE && token === "test-token") return true;
  if (!token || !env.TURNSTILE_SECRET) return false;
  const body = new URLSearchParams({ secret: env.TURNSTILE_SECRET, response: token });
  const res = await fetch("https://challenges.cloudflare.com/turnstile/v0/siteverify", { method: "POST", body });
  const jsonBody = await res.json();
  return Boolean(jsonBody.success);
}

function providerConfigured(provider, env) {
  if (env.TEST_MODE) return true;
  return provider === "google" ? Boolean(env.GOOGLE_CLIENT_ID) : Boolean(env.MICROSOFT_CLIENT_ID);
}

function publicRow(row, rank) {
  return {
    rank,
    callsign: row.live_callsign || row.callsign,
    score: row.score,
    grade: row.grade,
    aircraftFamily: row.aircraft_family,
    aircraftTitle: row.title || row.aircraft_title,
    runway: row.runway,
    windKt: row.wind_kt,
    touchdownUtc: row.touchdown_utc,
    submissionId: row.submission_id || row.id
  };
}

function boardPage(airport, env) {
  const ident = (airport || "").toUpperCase();
  return `<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>MSFS Landing Coach boards</title>
<style>
body{margin:0;background:#10141a;color:#e7edf2;font:15px/1.45 Segoe UI,sans-serif}
main{max-width:980px;margin:0 auto;padding:28px}
h1{margin:0 0 8px} p{color:#93a0ad}
input,select,button{background:#171d25;color:#e7edf2;border:1px solid #2a3440;border-radius:8px;padding:8px 10px}
table{width:100%;border-collapse:collapse;margin-top:16px}
th,td{text-align:left;padding:8px;border-bottom:1px solid #2a3440}
a{color:#d7a441}
</style></head>
<body><main>
<h1>MSFS Landing Coach boards</h1>
<p>Public airport boards. Practice in the coach needs no account. Recordings stay off this page.</p>
<form id="pick">
  <input id="icao" value="${escapeHtml(ident)}" placeholder="FAOR" maxlength="8">
  <select id="family"><option value="">Any family</option></select>
  <button type="submit">Open board</button>
</form>
<table><thead><tr><th>Rank</th><th>Callsign</th><th>Title</th><th>Family</th><th>Runway</th><th>Score</th><th>Grade</th><th>Wind</th><th>Date</th></tr></thead>
<tbody id="rows"></tbody></table>
<p id="status"></p>
<script>
const icao = document.getElementById("icao");
const family = document.getElementById("family");
async function load() {
  const code = icao.value.trim().toUpperCase();
  if (!code) return;
  history.replaceState(null, "", "/boards/" + code);
  const fam = family.value;
  const board = await fetch("/v1/boards/" + code + (fam ? "?family=" + encodeURIComponent(fam) : "")).then(r => r.json());
  const families = await fetch("/v1/boards/" + code + "/families").then(r => r.json());
  family.innerHTML = '<option value="">Any family</option>' + (families.families || []).map(f => '<option' + (f===fam?' selected':'') + '>' + f + '</option>').join("");
  document.getElementById("rows").innerHTML = (board.rows || []).map(row =>
    "<tr><td>" + row.rank + "</td><td>" + escape(row.callsign) + "</td><td>" + escape(row.aircraftTitle) + "</td><td>" + escape(row.aircraftFamily) + "</td><td>" + escape(row.runway) + "</td><td>" + row.score + "</td><td>" + escape(row.grade) + "</td><td>" + row.windKt + " kt</td><td>" + escape(row.touchdownUtc) + "</td></tr>"
  ).join("");
  document.getElementById("status").textContent = (board.rows || []).length ? "" : "No public rows for this airport yet.";
}
function escape(value){return String(value||"").replace(/[&<>"]/g, c => ({"&":"&amp;","<":"&lt;",">":"&gt;","\\"":"&quot;"}[c]));}
document.getElementById("pick").onsubmit = (event) => { event.preventDefault(); load(); };
if (icao.value) load();
</script>
</main></body></html>`;
}

function turnstilePage(url, env) {
  const redirect = url.searchParams.get("redirect") || "";
  const siteKey = env.TURNSTILE_SITE_KEY || "";
  if (!isLoopback(redirect)) {
    return "<p>The desktop redirect must be a loopback URL.</p>";
  }
  if (env.TEST_MODE) {
    return `<p>Test mode</p><script>location.replace(${JSON.stringify(redirect + (redirect.includes("?") ? "&" : "?") + "token=test-token")})</script>`;
  }
  return `<!DOCTYPE html><html><head><meta charset="utf-8"><title>Confirm</title>
<script src="https://challenges.cloudflare.com/turnstile/v0/api.js" async defer></script></head>
<body style="font-family:Segoe UI,sans-serif;background:#10141a;color:#e7edf2;padding:32px">
<h1>MSFS Landing Coach</h1>
<p>Confirm you are a person, then return to the coach.</p>
<div class="cf-turnstile" data-sitekey="${escapeHtml(siteKey)}" data-callback="done"></div>
<script>
function done(token){
  const redirect = ${JSON.stringify(redirect)};
  location.replace(redirect + (redirect.includes("?") ? "&" : "?") + "token=" + encodeURIComponent(token));
}
</script></body></html>`;
}

function isLoopback(value) {
  try {
    const url = new URL(value);
    return url.protocol === "http:" && (url.hostname === "127.0.0.1" || url.hostname === "localhost");
  } catch {
    return false;
  }
}

function redirectLoopback(redirect, params) {
  const url = new URL(redirect);
  for (const [key, value] of Object.entries(params)) url.searchParams.set(key, value);
  return Response.redirect(url.toString(), 302);
}

async function readJson(request) {
  try { return await request.json(); } catch { return {}; }
}

function json(body, status = 200, extra = {}) {
  return cors(new Response(JSON.stringify(body), {
    status,
    headers: { "content-type": "application/json; charset=utf-8", ...extra }
  }));
}

function html(body) {
  return cors(new Response(body, { headers: { "content-type": "text/html; charset=utf-8" } }));
}

function cors(response, env) {
  const headers = new Headers(response.headers);
  headers.set("access-control-allow-origin", "*");
  headers.set("access-control-allow-headers", "authorization, content-type");
  headers.set("access-control-allow-methods", "GET,POST,PUT,PATCH,DELETE,OPTIONS");
  return new Response(response.body, { status: response.status, headers });
}

function origin(env) {
  return (env.PUBLIC_ORIGIN || "https://msfs-landing-coach-api.workers.dev").replace(/\/+$/, "");
}

function now() { return new Date().toISOString(); }
function plusMinutes(minutes) { return new Date(Date.now() + minutes * 60000).toISOString(); }
function plusDays(days) { return new Date(Date.now() + days * 86400000).toISOString(); }

function randomToken() {
  const bytes = crypto.getRandomValues(new Uint8Array(32));
  return [...bytes].map((b) => b.toString(16).padStart(2, "0")).join("");
}

async function sha256(text) {
  return sha256Bytes(new TextEncoder().encode(text));
}

async function sha256Bytes(bytes) {
  const hash = await crypto.subtle.digest("SHA-256", bytes);
  return [...new Uint8Array(hash)].map((b) => b.toString(16).padStart(2, "0")).join("");
}

async function sha256Base64Url(text) {
  const hash = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text));
  const bytes = new Uint8Array(hash);
  let binary = "";
  for (const b of bytes) binary += String.fromCharCode(b);
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/g, "");
}

function escapeHtml(value) {
  return String(value || "").replace(/[&<>"]/g, (ch) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[ch]));
}
