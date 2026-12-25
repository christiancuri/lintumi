import type { FastifyInstance } from "fastify";

import { requireAuth } from "../../infra/auth-hook.ts";
import { PhoneService } from "../phone/phone.service.ts";
import { SyncService } from "../sync/sync.service.ts";
import { EventBus } from "./event-bus.ts";
import { EventStream } from "./event-stream.ts";

const MAX_STREAMS_PER_DEVICE = 5;

export async function eventsRoutes(app: FastifyInstance): Promise<void> {
  const streams = new Map<string, Set<EventStream>>();

  // An open stream would keep the server from closing.
  app.addHook("preClose", async () => {
    for (const set of streams.values()) for (const stream of set) stream.end();
  });

  app.get("/events", async (request, reply) => {
    const { userId, deviceId, kind } = requireAuth(request);
    const stream = new EventStream();
    const own = streams.get(deviceId) ?? new Set();
    streams.set(deviceId, own.add(stream));
    if (own.size > MAX_STREAMS_PER_DEVICE) {
      const [oldest] = own;
      oldest?.end();
    }

    const disconnected =
      kind === "android" ? PhoneService.connected(userId) : undefined;

    // Listen first, then say where things stand: nothing falls in between.
    const unsubscribe = EventBus.subscribe(userId, (event) => {
      if (event.type === "change") {
        stream.sendEvent("change", { seq: event.seq });
      } else if (event.type === "phone") {
        // The phone does not need news about itself.
        if (kind !== "android") stream.sendEvent("phone", event.data);
      } else if (!event.deviceId || event.deviceId === deviceId) {
        stream.end();
      }
    });
    stream.once("close", () => {
      unsubscribe();
      own.delete(stream);
      if (own.size === 0) streams.delete(deviceId);
      disconnected?.();
    });

    try {
      const [seq, phone] = await Promise.all([
        SyncService.currentSeq(userId),
        PhoneService.status(userId),
      ]);
      stream.sendEvent("phone", phone);
      stream.sendEvent("change", { seq });
    } catch (error) {
      stream.destroy();
      throw error;
    }

    return reply
      .type("text/event-stream")
      .header("cache-control", "no-store, no-transform")
      .header("x-accel-buffering", "no")
      .send(stream);
  });
}
