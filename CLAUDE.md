# lintumi: guide for agents

Read [README.md](README.md) for what the product is and [docs/plan.md](docs/plan.md)
for where it is going. This file is how to work on it. `AGENTS.md` is a symlink to it.

## Ground rules

- **Contract first.** `docs/api.md` and `packages/common/src` are the source of
  truth. Change both, then every client the change touches.
- **The server must stay blind.** Never add a field, log line or error that shows
  it a text, number, name or key. New data goes inside an envelope.
- **Crypto changes start at the vectors.** `pnpm -F @lintumi/common vectors` writes
  `vectors/crypto.json` with `node:crypto`, on purpose not with the code in `src`.
  TypeScript, Kotlin and Swift must all pass the same file.
- **Logs** hold ids, counts, states and durations. Never bodies, payloads, tokens,
  emails, phone numbers or addresses. Log an error as `{ err }`: the serializer drops
  its message, where the database driver puts values.
- **Secrets** are never printed or committed. Local ones live in `apps/api/.env`,
  made by `pnpm env:init`.
- **Errors** reach clients as codes from `contract/errors.ts`, never as text.
- **One version for all apps.** Every release ships Android, macOS and Windows with the same number, even if only one
  changed. The number is only in `VERSION`, the notes in `CHANGELOG.md`. See [docs/releasing.md](docs/releasing.md).
- Docs, code and commits in English. Conventional Commits, no attribution lines.

## Code

- TypeScript runs as written: Node strips the types. No enums, decorators,
  parameter properties or namespaces, and relative imports end in `.ts`.
- Dependencies are pinned in the catalogs of `pnpm-workspace.yaml`; a
  `package.json` only says `catalog:<group>`.
- Service modules export themselves as a namespace on their last line
  (`export * as AuthService from "./auth.service.ts";`) and callers import that name.
- Validate client input with `parse(schema, value)`. Never cast.
- **Every write to an account's records goes through `Db.accountTransaction`**, and
  every `seq` comes from its `takeSeqs`. That is what keeps a reader from skipping
  a change; `apps/api/test/sync.integration.test.ts` checks it under load. Publish
  events after the transaction, never inside: it may run more than once.
- The API is a single instance: events and rate limits live in memory.

## Verify before done

| Change           | Run                                            |
| ---------------- | ---------------------------------------------- |
| Any TypeScript   | `pnpm check`                                   |
| API              | `pnpm db:up && pnpm test:integration`          |
| Contract, crypto | Both, and the tests of every client it touches |
| Dockerfile       | `docker build -f apps/api/Dockerfile .`        |

Integration tests make and drop their own databases, and refuse any MongoDB that is
not on this machine.
