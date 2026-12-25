import { Db } from "../../infra/db.ts";
import { logger } from "../../infra/logger.ts";
import { EventsService } from "../events/events.service.ts";

/**
 * Starts the account over for a phone with a new bundle: whatever the old
 * keys sealed can never be read again. All or nothing. The account's `seq`
 * stays where it is, so no change number is ever used twice.
 */
export async function reset(userId: string): Promise<void> {
  const c = Db.data();
  const unlinked = await Db.accountTransaction(userId, async ({ session }) => {
    const linked = await c.devices
      .find({ userId, kind: { $ne: "android" } }, { session })
      .toArray();
    const deviceIds = linked.map((device) => device._id);
    await c.refreshTokens.deleteMany(
      { userId, deviceId: { $in: deviceIds } },
      { session },
    );
    // Their wrapped keys are part of them.
    await c.devices.deleteMany({ _id: { $in: deviceIds } }, { session });
    await c.pairings.deleteMany({ userId }, { session });
    await c.messages.deleteMany({ userId }, { session });
    await c.contacts.deleteMany({ userId }, { session });
    await c.sims.deleteMany({ userId }, { session });
    await c.commands.deleteMany({ userId }, { session });
    await c.attachments.deleteMany({ userId }, { session });
    await c.users.updateOne(
      { _id: userId },
      { $set: { epoch: 1 } },
      { session },
    );
    return deviceIds;
  });
  for (const deviceId of unlinked) EventsService.revoke(userId, deviceId);
  logger.info({ userId, unlinked: unlinked.length }, "Account reset");
}

export * as ResetService from "./reset.service.ts";
