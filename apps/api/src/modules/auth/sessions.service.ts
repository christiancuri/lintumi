import type { ClientSession } from "mongodb";

import type { Session } from "@lintumi/common";

import { Db } from "../../infra/db.ts";
import type { DeviceDoc, UserDoc } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";
import { signAccessToken } from "../../infra/jwt.ts";
import { logger } from "../../infra/logger.ts";
import { createOpaqueToken, hashOpaqueToken } from "../../infra/tokens.ts";
import { DevicesService } from "../devices/devices.service.ts";
import { judgeRefresh } from "./refresh-policy.ts";

const REFRESH_TTL_MS = 60 * 24 * 60 * 60 * 1000;

/** Starts a session of a device that is already stored. */
export async function issue(
  user: UserDoc,
  device: DeviceDoc,
  session: ClientSession,
): Promise<Session> {
  const { devices, refreshTokens } = Db.data();
  const refreshToken = createOpaqueToken();
  const sessionId = hashOpaqueToken(refreshToken);
  await refreshTokens.insertOne(
    {
      _id: sessionId,
      userId: user._id,
      deviceId: device._id,
      rotatedAt: null,
      expiresAt: new Date(Date.now() + REFRESH_TTL_MS),
    },
    { session },
  );
  await devices.updateOne(
    { _id: device._id },
    { $set: { unusedSession: sessionId } },
    { session },
  );
  return {
    accessToken: await signAccessToken({
      userId: user._id,
      deviceId: device._id,
      sessionId,
    }),
    refreshToken,
    user: { id: user._id, email: user.email },
    device: DevicesService.toDevice(device, {
      deviceId: device._id,
      kind: device.kind,
    }),
  };
}

/**
 * Swaps a refresh token for a new session of the same device. A token whose
 * new session was never used can be swapped again: that answer got lost.
 */
export async function refresh(refreshToken: string): Promise<Session> {
  const { devices, refreshTokens } = Db.data();
  const tokenHash = hashOpaqueToken(refreshToken);
  const known = await refreshTokens.findOne({ _id: tokenHash });
  if (!known || known.expiresAt.getTime() <= Date.now()) {
    throw new ApiError(401, "invalid_refresh_token");
  }
  const { userId, deviceId } = known;

  const result = await Db.accountTransaction(userId, async (tx) => {
    const { session, user } = tx;
    const now = Date.now();
    const token = await refreshTokens.findOne({ _id: tokenHash }, { session });
    if (!token) return "revoked";
    const device = await devices.findOneAndUpdate(
      { _id: deviceId, userId },
      { $set: { lastSeenAt: now } },
      { session, returnDocument: "after" },
    );
    if (!device) return "revoked";
    const { successor } = token;
    const verdict = judgeRefresh(
      {
        rotatedAt: token.rotatedAt,
        replaced: token.replaced ?? false,
        successorUnused:
          successor !== undefined && successor === device.unusedSession,
      },
      now,
    );
    if (verdict !== "rotate") return verdict;
    if (successor) {
      await refreshTokens.updateOne(
        { _id: successor },
        { $set: { replaced: true } },
        { session },
      );
    }
    const next = await issue(user, device, session);
    await refreshTokens.updateOne(
      { _id: tokenHash },
      {
        $set: { rotatedAt: now, successor: hashOpaqueToken(next.refreshToken) },
      },
      { session },
    );
    return next;
  });

  if (result === "concurrent") throw new ApiError(409, "refresh_conflict");
  if (result === "reused") {
    // Someone kept an old token: nobody can tell who is the real device.
    logger.warn({ userId, deviceId }, "Refresh token reused, session revoked");
    await DevicesService.revoke(userId, deviceId);
  }
  if (typeof result === "string") {
    throw new ApiError(401, "invalid_refresh_token");
  }
  return result;
}

export * as SessionsService from "./sessions.service.ts";
