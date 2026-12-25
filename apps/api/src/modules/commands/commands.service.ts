import {
  COMMAND_MAX_TTL_MS,
  PENDING_COMMANDS_LIMIT,
  canMoveCommand,
} from "@lintumi/common";
import type {
  Command,
  CommandState,
  CommandStateBody,
  CreateCommandBody,
} from "@lintumi/common";

import type { Auth } from "../../infra/auth-hook.ts";
import { Db } from "../../infra/db.ts";
import type { AccountTransaction, CommandDoc } from "../../infra/db.ts";
import { ApiError } from "../../infra/http.ts";
import { EventsService } from "../events/events.service.ts";
import { PushService } from "../push/push.service.ts";

/** The sender's clock may run a little ahead of ours. */
const CLOCK_SKEW_MS = 5 * 60 * 1000;

/** A finished command is of no use after this, and an open one expired long ago. */
const KEPT_MS = 7 * 24 * 60 * 60 * 1000;

const CANCELLED = "cancelled";

export function toCommand(doc: CommandDoc): Command {
  return {
    id: doc.id,
    type: doc.type,
    payload: doc.payload,
    state: doc.state,
    errorCode: doc.errorCode,
    messageId: doc.messageId,
    createdAt: doc.createdAt,
    expiresAt: doc.expiresAt,
    deviceId: doc.deviceId,
    seq: doc.seq,
  };
}

/** Stores a command once, however many times it arrives. */
export async function create(
  auth: Auth,
  body: CreateCommandBody,
): Promise<{ command: Command; created: boolean }> {
  const { userId, deviceId } = auth;
  const { commands } = Db.data();
  const _id = Db.recordKey(userId, body.id);

  const result = await Db.accountTransaction(userId, async (tx) => {
    const known = await commands.findOne({ _id }, { session: tx.session });
    if (known) {
      const same =
        known.type === body.type &&
        known.payload === body.payload &&
        known.expiresAt === body.expiresAt;
      if (!same) throw new ApiError(409, "command_conflict");
      return { doc: known, created: false };
    }
    const now = Date.now();
    if (
      body.expiresAt <= now ||
      body.expiresAt > now + COMMAND_MAX_TTL_MS + CLOCK_SKEW_MS
    ) {
      throw new ApiError(400, "invalid_expiry");
    }
    const seq = await tx.takeSeqs(1);
    const doc: CommandDoc = {
      _id,
      userId,
      id: body.id,
      seq,
      order: seq,
      type: body.type,
      payload: body.payload,
      state: "queued",
      errorCode: null,
      messageId: null,
      createdAt: now,
      expiresAt: body.expiresAt,
      deviceId,
    };
    await commands.insertOne(doc, { session: tx.session });
    return { doc, created: true };
  });

  const { doc, created } = result;
  if (created) EventsService.changed(userId, doc.seq);
  // Also on a repeat: the first wake-up may be what got lost.
  if (doc.state === "queued") {
    void PushService.wakePhone(userId, doc.type === "send" ? "now" : "soon");
  }
  return { command: toCommand(doc), created };
}

export async function pending(userId: string): Promise<Command[]> {
  const docs = await Db.data()
    .commands.find({
      userId,
      $or: [
        { state: "accepted" },
        { state: "queued", expiresAt: { $gt: Date.now() } },
      ],
    })
    .sort({ order: 1 })
    .limit(PENDING_COMMANDS_LIMIT)
    .toArray();
  return docs.map(toCommand);
}

async function move(
  tx: AccountTransaction,
  doc: CommandDoc,
  change: Pick<CommandDoc, "state"> &
    Partial<Pick<CommandDoc, "errorCode" | "messageId">>,
): Promise<CommandDoc> {
  const next = { ...doc, ...change, seq: await tx.takeSeqs(1) };
  await Db.data().commands.replaceOne({ _id: doc._id }, next, {
    session: tx.session,
  });
  return next;
}

/**
 * Runs one step on a command. A queued command past its time expires here,
 * whatever was asked, so a late phone can never accept it.
 */
async function step(
  userId: string,
  id: string,
  next: (doc: CommandDoc) => Parameters<typeof move>[2] | "keep" | "refuse",
  unknown: "command_not_found" | "not_found" = "command_not_found",
): Promise<Command> {
  const result = await Db.accountTransaction(userId, async (tx) => {
    let doc = await Db.data().commands.findOne(
      { _id: Db.recordKey(userId, id) },
      { session: tx.session },
    );
    if (!doc) throw new ApiError(404, unknown);
    const before = doc.seq;
    if (doc.state === "queued" && doc.expiresAt <= Date.now()) {
      doc = await move(tx, doc, { state: "expired" });
    }
    const change = next(doc);
    if (typeof change === "object") doc = await move(tx, doc, change);
    // Refused outside: throwing here would undo the expiry.
    return { doc, refused: change === "refuse", changed: doc.seq !== before };
  });
  if (result.changed) EventsService.changed(userId, result.doc.seq);
  if (result.refused) throw new ApiError(409, "invalid_transition");
  return toCommand(result.doc);
}

export async function setState(
  userId: string,
  id: string,
  { state, errorCode, messageId }: CommandStateBody,
): Promise<Command> {
  return step(
    userId,
    id,
    (doc) => {
      if (doc.state === state) return "keep";
      if (!canMoveCommand(doc.type, doc.state, state)) return "refuse";
      return {
        state,
        errorCode: errorCode ?? doc.errorCode,
        messageId: messageId ?? doc.messageId,
      };
    },
    // A late report on a removed command. Phones up to 0.3.0 only let go of it
    // on this code; on any other they stop syncing.
    "not_found",
  );
}

export async function cancel(userId: string, id: string): Promise<Command> {
  return step(userId, id, (doc) => {
    if (doc.state === "failed" && doc.errorCode === CANCELLED) return "keep";
    if (doc.state !== "queued") return "refuse";
    return { state: "failed", errorCode: CANCELLED };
  });
}

const EXPIRABLE: CommandState = "queued";

/** Expires every queued command past its time. Returns how many. */
export async function expireDue(): Promise<number> {
  const due = await Db.data()
    .commands.find({ state: EXPIRABLE, expiresAt: { $lte: Date.now() } })
    .limit(500)
    .toArray();
  for (const { userId, id } of due) {
    // The step itself expires it; there is nothing else to do.
    await step(userId, id, () => "keep");
  }
  return due.length;
}

/**
 * Removes commands a week after they were made, whatever their state. Takes
 * no seq: clients keep what they have read, and no other change is affected.
 */
export async function removeOld(): Promise<number> {
  const { deletedCount } = await Db.data().commands.deleteMany({
    createdAt: { $lte: Date.now() - KEPT_MS },
  });
  return deletedCount;
}

export * as CommandsService from "./commands.service.ts";
