import type { FastifyReply, FastifyRequest } from "fastify";

import type { ErrorBody, ErrorCode } from "@lintumi/common";

import { ApiError } from "./http.ts";

const CODES: Record<number, ErrorCode> = {
  413: "payload_too_large",
  415: "unsupported_media_type",
  429: "rate_limited",
};

function statusOf(error: unknown): number {
  const status =
    error instanceof Error && "statusCode" in error ? error.statusCode : 500;
  return typeof status === "number" ? status : 500;
}

/** Every error leaves as `{ error: { code } }`. */
export function errorHandler(
  error: unknown,
  request: FastifyRequest,
  reply: FastifyReply,
): FastifyReply {
  const status = statusOf(error);
  let code: ErrorCode;
  if (error instanceof ApiError) {
    code = error.code;
  } else if (status >= 400 && status < 500) {
    code = CODES[status] ?? "invalid_request";
  } else {
    request.log.error({ err: error }, "Unhandled error");
    return reply.status(500).send({
      error: { code: "internal_error" },
    } satisfies ErrorBody);
  }
  return reply.status(status).send({ error: { code } } satisfies ErrorBody);
}

export function notFoundHandler(
  _request: FastifyRequest,
  reply: FastifyReply,
): FastifyReply {
  return reply.status(404).send({
    error: { code: "not_found" },
  } satisfies ErrorBody);
}
