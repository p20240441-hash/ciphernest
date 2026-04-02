# Cipher Nest — Web

Production-ready ASP.NET Core 8 site: registration, cookie login, activity dashboard, JWT API for the desktop app.

## Run locally

```bash
cd CipherNest.Web
dotnet run --launch-profile https
```

- HTTPS: `https://localhost:7223` (HTTP: `http://localhost:5177`)
- In **Development**, HTTPS redirection is disabled so HTTP API calls from the desktop app work without certificate trust issues.

## Configuration (production)

| Setting | Description |
|--------|-------------|
| `ConnectionStrings__DefaultConnection` | SQLite path, e.g. `Data Source=/app/data/ciphernest.db` |
| `Jwt__Key` | **Required.** At least **32 characters**. Generate a random secret. |
| `Jwt__Issuer` / `Jwt__Audience` | Optional overrides (defaults: `CipherNest`, `CipherNest.Api`) |
| `ASPNETCORE_ENVIRONMENT` | `Production` |

Never commit real production secrets. Use environment variables or a secret manager.

## API (desktop / automation)

- `POST /api/v1/auth/token` — JSON `{ "email", "password" }` → `{ "accessToken", "tokenType", "expiresIn" }`
- `GET /api/v1/auth/me` — Bearer JWT
- `GET /api/v1/activity` — list activity (newest first)
- `POST /api/v1/activity` — body: `{ "utc"?, "kind", "success", "inputFile"?, "outputFile"?, "errorHint"? }`

Example (curl):

```bash
curl -s -X POST http://localhost:5177/api/v1/auth/token -H "Content-Type: application/json" -d "{\"email\":\"a@b.com\",\"password\":\"yourpassword\"}"
```

## Docker

From repo root (parent of `CipherNest.Web`):

```bash
docker build -f CipherNest.Web/Dockerfile -t ciphernest-web .
docker run -p 8080:8080 -e Jwt__Key="YOUR_32_CHAR_MIN_SECRET_HERE_RANDOM" -v ciphernest-data:/app/data ciphernest-web
```

## Database

EF Core migrations live in `Data/Migrations`. At startup the app runs `MigrateAsync()` so the SQLite file is created or upgraded automatically.
