import type { FastifyInstance } from "fastify";

import { Db } from "../../infra/db.ts";
import { APP_VERSION } from "../../infra/version.ts";

export async function healthRoutes(app: FastifyInstance): Promise<void> {
  app.get("/health", { config: { access: "public" } }, async (_req, reply) => {
    const ok = await Db.isUp();
    return reply.status(ok ? 200 : 503).send({ ok, version: APP_VERSION });
  });
}
