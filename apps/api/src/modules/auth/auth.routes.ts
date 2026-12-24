import type { FastifyInstance, FastifyRequest } from "fastify";

import {
  deleteAccountBodySchema,
  googleBodySchema,
  loginBodySchema,
  refreshBodySchema,
  registerBodySchema,
} from "@lintumi/common";

import { requireAuth } from "../../infra/auth-hook.ts";
import { ApiError, parse } from "../../infra/http.ts";
import { RateLimits } from "../../infra/rate-limits.ts";
import { DevicesService } from "../devices/devices.service.ts";
import { AccountService } from "./account.service.ts";
import { SessionsService } from "./sessions.service.ts";

export async function authRoutes(app: FastifyInstance): Promise<void> {
  const perIp = app.createRateLimit(RateLimits.loginPerIp);
  /** One count for both ways to sign in. */
  const limitSignIns = async (request: FastifyRequest) => {
    const limit = await perIp(request);
    if (!limit.isAllowed && limit.isExceeded) {
      throw new ApiError(429, "rate_limited");
    }
  };

  app.post(
    "/auth/register",
    { config: { access: "public", rateLimit: RateLimits.register } },
    async (request, reply) => {
      const body = parse(registerBodySchema, request.body);
      return reply.status(201).send(await AccountService.register(body));
    },
  );

  app.post(
    "/auth/login",
    { config: { access: "public", rateLimit: RateLimits.login } },
    async (request) => {
      await limitSignIns(request);
      return AccountService.login(parse(loginBodySchema, request.body));
    },
  );

  app.post(
    "/auth/google",
    { config: { access: "public" } },
    async (request) => {
      await limitSignIns(request);
      return AccountService.google(parse(googleBodySchema, request.body));
    },
  );

  app.post(
    "/auth/refresh",
    { config: { access: "public", rateLimit: RateLimits.refresh } },
    async (request) => {
      const { refreshToken } = parse(refreshBodySchema, request.body);
      return SessionsService.refresh(refreshToken);
    },
  );

  app.post("/auth/logout", async (request, reply) => {
    const { userId, deviceId } = requireAuth(request);
    await DevicesService.revoke(userId, deviceId);
    return reply.status(204).send();
  });

  app.get("/me", async (request) => AccountService.me(requireAuth(request)));

  app.delete(
    "/me",
    { config: { access: "phone", rateLimit: RateLimits.deleteAccount } },
    async (request, reply) => {
      const proof = parse(deleteAccountBodySchema, request.body);
      await AccountService.remove(requireAuth(request).userId, proof);
      return reply.status(204).send();
    },
  );
}
