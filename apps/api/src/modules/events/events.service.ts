import { EventBus } from "./event-bus.ts";

/** Open streams of each account's phone. */
const phoneStreams = new Map<string, number>();

export function isPhoneOnline(userId: string): boolean {
  return phoneStreams.has(userId);
}

export function changed(userId: string, seq: number): void {
  EventBus.publish(userId, { type: "change", seq });
}

export function phoneSeen(userId: string, lastSeenAt: number): void {
  EventBus.publish(userId, {
    type: "phone",
    data: { online: isPhoneOnline(userId), lastSeenAt },
  });
}

/** Counts a stream of the phone; call the result once it is closed. */
export function phoneConnected(userId: string): () => void {
  phoneStreams.set(userId, (phoneStreams.get(userId) ?? 0) + 1);
  phoneSeen(userId, Date.now());
  return () => {
    const left = (phoneStreams.get(userId) ?? 1) - 1;
    if (left > 0) phoneStreams.set(userId, left);
    else phoneStreams.delete(userId);
    phoneSeen(userId, Date.now());
  };
}

export function revoke(userId: string, deviceId: string): void {
  EventBus.publish(userId, { type: "revoked", deviceId });
}

export function revokeAccount(userId: string): void {
  EventBus.publish(userId, { type: "revoked" });
}

export * as EventsService from "./events.service.ts";
