import type { DeviceKey, RotateKeysBody } from "@lintumi/common";

import type { Auth } from "../../infra/auth-hook.ts";
import { Db } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";
import { DevicesService } from "../devices/devices.service.ts";

/** Stores the next epoch's bundle for every linked device, or for none. */
export async function rotate(
  userId: string,
  { epoch, entries }: RotateKeysBody,
): Promise<void> {
  const { users, devices } = Db.data();
  await Db.accountTransaction(userId, async ({ session, user }) => {
    const linked = await devices
      .find(
        { ...DevicesService.active(userId), kind: { $ne: "android" } },
        { session },
      )
      .toArray();
    const byId = new Map(linked.map((device) => [device._id, device]));
    if (entries.some((entry) => !byId.has(entry.deviceId))) {
      throw new ApiError(404, "device_not_found");
    }
    if (entries.length !== linked.length) {
      throw new ApiError(409, "entries_mismatch");
    }
    // The answer to the first try got lost: it is done already.
    const repeated =
      epoch > 1 &&
      epoch === user.epoch &&
      entries.every((entry) => {
        const key = byId.get(entry.deviceId)?.key;
        return key?.epoch === epoch && key.wrapped === entry.wrapped;
      });
    if (repeated) return;
    if (epoch !== user.epoch + 1) throw new ApiError(409, "epoch_conflict");

    for (const { deviceId, publicKey, wrapped } of entries) {
      await devices.updateOne(
        { _id: deviceId },
        { $set: { key: { epoch, publicKey, wrapped } } },
        { session },
      );
    }
    await users.updateOne({ _id: userId }, { $set: { epoch } }, { session });
  });
}

export async function mine(auth: Auth): Promise<DeviceKey> {
  const device = await Db.data().devices.findOne({
    _id: auth.deviceId,
    userId: auth.userId,
  });
  if (!device?.key) throw new ApiError(404, "no_key");
  return device.key;
}

export * as KeysService from "./keys.service.ts";
