# lintumi web

The site (`/`, `/pt-br`, privacy, terms, account deletion) and the web app (`/app`).

- The site is plain HTML made at build time from `src/site`, with no script.
- The app is a single page in `src/app`. It links to the phone by QR code
  (`docs/api.md`), keeps the records encrypted in IndexedDB, as they come from
  the API, and decrypts them in memory. One tab syncs; the others follow it.
- `src/config.ts` says what can be downloaded. Changing `ANDROID` there turns
  the APK button into the link to a Google Play test or into the Play badge.

## Commands

| Command        | What it does                                                                                                              |
| -------------- | ------------------------------------------------------------------------------------------------------------------------- |
| `pnpm dev`     | http://localhost:5180, with `/api` sent to http://localhost:3100                                                          |
| `pnpm phone`   | A fake phone with invented texts, to link a browser without Android                                                       |
| `pnpm build`   | The app, then the site's pages, into `dist`                                                                               |
| `pnpm preview` | Serves `dist` with the production headers                                                                                 |
| `pnpm test`    | Unit tests                                                                                                                |
| `pnpm e2e`     | The built app in a headless Chrome with an API and a fake phone of its own. Needs Chrome on macOS and the Mongo container |

`LINTUMI_API_URL` points `dev` and `preview` to another API.

## In production

- Serve `dist` and the API's `/api` from the same origin.
- `/app` and everything under it without an extension is `app/index.html`; a
  site address such as `/privacy` is `privacy/index.html`.
- Send the headers of `src/csp.ts`. The pages carry the policy in a `<meta>`
  too, but only a header can forbid framing.
- `/assets` has hashed names and can be cached forever; nothing else can.
- Do not buffer `/api/v1/events`: it is an event stream.
