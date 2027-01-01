# Leaderboard Worker

This Worker serves the `/v1` API and the public board for MSFS Landing Coach.

Jadon creates the Cloudflare account, D1 database, R2 bucket, Turnstile widget, Google OAuth client, and Microsoft Entra app. Secrets stay in Cloudflare. They do not go in git or in the installer.

## Local

```powershell
cd server
copy .dev.vars.example .dev.vars
npx wrangler d1 migrations apply msfs-landing-coach --local
npx wrangler dev
```

## Production

1. Create D1 `msfs-landing-coach` and R2 `msfs-landing-coach-records`.
2. Put the real D1 `database_id` in `wrangler.toml`.
3. Set Worker secrets: `GOOGLE_CLIENT_SECRET`, `MICROSOFT_CLIENT_SECRET`, `TURNSTILE_SECRET`, `SESSION_SIGNING_KEY`, `MODERATOR_TOKEN`.
4. Set vars: `GOOGLE_CLIENT_ID`, `MICROSOFT_CLIENT_ID`, `TURNSTILE_SITE_KEY`, `PUBLIC_ORIGIN`.
5. Apply migrations, then `npx wrangler deploy`.
6. Put the live `workers.dev` URL and Turnstile site key into the Release build before packing 1.0.0.

OAuth redirect URIs:

- Google: `https://<worker>.workers.dev/v1/auth/google/callback` and `https://<worker>.workers.dev/auth/callback/google`
- Microsoft: `https://<worker>.workers.dev/v1/auth/microsoft/callback` and `https://<worker>.workers.dev/auth/callback/microsoft`

Turnstile hostnames: the Worker host, and `127.0.0.1` if the widget page needs it.
