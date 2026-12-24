import cors from "@fastify/cors";
import rateLimit from "@fastify/rate-limit";
import Fastify, { LogController } from "fastify";
import type { FastifyBaseLogger, FastifyInstance } from "fastify";

import { API_PREFIX, EPOCH_HEADER } from "@lintumi/common";

import { attachmentsRoutes } from "../modules/attachments/attachments.routes.ts";
import { authRoutes } from "../modules/auth/auth.routes.ts";
import { commandsRoutes } from "../modules/commands/commands.routes.ts";
import { devicesRoutes } from "../modules/devices/devices.routes.ts";
import { eventsRoutes } from "../modules/events/events.routes.ts";
import { healthRoutes } from "../modules/health/health.routes.ts";
import { keysRoutes } from "../modules/keys/keys.routes.ts";
import { pairingsRoutes } from "../modules/pairings/pairings.routes.ts";
import { syncRoutes } from "../modules/sync/sync.routes.ts";
import { authHook } from "./auth-hook.ts";
import { trustProxySetting } from "./client-ip.ts";
import { Env } from "./env.ts";
import { errorHandler, notFoundHandler } from "./error-handler.ts";
import { logger } from "./logger.ts";

const JSON_BODY_LIMIT = 256 * 1024;

export async function buildServer(): Promise<FastifyInstance> {
  const loggerInstance: FastifyBaseLogger = logger;
  const server = Fastify({
    loggerInstance,
    // The onResponse line below replaces Fastify's request logs.
    logController: new LogController({ disableRequestLogging: true }),
    bodyLimit: JSON_BODY_LIMIT,
    trustProxy: trustProxySetting(Env.TRUST_PROXY),
  });

  // The route's pattern, not the URL: no ids and no query strings.
  server.addHook("onResponse", async (request, reply) => {
    request.log.info(
      {
        method: request.method,
        route: request.routeOptions.url ?? "unknown",
        status: reply.statusCode,
        ms: Math.round(reply.elapsedTime),
      },
      "request",
    );
  });

  server.addHook("onRequest", async (_request, reply) => {
    reply.header("cache-control", "no-store");
  });

  await server.register(cors, {
    origin: Env.CORS_ORIGIN.includes("*") ? "*" : Env.CORS_ORIGIN,
    methods: ["GET", "POST", "PUT", "DELETE"],
    allowedHeaders: ["authorization", "content-type", EPOCH_HEADER],
    exposedHeaders: [EPOCH_HEADER, "retry-after"],
    maxAge: 600,
  });

  // Only routes with `config.rateLimit`. After parsing and authentication, so
  // a limit can be per account or per email.
  await server.register(rateLimit, { global: false, hook: "preHandler" });

  server.setErrorHandler(errorHandler);
  server.setNotFoundHandler(notFoundHandler);

  // Like Fastify's own, but an empty body is no body (POST /auth/logout).
  server.removeContentTypeParser("application/json");
  server.addContentTypeParser(
    "application/json",
    { parseAs: "string" },
    (_request, body, done) => {
      const text = body.toString();
      try {
        done(null, text.trim() === "" ? undefined : JSON.parse(text));
      } catch {
        done(Object.assign(new Error("Invalid JSON"), { statusCode: 400 }));
      }
    },
  );

  server.addHook("onRequest", authHook);

  await server.register(healthRoutes);
  await server.register(
    async (api) => {
      await api.register(authRoutes);
      await api.register(devicesRoutes);
      await api.register(pairingsRoutes);
      await api.register(keysRoutes);
      await api.register(syncRoutes);
      await api.register(attachmentsRoutes);
      await api.register(eventsRoutes);
      await api.register(commandsRoutes);
    },
    { prefix: API_PREFIX },
  );

  await server.ready();
  return server;
}
