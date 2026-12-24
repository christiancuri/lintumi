import { logger } from "../../infra/logger.ts";
import { CommandsService } from "./commands.service.ts";

const EVERY_MS = 5000;

/** Expires commands in the background. Returns the function that stops it. */
export function start(): () => void {
  let running = false;
  const timer = setInterval(() => {
    if (running) return;
    running = true;
    CommandsService.expireDue()
      .catch((error: unknown) =>
        logger.error({ err: error }, "Command expiry failed"),
      )
      .finally(() => {
        running = false;
      });
  }, EVERY_MS);
  return () => clearInterval(timer);
}

export * as CommandExpiry from "./command-expiry.ts";
