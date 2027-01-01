CREATE TABLE account (
  id TEXT PRIMARY KEY,
  provider TEXT NOT NULL,
  provider_subject TEXT NOT NULL,
  callsign TEXT,
  callsign_normalized TEXT,
  created_utc TEXT NOT NULL,
  UNIQUE (provider, provider_subject),
  UNIQUE (callsign_normalized)
);

CREATE TABLE session (
  token_hash TEXT PRIMARY KEY,
  refresh_hash TEXT NOT NULL,
  account_id TEXT NOT NULL,
  expires_utc TEXT NOT NULL,
  refresh_expires_utc TEXT NOT NULL
);

CREATE TABLE oauth_pending (
  state TEXT PRIMARY KEY,
  provider TEXT NOT NULL,
  redirect TEXT NOT NULL,
  challenge TEXT NOT NULL,
  created_utc TEXT NOT NULL
);

CREATE TABLE auth_code (
  code_hash TEXT PRIMARY KEY,
  account_id TEXT NOT NULL,
  challenge TEXT NOT NULL,
  expires_utc TEXT NOT NULL
);

CREATE TABLE turnstile_ticket (
  ticket_hash TEXT PRIMARY KEY,
  expires_utc TEXT NOT NULL
);

CREATE TABLE submission (
  id TEXT PRIMARY KEY,
  account_id TEXT NOT NULL,
  airport TEXT NOT NULL,
  runway TEXT NOT NULL,
  aircraft_family TEXT NOT NULL,
  aircraft_title TEXT NOT NULL,
  score INTEGER NOT NULL,
  grade TEXT NOT NULL,
  wind_kt REAL NOT NULL,
  touchdown_utc TEXT NOT NULL,
  app_version TEXT NOT NULL,
  scorer_version TEXT NOT NULL,
  coach_started INTEGER NOT NULL,
  free_flight INTEGER NOT NULL,
  crash INTEGER NOT NULL,
  record_sha256 TEXT NOT NULL,
  record_key TEXT NOT NULL,
  record_bytes INTEGER NOT NULL,
  report_json TEXT,
  status TEXT NOT NULL,
  created_utc TEXT NOT NULL
);

CREATE INDEX submission_board
  ON submission (airport, aircraft_family, status, score DESC, touchdown_utc ASC);

CREATE TABLE board_best (
  airport TEXT NOT NULL,
  aircraft_family TEXT NOT NULL,
  account_id TEXT NOT NULL,
  submission_id TEXT NOT NULL,
  score INTEGER NOT NULL,
  grade TEXT NOT NULL,
  title TEXT NOT NULL,
  wind_kt REAL NOT NULL,
  runway TEXT NOT NULL,
  callsign TEXT NOT NULL,
  touchdown_utc TEXT NOT NULL,
  PRIMARY KEY (airport, aircraft_family, account_id)
);

CREATE INDEX board_best_rank
  ON board_best (airport, aircraft_family, score DESC, touchdown_utc ASC);

CREATE TABLE submit_day (
  account_id TEXT NOT NULL,
  utc_date TEXT NOT NULL,
  count INTEGER NOT NULL,
  PRIMARY KEY (account_id, utc_date)
);
