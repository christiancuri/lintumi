import type { RateLimitOptions } from "@fastify/rate-limit";
import type { FastifyRequest } from "fastify";

const MINUTE = 60 * 1000;

function perUser(max: number, timeWindow: number): RateLimitOptions {
  return {
    max,
    timeWindow,
    keyGenerator: (request) => request.auth?.userId ?? request.ip,
  };
}

function bodyEmail(request: FastifyRequest): string {
  const { body } = request;
  if (typeof body !== "object" || body === null || !("email" in body))
    return "";
  return typeof body.email === "string"
    ? body.email.trim().toLowerCase().slice(0, 254)
    : "";
}

/** Counters live in memory: the API runs as a single instance. */
export const RateLimits = {
  register: { max: 10, timeWindow: 60 * MINUTE },
  /** Guessing one account's password. */
  login: {
    max: 10,
    timeWindow: 15 * MINUTE,
    keyGenerator: (request: FastifyRequest) =>
      `${request.ip}|${bodyEmail(request)}`,
  },
  /** Trying many accounts from one address, on top of `login`. */
  loginPerIp: { max: 50, timeWindow: 15 * MINUTE },
  refresh: { max: 60, timeWindow: MINUTE },
  deleteAccount: perUser(5, 15 * MINUTE),
  createPairing: { max: 20, timeWindow: 10 * MINUTE },
  /** A waiting device asks every two seconds or so. */
  claimPairing: { max: 120, timeWindow: MINUTE },
  approvePairing: perUser(30, 10 * MINUTE),
  sync: perUser(600, MINUTE),
  resetSync: perUser(10, 15 * MINUTE),
  attachments: perUser(120, MINUTE),
  commands: perUser(120, MINUTE),
} satisfies Record<string, RateLimitOptions>;
