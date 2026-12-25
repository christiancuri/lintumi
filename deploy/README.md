# Deployment

Production runs as one Docker Compose stack on a Linux server (amd64), in `/opt/lintumi`.

```
browser, phone, Mac, PC
   |  HTTPS
Cloudflare  --tunnel-->  cloudflared --> caddy:80 --> /api, /health   api:3100 --> MongoDB
                                                  --> /releases       ./releases (Mac and Windows downloads)
                                                  --> everything else web:8080
```

The tunnel goes out from the server, so no port is open to the internet.

| File                 | What it is                                                           |
| -------------------- | -------------------------------------------------------------------- |
| `docker-compose.yml` | The four services: api, web, caddy, cloudflared                      |
| `Caddyfile`          | The internal router                                                  |
| `api.env.example`    | The API's production settings                                        |
| `publish.sh`         | Runs on your computer: builds, sends the images over SSH and deploys |
| `deploy.sh`          | Runs on the server: starts the stack with the given tags             |

Only on the server, never in git: `.env` (the tunnel's token), `api.env` (the API's secrets),
`.tags` (what runs now) and `releases/`.

## 1. Prepare the server, once

It needs Docker with Compose, and SSH access with a key.

1. Make the folders, with your own user as owner:

   ```sh
   sudo install -d -o "$USER" /opt/lintumi /opt/lintumi/releases
   ```

2. Copy `api.env.example` there as `api.env` and fill it in:

   | Setting                    | Notes                                                                                                                             |
   | -------------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
   | `MONGODB_URI`              | A replica set (one member is enough), because the API uses transactions                                                           |
   | `JWT_SECRET`               | `openssl rand -hex 32`. Changing it signs everyone out                                                                            |
   | `ARGON2_PEPPER`            | `openssl rand -hex 32`. Changing or losing it makes every password useless                                                        |
   | `CORS_ORIGIN`              | The address of the site, such as `https://lintumi.com`                                                                            |
   | `REGISTRATION_OPEN`        | `false` stops new accounts                                                                                                        |
   | `GOOGLE_CLIENT_IDS`        | Optional: sign in with Google                                                                                                     |
   | `FCM_SERVICE_ACCOUNT_PATH` | Optional: push. Put the file in `keys/firebase.json`, owned by uid 1000 and mode 400, and write `/run/lintumi/firebase.json` here |

   All settings are explained in [`apps/api/.env.example`](../apps/api/.env.example).

3. Make `.env` with one line, `TUNNEL_TOKEN=` and the token of the tunnel (next step).
4. Let only the owner read them: `chmod 600 .env api.env`.
5. Let the server's address reach MongoDB, if the database has a firewall.

## 2. Cloudflare Tunnel, once

1. Create a tunnel of type Cloudflared and copy its token to `.env`. Skip the connector's
   install: the `cloudflared` container is the connector.
2. Add two public hostnames, your domain and `www`, both with the service `http://caddy:80`.
   Cloudflare makes the DNS records.

Caddy redirects plain HTTP and `www` to `https://` and your domain.

## 3. Deploy

From your computer, with Docker running:

```sh
deploy/publish.sh <ssh host>
```

It builds both images for amd64, loads them on the server over SSH (there is no registry), copies
the tracked files of this folder and runs `deploy.sh`. That one waits until every service is
healthy, writes the tags to `.tags` and restarts Caddy if the Caddyfile changed. It never touches
`.env` or `api.env`.

Then check it:

```sh
curl https://lintumi.com/health      # {"ok":true,"version":"..."}
```

The API is a single instance: live events and rate limits are kept in memory. Do not run two.

## Going back

On the server:

```sh
cd /opt/lintumi
cat .tags                            # what runs now
docker images 'lintumi-*'            # the older tags that are still there
API_TAG=<tag> WEB_TAG=<tag> ./deploy.sh   # either one, or both
./deploy.sh                          # the same tags, with the settings read again
docker compose logs -f api
```

## Mac and Windows releases

`scripts/release.sh` publishes all the apps together. It copies the Mac download and its update feed to
`releases/`, and those of Windows to `releases/windows/`. Caddy serves them at `/releases`. The steps are in
[docs/releasing.md](../docs/releasing.md).

## Backups

- **`api.env`**, in a safe place outside the server. Without `ARGON2_PEPPER` nobody can sign in
  with a password again, and there is no way to reset one.
- **The database** holds accounts and encrypted data. The texts themselves stay on each phone, which
  can send them again.

## Self-hosting

You can run lintumi for yourself. There is no ready-made bundle: you own the setup, the updates and
the backups.

You need:

- A Linux server with Docker, or another way to run the two images.
- MongoDB 8 as a replica set, on the server or managed.
- A domain with HTTPS.

Steps:

1. In `Caddyfile`, change `lintumi.com` and `www.lintumi.com` to your domain, and `CORS_ORIGIN` in
   `api.env` to its address. Then follow the sections above.
2. **Without Cloudflare:** leave `cloudflared` out and put your own HTTPS proxy in front of `caddy:80`.
   Caddy reads the visitor's address from the header `Cf-Connecting-Ip`: change `client_ip_headers` to a
   header that your proxy always **replaces**, or visitors can get around the rate limits. Your proxy
   must also set `X-Forwarded-Proto` and must not buffer `/api/v1/events`.
3. Point the apps at your server:
   - **Web:** nothing to do. It talks to the address it was opened from.
   - **Android:** Settings, Server address, before you create the account.
   - **Mac:** `defaults write com.lintumi.mac server https://your.domain`, then open the app again.
   - **Windows:** on the screen with the QR code, click "Server: lintumi.com" and type your address. If the PC is
     linked, unlink it first.
   - On the Mac and Windows, only `https` is accepted, and updates still come from lintumi.com.
4. After you create your account, set `REGISTRATION_OPEN=false` and run `./deploy.sh`.

The links and legal pages of the site are those of lintumi.com: change them in
[`apps/web/src/config.ts`](../apps/web/src/config.ts) and `apps/web/src/site/content` if others will use your server.
If you change the code and let others use it, the [license](../LICENSE) asks you to offer them your source.
