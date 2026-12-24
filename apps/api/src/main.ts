import { Db } from "./infra/db.ts";
import { Env } from "./infra/env.ts";
import { logger } from "./infra/logger.ts";
import { buildServer } from "./infra/server.ts";
import { AccountService } from "./modules/auth/account.service.ts";
import { CommandExpiry } from "./modules/commands/command-expiry.ts";
import { PushService } from "./modules/push/push.service.ts";

await PushService.init(Env.FCM_SERVICE_ACCOUNT_PATH);
await Db.connect(Env.MONGODB_URI, Env.MONGODB_DB);
await AccountService.finishDeletions();
const server = await buildServer();
await server.listen({ port: Env.PORT, host: "0.0.0.0" });
const stopExpiry = CommandExpiry.start();

/** How long open requests may take to finish before their connections are cut. */
const SHUTDOWN_GRACE_MS = 5_000;

let stopping = false;
async function shutdown(signal: string): Promise<void> {
  if (stopping) return;
  stopping = true;
  logger.info({ signal }, "Shutting down");
  stopExpiry();
  const deadline = setTimeout(
    () => server.server.closeAllConnections(),
    SHUTDOWN_GRACE_MS,
  );
  await server.close();
  clearTimeout(deadline);
  await Db.disconnect();
}

process.on("SIGTERM", (signal) => void shutdown(signal));
process.on("SIGINT", (signal) => void shutdown(signal));
