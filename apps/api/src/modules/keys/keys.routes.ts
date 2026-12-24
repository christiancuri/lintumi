import type { FastifyInstance } from "fastify";

import { rotateKeysBodySchema } from "@lintumi/common";

import { requireAuth } from "../../infra/auth-hook.ts";
import { parse } from "../../infra/http.ts";
import { KeysService } from "./keys.service.ts";

/** Twenty devices, each with a bundle of up to 64 KB. */
const ROTATE_BODY_LIMIT = 2 * 1024 * 1024;

export async function keysRoutes(app: FastifyInstance): Promise<void> {
  app.post(
    "/keys/rotate",
    { bodyLimit: ROTATE_BODY_LIMIT, config: { access: "phone" } },
    async (request, reply) => {
      const body = parse(rotateKeysBodySchema, request.body);
      await KeysService.rotate(requireAuth(request).userId, body);
      return reply.status(204).send();
    },
  );

  app.get("/keys/me", async (request) =>
    KeysService.mine(requireAuth(request)),
  );
}
