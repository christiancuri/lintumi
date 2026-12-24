import "fastify";

import type { DeviceKind } from "@lintumi/common";

/** Who may call a route. */
type RouteAccess = "public" | "device" | "phone";

declare module "fastify" {
  interface FastifyRequest {
    /** Set by the auth hook on every route that is not public. */
    auth?: { userId: string; deviceId: string; kind: DeviceKind };
  }
  interface FastifyContextConfig {
    /** "device" (any signed-in device) when left out. */
    access?: RouteAccess;
  }
}
