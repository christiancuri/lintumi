import { pino } from "pino";

import { Env } from "./env.ts";

/**
 * An error as it may be logged: no message, because the database driver puts
 * values (an email, a payload) in it. The stack keeps its frames only.
 */
export function describeError(error: unknown): Record<string, unknown> {
  if (!(error instanceof Error)) return { type: typeof error };
  const code = "code" in error ? error.code : undefined;
  return {
    type: error.name,
    ...((typeof code === "string" || typeof code === "number") && { code }),
    frames: (error.stack ?? "")
      .split("\n")
      .filter((line) => /^\s+at /.test(line))
      .map((line) => line.trim()),
  };
}

/**
 * Log ids, counts, states and durations. Never bodies, payloads, tokens,
 * emails, phone numbers or client addresses.
 */
export const logger = pino({
  level: Env.LOG_LEVEL,
  base: undefined,
  serializers: { err: describeError },
  // Fastify attaches these to its own lines; ours never need them.
  redact: { paths: ["req", "res"], remove: true },
  ...(Env.NODE_ENV === "development" && {
    transport: {
      target: "pino-pretty",
      options: { translateTime: "SYS:HH:MM:ss.l" },
    },
  }),
});
