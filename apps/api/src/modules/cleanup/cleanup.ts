import { logger } from "../../infra/logger.ts";
import { AccountService } from "../auth/account.service.ts";
import { CommandsService } from "../commands/commands.service.ts";

const EVERY_MS = 5000;

async function run(): Promise<void> {
  // First: the commands of a half-deleted account cannot expire.
  await AccountService.finishDeletions();
  await CommandsService.removeOld();
  await CommandsService.expireDue();
}

/** Deletes and expires in the background. Returns the function that stops it. */
export function start(): () => void {
  let running = false;
  const timer = setInterval(() => {
    if (running) return;
    running = true;
    run()
      .catch((error: unknown) => logger.error({ err: error }, "Cleanup failed"))
      .finally(() => {
        running = false;
      });
  }, EVERY_MS);
  return () => clearInterval(timer);
}

export * as Cleanup from "./cleanup.ts";
