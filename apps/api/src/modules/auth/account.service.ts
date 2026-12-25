import { randomUUID } from "node:crypto";

import type {
  DeleteAccountBody,
  GoogleBody,
  LoginBody,
  MeResponse,
  RegisterBody,
  Session,
  SignInDevice,
} from "@lintumi/common";

import type { Auth } from "../../infra/auth-hook.ts";
import { Db } from "../../infra/db.ts";
import type { DeviceDoc, UserDoc } from "../../infra/db.ts";
import { Env } from "../../infra/env.ts";
import { ApiError } from "../../infra/http.ts";
import { logger } from "../../infra/logger.ts";
import { DevicesService } from "../devices/devices.service.ts";
import { EventsService } from "../events/events.service.ts";
import { GoogleService } from "./google.service.ts";
import type { GoogleIdentity } from "./google.ts";
import { hashPassword, verifyDummy, verifyPassword } from "./password.ts";
import { SessionsService } from "./sessions.service.ts";

/** Deleting an account takes a token made just for that. */
const GOOGLE_PROOF_MAX_AGE_MS = 5 * 60 * 1000;

function newPhone(userId: string, device: SignInDevice): DeviceDoc {
  const now = Date.now();
  return {
    _id: randomUUID(),
    userId,
    kind: device.kind,
    name: device.name,
    installId: device.installId,
    publicKey: null,
    createdAt: now,
    lastSeenAt: now,
  };
}

export async function register(body: RegisterBody): Promise<Session> {
  if (!Env.REGISTRATION_OPEN) throw new ApiError(403, "registration_closed");
  if (await Db.data().users.findOne({ email: body.email })) {
    throw new ApiError(409, "email_taken");
  }
  const passwordHash = await hashPassword(body.password, Env.ARGON2_PEPPER);
  return create({ email: body.email, passwordHash }, body.device);
}

async function create(
  owner: Pick<UserDoc, "email" | "passwordHash" | "googleSub">,
  device: SignInDevice,
): Promise<Session> {
  const { users, devices } = Db.data();
  const user: UserDoc = {
    _id: randomUUID(),
    ...owner,
    createdAt: Date.now(),
    seq: 0,
    epoch: 1,
    rev: 0,
  };
  const phone = newPhone(user._id, device);
  try {
    const created = await Db.transaction(async (session) => {
      await users.insertOne(user, { session });
      await devices.insertOne(phone, { session });
      return SessionsService.issue(user, phone, session);
    });
    logger.info({ userId: user._id }, "Account created");
    return created;
  } catch (error) {
    if (Db.isDuplicateKeyError(error)) throw new ApiError(409, "email_taken");
    throw error;
  }
}

export async function login(body: LoginBody): Promise<Session> {
  const user = await Db.data().users.findOne({ email: body.email });
  // An account of Google has no password: the same answer as no account.
  if (!user?.passwordHash) {
    await verifyDummy(body.password, Env.ARGON2_PEPPER);
    throw new ApiError(401, "invalid_credentials");
  }
  if (
    !(await verifyPassword(user.passwordHash, body.password, Env.ARGON2_PEPPER))
  ) {
    throw new ApiError(401, "invalid_credentials");
  }
  return signIn(user, body.device);
}

/** Signs in with Google, creating the account at the first time. */
export async function google(body: GoogleBody): Promise<Session> {
  const identity = await GoogleService.identify(body.idToken);
  if (!identity) throw new ApiError(401, "invalid_google_token");
  const known = await findGoogleUser(identity);
  if (known) return signIn(known, body.device);

  if (!Env.REGISTRATION_OPEN) throw new ApiError(403, "registration_closed");
  const { sub: googleSub, email } = identity;
  try {
    return await create({ email, googleSub }, body.device);
  } catch (error) {
    // Someone was faster: maybe this same person, with a second tap.
    const created = await findGoogleUser(identity);
    if (created) return signIn(created, body.device);
    throw error;
  }
}

/**
 * The account of a Google user, by Google's id and never by email. Nobody
 * proves an email when registering with a password, so an account that has
 * this one may belong to someone else: the two are never joined.
 */
async function findGoogleUser({
  sub,
  email,
}: GoogleIdentity): Promise<UserDoc | undefined> {
  const users = await Db.data()
    .users.find({ $or: [{ googleSub: sub }, { email }] })
    .toArray();
  const own = users.find((user) => user.googleSub === sub);
  const [other] = users;
  if (own || !other) return own;
  throw new ApiError(409, other.passwordHash ? "use_password" : "email_taken");
}

/** Signs the phone in. Any other phone of the account is signed out. */
async function signIn(user: UserDoc, device: SignInDevice): Promise<Session> {
  const { devices, refreshTokens } = Db.data();
  const { signedIn, replaced } = await Db.accountTransaction(
    user._id,
    async ({ session }) => {
      const phones = await devices
        .find({ userId: user._id, kind: "android" }, { session })
        .toArray();
      // The same installation keeps its device id.
      const known = phones.find(
        (phone) => phone.installId === device.installId,
      );
      const phone: DeviceDoc = known
        ? { ...known, name: device.name, lastSeenAt: Date.now() }
        : newPhone(user._id, device);
      const phoneIds = phones.map((other) => other._id);
      await refreshTokens.deleteMany(
        { userId: user._id, deviceId: { $in: phoneIds } },
        { session },
      );
      await devices.deleteMany({ _id: { $in: phoneIds } }, { session });
      await devices.insertOne(phone, { session });
      return {
        signedIn: await SessionsService.issue(user, phone, session),
        replaced: phoneIds.filter((id) => id !== phone._id),
      };
    },
  );
  for (const deviceId of replaced) EventsService.revoke(user._id, deviceId);
  return signedIn;
}

export async function me(auth: Auth): Promise<MeResponse> {
  const { users, devices } = Db.data();
  const [user, device] = await Promise.all([
    users.findOne({ _id: auth.userId }),
    devices.findOne({ _id: auth.deviceId, userId: auth.userId }),
  ]);
  if (!user || !device) throw new ApiError(401, "session_revoked");
  return {
    user: { id: user._id, email: user.email },
    device: DevicesService.toDevice(device, auth),
  };
}

/** 403, not 401, which would send the client to refresh its session. */
async function proveOwner(
  user: UserDoc,
  proof: DeleteAccountBody,
): Promise<void> {
  if ("password" in proof) {
    const { passwordHash } = user;
    const ok =
      passwordHash !== undefined &&
      (await verifyPassword(passwordHash, proof.password, Env.ARGON2_PEPPER));
    if (!ok) throw new ApiError(403, "invalid_password");
    return;
  }
  const identity = await GoogleService.identify(proof.googleIdToken);
  if (
    !identity ||
    identity.sub !== user.googleSub ||
    Date.now() - identity.issuedAt > GOOGLE_PROOF_MAX_AGE_MS
  ) {
    throw new ApiError(403, "invalid_google_token");
  }
}

export async function remove(
  userId: string,
  proof: DeleteAccountBody,
): Promise<void> {
  const user = await Db.data().users.findOne({ _id: userId });
  if (!user) throw new ApiError(401, "session_revoked");
  await proveOwner(user, proof);
  await Db.data().users.updateOne(
    { _id: userId },
    { $set: { deleting: true } },
  );
  await purge(userId);
  logger.info({ userId }, "Account deleted");
}

/**
 * The user goes last: if the process stops halfway, `finishDeletions` still
 * finds it. Once marked, no account transaction can add anything.
 */
async function purge(userId: string): Promise<void> {
  const c = Db.data();
  const owned = [
    c.devices,
    c.refreshTokens,
    c.pairings,
    c.messages,
    c.contacts,
    c.sims,
    c.commands,
    c.attachments,
  ];
  for (const collection of owned) await collection.deleteMany({ userId });
  EventsService.revokeAccount(userId);
  await c.users.deleteOne({ _id: userId });
}

/** Completes deletions that a stop or an error interrupted. */
export async function finishDeletions(): Promise<void> {
  const users = await Db.data().users.find({ deleting: true }).toArray();
  for (const user of users) await purge(user._id);
}

export * as AccountService from "./account.service.ts";
