import type { FastifyRequest } from "fastify";

import { DevicesService } from "../modules/devices/devices.service.ts";
import { ApiError } from "./http.ts";
import { verifyAccessToken } from "./jwt.ts";

export type Auth = NonNullable<FastifyRequest["auth"]>;

/**
 * Needs a valid access token of a device that still exists, so an unlinked
 * device is out at once and not when its token runs out.
 */
export async function authHook(request: FastifyRequest): Promise<void> {
  // Unknown routes fall through to the 404 handler.
  if (!request.routeOptions.url) return;
  const access = request.routeOptions.config.access ?? "device";
  if (access === "public") return;

  const header = request.headers.authorization ?? "";
  if (!header.startsWith("Bearer ")) throw new ApiError(401, "unauthorized");
  const token = await verifyAccessToken(header.slice("Bearer ".length));
  if (!token.ok) {
    throw new ApiError(401, token.expired ? "token_expired" : "unauthorized");
  }

  const { userId, deviceId } = token.claims;
  const device = await DevicesService.seen(token.claims);
  if (!device) throw new ApiError(401, "session_revoked");
  if (access === "phone" && device.kind !== "android") {
    throw new ApiError(403, "forbidden");
  }
  request.auth = { userId, deviceId, kind: device.kind };
}

export function requireAuth(request: FastifyRequest): Auth {
  if (!request.auth) throw new ApiError(401, "unauthorized");
  return request.auth;
}
