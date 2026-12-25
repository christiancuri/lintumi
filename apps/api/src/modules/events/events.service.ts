import { EventBus } from "./event-bus.ts";

export function changed(userId: string, seq: number): void {
  EventBus.publish(userId, { type: "change", seq });
}

export function revoke(userId: string, deviceId: string): void {
  EventBus.publish(userId, { type: "revoked", deviceId });
}

export function revokeAccount(userId: string): void {
  EventBus.publish(userId, { type: "revoked" });
}

export * as EventsService from "./events.service.ts";
