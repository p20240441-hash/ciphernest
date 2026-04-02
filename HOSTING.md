# Hosting the Cipher Nest website (demo / production)

The **desktop app** syncs activity to whatever URL you set in **`CIPHER_NEST_WEB_URL`** (or the default `http://localhost:5177`). Deploy the web app once, then point the app at that URL.

## Recommended hosts for ASP.NET Core + Docker

| Platform | Why use it |
|----------|------------|
| **[Render](https://render.com)** | Connect GitHub repo or deploy Docker image; free tier with limits; HTTPS included. |
| **[Railway](https://railway.app)** | Simple Dockerfile deploy; good for demos. |
| **[Fly.io](https://fly.io)** | Docker globally; small VMs. |
| **[Azure App Service](https://azure.microsoft.com/products/app-service)** | Native .NET support; publish from Visual Studio; strong fit if you already use Azure. |

Use the **`CipherNest.Web/Dockerfile`** from the repo root:

```bash
docker build -f CipherNest.Web/Dockerfile -t ciphernest-web .
```

Set environment variables on the host:

- **`Jwt__Key`** — random string, **at least 32 characters** (required in Production).
- **`ConnectionStrings__DefaultConnection`** — e.g. `Data Source=/app/data/ciphernest.db` and **mount a persistent volume** on `/app/data`, or use a managed database later.

## After deploy

1. Open `https://your-app.onrender.com` (or your URL) — register a user.
2. On **Windows**, set the app to use that URL (PowerShell before starting the app, or System environment variable):

   ```powershell
   setx CIPHER_NEST_WEB_URL "https://your-app.onrender.com"
   ```

   Restart the desktop app so it picks up the variable.

3. Sign in to the app with the **same email and password** as the website. Then encrypt/decrypt — activity should appear on the **Dashboard** within a few seconds.

## Not a fit

- **Netlify / Vercel** — not for long-running ASP.NET Core with SQLite/Identity as built here.

## Security reminder

Use HTTPS in production, rotate `Jwt__Key`, and back up the database/volume.
