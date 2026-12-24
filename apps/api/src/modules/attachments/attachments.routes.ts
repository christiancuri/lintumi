import type { FastifyInstance } from "fastify";
import { z } from "zod";

import {
  EPOCH_HEADER,
  MAX_ATTACHMENT_BYTES,
  NONCE_BYTES,
  TAG_BYTES,
  epochSchema,
  recordIdSchema,
} from "@lintumi/common";

import { requireAuth } from "../../infra/auth-hook.ts";
import { ApiError, parse } from "../../infra/http.ts";
import { RateLimits } from "../../infra/rate-limits.ts";
import { AttachmentsService } from "./attachments.service.ts";

const paramsSchema = z.object({ id: recordIdSchema });
const headersSchema = z.object({
  [EPOCH_HEADER]: z.coerce.number().pipe(epochSchema),
});

export async function attachmentsRoutes(app: FastifyInstance): Promise<void> {
  app.addContentTypeParser(
    "application/octet-stream",
    { parseAs: "buffer" },
    (_request, body, done) => done(null, body),
  );

  app.post(
    "/attachments/:id",
    {
      bodyLimit: MAX_ATTACHMENT_BYTES,
      config: { rateLimit: RateLimits.attachments },
    },
    async (request, reply) => {
      const { id } = parse(paramsSchema, request.params);
      const epoch = parse(headersSchema, request.headers)[EPOCH_HEADER];
      const { body } = request;
      if (!Buffer.isBuffer(body) || body.length < NONCE_BYTES + TAG_BYTES) {
        throw new ApiError(400, "invalid_request");
      }
      await AttachmentsService.put(
        requireAuth(request).userId,
        id,
        epoch,
        body,
      );
      return reply.status(201).send();
    },
  );

  app.get("/attachments/:id", async (request, reply) => {
    const { id } = parse(paramsSchema, request.params);
    const { epoch, data } = await AttachmentsService.get(
      requireAuth(request).userId,
      id,
    );
    return reply
      .type("application/octet-stream")
      .header(EPOCH_HEADER, epoch)
      .send(data);
  });
}
