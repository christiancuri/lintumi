import type { FastifyInstance } from "fastify";
import { z } from "zod";

import {
  commandIdSchema,
  commandStateBodySchema,
  createCommandBodySchema,
} from "@lintumi/common";
import type { PendingCommandsResponse } from "@lintumi/common";

import { requireAuth } from "../../infra/auth-hook.ts";
import { parse } from "../../infra/http.ts";
import { RateLimits } from "../../infra/rate-limits.ts";
import { CommandsService } from "./commands.service.ts";

const paramsSchema = z.object({ id: commandIdSchema });

export async function commandsRoutes(app: FastifyInstance): Promise<void> {
  app.post(
    "/commands",
    { config: { rateLimit: RateLimits.commands } },
    async (request, reply) => {
      const body = parse(createCommandBodySchema, request.body);
      const { command, created } = await CommandsService.create(
        requireAuth(request),
        body,
      );
      return reply.status(created ? 201 : 200).send(command);
    },
  );

  app.get(
    "/commands/pending",
    { config: { access: "phone" } },
    async (request) =>
      ({
        commands: await CommandsService.pending(requireAuth(request).userId),
      }) satisfies PendingCommandsResponse,
  );

  app.post(
    "/commands/:id/state",
    { config: { access: "phone" } },
    async (request) => {
      const { id } = parse(paramsSchema, request.params);
      const body = parse(commandStateBodySchema, request.body);
      return CommandsService.setState(requireAuth(request).userId, id, body);
    },
  );

  app.post("/commands/:id/cancel", async (request) => {
    const { id } = parse(paramsSchema, request.params);
    return CommandsService.cancel(requireAuth(request).userId, id);
  });
}
