# lintumi API contract (v1)

Source of truth together with `packages/common/src` (zod schemas). Change both, then every client.

Base path `/api/v1`. JSON, camelCase. Times are integer milliseconds since the epoch.
Binary values are base64url without padding (`b64u`). Errors: `{ "error": { "code": "snake_case" } }`
with a proper HTTP status; never user-facing text. Lists never return another account's data: a
foreign id answers 404.

## 1. Crypto (the server only stores and forwards these)

Account bundle, created by the phone, known to linked devices only:

```json
{
  "v": 1,
  "epoch": 1,
  "keys": { "1": "<b64u 32 bytes>" },
  "convKey": "<b64u 32 bytes>"
}
```

- `keys` holds the key of every epoch, so old records stay readable. New records use `epoch`.
- `convKey` never rotates: record ids stay stable.
- Encryption key of an epoch: `HKDF-SHA256(ikm = keys[epoch], salt = 32 zero bytes, info = "lintumi/v1/enc", 32 bytes)`.
- Envelope: `"v1." + epoch + "." + b64u(nonce, 12 random bytes) + "." + b64u(ciphertext || 16-byte tag)`,
  AES-256-GCM. AAD: UTF-8 of `"lintumi/v1|" + kind + "|" + id`. `kind` is `message`, `contact`, `sim`,
  `attachment`, or `command:<type>:<expiresAt>`. `id` is the record's id.
- Ids made by the phone: `b64u(first 16 bytes of HMAC-SHA256(convKey, text))`, text being
  - conversation: `"conv|" + addresses, normalized, sorted by their UTF-8 bytes, joined with ","`
  - message: `"msg|" + installId + "|" + "sms" or "mms" + "|" + provider row id`
  - contact: `"contact|" + normalized address`
  - SIM: `"sim|" + installId + "|" + subscription id`
  - Normalized address: E.164 when it parses as a phone number for the SIM's country, else the
    trimmed lower-case text (short codes, alphanumeric senders).

Linking a device:

1. The new device makes a P-256 ECDH key pair (kept as its device key) and 32 random bytes `s`.
   It creates a pairing with its public key. `s` is never sent to the server.
2. It shows a QR code: `lintumi://link?id=<pairingId>&k=<b64u public key, 65-byte uncompressed>&s=<b64u s>`.
3. The phone scans it, shows the device name, and on approval makes an ephemeral P-256 pair and
   wraps the bundle: `ikm = ecdhSharedX (32 bytes) || s`, `salt = SHA-256(newDevicePub || phoneEphPub)`,
   `info = "lintumi/v1/pair|" + pairingId`, HKDF-SHA256 to 32 bytes, then
   `wrapped = b64u(nonce) + "." + b64u(ciphertext || tag)` over the bundle JSON, AAD = `info`.
4. The new device opens it. A wrong `k` or `s` fails to open, so the server cannot stand in the middle.

Rotation (after an unlink) uses the same wrap with `s` empty, `info = "lintumi/v1/rotate|" + deviceId + "|" + epoch`.
Nothing in a rotation proves that it came from the phone, so a client refuses a new bundle unless its epoch is higher, it
holds every key the client already has, unchanged, and `convKey` is the same. When refused, it keeps the old bundle and
asks to link again.

The phone wraps only for public keys it read from a QR code itself, and keeps them. A `publicKey` from
`GET /devices` is for comparing: if it differs from the kept one, or there is none (a new phone, a
reinstall), the phone must not wrap for that device. It unlinks it, and the user links it again (`/sync/reset`, section 4, does it for all).
Otherwise the server could put its own key there and read the bundle at the next rotation.

A client that meets an envelope with an epoch it has no key for fetches `GET /keys/me`.

Test vectors: `packages/common/vectors/crypto.json`. TypeScript, Kotlin and Swift must all pass them.

## 2. Accounts and sessions

The phone signs in with email and password, or with Google. Browsers and Macs never do: linking gives them a session.
Access token: JWT, 15 min, claims `sub` (user), `did` (device) and `jti` (session). Refresh token: opaque, rotating,
stored hashed. What a refresh token that was already swapped for a new session gets:

| The new session                                          | Since the swap | Answer                                                      |
| -------------------------------------------------------- | -------------- | ----------------------------------------------------------- |
| never used: no request with its access token, no refresh | up to 10 s     | 409 `refresh_conflict`                                      |
| never used                                               | later          | 200, another new session; the unused one can't be refreshed |
| used                                                     | up to 30 s     | 409 `refresh_conflict`                                      |
| used                                                     | later          | 401 `invalid_refresh_token`, and the device is revoked      |

So a lost answer costs nothing: the client keeps its refresh token and sends it again. A refresh token that was replaced
as unused also revokes the device if it ever comes back. What clients do:

- Store the new session **before** using it, and only then drop the old one.
- One refresh at a time. Tabs share the stored session, and read it again before refreshing.
- On 409: read the stored session again. If another tab changed it, use that. If not, the answer got lost: wait 10 s and
  send the same token again.
- On no answer or a 5xx: keep the session and try again later. Only a 401 ends it.

| Method | Path             | Auth    | Body -> Response                                                      |
| ------ | ---------------- | ------- | --------------------------------------------------------------------- |
| POST   | `/auth/register` | -       | `{email, password, device}` -> Session (201)                          |
| POST   | `/auth/login`    | -       | `{email, password, device}` -> Session                                |
| POST   | `/auth/google`   | -       | `{idToken, device}` -> Session; creates the account at the first time |
| POST   | `/auth/refresh`  | -       | `{refreshToken}` -> Session                                           |
| POST   | `/auth/logout`   | yes     | -> 204, revokes this device                                           |
| GET    | `/me`            | yes     | -> `{user, device}`                                                   |
| DELETE | `/me`            | android | `{password}` or `{googleIdToken}` -> 204, deletes everything          |

`device` in: `{kind: "android"|"web"|"macos"|"windows", name, installId}`. Only `android` may register or log in.
Session: `{accessToken, refreshToken, user: {id, email}, device: Device}`.
One active phone per account: logging in on another Android revokes the previous one. The same
`installId` keeps its device id.

Email: trimmed, lower case. Password: 8 to 256 characters. `installId`: 8 to 64 of `A-Z a-z 0-9 _ -`.
Device name: 1 to 80 characters. A refresh token lasts 60 days, and a new one comes with every refresh.
Revoking a device, in any way, removes it from `GET /devices`; its access token stops at once.

401 codes: `token_expired` (refresh), `unauthorized`, `session_revoked` and `invalid_refresh_token` (sign in
or link again), `invalid_credentials` (login), `invalid_google_token` (Google). `DELETE /me` with a wrong password: 403
`invalid_password`.

Signing in with Google:

- `idToken` is an ID token that Google made for one of the server's client ids (`GOOGLE_CLIENT_IDS`), with a verified
  email. Anything else answers 401 `invalid_google_token`. A server without client ids answers 403 `google_disabled`.
- The account belongs to Google's id of the person (`sub`), never to the email. It keeps the email of the first sign-in.
- Accounts are never joined by email, because nobody proves an email when registering with a password. When the email
  has an account with a password: 409 `use_password`. When it has an account of another Google user: 409 `email_taken`.
  The other way round, registering an email that has an account of Google answers 409 `email_taken`, and logging in to
  it with a password 401 `invalid_credentials`.
- An account has one way to sign in, the one it was created with. There is no route to change or reset a password.
- To delete an account of Google, the phone asks Google for a new token, with a random `nonce` so that it does not get
  an old one: it must be of the same person and at most 5 minutes old, otherwise 403 `invalid_google_token`.
- A closed registration (`registration_closed`) also stops new accounts of Google.

## 3. Devices, linking, keys

Clients show a device whose `kind` they do not know by its name, and never refuse the list: new kinds may come.

Device: `{id, kind, name, createdAt, lastSeenAt, current, pushEnabled}`, and `publicKey` when the phone asks
(null for the phone itself). `epoch` is the account key epoch the server knows: 1 from the start, with no call to `/keys/rotate`. A pairing is
approved with the bundle of the current epoch.

| Method | Path                    | Auth    | Body -> Response                                                                                                                            |
| ------ | ----------------------- | ------- | ------------------------------------------------------------------------------------------------------------------------------------------- |
| GET    | `/devices`              | yes     | -> `{devices, epoch}`                                                                                                                       |
| DELETE | `/devices/:id`          | android | -> 204, revokes its session                                                                                                                 |
| PUT    | `/devices/me/push`      | android | `{token}` (FCM) -> 204                                                                                                                      |
| POST   | `/pairings`             | -       | `{publicKey, kind, name}` -> `{id, pollToken, expiresAt}` (5 min); `kind` is `web`, `macos` or `windows`                                    |
| GET    | `/pairings/:id`         | android | -> `{id, kind, name, publicKey, expiresAt}`                                                                                                 |
| POST   | `/pairings/:id/approve` | android | `{publicKey, wrapped}` -> `{device}`                                                                                                        |
| POST   | `/pairings/:id/claim`   | -       | `{pollToken}` -> 202 `{state:"pending"}` or 200 `{session, publicKey, wrapped}`, once                                                       |
| POST   | `/keys/rotate`          | android | `{epoch, entries: [{deviceId, publicKey, wrapped}]}` -> 204; epoch must be current + 1 and entries must cover every linked non-phone device |
| GET    | `/keys/me`              | yes     | -> `{epoch, publicKey, wrapped}` or 404 `no_key`                                                                                            |

The phone checks that `publicKey` from the server equals `k` in the QR code.
Device public keys are returned to the phone in `GET /devices` as `publicKey`.

- Only one approval and one claim succeed: another answers 409 `pairing_used`. An unknown or expired pairing, a
  wrong `pollToken` and one that another account approved answer 404 `pairing_not_found`.
- A device exists from its approval. If it never claims, it goes away when the pairing expires.
- An account has at most 20 linked devices: 409 `device_limit`.
- `/keys/rotate`: 409 `epoch_conflict` for another epoch, 409 `entries_mismatch` when a device is missing, 404
  `device_not_found` for one that is not linked. The very same request again answers 204.
- `/keys/me` only has bundles from rotations: `no_key` until the first one after the device was linked.

## 4. Sync

Each account has a counter. Every change to a message, contact, SIM or command takes the next `seq`.

Message: `{id, conversationId, direction: "in"|"out", at, read, status: "received"|"pending"|"sent"|"delivered"|"failed", payload, seq}`.
Contact and SIM: `{id, payload, seq}`. A deleted record comes as `{id, deleted: true, seq}` with no payload.

Message payload, before encryption:
`{addresses: [string], from: string|null, body, sim: 1|2|null, simId?: string|null, commandId?: string, attachments?: [{id, mime, name, size}]}`.
Contact payload: `{address, name}`.
SIM payload: `{slot: 1|2|null, label: string|null, carrier: string|null, number: string|null, color}`, see below.

- Record ids: 1 to 64 of `A-Z a-z 0-9 _ -`. An attachment's id is made at random by whoever uploads it.
- Largest envelope: 64 KB for a message or a command, 8 KB for a contact or a SIM.
- "Identical" includes the ciphertext: encrypting the same text again makes a new change. Keep what was sent, or
  compare before encrypting.
- An id in both lists ends deleted. Deleting an unknown id does nothing.
- Reading: start with `since=0`, then pass the `seq` of each answer as the next `since`, right away while `hasMore`.
  No change is ever skipped. The `seq` answered by a PUT is not a reading position.

| Method | Path                              | Auth                | Body -> Response                                                                                                                                     |
| ------ | --------------------------------- | ------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------- |
| PUT    | `/sync/messages`                  | android             | `{messages: [Message without seq, with attachments?: [id]], deleted: [id]}` up to 200 -> `{seq}`; upsert by id; an identical record takes no new seq |
| PUT    | `/sync/contacts`                  | android             | `{contacts, deleted}` up to 500 -> `{seq}`                                                                                                           |
| PUT    | `/sync/sims`                      | android             | `{sims, deleted}` up to 50 -> `{seq}`                                                                                                                |
| POST   | `/sync/reset`                     | android             | `{}` -> 204; starts the account over, see below                                                                                                      |
| GET    | `/sync/changes?since=0&limit=500` | yes                 | -> `{messages, contacts, sims, commands, seq, hasMore}` in seq order                                                                                 |
| GET    | `/events`                         | yes                 | SSE. `event: change`, data `{seq}`; `event: phone`, data `{online, lastSeenAt}`; comment ping every 20 s                                             |
| POST   | `/attachments/:id`                | android             | `application/octet-stream` ciphertext up to 5 MB -> 201                                                                                              |
| POST   | `/attachments/:id`                | web, macos, windows | the same, for a text being sent                                                                                                                      |
| GET    | `/attachments/:id`                | yes                 | -> ciphertext                                                                                                                                        |

`/sync/reset` is for a phone that signs in without the account bundle and so makes a new one: it calls it right
after registering or logging in, before anything else. Everything the old keys sealed is unreadable, so it unlinks
every other device and deletes the account's messages, contacts, attachments, commands, pairings and wrapped keys,
all at once or not at all. The epoch is 1 again, that of a new bundle; `seq` goes on from where it was. Never call it
with a bundle in hand: nothing brings the data back, except the phone sending it again.

SIMs: one record for each line the phone has seen while lintumi was installed. One that is taken out keeps its record with `slot: null`,
so that old texts still say where they arrived.

- `label` is the name the user gave it, `carrier` the SIM's carrier or else its network, `number` what the SIM says or what
  the user typed. Any of them can be null: many SIMs do not know their number.
- `color` is `blue`, `violet`, `pink`, `green` or `gray`, chosen by the phone and changed by the user; an unknown one is gray.
  Every client shows a line in its color.
- The name of a line, the same in every client: `label`, else `carrier`, else `SIM <slot>`, else `SIM`. With a number, add `·` and its
  last 4 digits. When two lines in the phone would still read the same, add ` · SIM <slot>`.
- A message says its line in `simId`; `sim` is the slot it was in, for older clients. Without a `simId`, or when its record is not
  there, show the line that is in slot `sim` now only for texts being sent. Others say `SIM <sim>` only where they always did, as
  in the code card: the SIM in that slot may have changed since.
- A linked device sends `simId` and `sim` together. The phone uses `simId`, and answers `failed` with `sim_missing` when that line is not in it.

An attachment body is the raw bytes `nonce || ciphertext || tag` with the epoch in header `x-lintumi-epoch`. The 5 MB
include the nonce and the tag. Uploading an id again replaces it.

The server cannot read which attachment belongs to which message, so the phone says it, to have them deleted together:

- Each message in `PUT /sync/messages` carries `attachments`: the ids in its payload, at most 100, uploaded before the PUT.
  **Always, also when there are none (`[]`).** It is never sent to readers.
- When a message is deleted, its attachments are deleted in the same transaction. Reading one answers 404 `attachment_not_found`.
- What a linked device uploads is for the phone to fetch and send, and is removed 7 days after the upload. The message
  that comes out of it has the phone's own copy.
- A phone up to 0.3.0 does not send the field, and its attachments stay until the account is deleted or reset. After the first
  message with the field, every attachment of the phone that no message claimed is removed 7 days later, unless one claims
  it before. So the app sends all its messages again once after updating, and the orphans left behind go away.

Events:

- The token goes in the `Authorization` header, never in the URL, so browsers read the stream with `fetch`, not
  `EventSource`.
- A stream opens with one `phone` and one `change` that say where things stand. A `change` only means "read
  `/sync/changes`"; its `seq` can be older than one already seen.
- `online` means that the phone has an event stream open, or that a push can be expected to wake it: it registered
  a push token, called in the last 24 h, and has not left a wake-up for a `send` unanswered for 60 s. Any request from
  it ends that silence. `lastSeenAt` is its last request, to the minute; null when the account has no phone.
- The stream ends when the device is unlinked, and when the server restarts. A device has at most 5: a sixth
  closes the oldest.

## 5. Commands (linked device to phone)

Command: `{id, type: "send"|"mark_read"|"delete", payload, state, errorCode, messageId, createdAt, expiresAt, deviceId, seq}`.
`id` is a lower-case UUID made by the sender. `expiresAt` is at most 24 h ahead (with 5 minutes of tolerance for
clocks); otherwise 400 `invalid_expiry`. `errorCode`: up to 64 of `a-z 0-9 _`.

Payloads before encryption: `send` `{addresses, body, sim, simId?, attachments?}`; `mark_read` `{conversationId, upTo}`;
`delete` `{messageIds}` or `{conversationId}`.

States: `queued -> accepted -> sent -> delivered`; or `failed`, `expired`, `uncertain`. Only forward moves; a repeat of the
current state is a no-op 200; anything else is 409 `invalid_transition`. `mark_read` and `delete` end in `sent`.

| From       | To                                                             |
| ---------- | -------------------------------------------------------------- |
| `queued`   | any other state                                                |
| `accepted` | `sent`, `delivered`, `failed`, `expired`, `uncertain`          |
| `sent`     | `delivered`, `failed` (texts only: a delivery report can fail) |
| the others | nothing                                                        |

A queued command past `expiresAt` can no longer be accepted, even before the server has marked it.

| Method | Path                   | Auth    | Body -> Response                                                                                                       |
| ------ | ---------------------- | ------- | ---------------------------------------------------------------------------------------------------------------------- |
| POST   | `/commands`            | yes     | `{id, type, payload, expiresAt}` -> Command (201); same id and body again -> 200; other body -> 409 `command_conflict` |
| GET    | `/commands/pending`    | android | -> `{commands}` queued or accepted, oldest first                                                                       |
| POST   | `/commands/:id/state`  | android | `{state, errorCode?, messageId?}` -> Command                                                                           |
| POST   | `/commands/:id/cancel` | yes     | -> Command; only from `queued`, becomes `failed` with `cancelled`                                                      |

A new command publishes `change` and, when push is configured, sends the phone a data-only
FCM message `{type: "wake"}` with no content: high priority for `send`, normal for the rest, which can wait. The server expires queued commands on its own. `/commands/pending`
answers at most 500. Cancelling a cancelled command again answers 200.

Commands are removed 7 days after they were made, whatever their state. No `seq` is taken and `/sync/changes` says
nothing about it: a client keeps the last state it read. One that was away for longer may never see how a command ended, so
it must not wait for the end of a command older than 7 days. `/commands/:id/state` for a command that is not there
answers 404 `not_found` (not `command_not_found`, which phones up to 0.3.0 do not know): the phone stops reporting it.

## 6. Health

`GET /health` (no prefix) -> `{ok: true, version}`; 503 when the database is down.

## 7. Errors and limits

Every code is in `packages/common/src/contract/errors.ts`. Any route can answer 400 `invalid_request`, 401 (section 2),
403 `forbidden` (a route for the phone only), 413 `payload_too_large`, 415 `unsupported_media_type`, 429 `rate_limited`
(with `Retry-After`, in seconds) and 500 `internal_error`.

| What                      | Limit                                                                    |
| ------------------------- | ------------------------------------------------------------------------ |
| Register                  | 10 per hour and address                                                  |
| Log in                    | 10 per 15 min, address and email; 50 per 15 min and address, with Google |
| Refresh                   | 60 per minute and address                                                |
| Create a pairing          | 20 per 10 min and address                                                |
| Claim a pairing           | 120 per minute and address: ask every 2 seconds                          |
| Read or approve a pairing | 30 per 10 min and account, each                                          |
| Delete the account        | 5 per 15 min and account                                                 |
| Reset the account         | 10 per 15 min and account                                                |
| Sync routes               | 600 per minute and account, each                                         |
| Upload attachments        | 120 per minute and account                                               |
| Create commands           | 120 per minute and account                                               |
