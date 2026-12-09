# Deploy AutoBooks on Vercel (Docker)

## a) MongoDB Atlas
1. Create a cluster and a database user. Copy the connection string.
2. Network Access: allow `0.0.0.0/0`. This is not ideal for real systems. It is fine for a school project.
3. The app creates collections on first run: `books`, `inventory`, `users`, `loans`, `borrowers`, `dataProtectionKeys`, `appState`.

## b) Deploy
Install the Vercel CLI, then deploy from this folder:

```
npm install -g vercel
vercel login
vercel deploy --prod
```

Or import the GitHub repo in the Vercel dashboard. Vercel builds `Dockerfile.vercel` and runs it as a Function. It scales to zero when idle.

## c) Fix framework detection
If Vercel detected another framework, run:

```
vercel project update --framework container --yes
```

`vercel.json` already sets `"framework": "container"`, and `Dockerfile.vercel` takes precedence over detected frameworks.

## d) Environment variables (Vercel project settings)
Set these for Production:

- `MongoDb__ConnectionString` — your Atlas connection string
- `MongoDb__DatabaseName` — e.g. `AutoBooksLMS`
- `ASPNETCORE_ENVIRONMENT` — `Production`
- `ADMIN_EMAIL` — first admin email (used only if no admin exists)
- `ADMIN_PASSWORD` — first admin password (used only if no admin exists; change it right after first login)
- `CRON_SECRET` — a long random string (letters and numbers only, at least 16 characters). Vercel Cron sends it as `Authorization: Bearer ...`.

Do not commit real values. `appsettings.json` holds placeholders only.

## e) First login
Sign in with `ADMIN_EMAIL` / `ADMIN_PASSWORD`, then change the password immediately. The account is forced to change it on first sign-in.

## f) Cold starts
The first request after idle can be slow. Open the site a few minutes before the defense.

## Cron
`vercel.json` runs `GET /internal/mark-overdue` daily at 01:00 UTC. Without `CRON_SECRET` set, the endpoint returns 404. With a wrong secret, 401. Staff pages also update overdue loans on demand (at most once every 10 minutes), so numbers are right even if cron does not run.

## Post-deploy checklist
- [ ] Login works, then change the admin password
- [ ] Logout works, and login survives a redeploy (cookies stored in MongoDB keys)
- [ ] Discover page loads
- [ ] Add a book with ISBN lookup
- [ ] Checkout and return a book
- [ ] Audit log shows the actions
- [ ] Login video loads (`/media/login-bg.webm`)
- [ ] `/internal/mark-overdue` returns 401 without the secret, 404 if `CRON_SECRET` is unset
- [ ] `/healthz` returns 200
