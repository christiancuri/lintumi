# @lintumi/api

Accounts, device linking, encrypted sync and the command queue. It stores and
forwards ciphertext; it never holds a key. Contract: [docs/api.md](../../docs/api.md).

```sh
pnpm env:init && pnpm db:up          # from the repository root, once
pnpm -F @lintumi/api dev             # http://localhost:3100
```

Configuration: [.env.example](.env.example).

## Layout

```
src/
  main.ts       connect, listen, stop
  infra/        env, logger, database, server, auth hook, errors, rate limits
  modules/      one folder per part of the contract: <name>.routes.ts reads and
                validates the request, <name>.service.ts does the work
test/           the whole API against a real MongoDB
```

## Decisions

- **MongoDB must be a replica set**, because each change to an account is a
  transaction. It writes the user document first, so two for the same account never
  overlap, and the counter commits together with the records it numbers.
- **Device check on every request.** Unlinking works at once, not when the access
  token runs out.
- **Unclaimed devices and pairings** are removed by TTL indexes.
- **Deleting an account** marks it first and removes the user last; a deletion that
  was interrupted is finished at the next start.
- **Push** is off without `FCM_SERVICE_ACCOUNT_PATH`. The phone still finds commands
  when it looks.
