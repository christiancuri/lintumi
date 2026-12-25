import type { Filter } from "mongodb";

import type { Device, DevicesResponse } from "@lintumi/common";

import type { Auth } from "../../infra/auth-hook.ts";
import { Db } from "../../infra/db.ts";
import type { DeviceDoc } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";
import type { AccessTokenClaims } from "../../infra/jwt.ts";
import { EventsService } from "../events/events.service.ts";
import { PhoneService } from "../phone/phone.service.ts";

const SEEN_EVERY_MS = 60_000;

export function toDevice(
  doc: DeviceDoc,
  viewer: Pick<Auth, "deviceId" | "kind">,
): Device {
  return {
    id: doc._id,
    kind: doc.kind,
    name: doc.name,
    createdAt: doc.createdAt,
    lastSeenAt: doc.lastSeenAt,
    current: doc._id === viewer.deviceId,
    pushEnabled: doc.pushToken !== undefined,
    ...(viewer.kind === "android" && { publicKey: doc.publicKey }),
  };
}

/** MongoDB removes unclaimed devices up to a minute late. */
export function active(userId: string): Filter<DeviceDoc> {
  return {
    userId,
    $or: [
      { unclaimedUntil: { $exists: false } },
      { unclaimedUntil: { $gt: new Date() } },
    ],
  };
}

export async function list(auth: Auth): Promise<DevicesResponse> {
  const { users, devices } = Db.data();
  const [user, docs] = await Promise.all([
    users.findOne({ _id: auth.userId }),
    devices.find(active(auth.userId)).sort({ createdAt: 1 }).toArray(),
  ]);
  if (!user) throw new ApiError(401, "session_revoked");
  return { devices: docs.map((doc) => toDevice(doc, auth)), epoch: user.epoch };
}

/** The device of a request, or null when it was revoked. */
export async function seen({
  userId,
  deviceId,
  sessionId,
}: AccessTokenClaims): Promise<DeviceDoc | null> {
  const { devices } = Db.data();
  const device = await devices.findOne({ _id: deviceId, userId });
  // The answer with this session arrived: the token before it is done.
  if (device?.unusedSession === sessionId) {
    await devices.updateOne(
      { _id: deviceId, unusedSession: sessionId },
      { $unset: { unusedSession: "" } },
    );
  }
  const now = Date.now();
  const isPhone = device?.kind === "android";
  const isBack = isPhone && PhoneService.answered(userId);
  const isDue = device && now - device.lastSeenAt >= SEEN_EVERY_MS;
  if (isDue) {
    await devices.updateOne({ _id: deviceId }, { $set: { lastSeenAt: now } });
  }
  if (isBack || (isPhone && isDue)) void PhoneService.announce(userId);
  return device;
}

/**
 * Signs a device out for good: its tokens, its streams and itself. False when
 * the account has no such device.
 */
export async function revoke(
  userId: string,
  deviceId: string,
): Promise<boolean> {
  const { devices, refreshTokens } = Db.data();
  const revoked = await Db.accountTransaction(userId, async ({ session }) => {
    const { deletedCount } = await devices.deleteOne(
      { _id: deviceId, userId },
      { session },
    );
    await refreshTokens.deleteMany({ userId, deviceId }, { session });
    return deletedCount > 0;
  });
  EventsService.revoke(userId, deviceId);
  return revoked;
}

export async function setPushToken(auth: Auth, token: string): Promise<void> {
  const { devices } = Db.data();
  // One installation has one token, whichever account it had before.
  await devices.updateMany(
    { pushToken: token, _id: { $ne: auth.deviceId } },
    { $unset: { pushToken: "" } },
  );
  await devices.updateOne(
    { _id: auth.deviceId, userId: auth.userId },
    { $set: { pushToken: token } },
  );
  void PhoneService.announce(auth.userId);
}

export * as DevicesService from "./devices.service.ts";
