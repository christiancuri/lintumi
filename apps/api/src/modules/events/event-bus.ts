import { EventEmitter } from "node:events";

import type { PhoneEvent } from "@lintumi/common";

export type AccountEvent =
  | { type: "change"; seq: number }
  | { type: "phone"; data: PhoneEvent }
  /** Closes the streams of one device, or of all when there is no id. */
  | { type: "revoked"; deviceId?: string };

/** Reaches this process only: the API runs as a single instance. */
const emitter = new EventEmitter();
emitter.setMaxListeners(0);

export function publish(userId: string, event: AccountEvent): void {
  emitter.emit(userId, event);
}

export function subscribe(
  userId: string,
  listener: (event: AccountEvent) => void,
): () => void {
  emitter.on(userId, listener);
  return () => emitter.off(userId, listener);
}

export * as EventBus from "./event-bus.ts";
