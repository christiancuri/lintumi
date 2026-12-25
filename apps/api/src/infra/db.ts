import { MongoClient } from "mongodb";
import type { Binary, ClientSession, Collection } from "mongodb";

import type {
  CommandState,
  CommandType,
  ContactInput,
  SimInput,
  DeviceKind,
  LinkedDeviceKind,
  MessageInput,
} from "@lintumi/common";

import { ApiError } from "./http.ts";

export interface UserDoc {
  _id: string;
  email: string;
  /** Accounts that sign in with a password. The others have `googleSub`. */
  passwordHash?: string;
  /** Google's id of the person. Their email can change, this never does. */
  googleSub?: string;
  createdAt: number;
  /** The last change number given out. Only `accountTransaction` moves it. */
  seq: number;
  /** Epoch of the account key, as announced by the phone. */
  epoch: number;
  /** Written by every account transaction, which makes them take turns. */
  rev: number;
  /** Set once deletion starts: from then on the account does not exist. */
  deleting?: true;
}

export interface DeviceDoc {
  _id: string;
  userId: string;
  kind: DeviceKind;
  name: string;
  /** Phones only. */
  installId: string | null;
  /** Linked devices only. */
  publicKey: string | null;
  createdAt: number;
  lastSeenAt: number;
  pushToken?: string;
  /** Its newest session, by refresh token id, until the first request. */
  unusedSession?: string;
  /** The account bundle of the last rotation, wrapped for this device. */
  key?: { epoch: number; publicKey: string; wrapped: string };
  /** Approved but not claimed: MongoDB removes the device at this time. */
  unclaimedUntil?: Date;
}

export interface RefreshTokenDoc {
  _id: string;
  userId: string;
  deviceId: string;
  /** When a newer token took its place. */
  rotatedAt: number | null;
  /** The token that took its place. */
  successor?: string;
  /** Its answer never arrived, and another token was given out instead. */
  replaced?: true;
  expiresAt: Date;
}

export interface PairingDoc {
  _id: string;
  pollTokenHash: string;
  publicKey: string;
  kind: LinkedDeviceKind;
  name: string;
  state: "pending" | "approved" | "claimed";
  expiresAt: Date;
  userId?: string;
  deviceId?: string;
  /** From the phone; dropped once claimed. */
  answer?: { publicKey: string; wrapped: string };
}

/** Records are keyed by `recordKey`, so an id only exists inside its account. */
interface RecordDoc {
  _id: string;
  userId: string;
  id: string;
  seq: number;
}

/** A message, a contact or a SIM. A deleted one stays, without its fields. */
export interface SyncedDoc<Fields> extends RecordDoc {
  fields: Fields | null;
}

export type MessageFields = Omit<MessageInput, "id">;
export type ContactFields = Omit<ContactInput, "id">;
export type SimFields = Omit<SimInput, "id">;

export interface CommandDoc extends RecordDoc {
  type: CommandType;
  payload: string;
  state: CommandState;
  errorCode: string | null;
  messageId: string | null;
  createdAt: number;
  expiresAt: number;
  deviceId: string;
  /** Its first seq: the order in which commands were made. */
  order: number;
}

export interface AttachmentDoc {
  _id: string;
  userId: string;
  epoch: number;
  data: Binary;
  createdAt: number;
  /** The message it belongs to and is deleted with, once the phone said so. */
  messageId?: string;
  /** Belongs to no message: MongoDB removes it at this time. */
  expiresAt?: Date;
}

export interface Collections {
  users: Collection<UserDoc>;
  devices: Collection<DeviceDoc>;
  refreshTokens: Collection<RefreshTokenDoc>;
  pairings: Collection<PairingDoc>;
  messages: Collection<SyncedDoc<MessageFields>>;
  contacts: Collection<SyncedDoc<ContactFields>>;
  sims: Collection<SyncedDoc<SimFields>>;
  commands: Collection<CommandDoc>;
  attachments: Collection<AttachmentDoc>;
}

let client: MongoClient | undefined;
let collections: Collections | undefined;

export function recordKey(userId: string, id: string): string {
  return `${userId}:${id}`;
}

export async function connect(uri: string, dbName: string): Promise<void> {
  client = new MongoClient(uri, {
    ignoreUndefined: true,
    serverSelectionTimeoutMS: 5000,
    // A change number a client has seen must survive a failover, or the same
    // number could be given to another change and be missed.
    readConcernLevel: "majority",
    writeConcern: { w: "majority" },
    readPreference: "primary",
  });
  await client.connect();
  const db = client.db(dbName);
  collections = {
    users: db.collection("users"),
    devices: db.collection("devices"),
    refreshTokens: db.collection("refresh_tokens"),
    pairings: db.collection("pairings"),
    messages: db.collection("messages"),
    contacts: db.collection("contacts"),
    sims: db.collection("sims"),
    commands: db.collection("commands"),
    attachments: db.collection("attachments"),
  };
  await createIndexes(collections);
}

async function createIndexes(c: Collections): Promise<void> {
  await Promise.all([
    c.users.createIndex({ email: 1 }, { unique: true }),
    c.users.createIndex({ googleSub: 1 }, { unique: true, sparse: true }),
    c.users.createIndex({ deleting: 1 }, { sparse: true }),
    c.devices.createIndex({ userId: 1 }),
    c.devices.createIndex({ pushToken: 1 }, { sparse: true }),
    c.devices.createIndex({ unclaimedUntil: 1 }, { expireAfterSeconds: 0 }),
    c.refreshTokens.createIndex({ userId: 1, deviceId: 1 }),
    c.refreshTokens.createIndex({ expiresAt: 1 }, { expireAfterSeconds: 0 }),
    c.pairings.createIndex({ expiresAt: 1 }, { expireAfterSeconds: 0 }),
    c.pairings.createIndex({ userId: 1 }, { sparse: true }),
    c.messages.createIndex({ userId: 1, id: 1 }),
    c.contacts.createIndex({ userId: 1, id: 1 }),
    c.messages.createIndex({ userId: 1, seq: 1 }),
    c.contacts.createIndex({ userId: 1, seq: 1 }),
    c.sims.createIndex({ userId: 1, seq: 1 }),
    c.commands.createIndex({ userId: 1, seq: 1 }),
    c.commands.createIndex({ userId: 1, state: 1, order: 1 }),
    c.commands.createIndex({ state: 1, expiresAt: 1 }),
    c.commands.createIndex({ createdAt: 1 }),
    c.attachments.createIndex({ userId: 1, messageId: 1 }),
    c.attachments.createIndex({ expiresAt: 1 }, { expireAfterSeconds: 0 }),
  ]);
}

export async function disconnect(): Promise<void> {
  await client?.close();
  client = undefined;
  collections = undefined;
}

export function data(): Collections {
  if (!collections) throw new Error("The database is not connected");
  return collections;
}

export async function isUp(): Promise<boolean> {
  try {
    if (!client) return false;
    await client.db("admin").command({ ping: 1 }, { timeoutMS: 2000 });
    return true;
  } catch {
    return false;
  }
}

/** Only for tests, which make their own databases. */
export async function dropDatabase(dbName: string): Promise<void> {
  await client?.db(dbName).dropDatabase();
}

export async function transaction<T>(
  run: (session: ClientSession) => Promise<T>,
): Promise<T> {
  if (!client) throw new Error("The database is not connected");
  return client.withSession((session) =>
    session.withTransaction(() => run(session), {
      readConcern: { level: "snapshot" },
      writeConcern: { w: "majority" },
    }),
  );
}

export interface AccountTransaction {
  session: ClientSession;
  /** The account as it is at the start of the transaction. */
  user: UserDoc;
  /** Takes the next `count` change numbers and returns the first. */
  takeSeqs(count: number): Promise<number>;
}

/**
 * The only way to change an account's records.
 *
 * Every one of these transactions writes the user document first, so two of
 * the same account can never overlap: MongoDB makes the later one start again.
 * The counter and the records it numbers commit together, hence a reader that
 * sees counter N also finds every record numbered up to N.
 */
export async function accountTransaction<T>(
  userId: string,
  run: (tx: AccountTransaction) => Promise<T>,
): Promise<T> {
  return transaction(async (session) => {
    const { users } = data();
    const user = await users.findOneAndUpdate(
      { _id: userId, deleting: { $exists: false } },
      { $inc: { rev: 1 } },
      { session, returnDocument: "after" },
    );
    if (!user) throw new ApiError(401, "session_revoked");
    let seq = user.seq;
    return run({
      session,
      user,
      takeSeqs: async (count) => {
        const first = seq + 1;
        seq += count;
        await users.updateOne({ _id: userId }, { $set: { seq } }, { session });
        return first;
      },
    });
  });
}

export function isDuplicateKeyError(error: unknown): boolean {
  return error instanceof Error && "code" in error && error.code === 11000;
}

export * as Db from "./db.ts";
