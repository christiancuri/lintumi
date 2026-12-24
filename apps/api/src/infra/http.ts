import type { z } from "zod";

import type { ErrorCode } from "@lintumi/common";

/** An answer other than success. The code is all the client gets. */
export class ApiError extends Error {
  override name = "ApiError";
  readonly statusCode: number;
  readonly code: ErrorCode;

  constructor(statusCode: number, code: ErrorCode) {
    super(code);
    this.statusCode = statusCode;
    this.code = code;
  }
}

/** Validates client input; anything wrong is a 400. */
export function parse<Schema extends z.ZodType>(
  schema: Schema,
  value: unknown,
): z.infer<Schema> {
  const result = schema.safeParse(value);
  if (!result.success) throw new ApiError(400, "invalid_request");
  return result.data;
}
