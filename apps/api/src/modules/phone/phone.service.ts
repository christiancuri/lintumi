import { Db } from "../../infra/db.ts";
import type { DeviceDoc } from "../../infra/db.ts";
import { logger } from "../../infra/logger.ts";
import { EventBus } from "../events/event-bus.ts";
import type { Urgency } from "../push/push-sender.ts";
import { PushService } from "../push/push.service.ts";

/** A phone that is on answers a wake-up in a second or two. */
const ANSWER_MS = 60_000;

/** A phone looks by itself several times a day, so this long means it is off. */
const GONE_MS = 24 * 60 * 60 * 1000;

/** Open streams of each account's phone. */
const streams = new Map<string, number>();

/** Accounts whose phone was woken for a text and has not called since. */
const waiting = new Map<string, NodeJS.Timeout>();

/** Accounts whose phone did not answer in time. */
const silent = new Set<string>();

let answerMs = ANSWER_MS;

/** For tests, which cannot wait a minute. */
export function useAnswerTime(ms = ANSWER_MS): void {
  answerMs = ms;
}

type Phone = Pick<DeviceDoc, "lastSeenAt" | "pushToken">;

/** Online: the phone is listening now, or a push can be expected to wake it. */
function isOnline(userId: string, phone: Phone | null): boolean {
  if (streams.has(userId)) return true;
  return (
    phone?.pushToken !== undefined &&
    PushService.isEnabled() &&
    !silent.has(userId) &&
    Date.now() - phone.lastSeenAt < GONE_MS
  );
}

export async function status(
  userId: string,
): Promise<{ online: boolean; lastSeenAt: number | null }> {
  const phone = await Db.data().devices.findOne({ userId, kind: "android" });
  return {
    online: isOnline(userId, phone),
    lastSeenAt: phone?.lastSeenAt ?? null,
  };
}

/** Tells the account's devices how the phone stands. Never fails. */
export async function announce(userId: string): Promise<void> {
  try {
    const { online, lastSeenAt } = await status(userId);
    if (lastSeenAt === null) return;
    EventBus.publish(userId, { type: "phone", data: { online, lastSeenAt } });
  } catch (error) {
    logger.warn({ userId, err: error }, "Phone status not announced");
  }
}

/** On every request of the phone. True when it had been given up on. */
export function answered(userId: string): boolean {
  clearTimeout(waiting.get(userId));
  waiting.delete(userId);
  return silent.delete(userId);
}

/** Counts a stream of the phone; call the result once it is closed. */
export function connected(userId: string): () => void {
  streams.set(userId, (streams.get(userId) ?? 0) + 1);
  void announce(userId);
  return () => {
    const left = (streams.get(userId) ?? 1) - 1;
    if (left > 0) streams.set(userId, left);
    else streams.delete(userId);
    void announce(userId);
  };
}

/** Wakes the phone for a new command. Never fails. */
export async function wake(userId: string, urgency: Urgency): Promise<void> {
  // Before the push: the phone may answer while Google still does.
  if (urgency === "now" && !waiting.has(userId) && !silent.has(userId)) {
    const timer = setTimeout(() => {
      waiting.delete(userId);
      silent.add(userId);
      void announce(userId);
    }, answerMs);
    waiting.set(userId, timer.unref());
  }
  if ((await PushService.wakePhone(userId, urgency)) === "unregistered") {
    await announce(userId);
  }
}

export * as PhoneService from "./phone.service.ts";
