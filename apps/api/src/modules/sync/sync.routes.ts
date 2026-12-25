import type { FastifyInstance } from "fastify";

import {
  changesQuerySchema,
  putContactsBodySchema,
  putMessagesBodySchema,
  putSimsBodySchema,
  resetSyncBodySchema,
} from "@lintumi/common";
import type { SeqResponse } from "@lintumi/common";

import { requireAuth } from "../../infra/auth-hook.ts";
import { parse } from "../../infra/http.ts";
import { RateLimits } from "../../infra/rate-limits.ts";
import { ResetService } from "./reset.service.ts";
import { SyncService } from "./sync.service.ts";

/** Room for a full batch of the largest payloads. */
const SYNC_BODY_LIMIT = 14 * 1024 * 1024;

export async function syncRoutes(app: FastifyInstance): Promise<void> {
  const write = {
    bodyLimit: SYNC_BODY_LIMIT,
    config: { access: "phone", rateLimit: RateLimits.sync },
  } as const;

  app.put("/sync/messages", write, async (request) => {
    const body = parse(putMessagesBodySchema, request.body);
    const { userId } = requireAuth(request);
    return {
      seq: await SyncService.putMessages(userId, body),
    } satisfies SeqResponse;
  });

  app.put("/sync/contacts", write, async (request) => {
    const body = parse(putContactsBodySchema, request.body);
    const { userId } = requireAuth(request);
    return {
      seq: await SyncService.putContacts(userId, body),
    } satisfies SeqResponse;
  });

  app.put("/sync/sims", write, async (request) => {
    const body = parse(putSimsBodySchema, request.body);
    const { userId } = requireAuth(request);
    return {
      seq: await SyncService.putSims(userId, body),
    } satisfies SeqResponse;
  });

  app.post(
    "/sync/reset",
    { config: { access: "phone", rateLimit: RateLimits.resetSync } },
    async (request, reply) => {
      parse(resetSyncBodySchema, request.body);
      await ResetService.reset(requireAuth(request).userId);
      return reply.status(204).send();
    },
  );

  app.get(
    "/sync/changes",
    { config: { rateLimit: RateLimits.sync } },
    async (request) => {
      const query = parse(changesQuerySchema, request.query);
      return SyncService.changes(requireAuth(request).userId, query);
    },
  );
}
