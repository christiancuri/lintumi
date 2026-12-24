import type { FastifyInstance } from "fastify";
import { z } from "zod";

import { pushTokenBodySchema } from "@lintumi/common";

import { requireAuth } from "../../infra/auth-hook.ts";
import { ApiError, parse } from "../../infra/http.ts";
import { DevicesService } from "./devices.service.ts";

const paramsSchema = z.object({ id: z.uuid() });

export async function devicesRoutes(app: FastifyInstance): Promise<void> {
  app.get("/devices", async (request) =>
    DevicesService.list(requireAuth(request)),
  );

  app.delete(
    "/devices/:id",
    { config: { access: "phone" } },
    async (request, reply) => {
      const { id } = parse(paramsSchema, request.params);
      if (!(await DevicesService.revoke(requireAuth(request).userId, id))) {
        throw new ApiError(404, "device_not_found");
      }
      return reply.status(204).send();
    },
  );

  app.put(
    "/devices/me/push",
    { config: { access: "phone" } },
    async (request, reply) => {
      const { token } = parse(pushTokenBodySchema, request.body);
      await DevicesService.setPushToken(requireAuth(request), token);
      return reply.status(204).send();
    },
  );
}
