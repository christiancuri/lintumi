import { randomBytes, randomUUID } from "node:crypto";

import { MAX_LINKED_DEVICES } from "@lintumi/common";
import type {
  ApprovePairingBody,
  ApprovePairingResponse,
  ClaimedPairing,
  CreatePairingBody,
  CreatePairingResponse,
  Pairing,
  PendingPairing,
} from "@lintumi/common";

import type { Auth } from "../../infra/auth-hook.ts";
import { Db } from "../../infra/db.ts";
import type { DeviceDoc } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";
import { logger } from "../../infra/logger.ts";
import { createOpaqueToken, hashOpaqueToken } from "../../infra/tokens.ts";
import { SessionsService } from "../auth/sessions.service.ts";
import { DevicesService } from "../devices/devices.service.ts";

const PAIRING_TTL_MS = 5 * 60 * 1000;

const notFound = () => new ApiError(404, "pairing_not_found");

export async function create(
  body: CreatePairingBody,
): Promise<CreatePairingResponse> {
  const id = randomBytes(16).toString("base64url");
  const pollToken = createOpaqueToken();
  const expiresAt = Date.now() + PAIRING_TTL_MS;
  await Db.data().pairings.insertOne({
    _id: id,
    pollTokenHash: hashOpaqueToken(pollToken),
    publicKey: body.publicKey,
    kind: body.kind,
    name: body.name,
    state: "pending",
    expiresAt: new Date(expiresAt),
  });
  return { id, pollToken, expiresAt };
}

export async function get(auth: Auth, id: string): Promise<Pairing> {
  const pairing = await Db.data().pairings.findOne({
    _id: id,
    expiresAt: { $gt: new Date() },
    $or: [{ state: "pending" }, { userId: auth.userId }],
  });
  if (!pairing) throw notFound();
  return {
    id,
    kind: pairing.kind,
    name: pairing.name,
    publicKey: pairing.publicKey,
    expiresAt: pairing.expiresAt.getTime(),
  };
}

/** The phone accepts the new device, which exists from here on. */
export async function approve(
  auth: Auth,
  id: string,
  answer: ApprovePairingBody,
): Promise<ApprovePairingResponse> {
  const { userId } = auth;
  const { pairings, devices } = Db.data();
  const device = await Db.accountTransaction(userId, async ({ session }) => {
    const now = Date.now();
    const deviceId = randomUUID();
    const pairing = await pairings.findOneAndUpdate(
      { _id: id, state: "pending", expiresAt: { $gt: new Date(now) } },
      { $set: { state: "approved", userId, deviceId, answer } },
      { session },
    );
    if (!pairing) {
      const used = await pairings.findOne({ _id: id, userId }, { session });
      throw used ? new ApiError(409, "pairing_used") : notFound();
    }
    const linked = await devices.countDocuments(
      { ...DevicesService.active(userId), kind: { $ne: "android" } },
      { session },
    );
    if (linked >= MAX_LINKED_DEVICES) throw new ApiError(409, "device_limit");
    const doc: DeviceDoc = {
      _id: deviceId,
      userId,
      kind: pairing.kind,
      name: pairing.name,
      installId: null,
      publicKey: pairing.publicKey,
      createdAt: now,
      lastSeenAt: now,
      unclaimedUntil: pairing.expiresAt,
    };
    await devices.insertOne(doc, { session });
    return doc;
  });
  logger.info({ userId, deviceId: device._id }, "Device linked");
  return { device: DevicesService.toDevice(device, auth) };
}

/** The new device picks up its session and the wrapped bundle, once. */
export async function claim(
  id: string,
  pollToken: string,
): Promise<ClaimedPairing | PendingPairing> {
  const { pairings, devices } = Db.data();
  const pairing = await pairings.findOne({
    _id: id,
    pollTokenHash: hashOpaqueToken(pollToken),
    expiresAt: { $gt: new Date() },
  });
  if (!pairing) throw notFound();
  if (pairing.state === "pending") return { state: "pending" };
  const { userId, deviceId } = pairing;
  if (pairing.state === "claimed" || !userId || !deviceId) {
    throw new ApiError(409, "pairing_used");
  }

  return Db.accountTransaction(userId, async ({ session, user }) => {
    const approved = await pairings.findOneAndUpdate(
      { _id: id, state: "approved" },
      { $set: { state: "claimed" }, $unset: { answer: "" } },
      { session, returnDocument: "before" },
    );
    if (!approved?.answer) throw new ApiError(409, "pairing_used");
    const device = await devices.findOneAndUpdate(
      { _id: deviceId, userId },
      { $unset: { unclaimedUntil: "" }, $set: { lastSeenAt: Date.now() } },
      { session, returnDocument: "after" },
    );
    // The phone unlinked it before it got here.
    if (!device) throw notFound();
    return {
      session: await SessionsService.issue(user, device, session),
      ...approved.answer,
    };
  });
}

export * as PairingsService from "./pairings.service.ts";
