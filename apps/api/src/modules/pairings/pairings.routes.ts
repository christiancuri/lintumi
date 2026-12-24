import type { FastifyInstance } from "fastify";
import { z } from "zod";

import {
  approvePairingBodySchema,
  claimPairingBodySchema,
  createPairingBodySchema,
  recordIdSchema,
} from "@lintumi/common";

import { requireAuth } from "../../infra/auth-hook.ts";
import { parse } from "../../infra/http.ts";
import { RateLimits } from "../../infra/rate-limits.ts";
import { PairingsService } from "./pairings.service.ts";

const paramsSchema = z.object({ id: recordIdSchema });

export async function pairingsRoutes(app: FastifyInstance): Promise<void> {
  app.post(
    "/pairings",
    { config: { access: "public", rateLimit: RateLimits.createPairing } },
    async (request, reply) => {
      const body = parse(createPairingBodySchema, request.body);
      return reply.status(201).send(await PairingsService.create(body));
    },
  );

  app.get(
    "/pairings/:id",
    { config: { access: "phone", rateLimit: RateLimits.approvePairing } },
    async (request) => {
      const { id } = parse(paramsSchema, request.params);
      return PairingsService.get(requireAuth(request), id);
    },
  );

  app.post(
    "/pairings/:id/approve",
    { config: { access: "phone", rateLimit: RateLimits.approvePairing } },
    async (request) => {
      const { id } = parse(paramsSchema, request.params);
      const body = parse(approvePairingBodySchema, request.body);
      return PairingsService.approve(requireAuth(request), id, body);
    },
  );

  app.post(
    "/pairings/:id/claim",
    { config: { access: "public", rateLimit: RateLimits.claimPairing } },
    async (request, reply) => {
      const { id } = parse(paramsSchema, request.params);
      const { pollToken } = parse(claimPairingBodySchema, request.body);
      const result = await PairingsService.claim(id, pollToken);
      return reply.status("state" in result ? 202 : 200).send(result);
    },
  );
}
