import { API_PREFIX, errorBodySchema } from "@lintumi/common";
import type { ErrorCode } from "@lintumi/common";

/** The server answered with an error. */
export class ApiError extends Error {
  override name = "ApiError";
  readonly status: number;
  readonly code: ErrorCode | "unknown";

  constructor(status: number, code: ErrorCode | "unknown") {
    super(`${status} ${code}`);
    this.status = status;
    this.code = code;
  }
}

/** There was no answer. */
export class NetworkError extends Error {
  override name = "NetworkError";
}

/** Worth trying again later with the very same request. */
export function isTemporary(error: unknown): boolean {
  return (
    error instanceof NetworkError ||
    (error instanceof ApiError && (error.status >= 500 || error.status === 429))
  );
}

export interface RequestOptions {
  method?: "GET" | "POST";
  token?: string;
  json?: object;
  bytes?: Uint8Array<ArrayBuffer>;
  headers?: Record<string, string>;
  signal?: AbortSignal;
}

export async function request(
  path: string,
  { method = "GET", token, json, bytes, headers, signal }: RequestOptions = {},
): Promise<Response> {
  let response: Response;
  try {
    response = await fetch(API_PREFIX + path, {
      method,
      headers: {
        ...(token && { authorization: `Bearer ${token}` }),
        ...(json && { "content-type": "application/json" }),
        ...(bytes && { "content-type": "application/octet-stream" }),
        ...headers,
      },
      body: json ? JSON.stringify(json) : (bytes ?? null),
      signal: signal ?? null,
      credentials: "omit",
      cache: "no-store",
    });
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new NetworkError();
  }
  if (response.ok) return response;
  const body = errorBodySchema.safeParse(
    await response.json().catch(() => null),
  );
  throw new ApiError(
    response.status,
    body.success ? body.data.error.code : "unknown",
  );
}
