import { Db } from "../../infra/db.ts";
import { logger } from "../../infra/logger.ts";
import { FcmSender, readServiceAccount } from "./fcm.ts";
import { noPush } from "./push-sender.ts";
import type { PushSender, Urgency } from "./push-sender.ts";

let sender = noPush;

/** Without a path, push stays off. A path that does not work stops the API. */
export async function init(serviceAccountPath: string): Promise<void> {
  if (serviceAccountPath) {
    use(new FcmSender(await readServiceAccount(serviceAccountPath)));
  }
  logger.info({ enabled: sender !== noPush }, "Push");
}

export function use(next: PushSender): void {
  sender = next;
}

/** Wakes the account's phone. Never fails: the phone also looks by itself. */
export async function wakePhone(
  userId: string,
  urgency: Urgency,
): Promise<void> {
  try {
    const { devices } = Db.data();
    const phone = await devices.findOne({
      userId,
      kind: "android",
      pushToken: { $exists: true },
    });
    if (!phone?.pushToken) return;
    const result = await sender.wake(phone.pushToken, urgency);
    if (result === "sent") return;
    logger.warn({ userId, result }, "Push not delivered");
    if (result === "unregistered") {
      await devices.updateOne(
        { _id: phone._id, pushToken: phone.pushToken },
        { $unset: { pushToken: "" } },
      );
    }
  } catch (error) {
    logger.warn({ userId, err: error }, "Push failed");
  }
}

export * as PushService from "./push.service.ts";
