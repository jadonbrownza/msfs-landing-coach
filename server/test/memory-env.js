export function createMemoryEnv() {
  const tables = {
    account: [],
    session: [],
    oauth_pending: [],
    auth_code: [],
    turnstile_ticket: [],
    submission: [],
    board_best: [],
    submit_day: []
  };
  const records = new Map();

  const env = {
    TEST_MODE: true,
    PUBLIC_ORIGIN: "https://example.test",
    MODERATOR_TOKEN: "mod-token",
    GOOGLE_CLIENT_ID: "google",
    MICROSOFT_CLIENT_ID: "microsoft",
    TURNSTILE_SITE_KEY: "site",
    DB: {
      prepare(sql) {
        return new Statement(sql, tables);
      }
    },
    RECORDS: {
      async put(key, bytes) { records.set(key, bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes)); },
      async get(key) {
        const value = records.get(key);
        if (!value) return null;
        return {
          body: value,
          async arrayBuffer() { return value.buffer.slice(value.byteOffset, value.byteOffset + value.byteLength); }
        };
      },
      async delete(key) { records.delete(key); }
    },
    _tables: tables,
    _records: records
  };
  return env;
}

class Statement {
  constructor(sql, tables) {
    this.sql = sql.replace(/\s+/g, " ").trim();
    this.tables = tables;
    this.values = [];
  }
  bind(...values) {
    this.values = values;
    return this;
  }
  async first() {
    const rows = await this.all();
    return rows.results[0] || null;
  }
  async all() {
    return { results: this.select() };
  }
  async run() {
    this.mutate();
    return { success: true };
  }
  select() {
    const sql = this.sql;
    const v = this.values;
    if (sql.startsWith("SELECT ticket_hash FROM turnstile_ticket")) {
      return this.tables.turnstile_ticket.filter((row) => row.ticket_hash === v[0] && row.expires_utc > v[1]);
    }
    if (sql.startsWith("SELECT * FROM oauth_pending")) {
      return this.tables.oauth_pending.filter((row) => row.state === v[0]);
    }
    if (sql.startsWith("SELECT * FROM account WHERE provider")) {
      return this.tables.account.filter((row) => row.provider === v[0] && row.provider_subject === v[1]);
    }
    if (sql.startsWith("SELECT * FROM auth_code")) {
      return this.tables.auth_code.filter((row) => row.code_hash === v[0] && row.expires_utc > v[1]);
    }
    if (sql.startsWith("SELECT * FROM session WHERE refresh_hash")) {
      return this.tables.session.filter((row) => row.refresh_hash === v[0] && row.refresh_expires_utc > v[1]);
    }
    if (sql.startsWith("SELECT * FROM session WHERE token_hash")) {
      return this.tables.session.filter((row) => row.token_hash === v[0] && row.expires_utc > v[1]);
    }
    if (sql.startsWith("SELECT * FROM account WHERE id")) {
      return this.tables.account.filter((row) => row.id === v[0]);
    }
    if (sql.startsWith("SELECT id FROM account WHERE callsign_normalized")) {
      return this.tables.account.filter((row) => row.callsign_normalized === v[0] && row.id !== v[1]);
    }
    if (sql.startsWith("SELECT id, record_key FROM submission WHERE account_id")) {
      return this.tables.submission.filter((row) => row.account_id === v[0]);
    }
    if (sql.startsWith("SELECT count FROM submit_day")) {
      return this.tables.submit_day.filter((row) => row.account_id === v[0] && row.utc_date === v[1]);
    }
    if (sql.startsWith("SELECT * FROM submission WHERE id = ? AND airport")) {
      return this.tables.submission.filter((row) => row.id === v[0] && row.airport === v[1] && row.status === "public");
    }
    if (sql.startsWith("SELECT * FROM submission WHERE id")) {
      return this.tables.submission.filter((row) => row.id === v[0]);
    }
    if (sql.startsWith("SELECT callsign FROM account WHERE id")) {
      return this.tables.account.filter((row) => row.id === v[0]);
    }
    if (sql.includes("FROM board_best b")) {
      let rows = this.tables.board_best.filter((row) => row.airport === v[0]);
      let limit = v[1];
      if (sql.includes("aircraft_family")) {
        rows = rows.filter((row) => row.aircraft_family === v[1]);
        limit = v[2];
      }
      rows = rows.map((row) => ({
        ...row,
        live_callsign: this.tables.account.find((account) => account.id === row.account_id)?.callsign
      }));
      rows.sort((a, b) => b.score - a.score || String(a.touchdown_utc).localeCompare(String(b.touchdown_utc)));
      return rows.slice(0, limit);
    }
    if (sql.startsWith("SELECT DISTINCT aircraft_family FROM board_best")) {
      return [...new Set(this.tables.board_best.filter((row) => row.airport === v[0]).map((row) => row.aircraft_family))]
        .sort()
        .map((aircraft_family) => ({ aircraft_family }));
    }
    if (sql.includes("FROM submission s")) {
      const rows = this.tables.submission
        .filter((row) => row.airport === v[0] && row.aircraft_family === v[1] && row.account_id === v[2] && row.status === "public")
        .map((row) => ({ ...row, callsign: this.tables.account.find((account) => account.id === row.account_id)?.callsign }));
      rows.sort((a, b) => b.score - a.score || String(a.touchdown_utc).localeCompare(String(b.touchdown_utc)));
      return rows.slice(0, 1);
    }
    if (sql.startsWith("SELECT account_id FROM board_best")) {
      const rows = this.tables.board_best.filter((row) => row.airport === v[0] && row.aircraft_family === v[1]);
      rows.sort((a, b) => b.score - a.score || String(a.touchdown_utc).localeCompare(String(b.touchdown_utc)));
      return rows;
    }
    throw new Error("Unhandled SELECT: " + sql);
  }
  mutate() {
    const sql = this.sql;
    const v = this.values;
    if (sql.startsWith("INSERT INTO turnstile_ticket")) {
      this.tables.turnstile_ticket.push({ ticket_hash: v[0], expires_utc: v[1] });
      return;
    }
    if (sql.startsWith("DELETE FROM turnstile_ticket")) {
      this.tables.turnstile_ticket = this.tables.turnstile_ticket.filter((row) => row.ticket_hash !== v[0]);
      return;
    }
    if (sql.startsWith("INSERT INTO oauth_pending")) {
      this.tables.oauth_pending.push({ state: v[0], provider: v[1], redirect: v[2], challenge: v[3], created_utc: v[4] });
      return;
    }
    if (sql.startsWith("DELETE FROM oauth_pending")) {
      this.tables.oauth_pending = this.tables.oauth_pending.filter((row) => row.state !== v[0]);
      return;
    }
    if (sql.startsWith("INSERT INTO account")) {
      this.tables.account.push({ id: v[0], provider: v[1], provider_subject: v[2], created_utc: v[3], callsign: null, callsign_normalized: null });
      return;
    }
    if (sql.startsWith("INSERT INTO auth_code")) {
      this.tables.auth_code.push({ code_hash: v[0], account_id: v[1], challenge: v[2], expires_utc: v[3] });
      return;
    }
    if (sql.startsWith("DELETE FROM auth_code")) {
      this.tables.auth_code = this.tables.auth_code.filter((row) => row.code_hash !== v[0]);
      return;
    }
    if (sql.startsWith("DELETE FROM session WHERE refresh_hash")) {
      this.tables.session = this.tables.session.filter((row) => row.refresh_hash !== v[0]);
      return;
    }
    if (sql.startsWith("DELETE FROM session WHERE account_id")) {
      this.tables.session = this.tables.session.filter((row) => row.account_id !== v[0]);
      return;
    }
    if (sql.startsWith("INSERT INTO session")) {
      this.tables.session.push({ token_hash: v[0], refresh_hash: v[1], account_id: v[2], expires_utc: v[3], refresh_expires_utc: v[4] });
      return;
    }
    if (sql.startsWith("UPDATE account SET callsign")) {
      const row = this.tables.account.find((item) => item.id === v[2]);
      if (row) { row.callsign = v[0]; row.callsign_normalized = v[1]; }
      return;
    }
    if (sql.startsWith("UPDATE board_best SET callsign")) {
      for (const row of this.tables.board_best.filter((item) => item.account_id === v[1])) row.callsign = v[0];
      return;
    }
    if (sql.startsWith("DELETE FROM board_best WHERE account_id")) {
      this.tables.board_best = this.tables.board_best.filter((row) => row.account_id !== v[0]);
      return;
    }
    if (sql.startsWith("DELETE FROM board_best WHERE airport")) {
      this.tables.board_best = this.tables.board_best.filter((row) => !(row.airport === v[0] && row.aircraft_family === v[1] && row.account_id === v[2]));
      return;
    }
    if (sql.startsWith("UPDATE submission SET status = 'hidden' WHERE account_id")) {
      for (const row of this.tables.submission.filter((item) => item.account_id === v[0])) row.status = "hidden";
      return;
    }
    if (sql.startsWith("UPDATE submission SET status = 'hidden' WHERE id")) {
      const row = this.tables.submission.find((item) => item.id === v[0]);
      if (row) row.status = "hidden";
      return;
    }
    if (sql.startsWith("UPDATE submission SET status = 'public'")) {
      const row = this.tables.submission.find((item) => item.id === v[0]);
      if (row) row.status = "public";
      return;
    }
    if (sql.startsWith("DELETE FROM submission WHERE account_id")) {
      this.tables.submission = this.tables.submission.filter((row) => row.account_id !== v[0]);
      return;
    }
    if (sql.startsWith("DELETE FROM submit_day")) {
      this.tables.submit_day = this.tables.submit_day.filter((row) => row.account_id !== v[0]);
      return;
    }
    if (sql.startsWith("DELETE FROM account")) {
      this.tables.account = this.tables.account.filter((row) => row.id !== v[0]);
      return;
    }
    if (sql.startsWith("INSERT INTO submission")) {
      this.tables.submission.push({
        id: v[0], account_id: v[1], airport: v[2], runway: v[3], aircraft_family: v[4], aircraft_title: v[5],
        score: v[6], grade: v[7], wind_kt: v[8], touchdown_utc: v[9], app_version: v[10], scorer_version: v[11],
        coach_started: v[12], free_flight: v[13], crash: v[14], record_sha256: v[15], record_key: v[16],
        record_bytes: v[17], report_json: v[18], status: "pending", created_utc: v[19]
      });
      return;
    }
    if (sql.startsWith("UPDATE submission SET record_sha256")) {
      const row = this.tables.submission.find((item) => item.id === v[2]);
      if (row) { row.record_sha256 = v[0]; row.record_bytes = v[1]; }
      return;
    }
    if (sql.startsWith("INSERT INTO submit_day")) {
      const existing = this.tables.submit_day.find((row) => row.account_id === v[0] && row.utc_date === v[1]);
      if (existing) existing.count += 1;
      else this.tables.submit_day.push({ account_id: v[0], utc_date: v[1], count: 1 });
      return;
    }
    if (sql.startsWith("INSERT INTO board_best")) {
      const existing = this.tables.board_best.find((row) => row.airport === v[0] && row.aircraft_family === v[1] && row.account_id === v[2]);
      const next = {
        airport: v[0], aircraft_family: v[1], account_id: v[2], submission_id: v[3], score: v[4], grade: v[5],
        title: v[6], wind_kt: v[7], runway: v[8], callsign: v[9], touchdown_utc: v[10]
      };
      if (existing) Object.assign(existing, next);
      else this.tables.board_best.push(next);
      return;
    }
    throw new Error("Unhandled MUTATE: " + sql);
  }
}
